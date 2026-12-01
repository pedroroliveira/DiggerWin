using Garimpo.Core.Config;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;

namespace Garimpo.Core.Simulation;

public enum CherryState
{
    Hidden,
    Visible,
    Taken,
}

public enum DeathCause
{
    None,
    Monster,
    Bag,
}

/// <summary>
/// Estado completo de uma fase e as regras que o fazem avançar em passos fixos.
/// Não conhece teclado, texturas nem áudio: recebe <see cref="PlayerInput"/> e emite <see cref="GameEvent"/>s.
/// </summary>
/// <remarks>
/// Ordem de cada passo (fixa, para resultados determinísticos):
/// jogador → sacos (queda/esmagamento) → entrada de monstros → monstros → projétil →
/// contatos jogador×monstro → coletas → bônus → limpeza → conclusão da fase.
/// Mortes, remoções e pontos são aplicados uma única vez: entidades mortas mudam de estado
/// imediatamente e todas as rotinas ignoram quem já está morrendo.
/// </remarks>
public sealed class World
{
    private static readonly Comparison<Bag> BagUpdateOrder = static (a, b) =>
    {
        // De baixo para cima: o apoio de um saco é resolvido antes do saco de cima.
        int c = b.Motion.Cell.Y.CompareTo(a.Motion.Cell.Y);
        if (c != 0)
        {
            return c;
        }

        c = a.Motion.Cell.X.CompareTo(b.Motion.Cell.X);
        return c != 0 ? c : a.Id.CompareTo(b.Id);
    };

    private readonly bool[] _emeralds;
    private readonly ScoreKeeper _score;
    private readonly EventLog _events;
    private readonly Rng _rng;
    private readonly int[] _dist;
    private readonly int[] _queue;
    private int _distStamp = -1;
    private int _stepIndex;
    private int _nextMonsterId = 1;
    private bool _bonusWarned;

    public World(MapDefinition map, int levelNumber, GameConfig config, ScoreKeeper score, EventLog events, Rng rng)
    {
        Map = map;
        LevelNumber = levelNumber;
        Config = config;
        Difficulty = Difficulty.ForLevel(levelNumber, config);
        _score = score;
        _events = events;
        _rng = rng;

        Terrain = Terrain.FromMap(map);
        _emeralds = new bool[map.Width * map.Height];
        foreach (var e in map.Emeralds)
        {
            _emeralds[Terrain.Index(e)] = true;
            EmeraldCount++;
        }

        int bagId = 1;
        foreach (var b in map.Bags)
        {
            Bags.Add(new Bag(bagId++, b));
        }

        Player = new Player(map.PlayerStart);
        Spawner = new MonsterSpawner(Difficulty.TotalMonsters, config.FirstSpawnDelay);
        CherryCell = map.CherryCell;
        _dist = new int[map.Width * map.Height];
        _queue = new int[map.Width * map.Height];
    }

    public GameConfig Config { get; }

    public Difficulty Difficulty { get; }

    public MapDefinition Map { get; }

    public int LevelNumber { get; }

    public Terrain Terrain { get; }

    public Player Player { get; }

    public List<Bag> Bags { get; } = new();

    public List<Monster> Monsters { get; } = new();

    public Projectile Shot { get; } = new();

    public MonsterSpawner Spawner { get; }

    public CherryState Cherry { get; private set; }

    public Cell CherryCell { get; }

    public float BonusTimeLeft { get; private set; }

    public bool BonusActive => BonusTimeLeft > 0f;

    public bool BonusWarning => BonusActive && BonusTimeLeft <= Config.BonusWarningSeconds;

    public int BonusChain { get; private set; }

    public int EmeraldCount { get; private set; }

    /// <summary>Tempo de simulação da fase (para animações e regras temporais).</summary>
    public float Time { get; private set; }

    public bool PlayerDead { get; private set; }

    public DeathCause LastDeathCause { get; private set; }

    public bool IsComplete { get; private set; }

    /// <summary>Disparo disponível: sem projétil em voo e recarga concluída.</summary>
    public bool CanFire => Player.Alive && !Shot.Active && Player.FireCooldown <= 0f;

    /// <summary>Fração de recarga (0 = acabou de disparar, 1 = pronto).</summary>
    public float FireReadiness =>
        Shot.Active ? 0f : 1f - Math.Clamp(Player.FireCooldown / MathF.Max(0.01f, Difficulty.FireCooldown), 0f, 1f);

    public bool HasEmerald(Cell c) => Terrain.InBounds(c) && _emeralds[Terrain.Index(c)];

    public int AliveMonsterCount
    {
        get
        {
            int n = 0;
            foreach (var m in Monsters)
            {
                if (m.State != MonsterState.Dying)
                {
                    n++;
                }
            }

            return n;
        }
    }

    // =====================================================================================
    // Passo de simulação
    // =====================================================================================

    public void Update(float dt, PlayerInput input)
    {
        if (IsComplete || PlayerDead)
        {
            return;
        }

        Time += dt;
        _stepIndex++;

        UpdatePlayer(dt, input);
        UpdateBags(dt);
        UpdateSpawner(dt);
        UpdateMonsters(dt);
        UpdateShot(dt);
        ResolveContacts();
        ResolvePickups();
        UpdateBonus(dt);
        Cleanup();
        CheckCompletion();
    }

