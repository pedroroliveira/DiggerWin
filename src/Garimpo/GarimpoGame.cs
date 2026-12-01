using Garimpo.Audio;
using Garimpo.Core.Config;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;
using Garimpo.Core.Persistence;
using Garimpo.Diagnostics;
using Garimpo.Input;
using Garimpo.Rendering;
using Garimpo.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo;

/// <summary>
/// Janela e ciclo do MonoGame. Tudo é desenhado num <see cref="RenderTarget2D"/> de 320×200 e
/// depois ampliado com <see cref="SamplerState.PointClamp"/> (escala inteira + barras).
/// </summary>
public sealed class GarimpoGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch _batch = null!;
    private RenderTarget2D _canvas = null!;
    private Screen _screen = null!;
    private Screen? _nextScreen;
    private string? _toast;
    private float _toastTime;
    private AutoTestRunner? _autoTest;
    private float _fpsTimer;
    private int _fpsFrames;
    private int _fpsValue;

    public GarimpoGame(LaunchOptions options)
    {
        Options = options;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = GridSpace.ScreenWidth * 3,
            PreferredBackBufferHeight = GridSpace.ScreenHeight * 3,
            SynchronizeWithVerticalRetrace = !options.AutoTest,
            HardwareModeSwitch = false,
            GraphicsProfile = GraphicsProfile.HiDef,
        };

        // Passo variável no MonoGame; a simulação usa seu próprio acumulador de passo fixo.
        IsFixedTimeStep = false;
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Garimpo";
        Content.RootDirectory = "Content";
        Activated += (_, _) => OnFocusChanged(true);
        Deactivated += (_, _) => OnFocusChanged(false);
    }

    public LaunchOptions Options { get; }

    public GameConfig Config { get; } = GameConfig.Default;

    public InputManager Input { get; } = new();

    public AudioManager Audio { get; } = new();

    public GameStorage Storage { get; private set; } = null!;

    public UserSettings Settings { get; private set; } = null!;

    public HighScoreTable HighScores { get; private set; } = null!;

    public MapLibrary Maps { get; private set; } = null!;

    public Assets Assets { get; private set; } = null!;

    public DisplayManager Display { get; private set; } = null!;

    public Screen CurrentScreen => _screen;

    /// <summary>Tempo real acumulado (animações de interface).</summary>
    public float Time { get; private set; }

    public int ExitCode { get; set; }

    public int Fps => _fpsValue;

    public RenderTarget2D Canvas => _canvas;

    public SpriteBatch Batch => _batch;

    public void SetScreen(Screen screen) => _nextScreen = screen;

    public void Toast(string message)
    {
        _toast = message;
        _toastTime = 1.6f;
    }

    public void SaveSettings()
    {
        if (!Storage.SaveSettings(Settings))
        {
            Toast("NÃO FOI POSSÍVEL SALVAR");
        }
    }

    public void SaveHighScores()
    {
        if (!Storage.SaveHighScores(HighScores))
        {
            Toast("NÃO FOI POSSÍVEL SALVAR O RANKING");
        }
    }

    public void ToggleFullscreen()
    {
        Display.ToggleFullscreen();
        Settings.Fullscreen = Display.IsFullscreen;
        SaveSettings();
    }

    public void ToggleAudio()
    {
        Settings.AudioEnabled = !Settings.AudioEnabled;
        Audio.Apply(Settings);
        SaveSettings();
        Toast(!Audio.Available ? "ÁUDIO INDISPONÍVEL" : Settings.AudioEnabled ? "SOM LIGADO" : "SOM DESLIGADO");
    }

    /// <summary>Troca a biblioteca de mapas (recarga de mapas nas ferramentas de depuração).</summary>
    public void DebugReplaceMaps(MapLibrary maps) => Maps = maps;

    /// <summary>Simula a perda de foco (usado pelo teste automático).</summary>
    public void SimulateFocusChange(bool focused) => OnFocusChanged(focused);

    protected override void Initialize()
    {
        Storage = new GameStorage(Options.DataFolder);
        Settings = Storage.LoadSettings();
        HighScores = Storage.LoadHighScores();
        Display = new DisplayManager(_graphics, Window);
        Display.Apply(Settings.Fullscreen && !Options.AutoTest, Settings.WindowScale);
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _canvas = new RenderTarget2D(GraphicsDevice, GridSpace.ScreenWidth, GridSpace.ScreenHeight,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
        Assets = Assets.Load(Content);
        if (Options.NoAudio)
        {
            Audio.MarkUnavailable("desativado por --no-audio");
        }
        else
        {
            Audio.Load(Content);
        }

        Audio.Apply(Settings);
        Maps = MapLibrary.Load(Assets.ReadText("Maps/" + MapLibrary.IndexFileName), f => Assets.ReadText("Maps/" + f));

        _screen = new TitleScreen(this);
        _screen.OnEnter();
        if (Options.AutoTest)
        {
            _autoTest = new AutoTestRunner(this);
        }
    }

    protected override void UnloadContent()
    {
        Audio.Dispose();
        _canvas?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        float dt = Math.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0f, Config.MaxFrameDelta);
        Time += dt;
        Input.Update(IsActive || Options.AutoTest);

        if (Input.Pressed(InputAction.Fullscreen))
        {
            ToggleFullscreen();
        }

        if (Input.Pressed(InputAction.Mute) && _screen.AllowsMuteKey)
        {
            ToggleAudio();
        }

        _autoTest?.BeforeUpdate(dt);
        _screen.Update(dt);
        if (_nextScreen is not null)
        {
            _screen = _nextScreen;
            _nextScreen = null;
            Input.Clear();
            _screen.OnEnter();
        }

        Audio.Update(dt);
        if (_toastTime > 0f)
        {
            _toastTime -= dt;
        }

        _fpsTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        _fpsFrames++;
        if (_fpsTimer >= 0.5f)
        {
            _fpsValue = (int)MathF.Round(_fpsFrames / _fpsTimer);
            _fpsTimer = 0f;
            _fpsFrames = 0;
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(_canvas);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _screen.Draw(_batch);
        DrawOverlay();
        _batch.End();

        _autoTest?.AfterCanvasDrawn();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        var pp = GraphicsDevice.PresentationParameters;
        var dest = DisplayManager.ComputeDestination(pp.BackBufferWidth, pp.BackBufferHeight);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _batch.Draw(_canvas, dest, Color.White);
        _batch.End();

        base.Draw(gameTime);
    }

    private void DrawOverlay()
    {
        var font = Assets.Font;
        if (_toastTime > 0f && _toast is not null)
        {
            int w = font.Measure(_toast) + 10;
            int x = (GridSpace.ScreenWidth - w) / 2;
            float a = Math.Clamp(_toastTime * 3f, 0f, 1f);
            _batch.Draw(Assets.Sprites, new Rectangle(x, 184, w, 13), Assets.S.Pixel, UiColors.Panel * a);
            font.Draw(_batch, _toast, x + 5, 184, UiColors.Gold * a);
        }

        if (Settings.ShowFps)
        {
            font.DrawNumber(_batch, _fpsValue, 3, GridSpace.ScreenWidth - 20, GridSpace.ScreenHeight - 10, UiColors.Emerald);
        }
    }

    private void OnFocusChanged(bool focused)
    {
        if (_screen is null)
        {
            return;
        }

        Input.Clear();
        Audio.SetFocus(focused || Options.AutoTest);
        _screen.OnFocusChanged(focused);
    }
}
