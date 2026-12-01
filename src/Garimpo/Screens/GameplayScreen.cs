using Garimpo.Audio;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;
using Garimpo.Core.Persistence;
using Garimpo.Core.Simulation;
using Garimpo.Input;
using Garimpo.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Garimpo.Screens;

/// <summary>
/// Partida em andamento. A simulação avança em passos fixos (acumulador); pausa, perda de foco e
/// Game Over simplesmente param o acumulador, congelando quedas, recargas, monstros e bônus.
/// </summary>
public sealed class GameplayScreen : Screen
{
    private const int MaxStepsPerFrame = 8;

    private readonly GameSession _session;
    private readonly WorldRenderer _world;
    private readonly HudRenderer _hud;
    private readonly Effects _fx = new();
    private readonly InitialsEntry _entry = new();
    private float _accumulator;
    private bool _paused;
    private float _warnBeep;
    private OverState _over;
    private float _overTimer;
    private int _rankIndex = -1;
    private float _simTime;

    public GameplayScreen(GarimpoGame game, int startLevel, int seed)
        : base(game)
    {
        _session = new GameSession(game.Config, game.Maps, seed, startLevel);
        _world = new WorldRenderer(game.Assets);
        _hud = new HudRenderer(game.Assets);
    }

    private enum OverState
    {
        None,
        Waiting,
        EnteringInitials,
        Choosing,
    }

    public GameSession Session => _session;

    public bool IsPaused => _paused;

    public bool IsEnteringInitials => _over == OverState.EnteringInitials;

    public WorldRenderer Renderer => _world;

    /// <summary>Entrada roteirizada (teste automático); quando nula usa o teclado.</summary>
    public Func<PlayerInput>? ScriptedInput { get; set; }

    public override bool AllowsMuteKey => _over != OverState.EnteringInitials;

    public override void OnEnter()
    {
        _fx.Clear();
        Game.Audio.PauseMusic(false);
        Game.Audio.SetMusic(MusicTrack.None);
        ProcessEvents(); // eventos de início (som de começo de fase)
    }

    public override void OnFocusChanged(bool focused)
    {
        if (!focused && _over == OverState.None)
        {
            SetPaused(true);
        }
    }

    public void SetPaused(bool paused)
    {
        if (_paused == paused)
        {
            return;
        }

        _paused = paused;
        _accumulator = 0f; // retomada sem saltos
        Game.Audio.PauseMusic(paused);
        Game.Audio.Play(Sfx.Pause);
    }

    public override void Update(float dt)
    {
        var input = Game.Input;

        if (_over != OverState.None)
        {
            UpdateGameOver(dt);
            _fx.Update(dt);
            return;
        }

        if (input.Pressed(InputAction.Pause))
        {
            SetPaused(!_paused);
        }

        if (_paused)
        {
            if (input.Pressed(InputAction.Quit))
            {
                Game.Audio.PauseMusic(false);
                Game.SetScreen(new TitleScreen(Game));
            }

            return; // nada avança: simulação, efeitos, recargas, bônus
        }

        HandleDebugKeys();

        var playerInput = ScriptedInput?.Invoke() ?? new PlayerInput(input.HeldDirection, input.Held(InputAction.Fire));
        float step = Game.Config.SimulationStep;
        _accumulator += dt;
        int steps = 0;
        while (_accumulator >= step && steps < MaxStepsPerFrame)
        {
            _session.Update(step, playerInput);
            _accumulator -= step;
            _simTime += step;
            steps++;
        }

        if (steps == MaxStepsPerFrame)
        {
            _accumulator = 0f; // máquina lenta: desacelera em vez de "pular"
        }

        ProcessEvents();
        _fx.Update(dt);
        UpdateMusic(dt);

        if (_session.IsGameOver)
        {
            _over = OverState.Waiting;
            _overTimer = 1.2f;
        }
    }

    private void UpdateMusic(float dt)
    {
        var audio = Game.Audio;
        var w = _session.World;
        switch (_session.Phase)
        {
            case SessionPhase.Playing:
            case SessionPhase.LevelIntro:
                audio.SetMusic(w.BonusActive ? MusicTrack.Bonus : MusicTrack.Main);
                break;
            default:
                audio.SetMusic(MusicTrack.None);
                break;
        }

        if (w.BonusWarning && _session.Phase == SessionPhase.Playing)
        {
            _warnBeep -= dt;
            if (_warnBeep <= 0f)
            {
                audio.Play(Sfx.BonusWarn, 0.8f);
                _warnBeep = 0.5f;
            }
        }
        else
        {
            _warnBeep = 0f;
        }
    }