    // =====================================================================================
    // Jogador
    // =====================================================================================

    private void UpdatePlayer(float dt, PlayerInput input)
    {
        var p = Player;
        if (!p.Alive)
        {
            return;
        }

        p.AnimTime += dt;
        if (!Shot.Active && p.FireCooldown > 0f)
        {
            p.FireCooldown = MathF.Max(0f, p.FireCooldown - dt);
        }

        if (input.Fire)
        {
            TryFire();
        }

        var desired = input.Direction;
        bool newlyRequested = desired != p.LastDesired;
        p.LastDesired = desired;
        ref var m = ref p.Motion;

        if (m.IsMoving && desired != Direction.None && desired != m.Dir)
        {
            if (desired == m.Dir.Opposite())
            {
                ReversePlayer();
            }
            else
            {
                // Curva pedida no meio do passo: memoriza e, se acabou de ser pedida perto da
                // origem, volta suavemente para fazer a curva lá (tolerância de controle).
                p.BufferedTurn = desired;
                p.BufferTimer = Config.TurnBufferSeconds;
                if (newlyRequested && m.Progress <= Config.TurnTolerance && CanPlayerEnter(m.Cell, desired, out _))
                {
                    ReversePlayer();
                }
            }
        }
        else if (p.BufferTimer > 0f)
        {
            p.BufferTimer -= dt;
            if (p.BufferTimer <= 0f)
            {
                p.BufferedTurn = Direction.None;
            }
        }

        float timeLeft = dt;
        for (int guard = 0; guard < 6 && timeLeft > 1e-6f; guard++)
        {
            if (!m.IsMoving && !TryStartPlayerMove(desired))
            {
                break;
            }

            float rate = PlayerRate(p);
            float needed = (1f - m.Progress) / rate;
            if (timeLeft < needed)
            {
                m.Progress += rate * timeLeft;
                timeLeft = 0f;
                if (p.Digging && !p.DigApplied && m.Progress >= 0.5f)
                {
                    ApplyPlayerDig();
                }
            }
            else
            {
                timeLeft -= needed;
                m.Progress = 1f;
                if (p.Digging && !p.DigApplied)
                {
                    ApplyPlayerDig();
                }

                ArrivePlayer();
            }
        }
    }

    private float PlayerRate(Player p)
    {
        float rate = Config.PlayerSpeed;
        if (p.Digging)
        {
            rate *= Config.PlayerDigSpeedFactor;
        }

        if (p.PushingBag is not null)
        {
            rate *= Config.PushSpeedFactor;
        }

        return rate;
    }

    private bool TryStartPlayerMove(Direction desired)
    {
        var p = Player;
        // A curva memorizada é a intenção mais recente: tem prioridade.
        if (p.BufferTimer > 0f && p.BufferedTurn != Direction.None && p.BufferedTurn != desired &&
            TryStartPlayerDirection(p.BufferedTurn))
        {
            p.BufferedTurn = Direction.None;
            p.BufferTimer = 0f;
            return true;
        }

        if (desired == Direction.None)
        {
            return false;
        }

        if (TryStartPlayerDirection(desired))
        {
            if (p.BufferedTurn == desired)
            {
                p.BufferedTurn = Direction.None;
                p.BufferTimer = 0f;
            }

            return true;
        }

        // Bloqueado: vira no lugar (permite mirar o disparo).
        p.Facing = desired;
        return false;
    }

    private bool TryStartPlayerDirection(Direction d)
    {
        var p = Player;
        ref var m = ref p.Motion;
        if (!CanPlayerEnter(m.Cell, d, out var push))
        {
            return false;
        }

        m.Start(d);
        p.Facing = d;
        p.Digging = !Terrain.CanTravel(m.Cell, d);
        p.DigApplied = false;
        p.PushingBag = push;
        if (push is not null)
        {
            push.StartPush(d, PlayerRate(p));
            _events.Emit(GameEventType.BagPushed, push.Motion.Center);
        }

        return true;
    }

    /// <summary>Regras de bloqueio do jogador: bordas e sacos (empurráveis só na horizontal, se houver espaço).</summary>
    private bool CanPlayerEnter(Cell from, Direction d, out Bag? push)
    {
        push = null;
        var target = from.Step(d);
        if (!Terrain.InBounds(target))
        {
            return false;
        }

        var bag = SolidBagAt(target);
        if (bag is null)
        {
            return true;
        }

        if (bag.State == BagState.Rest && d.IsHorizontal() && bag.Motion.Cell == target && CanPushBag(bag, d))
        {
            push = bag;
            return true;
        }

        return false;
    }

    private bool CanPushBag(Bag bag, Direction d)
    {
        var dest = bag.Motion.Cell.Step(d);
        if (!Terrain.InBounds(dest) || SolidBagAt(dest) is not null || GoldAt(dest) is not null || HasEmerald(dest))
        {
            return false;
        }

        foreach (var mo in Monsters)
        {
            if (mo.State != MonsterState.Dying && mo.Motion.Occupies(dest))
            {
                return false;
            }
        }

        return true;
    }

