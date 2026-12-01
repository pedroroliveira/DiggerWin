using System.Diagnostics;
using System.Globalization;
using Garimpo.Core.Grid;
using Garimpo.Core.Simulation;
using Garimpo.Rendering;
using Garimpo.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Diagnostics;

/// <summary>
/// Roteiro executado com <c>--autotest &lt;pasta&gt;</c>: navega pelas telas, joga com um piloto
/// automático, testa pausa/foco/escala/fim de jogo, mede desempenho e grava capturas de tela
/// e um log. Encerra o jogo sozinho (código de saída 0 = tudo certo).
/// </summary>
public sealed class AutoTestRunner
{
    private const float TimeoutSeconds = 180f;

    private readonly GarimpoGame _g;
    private readonly string _dir;
    private readonly List<(float At, string Label, Action Action)> _steps = new();
    private readonly List<string> _log = new();
    private readonly Stopwatch _wall = Stopwatch.StartNew();
    private int _next;
    private float _t;
    private float _cursor;
    private string? _pendingShot;
    private int _failures;
    private GameplayScreen? _gameplay;
    private Autopilot? _pilot;

    private bool _measuring;
    private int _perfFrames;
    private double _perfStart;
    private long _allocStart;
    private int _gen0Start;
    private int _gen2Start;
    private float _worldTimeAtPause;