    private void ProcessEvents()
    {
        var audio = Game.Audio;
        int palette = WorldRenderer.DirtPaletteFor(_session.LevelNumber);
        var dirtA = palette switch
        {
            1 => new Color(182, 73, 43),
            2 => new Color(184, 138, 50),
            3 => new Color(132, 73, 74),
            _ => new Color(181, 101, 42),
        };
        var dirtB = new Color(dirtA.R / 2, dirtA.G / 2, dirtA.B / 2);

        foreach (var e in _session.Events.Items)
        {
            var at = e.Position;
            switch (e.Type)
            {
                case GameEventType.LevelStarted:
                    _fx.Clear();
                    audio.Play(Sfx.LevelStart);
                    break;
                case GameEventType.Dig:
                    audio.Play(Sfx.Dig, 0.6f);
                    _fx.Burst(at, 5, dirtA, dirtB, 50f, 0.35f);
                    break;
                case GameEventType.EmeraldCollected:
                    audio.Play(Sfx.Emerald);
                    _fx.Burst(at, 8, UiColors.Emerald, Color.White, 60f, 0.4f, 40f);
                    break;
                case GameEventType.EmeraldStreak:
                    audio.Play(Sfx.Streak);
                    _fx.Popup(at, "+" + Effects.Points(e.Points), UiColors.Emerald);
                    _fx.Burst(at, 16, UiColors.Emerald, UiColors.Gold, 90f, 0.6f, 40f);
                    break;
                case GameEventType.EmeraldDestroyed:
                    _fx.Burst(at, 6, UiColors.Emerald, new Color(14, 106, 44), 45f, 0.35f);
                    break;
                case GameEventType.GoldCollected:
                    audio.Play(Sfx.Gold);
                    _fx.Popup(at, "+" + Effects.Points(e.Points), UiColors.Gold);
                    _fx.Burst(at, 12, UiColors.Gold, Color.White, 70f, 0.5f);
                    break;
                case GameEventType.GoldEatenByMonster:
                    audio.Play(Sfx.Dig, 0.4f, -0.5f);
                    _fx.Burst(at, 8, UiColors.Gold, UiColors.Orange, 40f, 0.4f);
                    break;
                case GameEventType.GoldVanished:
                    _fx.Burst(at, 6, UiColors.Gold, Color.Gray, 25f, 0.5f, -20f);
                    break;
                case GameEventType.BagWobble:
                    audio.Play(Sfx.BagWobble);
                    break;
                case GameEventType.BagFall:
                    audio.Play(Sfx.BagFall);
                    break;
                case GameEventType.BagLand:
                    audio.Play(Sfx.BagLand);
                    _fx.Shake(0.12f, 1f);
                    _fx.Burst(at + new Vec2(0, 6), 6, dirtA, dirtB, 35f, 0.3f);
                    break;
                case GameEventType.BagBreak:
                    audio.Play(Sfx.BagBreak);
                    _fx.Shake(0.25f, 2f);
                    _fx.Burst(at, 14, UiColors.Gold, new Color(140, 90, 44), 80f, 0.5f);
                    break;
                case GameEventType.Shot:
                    audio.Play(Sfx.Shot);
                    break;
                case GameEventType.ShotImpact:
                    audio.Play(Sfx.ShotHit, 0.8f);
                    _fx.Impact(at);
                    _fx.Burst(at, 6, UiColors.Orange, UiColors.Gold, 50f, 0.25f, 0f);
                    break;
                case GameEventType.MonsterSpawned:
                    audio.Play(Sfx.MonsterSpawn, 0.7f);
                    break;
                case GameEventType.MonsterShot:
                case GameEventType.MonsterCrushed:
                    audio.Play(Sfx.MonsterDie);
                    _fx.Popup(at, "+" + Effects.Points(e.Points), Color.White);
                    _fx.Burst(at, 14, UiColors.Purple, Color.White, 80f, 0.5f);
                    break;
                case GameEventType.MonsterEaten:
                    audio.Play(Sfx.MonsterEat);
                    _fx.Popup(at, "+" + Effects.Points(e.Points), UiColors.Blue);
                    _fx.Burst(at, 14, UiColors.Blue, Color.White, 80f, 0.5f);
                    break;
                case GameEventType.MonsterTransformed:
                    audio.Play(Sfx.MonsterMorph, 0.6f);
                    break;
                case GameEventType.PlayerDied:
                    audio.Play(Sfx.PlayerDie);
                    _fx.Shake(0.35f, 2f);
                    _fx.Burst(at, 24, UiColors.Orange, UiColors.Gold, 110f, 0.7f);
                    break;
                case GameEventType.CherryAppeared:
                    audio.Play(Sfx.MenuSelect);
                    _fx.Burst(at, 10, UiColors.Red, Color.White, 50f, 0.5f, 0f);
                    break;
                case GameEventType.CherryCollected:
                    audio.Play(Sfx.Cherry);
                    _fx.Popup(at, "+" + Effects.Points(e.Points), UiColors.Red);
                    break;
                case GameEventType.BonusStarted:
                    _fx.Flash(Color.White, 0.18f);
                    break;
                case GameEventType.BonusEnded:
                    audio.Play(Sfx.BonusEnd);
                    break;
                case GameEventType.ExtraLife:
                    audio.Play(Sfx.ExtraLife);
                    _fx.Popup(_session.World.Player.Motion.Center + new Vec2(0, -10), "VIDA EXTRA!", UiColors.Emerald);
                    break;
                case GameEventType.LevelComplete:
                    audio.Play(Sfx.LevelComplete);
                    break;
                case GameEventType.GameOver:
                    audio.Play(Sfx.GameOver);
                    break;
            }
        }

        _session.Events.Clear();
    }