    private void ReversePlayer()
    {
        var p = Player;
        ReverseMotion(ref p.Motion, p.Digging, p.DigApplied, out bool digging);
        p.Digging = digging;
        p.DigApplied = false;
        p.PushingBag = null; // o saco termina sozinho o passo dele
        p.Facing = p.Motion.Dir;
    }

    /// <summary>
    /// Inverte um passo. Se a escavação ainda não tinha sido aplicada, a entidade apenas
    /// "sai de ré" da terra, sem abrir nada; caso contrário segue as regras normais.
    /// </summary>
    private void ReverseMotion(ref GridMotion m, bool digging, bool digApplied, out bool newDigging)
    {
        bool backingOut = digging && !digApplied;
        m.Reverse();
        newDigging = !backingOut && !Terrain.CanTravel(m.Cell, m.Dir);
    }

    private void ApplyPlayerDig()
    {
        var p = Player;
        p.DigApplied = true;
        var target = p.Motion.Target;
        if (Terrain.Dig(p.Motion.Cell, p.Motion.Dir))
        {
            _events.Emit(GameEventType.Dig, GridSpace.CellCenter(target));
        }

        CollectEmeraldAt(target);
    }

    private void ArrivePlayer()
    {
        var p = Player;
        p.Motion.Arrive();
        p.Digging = false;
        p.DigApplied = false;
        p.PushingBag = null;
    }

    private void CollectEmeraldAt(Cell c)
    {
        if (!TakeEmerald(c))
        {
            return;
        }

        var pos = GridSpace.CellCenter(c);
        int bonus = _score.RegisterEmerald(Time, pos);
        _events.Emit(GameEventType.EmeraldCollected, pos, Config.EmeraldPoints);
        if (bonus > 0)
        {
            _events.Emit(GameEventType.EmeraldStreak, pos, bonus);
        }
    }

    private bool TakeEmerald(Cell c)
    {
        if (!HasEmerald(c))
        {
            return false;
        }

        _emeralds[Terrain.Index(c)] = false;
        EmeraldCount--;
        return true;
    }

    private void KillPlayer(DeathCause cause)
    {
        if (!Player.Alive)
        {
            return;
        }

        Player.Alive = false;
        PlayerDead = true;
        LastDeathCause = cause;
        _events.Emit(GameEventType.PlayerDied, Player.Motion.Center);
    }

    // =====================================================================================
    // Disparo
    // =====================================================================================

    private void TryFire()
    {
        if (!CanFire)
        {
            return;
        }

        var center = Player.Motion.Center;
        var cell = GridSpace.WorldToCell(center);
        cell = new Cell(Math.Clamp(cell.X, 0, Terrain.Width - 1), Math.Clamp(cell.Y, 0, Terrain.Height - 1));
        Shot.Fire(center, Player.Facing, cell);
        _events.Emit(GameEventType.Shot, center);
    }

    private void UpdateShot(float dt)
    {
        if (!Shot.Active)
        {
            return;
        }

        Shot.Age += dt;
        const float wallStop = 5f;
        var dir = Vec2.FromDirection(Shot.Dir);
        float remaining = Config.ProjectileSpeed * GridSpace.CellSize * dt;

        if (CheckShotHit())
        {
            return;
        }

        while (remaining > 0f)
        {
            float step = MathF.Min(remaining, 3f);
            remaining -= step;

            var center = GridSpace.CellCenter(Shot.Cell);
            var next = Shot.Position + dir * step;
            float along = (next.X - center.X) * dir.X + (next.Y - center.Y) * dir.Y;
            var ahead = Shot.Cell.Step(Shot.Dir);
            bool open = Terrain.CanTravel(Shot.Cell, Shot.Dir) && SolidBagAt(ahead) is null;

            if (!open && along >= wallStop)
            {
                Shot.Position = center + dir * wallStop;
                ImpactShot();
                return;
            }

            Shot.Position = next;
            if (along >= GridSpace.HalfCell)
            {
                Shot.Cell = ahead;
            }

            if (CheckShotHit())
            {
                return;
            }
        }
    }

    private bool CheckShotHit()
    {
        var pos = Shot.Position;
        foreach (var mo in Monsters)
        {
            if (!mo.IsInteractive)
            {
                continue;
            }

            var c = mo.Motion.Center;
            if (MathF.Abs(c.X - pos.X) < 8f && MathF.Abs(c.Y - pos.Y) < 8f)
            {
                KillMonster(mo, KillCause.Shot);
                ImpactShot();
                return true;
            }
        }

        return false;
    }

    private void ImpactShot()
    {
        Shot.Active = false;
        Player.FireCooldown = Difficulty.FireCooldown;
        _events.Emit(GameEventType.ShotImpact, Shot.Position);
    }

    // =====================================================================================
    // Sacos e ouro
    // =====================================================================================

