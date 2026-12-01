using Garimpo.Core.Grid;

namespace Garimpo.Core.Simulation;

public sealed class Player
{
    public GridMotion Motion;

    public Player(Cell start) => Reset(start);

    public Direction Facing { get; set; }

    public bool Alive { get; set; }

    /// <summary>O passo atual abre terra (célula ou passagem fechada).</summary>
    public bool Digging { get; set; }

    /// <summary>A escavação deste passo já foi aplicada ao terreno (acontece na metade do passo).</summary>
    public bool DigApplied { get; set; }

    public Bag? PushingBag { get; set; }

    public Direction BufferedTurn { get; set; }

    public float BufferTimer { get; set; }

    /// <summary>Direção pedida no passo anterior (para detectar pedidos novos).</summary>
    public Direction LastDesired { get; set; }

    /// <summary>Segundos até poder disparar de novo (0 = pronto, se não houver projétil ativo).</summary>
    public float FireCooldown { get; set; }

    public float AnimTime { get; set; }

    public bool IsMoving => Motion.IsMoving;

    public void Reset(Cell start)
    {
        Motion = new GridMotion(start);
        Facing = Direction.Right;
        Alive = true;
        Digging = false;
        DigApplied = false;
        PushingBag = null;
        BufferedTurn = Direction.None;
        BufferTimer = 0f;
        LastDesired = Direction.None;
        FireCooldown = 0f;
        AnimTime = 0f;
    }
}

public enum MonsterKind
{
    /// <summary>Persegue usando apenas túneis existentes.</summary>
    Olhudo,

    /// <summary>Forma agressiva temporária que escava o próprio caminho.</summary>
    Furao,
}

public enum MonsterState
{
    Spawning,
    Active,
    Transforming,
    Dying,
}

public enum KillCause
{
    Shot,
    Bag,
    Bonus,
}

public sealed class Monster
{
    public GridMotion Motion;

    public Monster(int id, Cell cell)
    {
        Id = id;
        Motion = new GridMotion(cell);
    }

    public int Id { get; }

    public MonsterKind Kind { get; set; } = MonsterKind.Olhudo;

    public MonsterState State { get; set; } = MonsterState.Spawning;

    public MonsterKind TransformTo { get; set; }

    public float Timer { get; set; }

    public float FuraoTimeLeft { get; set; }

    public float StuckTime { get; set; }

    public Direction Facing { get; set; } = Direction.Left;

    public Direction LastDir { get; set; }

    public bool Digging { get; set; }

    public bool DigApplied { get; set; }

    public float AnimTime { get; set; }

    /// <summary>Monstro que ainda interage (encosta, bloqueia, pode ser atingido).</summary>
    public bool IsInteractive => State is MonsterState.Active or MonsterState.Transforming;
}

public enum BagState
{
    Rest,
    Pushed,
    Wobbling,
    Falling,
    Settling,
    Gold,
    Gone,
}

public sealed class Bag
{
    public GridMotion Motion;

    public Bag(int id, Cell cell)
    {
        Id = id;
        Motion = new GridMotion(cell);
    }

    public int Id { get; }

    public BagState State { get; private set; } = BagState.Rest;

    /// <summary>Tempo no estado atual (animações).</summary>
    public float StateTime { get; set; }

    /// <summary>Contador do estado (balanço, assentamento, vida do ouro).</summary>
    public float Timer { get; set; }

    public int FallStartRow { get; set; }

    public float PushRate { get; set; }

    public bool DigApplied { get; set; }

    /// <summary>Saco inteiro que ocupa espaço (bloqueia passagem).</summary>
    public bool IsSolid => State is not (BagState.Gold or BagState.Gone);

    /// <summary>Pode servir de apoio para outro saco.</summary>
    public bool IsSupport => State is BagState.Rest or BagState.Wobbling or BagState.Settling or BagState.Pushed;

    public void SetState(BagState state)
    {
        State = state;
        StateTime = 0f;
    }

    public void StartPush(Direction d, float rate)
    {
        SetState(BagState.Pushed);
        Motion.Start(d);
        PushRate = rate;
        DigApplied = false;
    }
}

public sealed class Projectile
{
    public bool Active { get; set; }

    public Vec2 Position { get; set; }

    public Direction Dir { get; set; }

    /// <summary>Célula que contém o centro do projétil.</summary>
    public Cell Cell { get; set; }

    public float Age { get; set; }

    public void Fire(Vec2 position, Direction dir, Cell cell)
    {
        Active = true;
        Position = position;
        Dir = dir;
        Cell = cell;
        Age = 0f;
    }
}

/// <summary>Controla a entrada gradual dos monstros previstos para a fase.</summary>
public sealed class MonsterSpawner
{
    public MonsterSpawner(int total, float firstDelay)
    {
        Total = total;
        Timer = firstDelay;
    }

    public int Total { get; }

    /// <summary>Quantos já entraram (monstros devolvidos à fila após a morte do jogador são descontados).</summary>
    public int Spawned { get; set; }

    public int Killed { get; set; }

    public float Timer { get; set; }

    public int NextEntry { get; set; }

    public int Pending => Math.Max(0, Total - Spawned);

    public bool AllSpawned => Spawned >= Total;
}
