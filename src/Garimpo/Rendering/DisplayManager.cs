using Garimpo.Core.Grid;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Rendering;

/// <summary>
/// Janela, tela cheia (sem troca de modo de vídeo) e o encaixe do quadro lógico 320×200
/// na área disponível: escala inteira quando possível e barras pretas no que sobrar.
/// </summary>
public sealed class DisplayManager
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly GameWindow _window;
    private bool _applying;

    public DisplayManager(GraphicsDeviceManager graphics, GameWindow window)
    {
        _graphics = graphics;
        _window = window;
        _window.ClientSizeChanged += OnClientSizeChanged;
    }

    public bool IsFullscreen => _graphics.IsFullScreen;

    public int WindowScale { get; private set; } = 3;

    /// <summary>Maior escala inteira que cabe na área de trabalho.</summary>
    public static int MaxWindowScale
    {
        get
        {
            var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            int sx = mode.Width / GridSpace.ScreenWidth;
            int sy = (mode.Height - 80) / GridSpace.ScreenHeight; // reserva para barra de título/tarefas
            return Math.Max(1, Math.Min(sx, sy));
        }
    }

    public void Apply(bool fullscreen, int windowScale)
    {
        WindowScale = Math.Clamp(windowScale, 1, MaxWindowScale);
        if (fullscreen)
        {
            EnterFullscreen();
        }
        else
        {
            EnterWindowed();
        }
    }

    public void ToggleFullscreen()
    {
        if (IsFullscreen)
        {
            EnterWindowed();
        }
        else
        {
            EnterFullscreen();
        }
    }

    public void SetWindowScale(int scale)
    {
        WindowScale = Math.Clamp(scale, 1, MaxWindowScale);
        if (!IsFullscreen)
        {
            EnterWindowed();
        }
    }

    /// <summary>Retângulo de destino do quadro lógico dentro do back buffer atual.</summary>
    public static Rectangle ComputeDestination(int backWidth, int backHeight)
    {
        if (backWidth <= 0 || backHeight <= 0)
        {
            return Rectangle.Empty;
        }

        float sx = backWidth / (float)GridSpace.ScreenWidth;
        float sy = backHeight / (float)GridSpace.ScreenHeight;
        float scale = Math.Min(sx, sy);
        if (scale >= 1f)
        {
            scale = MathF.Floor(scale); // escala inteira: pixels nítidos e uniformes
        }

        int w = (int)(GridSpace.ScreenWidth * scale);
        int h = (int)(GridSpace.ScreenHeight * scale);
        return new Rectangle((backWidth - w) / 2, (backHeight - h) / 2, w, h);
    }

    private void EnterWindowed()
    {
        _applying = true;
        _graphics.IsFullScreen = false;
        _graphics.PreferredBackBufferWidth = GridSpace.ScreenWidth * WindowScale;
        _graphics.PreferredBackBufferHeight = GridSpace.ScreenHeight * WindowScale;
        _graphics.ApplyChanges();
        _applying = false;
    }

    private void EnterFullscreen()
    {
        _applying = true;
        var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        _graphics.HardwareModeSwitch = false; // tela cheia "sem bordas": alternância rápida e segura
        _graphics.PreferredBackBufferWidth = mode.Width;
        _graphics.PreferredBackBufferHeight = mode.Height;
        _graphics.IsFullScreen = true;
        _graphics.ApplyChanges();
        _applying = false;
    }

    private void OnClientSizeChanged(object? sender, EventArgs e)
    {
        if (_applying || _graphics.IsFullScreen)
        {
            return;
        }

        var bounds = _window.ClientBounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return; // minimizada
        }

        if (bounds.Width != _graphics.PreferredBackBufferWidth || bounds.Height != _graphics.PreferredBackBufferHeight)
        {
            _applying = true;
            _graphics.PreferredBackBufferWidth = bounds.Width;
            _graphics.PreferredBackBufferHeight = bounds.Height;
            _graphics.ApplyChanges();
            _applying = false;
        }
    }
}