    public Bag? SolidBagAt(Cell c)
    {
        foreach (var b in Bags)
        {
            if (b.IsSolid && b.Motion.Occupies(c))
            {
                return b;
            }
        }

        return null;
    }

    public Bag? GoldAt(Cell c)
    {
        foreach (var b in Bags)
        {
            if (b.State == BagState.Gold && b.Motion.Cell == c)
            {
                return b;
            }
        }

        return null;
    }

    public bool IsBagSupported(Bag bag)
    {
        var below = bag.Motion.Cell.Step(Direction.Down);
        if (!Terrain.InBounds(below) || !Terrain.IsOpen(below))
        {
            return true; // fundo do mapa ou terra
        }

        foreach (var other in Bags)
        {
            if (!ReferenceEquals(other, bag) && other.IsSupport && other.Motion.Occupies(below))
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateBags(float dt)
    {
        Bags.Sort(BagUpdateOrder);
        for (int i = 0; i < Bags.Count; i++)
        {
            var bag = Bags[i];
            bag.StateTime += dt;
            switch (bag.State)
            {
                case BagState.Rest:
                    if (!IsBagSupported(bag))
                    {
                        bag.SetState(BagState.Wobbling);
                        bag.Timer = Config.BagWobbleSeconds;
                        _events.Emit(GameEventType.BagWobble, bag.Motion.Center);
                    }

                    break;

                case BagState.Wobbling:
                    if (IsBagSupported(bag))
                    {
                        bag.SetState(BagState.Rest);
                        break;
                    }

                    bag.Timer -= dt;
                    if (bag.Timer <= 0f)
                    {
                        bag.SetState(BagState.Falling);
                        bag.FallStartRow = bag.Motion.Cell.Y;
                        bag.Motion.Start(Direction.Down);
                        bag.DigApplied = false;
                        _events.Emit(GameEventType.BagFall, bag.Motion.Center);
                    }

                    break;

                case BagState.Pushed:
                    AdvanceBagPush(bag, dt);
                    break;

                case BagState.Falling:
                    AdvanceBagFall(bag, dt);
                    break;

                case BagState.Settling:
                    bag.Timer -= dt;
                    if (bag.Timer <= 0f)
                    {
                        bag.SetState(BagState.Rest);
                    }

                    break;

                case BagState.Gold:
                    bag.Timer -= dt;
                    if (bag.Timer <= 0f)
                    {
                        bag.SetState(BagState.Gone);
                        _events.Emit(GameEventType.GoldVanished, bag.Motion.Center);
                    }

                    break;
            }
        }
    }

    private void AdvanceBagPush(Bag bag, float dt)
    {
        ref var m = ref bag.Motion;
        m.Progress += bag.PushRate * dt;
        if (!bag.DigApplied && m.Progress >= 0.5f)
        {
            bag.DigApplied = true;
            Terrain.Dig(m.Cell, m.Dir);
        }

        if (m.Progress >= 1f)
        {
            if (!bag.DigApplied)
            {
                Terrain.Dig(m.Cell, m.Dir);
            }

            m.Arrive();
            bag.DigApplied = false;
            bag.SetState(BagState.Rest);
        }
    }

    private void AdvanceBagFall(Bag bag, float dt)
    {
        ref var m = ref bag.Motion;
        float remaining = Config.BagFallSpeed * dt;
        while (remaining > 1e-6f && bag.State == BagState.Falling)
        {
            float step = MathF.Min(remaining, 1f - m.Progress);
            m.Progress += step;
            remaining -= step;

            if (!bag.DigApplied && m.Progress >= 0.5f)
            {
                bag.DigApplied = true;
                Terrain.Dig(m.Cell, Direction.Down);
                GoldAt(m.Target)?.SetState(BagState.Gone); // ouro atingido pela queda some
            }

            CrushUnder(bag);

            if (m.Progress >= 1f - 1e-5f)
            {
                m.Arrive();
                bag.DigApplied = false;
                if (IsBagSupported(bag))
                {
                    LandBag(bag);
                }
                else
                {
                    m.Start(Direction.Down);
                }
            }
        }
    }

    private void LandBag(Bag bag)
    {
        int fallen = bag.Motion.Cell.Y - bag.FallStartRow;
        if (fallen >= Config.BagBreakMinFallCells)
        {
            bag.SetState(BagState.Gold);
            bag.Timer = Difficulty.GoldLifetime;
            _events.Emit(GameEventType.BagBreak, bag.Motion.Center);
        }
        else
        {
            bag.SetState(BagState.Settling);
            bag.Timer = Config.BagSettleSeconds;
            _events.Emit(GameEventType.BagLand, bag.Motion.Center);
        }
    }

    /// <summary>Saco em queda esmaga quem estiver logo abaixo dele (jogador e monstros).</summary>
    private void CrushUnder(Bag bag)
    {
        var top = bag.Motion.TopLeft;
        if (Player.Alive && IsUnder(top, Player.Motion.TopLeft))
        {
            KillPlayer(DeathCause.Bag);
        }

        foreach (var mo in Monsters)
        {
            if (mo.State != MonsterState.Dying && IsUnder(top, mo.Motion.TopLeft))
            {
                KillMonster(mo, KillCause.Bag);
            }
        }

        static bool IsUnder(Vec2 bagTop, Vec2 entityTop)
        {
            float dy = entityTop.Y - bagTop.Y;
            return MathF.Abs(entityTop.X - bagTop.X) < 12f && dy > 0f && dy < 14f;
        }
    }

    // =====================================================================================
    // Monstros
    // =====================================================================================

    private void UpdateSpawner(float dt)
    {
        var s = Spawner;
        if (s.AllSpawned)
        {
            if (Cherry == CherryState.Hidden)
            {
                Cherry = CherryState.Visible;
                _events.Emit(GameEventType.CherryAppeared, GridSpace.CellCenter(CherryCell));
            }

            return;
        }

        s.Timer -= dt;
        if (s.Timer > 0f)
        {
            return;
        }

        if (AliveMonsterCount >= Difficulty.MaxActive)
        {
            s.Timer = Config.SpawnRetrySeconds;
            return;
        }

        int entries = Map.MonsterEntries.Count;
        for (int k = 0; k < entries; k++)
        {
            int index = (s.NextEntry + k) % entries;
            var entry = Map.MonsterEntries[index];
            if (!IsEntryFree(entry))
            {
                continue;
            }

            var mo = new Monster(_nextMonsterId++, entry)
            {
                State = MonsterState.Spawning,
                Timer = Config.MonsterSpawnSeconds,
                Facing = entry.X >= Terrain.Width / 2 ? Direction.Left : Direction.Right,
            };
            Monsters.Add(mo);
            s.Spawned++;
            s.NextEntry = (index + 1) % entries;
            s.Timer = Difficulty.SpawnInterval;
            _events.Emit(GameEventType.MonsterSpawned, mo.Motion.Center);
            return;
        }

        s.Timer = Config.SpawnRetrySeconds;
    }

    private bool IsEntryFree(Cell entry)
    {
        if (SolidBagAt(entry) is not null)
        {
            return false;
        }

        if (Player.Alive && Player.Motion.NearestCell.ManhattanTo(entry) <= 1)
        {
            return false;
        }

        foreach (var mo in Monsters)
        {
            if (mo.State != MonsterState.Dying && mo.Motion.Occupies(entry))
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateMonsters(float dt)
    {
        for (int i = 0; i < Monsters.Count; i++)
        {
            var mo = Monsters[i];
            mo.AnimTime += dt;
            switch (mo.State)
            {
                case MonsterState.Spawning:
                    mo.Timer -= dt;
                    if (mo.Timer <= 0f)
                    {
                        mo.State = MonsterState.Active;
                    }

                    break;
                case MonsterState.Transforming:
                    mo.Timer -= dt;
                    if (mo.Timer <= 0f)
                    {
                        FinishTransform(mo);
                    }

                    break;
                case MonsterState.Dying:
                    mo.Timer -= dt;
                    break;
                case MonsterState.Active:
                    StepMonster(mo, dt);
                    break;
            }
        }
    }

    private void StepMonster(Monster mo, float dt)
    {
        if (mo.Kind == MonsterKind.Furao)
        {
            mo.FuraoTimeLeft -= dt;
        }

        ref var m = ref mo.Motion;
        float timeLeft = dt;
        for (int guard = 0; guard < 6 && timeLeft > 1e-6f; guard++)
        {
            if (!m.IsMoving)
            {
                if (mo.Kind == MonsterKind.Furao && mo.FuraoTimeLeft <= 0f)
                {
                    BeginTransform(mo, MonsterKind.Olhudo);
                    return;
                }

                var dir = ChooseMonsterDirection(mo);
                if (dir == Direction.None)
                {
                    mo.StuckTime += timeLeft;
                    if (mo.Kind == MonsterKind.Olhudo && !BonusActive &&
                        mo.StuckTime >= Config.MonsterStuckSeconds && CanAddFurao())
                    {
                        BeginTransform(mo, MonsterKind.Furao);
                    }

                    return;
                }

                mo.StuckTime = 0f;
                m.Start(dir);
                mo.Facing = dir;
                mo.LastDir = dir;
                mo.Digging = !Terrain.CanTravel(m.Cell, dir);
                mo.DigApplied = false;
            }

            float rate = MonsterRate(mo);
            float needed = (1f - m.Progress) / rate;
            if (timeLeft < needed)
            {
                m.Progress += rate * timeLeft;
                timeLeft = 0f;
                if (mo.Digging && !mo.DigApplied && m.Progress >= 0.5f)
                {
                    ApplyMonsterDig(mo);
                }
            }
            else
            {
                timeLeft -= needed;
                m.Progress = 1f;
                if (mo.Digging && !mo.DigApplied)
                {
                    ApplyMonsterDig(mo);
                }

                m.Arrive();
                mo.Digging = false;
                mo.DigApplied = false;

                // Variação: às vezes um Olhudo decide virar Furão no meio da caçada —
                // bem mais provável quando os túneis não levam até o jogador.
                if (mo.Kind == MonsterKind.Olhudo && !BonusActive && CanAddFurao())
                {
                    EnsureDistanceMap();
                    bool unreachable = _dist[Terrain.Index(m.Cell)] == int.MaxValue;
                    float chance = Difficulty.FuraoChance * (unreachable ? 4f : 1f);
                    if (_rng.Chance(chance))
                    {
                        BeginTransform(mo, MonsterKind.Furao);
                        return;
                    }
                }
            }
        }
    }

    private float MonsterRate(Monster mo)
    {
        float rate = Difficulty.MonsterSpeed;
        if (mo.Kind == MonsterKind.Furao)
        {
            rate *= mo.Digging ? Config.FuraoDigSpeedFactor : Config.FuraoSpeedFactor;
        }

        if (BonusActive)
        {
            rate *= Config.FleeSpeedFactor;
        }

        return rate;
    }

    private void ApplyMonsterDig(Monster mo)
    {
        mo.DigApplied = true;
        var target = mo.Motion.Target;
        Terrain.Dig(mo.Motion.Cell, mo.Motion.Dir);
        if (TakeEmerald(target))
        {
            _events.Emit(GameEventType.EmeraldDestroyed, GridSpace.CellCenter(target));
        }
    }

    private Direction ChooseMonsterDirection(Monster mo)
    {
        var cell = mo.Motion.Cell;
        Span<Direction> candidates = stackalloc Direction[4];
        int n = 0;
        foreach (var d in DirectionExtensions.Cardinal)
        {
            var t = cell.Step(d);
            if (!Terrain.InBounds(t))
            {
                continue;
            }

            if (mo.Kind == MonsterKind.Olhudo && !Terrain.CanTravel(cell, d))
            {
                continue;
            }

            if (IsBlockedForMonster(t, mo))
            {
                continue;
            }

            candidates[n++] = d;
        }

        if (n == 0)
        {
            return Direction.None;
        }

        // Evita dar meia-volta, a não ser em beco sem saída.
        var back = mo.LastDir.Opposite();
        if (n > 1 && back != Direction.None)
        {
            int w = 0;
            for (int i = 0; i < n; i++)
            {
                if (candidates[i] != back)
                {
                    candidates[w++] = candidates[i];
                }
            }

            n = w;
        }

        bool flee = BonusActive && Player.Alive;
        float accuracy = flee ? Config.FleeAccuracy : Difficulty.ChaseAccuracy;
        if (!_rng.Chance(accuracy))
        {
            return candidates[_rng.Next(n)];
        }

        EnsureDistanceMap();
        var target = Player.Motion.NearestCell;
        int bestScore = flee ? int.MinValue : int.MaxValue;
        var best = candidates[0];
        int ties = 0;
        for (int i = 0; i < n; i++)
        {
            var d = candidates[i];
            var t = cell.Step(d);
            int score = MonsterScore(mo, cell, d, t, target);
            bool better = flee ? score > bestScore : score < bestScore;
            if (better)
            {
                bestScore = score;
                best = d;
                ties = 1;
            }
            else if (score == bestScore)
            {
                ties++;
                if (_rng.Next(ties) == 0)
                {
                    best = d;
                }
            }
        }

        return best;
    }

    private int MonsterScore(Monster mo, Cell from, Direction d, Cell t, Cell target)
    {
        if (mo.Kind == MonsterKind.Olhudo)
        {
            int dist = _dist[Terrain.Index(t)];
            // Alcançável pelos túneis: distância real; senão, aproximação em linha reta (pior).
            return dist != int.MaxValue ? dist : 1000 + t.ManhattanTo(target);
        }

        // Furão: segue em linha reta, preferindo túneis prontos quando empata.
        return t.ManhattanTo(target) * 2 + (Terrain.CanTravel(from, d) ? 0 : 1);
    }

    private bool IsBlockedForMonster(Cell t, Monster self)
    {
        if (SolidBagAt(t) is not null)
        {
            return true;
        }

        foreach (var other in Monsters)
        {
            if (!ReferenceEquals(other, self) && other.State != MonsterState.Dying && other.Motion.Occupies(t))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Distâncias (em passos pelos túneis) até o jogador; calculado no máximo uma vez por passo.</summary>
    private void EnsureDistanceMap()
    {
        if (_distStamp == _stepIndex)
        {
            return;
        }

        _distStamp = _stepIndex;
        Array.Fill(_dist, int.MaxValue);
        var start = Player.Motion.NearestCell;
        if (!Terrain.InBounds(start))
        {
            return;
        }

        int head = 0, tail = 0;
        _dist[Terrain.Index(start)] = 0;
        _queue[tail++] = Terrain.Index(start);
        while (head < tail)
        {
            int idx = _queue[head++];
            var c = new Cell(idx % Terrain.Width, idx / Terrain.Width);
            int next = _dist[idx] + 1;
            foreach (var d in DirectionExtensions.Cardinal)
            {
                if (!Terrain.CanTravel(c, d))
                {
                    continue;
                }

                int ni = Terrain.Index(c.Step(d));
                if (_dist[ni] != int.MaxValue)
                {
                    continue;
                }

                _dist[ni] = next;
                _queue[tail++] = ni;
            }
        }
    }

    private bool CanAddFurao()
    {
        int n = 0;
        foreach (var mo in Monsters)
        {
            if (mo.State == MonsterState.Dying)
            {
                continue;
            }

            if ((mo.State != MonsterState.Transforming && mo.Kind == MonsterKind.Furao) ||
                (mo.State == MonsterState.Transforming && mo.TransformTo == MonsterKind.Furao))
            {
                n++;
            }
        }

        return n < Difficulty.MaxFurao;
    }

    private void BeginTransform(Monster mo, MonsterKind to)
    {
        mo.State = MonsterState.Transforming;
        mo.TransformTo = to;
        mo.Timer = Config.TransformSeconds;
        _events.Emit(GameEventType.MonsterTransformed, mo.Motion.Center);
    }

    private void FinishTransform(Monster mo)
    {
        mo.Kind = mo.TransformTo;
        mo.State = MonsterState.Active;
        mo.StuckTime = 0f;
        mo.LastDir = Direction.None;
        if (mo.Kind == MonsterKind.Furao)
        {
            mo.FuraoTimeLeft = Difficulty.FuraoDuration;
        }
    }

    private void KillMonster(Monster mo, KillCause cause)
    {
        if (mo.State == MonsterState.Dying)
        {
            return; // cada morte é contabilizada uma única vez
        }

        mo.State = MonsterState.Dying;
        mo.Timer = Config.MonsterDeathSeconds;
        Spawner.Killed++;

        var pos = mo.Motion.Center;
        int points;
        GameEventType type;
        switch (cause)
        {
            case KillCause.Bonus:
                points = Config.BonusEatBasePoints << Math.Min(BonusChain, 10);
                BonusChain++;
                type = GameEventType.MonsterEaten;
                break;
            case KillCause.Bag:
                points = Config.MonsterKillPoints;
                type = GameEventType.MonsterCrushed;
                break;
            default:
                points = Config.MonsterKillPoints;
                type = GameEventType.MonsterShot;
                break;
        }

        _score.AddPoints(points, pos);
        _events.Emit(type, pos, points);
    }

    // =====================================================================================
    // Contatos, coletas, bônus
    // =====================================================================================

    private void ResolveContacts()
    {
        if (!Player.Alive)
        {
            return;
        }

        var pc = Player.Motion.Center;
        for (int i = 0; i < Monsters.Count; i++)
        {
            var mo = Monsters[i];
            if (!mo.IsInteractive)
            {
                continue;
            }

            var mc = mo.Motion.Center;
            if (MathF.Abs(mc.X - pc.X) < Config.ContactDistance && MathF.Abs(mc.Y - pc.Y) < Config.ContactDistance)
            {
                if (BonusActive)
                {
                    KillMonster(mo, KillCause.Bonus);
                }
                else
                {
                    KillPlayer(DeathCause.Monster);
                    return;
                }
            }
        }
    }

    private void ResolvePickups()
    {
        if (Player.Alive)
        {
            var c = Player.Motion.NearestCell;
            CollectEmeraldAt(c);

            var gold = GoldAt(c);
            if (gold is not null)
            {
                gold.SetState(BagState.Gone);
                var pos = GridSpace.CellCenter(c);
                _score.AddPoints(Config.GoldPoints, pos);
                _events.Emit(GameEventType.GoldCollected, pos, Config.GoldPoints);
            }

            if (Cherry == CherryState.Visible && c == CherryCell)
            {
                Cherry = CherryState.Taken;
                var pos = GridSpace.CellCenter(c);
                _score.AddPoints(Config.CherryPoints, pos);
                _events.Emit(GameEventType.CherryCollected, pos, Config.CherryPoints);
                StartBonus();
            }
        }

        foreach (var mo in Monsters)
        {
            if (!mo.IsInteractive)
            {
                continue;
            }

            var gold = GoldAt(mo.Motion.NearestCell);
            if (gold is not null)
            {
                gold.SetState(BagState.Gone);
                _events.Emit(GameEventType.GoldEatenByMonster, gold.Motion.Center);
            }
        }
    }

    private void StartBonus()
    {
        BonusTimeLeft = Difficulty.BonusDuration;
        BonusChain = 0;
        _bonusWarned = false;
        foreach (var mo in Monsters)
        {
            if (mo.State == MonsterState.Active && mo.Motion.IsMoving)
            {
                ReverseMotion(ref mo.Motion, mo.Digging, mo.DigApplied, out bool digging);
                mo.Digging = digging;
                mo.DigApplied = false;
                mo.Facing = mo.Motion.Dir;
            }

            mo.LastDir = Direction.None;
        }

        _events.Emit(GameEventType.BonusStarted, Player.Motion.Center);
    }

    private void UpdateBonus(float dt)
    {
        if (BonusTimeLeft <= 0f)
        {
            return;
        }

        BonusTimeLeft -= dt;
        if (!_bonusWarned && BonusTimeLeft <= Config.BonusWarningSeconds)
        {
            _bonusWarned = true;
            _events.Emit(GameEventType.BonusWarning, Player.Motion.Center);
        }

        if (BonusTimeLeft <= 0f)
        {
            EndBonus();
        }
    }

    private void EndBonus()
    {
        BonusTimeLeft = 0f;
        foreach (var mo in Monsters)
        {
            mo.LastDir = Direction.None; // volta a perseguir imediatamente
        }

        _events.Emit(GameEventType.BonusEnded, Player.Motion.Center);
    }

    private void Cleanup()
    {
        Monsters.RemoveAll(static m => m.State == MonsterState.Dying && m.Timer <= 0f);
        Bags.RemoveAll(static b => b.State == BagState.Gone);
    }

    private void CheckCompletion()
    {
        if (PlayerDead || IsComplete)
        {
            return;
        }

        // Inimigos ainda aguardando entrada impedem a conclusão por eliminação.
        bool allMonstersDone = Spawner.AllSpawned && Monsters.Count == 0;
        if (EmeraldCount == 0 || allMonstersDone)
        {
            IsComplete = true;
            _events.Emit(GameEventType.LevelComplete, Player.Motion.Center);
        }
    }

    // =====================================================================================
    // Morte do jogador: política de reinício
    // =====================================================================================

    /// <summary>
    /// Política após a morte (com vidas restantes):
    /// terreno, esmeraldas, ouro e pontos são preservados; monstros ativos voltam para a fila
    /// de entrada (o total da fase não muda); sacos em movimento/balanço são estabilizados na
    /// célula mais próxima; projétil e bônus são cancelados; o jogador volta ao início ou à
    /// célula livre mais próxima dele.
    /// </summary>
    public void RespawnAfterDeath()
    {
        int returning = 0;
        foreach (var mo in Monsters)
        {
            if (mo.State != MonsterState.Dying)
            {
                returning++;
            }
        }

        Monsters.Clear();
        Spawner.Spawned = Math.Max(0, Spawner.Spawned - returning);
        Spawner.Timer = Config.FirstSpawnDelay;

        foreach (var bag in Bags)
        {
            switch (bag.State)
            {
                case BagState.Pushed:
                case BagState.Falling:
                    if (bag.Motion.Progress >= 0.5f)
                    {
                        if (!bag.DigApplied)
                        {
                            Terrain.Dig(bag.Motion.Cell, bag.Motion.Dir);
                        }

                        bag.Motion.Arrive();
                    }
                    else
                    {
                        bag.Motion.Dir = Direction.None;
                        bag.Motion.Progress = 0f;
                    }

                    bag.DigApplied = false;
                    bag.SetState(BagState.Rest);
                    break;
                case BagState.Wobbling:
                case BagState.Settling:
                    bag.SetState(BagState.Rest);
                    break;
            }
        }

        Shot.Active = false;
        if (BonusActive)
        {
            BonusTimeLeft = 0f;
        }

        BonusChain = 0;
        Player.Reset(FindSafeStart());
        PlayerDead = false;
        LastDeathCause = DeathCause.None;
    }

    private Cell FindSafeStart()
    {
        var start = Map.PlayerStart;
        if (IsSafeCell(start))
        {
            return start;
        }

        // Busca em largura pela célula aberta e livre mais próxima.
        var seen = new bool[Terrain.Width * Terrain.Height];
        var queue = new Queue<Cell>();
        queue.Enqueue(start);
        seen[Terrain.Index(start)] = true;
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (IsSafeCell(c))
            {
                return c;
            }

            foreach (var d in DirectionExtensions.Cardinal)
            {
                var n = c.Step(d);
                if (Terrain.InBounds(n) && !seen[Terrain.Index(n)])
                {
                    seen[Terrain.Index(n)] = true;
                    queue.Enqueue(n);
                }
            }
        }

        return start;
    }

    private bool IsSafeCell(Cell c) => Terrain.IsOpen(c) && SolidBagAt(c) is null && GoldAt(c) is null;

    // =====================================================================================
    // Ferramentas de depuração / testes
    // =====================================================================================

    /// <summary>Inicia o período de caça sem precisar das cerejas (depuração).</summary>
    public void DebugStartBonus()
    {
        if (Player.Alive)
        {
            StartBonus();
        }
    }

    /// <summary>Coloca um monstro diretamente na mina (depuração, vitrine do teste automático e testes).</summary>
    public Monster DebugAddMonster(Cell cell, MonsterKind kind = MonsterKind.Olhudo, MonsterState state = MonsterState.Active)
    {
        var mo = new Monster(_nextMonsterId++, cell) { Kind = kind, State = state };
        if (kind == MonsterKind.Furao)
        {
            mo.FuraoTimeLeft = Difficulty.FuraoDuration;
        }

        Monsters.Add(mo);
        Spawner.Spawned++;
        return mo;
    }

    internal void DebugSetEmerald(Cell c, bool present)
    {
        int i = Terrain.Index(c);
        if (_emeralds[i] != present)
        {
            _emeralds[i] = present;
            EmeraldCount += present ? 1 : -1;
        }
    }

    internal void DebugKillPlayer() => KillPlayer(DeathCause.Monster);
}