    private void UpdateGameOver(float dt)
    {
        var input = Game.Input;
        Game.Audio.SetMusic(MusicTrack.None);
        switch (_over)
        {
            case OverState.Waiting:
                _overTimer -= dt;
                if (_overTimer <= 0f)
                {
                    _over = Game.HighScores.Qualifies(_session.Score.Score) ? OverState.EnteringInitials : OverState.Choosing;
                    Game.Input.Clear(); // teclas seguradas na hora da morte não viram letras
                }

                break;

            case OverState.EnteringInitials:
                if (_entry.Update(input, Game.Audio))
                {
                    _rankIndex = Game.HighScores.Insert(_entry.Text, _session.Score.Score, _session.LevelNumber, DateTime.Now);
                    Game.SaveHighScores();
                    Game.Audio.Play(Sfx.MenuSelect);
                    _over = OverState.Choosing;
                }

                break;

            case OverState.Choosing:
                if (input.Pressed(InputAction.Restart))
                {
                    Restart();
                }
                else if (input.Pressed(InputAction.Confirm))
                {
                    Game.Audio.Play(Sfx.MenuSelect);
                    Game.SetScreen(new RankingScreen(Game, _rankIndex, fromGameOver: true));
                }
                else if (input.Pressed(InputAction.Back))
                {
                    Game.Audio.Play(Sfx.MenuSelect);
                    Game.SetScreen(new TitleScreen(Game));
                }

                break;
        }
    }

    /// <summary>Confirma iniciais sem teclado (teste automático).</summary>
    public void DebugSubmitInitials(string initials)
    {
        if (_over != OverState.EnteringInitials)
        {
            return;
        }

        string text = HighScoreTable.NormalizeInitials(initials);
        _rankIndex = Game.HighScores.Insert(text, _session.Score.Score, _session.LevelNumber, DateTime.Now);
        Game.SaveHighScores();
        _over = OverState.Choosing;
    }

    /// <summary>Reinicia a partida (tecla R após o Game Over).</summary>
    public void Restart()
    {
        _session.StartNewGame(Game.Options.StartLevel);
        _over = OverState.None;
        _rankIndex = -1;
        _entry.Reset();
        _accumulator = 0f;
        _paused = false;
        Game.Audio.Play(Sfx.MenuSelect);
        ProcessEvents();
    }

    private void HandleDebugKeys()
    {
#if DEBUG
        var input = Game.Input;
        if (input.WasPressed(Keys.F2))
        {
            _world.ShowGrid = !_world.ShowGrid;
        }

        if (input.WasPressed(Keys.F3))
        {
            _session.World.DebugStartBonus();
        }

        if (input.WasPressed(Keys.F4))
        {
            bool back = input.IsDown(Keys.LeftShift) || input.IsDown(Keys.RightShift);
            _session.DebugLoadLevel(Math.Max(1, _session.LevelNumber + (back ? -1 : 1)));
        }

        if (input.WasPressed(Keys.F5))
        {
            DebugReloadMaps();
        }
#endif
    }

#if DEBUG
    private void DebugReloadMaps()
    {
        try
        {
            // Prefere os arquivos-fonte do repositório, se encontrados; senão os da pasta Content.
            string? dir = FindSourceMaps() ?? Path.Combine(AppContext.BaseDirectory, "Content", "Maps");
            var lib = MapLibrary.LoadFromDirectory(dir);
            Game.DebugReplaceMaps(lib);
            Game.SetScreen(new GameplayScreen(Game, _session.LevelNumber, Environment.TickCount));
            Game.Toast("MAPAS RECARREGADOS");
        }
        catch (MapValidationException ex)
        {
            Game.Toast("MAPA INVÁLIDO: " + ex.Errors.Count + " ERRO(S)");
        }
    }