    public AutoTestRunner(GarimpoGame game)
    {
        _g = game;
        _dir = game.Options.AutoTestDir!;
        Directory.CreateDirectory(_dir);
        Info($"Garimpo autoteste - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Info($"Adaptador: {GraphicsAdapter.DefaultAdapter.Description}");
        Info($"Perfil: {_g.GraphicsDevice.GraphicsProfile}, back buffer {_g.GraphicsDevice.PresentationParameters.BackBufferWidth}x{_g.GraphicsDevice.PresentationParameters.BackBufferHeight}");
        Info($"Pasta de dados: {game.Storage.Folder}");
        Info($"Executável: {AppContext.BaseDirectory}");
        Info($"Áudio: {(game.Audio.Available ? "disponível" : "indisponível")} ({game.Audio.Status})");
        Check(game.Maps.Count >= 8, $"{game.Maps.Count} mapas carregados e validados");
        BuildScript();
    }

    public void BeforeUpdate(float dt)
    {
        _t += dt;
        if (_measuring)
        {
            _perfFrames++;
        }

        if (_t > TimeoutSeconds)
        {
            Fail("tempo limite do autoteste excedido");
            Finish();
            return;
        }

        while (_next < _steps.Count && _t >= _steps[_next].At)
        {
            var (_, label, action) = _steps[_next++];
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Fail($"{label}: exceção {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    public void AfterCanvasDrawn()
    {
        if (_pendingShot is null)
        {
            return;
        }

        string name = _pendingShot;
        _pendingShot = null;
        var device = _g.GraphicsDevice;
        const int scale = 3;
        using var big = new RenderTarget2D(device, GridSpace.ScreenWidth * scale, GridSpace.ScreenHeight * scale);
        device.SetRenderTarget(big);
        _g.Batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        _g.Batch.Draw(_g.Canvas, new Rectangle(0, 0, big.Width, big.Height), Color.White);
        _g.Batch.End();
        device.SetRenderTarget(null);
        string path = Path.Combine(_dir, name + ".png");
        using (var fs = File.Create(path))
        {
            big.SaveAsPng(fs, big.Width, big.Height);
        }

        Info($"captura: {name}.png");
    }

    private void BuildScript()
    {
        At(0.5f, "título", () =>
        {
            Check(_g.CurrentScreen is TitleScreen, "abre no menu inicial");
            Shot("01_titulo");
        });
        At(0.2f, "opções", () => _g.SetScreen(new OptionsScreen(_g)));
        At(0.3f, "opções/captura", () => Shot("02_opcoes"));
        At(0.2f, "ranking", () => _g.SetScreen(new RankingScreen(_g, -1, false)));
        At(0.3f, "ranking/captura", () => Shot("03_ranking"));
        At(0.2f, "iniciar partida", () =>
        {
            _gameplay = new GameplayScreen(_g, 1, 2026);
            _pilot = new Autopilot();
            _gameplay.ScriptedInput = () => _pilot.Next(_gameplay.Session);
            _g.SetScreen(_gameplay);
        });
        At(0.6f, "intro", () =>
        {
            Check(_gameplay!.Session.Phase == SessionPhase.LevelIntro, "fase começa com a apresentação");
            Shot("04_intro_fase");
        });
        At(2.8f, "jogando 1", () =>
        {
            Check(_gameplay!.Session.Phase is SessionPhase.Playing or SessionPhase.PlayerDying or SessionPhase.LevelIntro, "partida em andamento");
            Check(_gameplay.Session.World.Terrain.CountOpenCells() > CountMapTunnels(), "a escavadeira abriu túneis novos");
            Shot("05_jogando");
        });
        At(2.6f, "jogando 2", () =>
        {
            Info($"pontos após ~5 s: {_gameplay!.Session.Score.Score}, monstros na mina: {_gameplay.Session.World.Monsters.Count}");
            Shot("06_jogando");
        });
        At(0.1f, "bônus", () => _gameplay!.Session.World.DebugStartBonus());
        At(0.6f, "bônus/captura", () =>
        {
            Check(_gameplay!.Session.World.BonusActive || _gameplay.Session.Phase != SessionPhase.Playing, "bônus ativo");
            Shot("07_bonus");
        });
        At(0.2f, "pausa", () =>
        {
            _gameplay!.SetPaused(true);
            _worldTimeAtPause = _gameplay.Session.World.Time;
        });
        At(0.6f, "pausa/verifica", () =>
        {
            Check(_gameplay!.IsPaused, "pausa ativada");
            Check(Math.Abs(_gameplay.Session.World.Time - _worldTimeAtPause) < 1e-6f, "simulação congelada durante a pausa (quedas, recarga, monstros e bônus)");
            Shot("08_pausa");
        });
        At(0.2f, "retomar", () => _gameplay!.SetPaused(false));
        At(0.3f, "perda de foco", () =>
        {
            _g.SimulateFocusChange(false);
            Check(_gameplay!.IsPaused, "perder o foco pausa a partida");
            _g.SimulateFocusChange(true);
            _gameplay.SetPaused(false);
        });
        At(0.2f, "desempenho/início", StartPerf);
        At(3.0f, "desempenho/fim", StopPerf);

        for (int level = 2; level <= 8; level++)
        {
            int n = level;
            At(0.1f, $"mapa {n}", () => _gameplay!.Session.DebugLoadLevel(n));
            At(0.3f, $"mapa {n}/captura", () =>
            {
                Check(_gameplay!.Session.World.Map == _g.Maps.ForLevel(n), $"mapa {n} carregado ({_g.Maps.ForLevel(n).Name})");
                Shot($"09_mapa_{n:00}");
            });
        }

        At(0.1f, "fase 12", () => _gameplay!.Session.DebugLoadLevel(12));
        At(2.2f, "fase 12/captura", () =>
        {
            var d = _gameplay!.Session.World.Difficulty;
            Info(string.Create(CultureInfo.InvariantCulture,
                $"fase 12: velocidade monstros {d.MonsterSpeed:F2}, total {d.TotalMonsters}, simultâneos {d.MaxActive}, recarga {d.FireCooldown:F2}s, bônus {d.BonusDuration:F1}s"));
            Shot("10_fase_12");
        });

        At(0.1f, "escala 2x", () => _g.Display.SetWindowScale(2));
        At(0.4f, "escala 2x/verifica", () => CheckBackBuffer(640, 400));
        At(0.1f, "escala 4x", () => _g.Display.SetWindowScale(Math.Min(4, DisplayManager.MaxWindowScale)));
        At(0.4f, "escala 4x/verifica", () =>
        {
            int s = Math.Min(4, DisplayManager.MaxWindowScale);
            CheckBackBuffer(320 * s, 200 * s);
        });
        At(0.1f, "escala 3x", () => _g.Display.SetWindowScale(Math.Min(3, DisplayManager.MaxWindowScale)));
        At(0.1f, "letterbox", () =>
        {
            var r = DisplayManager.ComputeDestination(1000, 700);
            Check(r == new Rectangle(20, 50, 960, 600), $"janela 1000x700 → escala inteira 3x com barras ({r})");
            var r2 = DisplayManager.ComputeDestination(1920, 1080);
            Check(r2 == new Rectangle(160, 40, 1600, 1000), $"tela 1920x1080 → escala 5x com barras ({r2})");
        });

        if (_g.Options.AutoTestFullscreen)
        {
            At(0.3f, "tela cheia", () => _g.ToggleFullscreen());
            At(0.8f, "tela cheia/verifica", () =>
            {
                var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                Check(_g.Display.IsFullscreen, "tela cheia ativada");
                CheckBackBuffer(mode.Width, mode.Height);
                Shot("11_tela_cheia");
            });
            At(0.3f, "janela", () => _g.ToggleFullscreen());
            At(0.8f, "janela/verifica", () => Check(!_g.Display.IsFullscreen, "voltou para janela"));
        }

        // Vitrine: saco rompendo, ouro exposto, cerejas e um Furão (fase 1 recarregada).
        At(0.2f, "vitrine", () =>
        {
            _gameplay!.ScriptedInput = () => PlayerInput.None;
            _gameplay.Session.DebugLoadLevel(1);
        });
        At(1.8f, "vitrine/preparar", () =>
        {
            var w = _gameplay!.Session.World;
            w.Terrain.Dig(new Cell(16, 2), Direction.Down); // tira o apoio do saco em (16,1)
            w.DebugAddMonster(new Cell(17, 0), Garimpo.Core.Simulation.MonsterKind.Furao);
            w.Spawner.Spawned = w.Spawner.Total; // todos "entraram": cerejas aparecem
        });
        At(0.5f, "vitrine/balanço", () => Shot("15_saco_balancando"));
        At(1.1f, "vitrine/captura", () =>
        {
            var w = _gameplay!.Session.World;
            Check(w.Bags.Exists(b => b.State == BagState.Gold), "saco caiu duas células e rompeu (ouro exposto)");
            Check(w.Cherry == CherryState.Visible, "cerejas disponíveis depois que todos os monstros entraram");
            Shot("16_ouro_cereja_furao");
        });
        At(0.2f, "fim de jogo", () =>
        {
            _gameplay!.Session.Score.AddPoints(12_345); // garante entrada no ranking
            _gameplay.Session.DebugForceGameOver();
        });
        At(3.4f, "fim de jogo/captura", () =>
        {
            Check(_gameplay!.Session.IsGameOver, "Game Over após a última vida");
            Check(_gameplay.IsEnteringInitials, "pontuação alta pede as iniciais");
            Shot("12_fim_de_jogo_iniciais");
        });
        At(0.2f, "iniciais", () => _gameplay!.DebugSubmitInitials("TST"));
        At(0.5f, "escolhas", () => Shot("13_fim_de_jogo_opcoes"));
        At(0.1f, "reinício", () =>
        {
            _gameplay!.Restart();
            var s = _gameplay.Session;
            Check(s.Score.Score == 0 && s.Score.Lives == _g.Config.StartLives && s.LevelNumber == 1 && !s.IsGameOver,
                "R reinicia a partida (pontos 0, 3 vidas, fase 1)");
        });
        At(0.3f, "ranking final", () => _g.SetScreen(new RankingScreen(_g, 0, true)));
        At(0.4f, "ranking final/captura", () =>
        {
            Check(File.Exists(Path.Combine(_g.Storage.Folder, "highscores.json")), "ranking gravado em disco");
            Check(_g.HighScores.Entries.Exists(e => e.Initials == "TST"), "iniciais aparecem no ranking");
            Shot("14_ranking_final");
        });
        At(0.3f, "fim", Finish);
    }

    private int CountMapTunnels()
    {
        var map = _gameplay!.Session.World.Map;
        int n = 0;
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                if (map.IsTunnel(x, y))
                {
                    n++;
                }
            }
        }

        return n;
    }

    private void StartPerf()
    {
        _measuring = true;
        _perfFrames = 0;
        _perfStart = _wall.Elapsed.TotalSeconds;
        _allocStart = GC.GetTotalAllocatedBytes(false);
        _gen0Start = GC.CollectionCount(0);
        _gen2Start = GC.CollectionCount(2);
    }

    private void StopPerf()
    {
        _measuring = false;
        double secs = _wall.Elapsed.TotalSeconds - _perfStart;
        double fps = _perfFrames / Math.Max(0.001, secs);
        long bytes = GC.GetTotalAllocatedBytes(false) - _allocStart;
        Info(string.Create(CultureInfo.InvariantCulture,
            $"desempenho (VSync desligado, jogo em andamento): {fps:F0} FPS médios em {secs:F1}s; {bytes / Math.Max(1, _perfFrames)} bytes alocados/quadro; GC gen0 {GC.CollectionCount(0) - _gen0Start}, gen2 {GC.CollectionCount(2) - _gen2Start}"));
        Check(fps >= 60, string.Create(CultureInfo.InvariantCulture, $"desempenho ≥ 60 FPS ({fps:F0})"));
    }

    private void CheckBackBuffer(int w, int h)
    {
        var pp = _g.GraphicsDevice.PresentationParameters;
        Check(pp.BackBufferWidth == w && pp.BackBufferHeight == h, $"back buffer {pp.BackBufferWidth}x{pp.BackBufferHeight} (esperado {w}x{h})");
    }

    private void At(float delay, string label, Action action)
    {
        _cursor += delay;
        _steps.Add((_cursor, label, action));
    }

    private void Shot(string name) => _pendingShot = name;

    private void Check(bool ok, string what)
    {
        if (ok)
        {
            _log.Add("[OK]    " + what);
        }
        else
        {
            Fail(what);
        }
    }

    private void Fail(string what)
    {
        _failures++;
        _log.Add("[FALHA] " + what);
    }

    private void Info(string what) => _log.Add("[INFO]  " + what);

    private void Finish()
    {
        Info($"Áudio ao final: {(_g.Audio.Available ? "disponível" : "indisponível")} ({_g.Audio.Status})");
        Info(_failures == 0 ? "RESULTADO: todas as verificações passaram" : $"RESULTADO: {_failures} falha(s)");
        File.WriteAllLines(Path.Combine(_dir, "autotest.log"), _log);
        _g.ExitCode = _failures == 0 ? 0 : 1;
        _g.Exit();
    }

    /// <summary>Piloto automático simples: alterna direções escavando e dispara de vez em quando.</summary>
    private sealed class Autopilot
    {
        private static readonly (Direction Dir, float Seconds)[] Plan =
        {
            (Direction.Left, 1.1f), (Direction.Up, 1.3f), (Direction.Left, 0.9f), (Direction.Up, 0.7f),
            (Direction.Right, 1.6f), (Direction.Down, 0.6f), (Direction.Right, 1.2f), (Direction.Up, 1.0f),
            (Direction.Left, 1.4f), (Direction.Down, 1.2f),
        };

        private int _index;
        private float _time;
        private float _last;

        public PlayerInput Next(GameSession session)
        {
            float now = session.World.Time;
            float dt = Math.Max(0f, now - _last);
            _last = now;
            _time += dt;
            if (_time >= Plan[_index].Seconds)
            {
                _time = 0f;
                _index = (_index + 1) % Plan.Length;
            }

            bool fire = ((int)(now * 2f) % 3) == 0;
            return new PlayerInput(Plan[_index].Dir, fire);
        }
    }
}