    private static string? FindSourceMaps()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Garimpo", "Content", "Maps");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }
#endif

    public override void Draw(SpriteBatch sb)
    {
        float t = Game.Time;
        _world.Draw(sb, _session, _simTime, _fx);
        _hud.Draw(sb, _session, Game.HighScores.TopScore, t);

        if (_fx.FlashTime > 0f)
        {
            Rect(sb, new Rectangle(0, GridSpace.FieldOriginY, GridSpace.ScreenWidth, GridSpace.FieldHeight), _fx.FlashColor * Math.Min(0.6f, _fx.FlashTime * 4f));
        }

        int midY = GridSpace.FieldOriginY + GridSpace.FieldHeight / 2;
        switch (_session.Phase)
        {
            case SessionPhase.LevelIntro when _over == OverState.None:
                if (_session.IsRespawnIntro)
                {
                    Banner(sb, midY - 14, 30);
                    Font.DrawCentered(sb, "PRONTO!", Center, midY - 12, UiColors.Gold, scale: 2);
                }
                else
                {
                    Banner(sb, midY - 22, 46);
                    Font.DrawCentered(sb, LevelText(), Center, midY - 20, UiColors.Gold, scale: 2);
                    Font.DrawCentered(sb, _session.World.Map.Name, Center, midY + 2, UiColors.Text);
                    Font.DrawCentered(sb, "PREPARE-SE!", Center, midY + 12, UiColors.Dim);
                }

                break;
            case SessionPhase.LevelComplete:
                Banner(sb, midY - 14, 30);
                Font.DrawCentered(sb, "FASE CONCLUÍDA!", Center, midY - 12, UiColors.Emerald, scale: 2);
                break;
        }

        if (_paused)
        {
            DrawPause(sb);
        }

        if (_over != OverState.None && _over != OverState.Waiting)
        {
            DrawGameOver(sb, t);
        }
        else if (_over == OverState.Waiting)
        {
            Banner(sb, midY - 14, 30);
            Font.DrawCentered(sb, "FIM DE JOGO", Center, midY - 12, UiColors.Red, scale: 2);
        }

#if DEBUG
        if (_world.ShowGrid)
        {
            Font.Draw(sb, "DEBUG F2 GRADE F3 BÔNUS F4 MAPA F5 RECARREGA", 2, GridSpace.ScreenHeight - 10, UiColors.Gold);
        }
#endif
    }

    private string? _levelText;
    private int _levelTextFor = -1;

    private string LevelText()
    {
        if (_levelTextFor != _session.LevelNumber)
        {
            _levelTextFor = _session.LevelNumber;
            _levelText = "FASE " + _session.LevelNumber.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        return _levelText!;
    }

    private void Banner(SpriteBatch sb, int y, int height)
    {
        Rect(sb, new Rectangle(0, y, GridSpace.ScreenWidth, height), UiColors.Panel);
        Rect(sb, new Rectangle(0, y, GridSpace.ScreenWidth, 1), UiColors.PanelBorder);
        Rect(sb, new Rectangle(0, y + height - 1, GridSpace.ScreenWidth, 1), UiColors.PanelBorder);
    }

    private void DrawPause(SpriteBatch sb)
    {
        Rect(sb, new Rectangle(0, GridSpace.FieldOriginY, GridSpace.ScreenWidth, GridSpace.FieldHeight), Color.Black * 0.45f);
        var r = new Rectangle(60, 54, 200, 104);
        Panel(sb, r);
        Font.DrawCentered(sb, "PAUSA", Center, r.Y + 6, UiColors.Gold, scale: 2);
        Font.DrawCentered(sb, "P/ESC  CONTINUAR", Center, r.Y + 32, UiColors.Text);
        Font.DrawCentered(sb, "Q      MENU INICIAL", Center, r.Y + 44, UiColors.Text);
        Font.DrawCentered(sb, "M SOM   F11 TELA CHEIA", Center, r.Y + 58, UiColors.Dim);
        Font.DrawCentered(sb, "SETAS/WASD MOVER", Center, r.Y + 72, UiColors.Dim);
        Font.DrawCentered(sb, "ESPAÇO/F1 DISPARAR", Center, r.Y + 84, UiColors.Dim);
    }

    private void DrawGameOver(SpriteBatch sb, float t)
    {
        Rect(sb, new Rectangle(0, GridSpace.FieldOriginY, GridSpace.ScreenWidth, GridSpace.FieldHeight), Color.Black * 0.55f);
        var r = new Rectangle(50, 44, 220, 118);
        Panel(sb, r);
        Font.DrawCentered(sb, "FIM DE JOGO", Center, r.Y + 6, UiColors.Red, scale: 2);
        Font.Draw(sb, "PONTOS", r.X + 52, r.Y + 30, UiColors.Dim);
        Font.DrawNumber(sb, _session.Score.Score, 7, r.X + 100, r.Y + 30, UiColors.Gold);
        Font.Draw(sb, "FASE", r.X + 52, r.Y + 41, UiColors.Dim);
        Font.DrawNumber(sb, _session.LevelNumber, 2, r.X + 100, r.Y + 41, UiColors.Text);

        if (_over == OverState.EnteringInitials)
        {
            bool best = _session.Score.Score > Game.HighScores.TopScore;
            Font.DrawCentered(sb, best ? "NOVO RECORDE! SUAS INICIAIS:" : "ENTROU NO RANKING! INICIAIS:", Center, r.Y + 56, UiColors.Emerald);
            for (int i = 0; i < HighScoreTable.InitialsLength; i++)
            {
                int x = Center - 27 + i * 20;
                bool cur = i == _entry.Cursor;
                var c = cur ? UiColors.Gold : UiColors.Text;
                Font.Draw(sb, CharText(_entry.Letters[i]), x, r.Y + 70, c, 2);
                if (cur && ((int)(t * 4f) & 1) == 0)
                {
                    Rect(sb, new Rectangle(x, r.Y + 88, 10, 1), UiColors.Gold);
                }
            }

            Font.DrawCentered(sb, "LETRAS/↑↓ ESCOLHER  ENTER OK", Center, r.Y + 100, UiColors.Dim);
        }
        else
        {
            if (_rankIndex >= 0)
            {
                Font.DrawCentered(sb, "VOCÊ ENTROU NO RANKING!", Center, r.Y + 58, UiColors.Emerald);
            }

            Font.DrawCentered(sb, "R  JOGAR NOVAMENTE", Center, r.Y + 74, UiColors.Text);
            Font.DrawCentered(sb, "ENTER  VER RANKING", Center, r.Y + 86, UiColors.Text);
            Font.DrawCentered(sb, "ESC  MENU INICIAL", Center, r.Y + 98, UiColors.Text);
        }
    }

    private static readonly string[] LetterTexts = BuildLetters();

    private static string CharText(char c) => c is >= 'A' and <= 'Z' ? LetterTexts[c - 'A'] : "?";

    private static string[] BuildLetters()
    {
        var a = new string[26];
        for (int i = 0; i < 26; i++)
        {
            a[i] = ((char)('A' + i)).ToString();
        }

        return a;
    }

    /// <summary>Entrada das três iniciais: letras digitadas ou setas.</summary>
    private sealed class InitialsEntry
    {
        public char[] Letters { get; } = { 'A', 'A', 'A' };

        public int Cursor { get; private set; }

        public string Text => new(Letters);

        public void Reset()
        {
            Letters[0] = Letters[1] = Letters[2] = 'A';
            Cursor = 0;
        }

        /// <summary>Retorna verdadeiro quando o jogador confirma.</summary>
        public bool Update(InputManager input, AudioManager audio)
        {
            if (input.TryGetTypedLetter(out char c))
            {
                Letters[Cursor] = c;
                Cursor = Math.Min(Letters.Length - 1, Cursor + 1);
                audio.Play(Sfx.MenuMove);
            }

            if (input.WasPressed(Keys.Up))
            {
                Letters[Cursor] = Letters[Cursor] == 'Z' ? 'A' : (char)(Letters[Cursor] + 1);
                audio.Play(Sfx.MenuMove);
            }

            if (input.WasPressed(Keys.Down))
            {
                Letters[Cursor] = Letters[Cursor] == 'A' ? 'Z' : (char)(Letters[Cursor] - 1);
                audio.Play(Sfx.MenuMove);
            }

            if (input.WasPressed(Keys.Left) || input.WasPressed(Keys.Back))
            {
                Cursor = Math.Max(0, Cursor - 1);
            }

            if (input.WasPressed(Keys.Right))
            {
                Cursor = Math.Min(Letters.Length - 1, Cursor + 1);
            }

            return input.WasPressed(Keys.Enter);
        }
    }
}
