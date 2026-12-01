using Garimpo.Core.Grid;
using Garimpo.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Screens;

/// <summary>Estado de tela (título, opções, ranking, jogo). Recebe o tempo do quadro e desenha no quadro lógico.</summary>
public abstract class Screen
{
    protected Screen(GarimpoGame game) => Game = game;

    protected GarimpoGame Game { get; }

    protected Assets A => Game.Assets;

    protected BitmapFont Font => Game.Assets.Font;

    /// <summary>Falso enquanto o jogador digita letras (a tecla M não deve silenciar o jogo).</summary>
    public virtual bool AllowsMuteKey => true;

    public virtual void OnEnter()
    {
    }

    public virtual void OnFocusChanged(bool focused)
    {
    }

    public abstract void Update(float dt);

    public abstract void Draw(SpriteBatch sb);

    protected void Rect(SpriteBatch sb, Rectangle r, Color c) => sb.Draw(A.Sprites, r, A.S.Pixel, c);

    protected void Panel(SpriteBatch sb, Rectangle r)
    {
        Rect(sb, r, UiColors.Panel);
        Rect(sb, new Rectangle(r.X, r.Y, r.Width, 1), UiColors.PanelBorder);
        Rect(sb, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), UiColors.PanelBorder);
        Rect(sb, new Rectangle(r.X, r.Y, 1, r.Height), UiColors.PanelBorder);
        Rect(sb, new Rectangle(r.Right - 1, r.Y, 1, r.Height), UiColors.PanelBorder);
    }

    protected void DirtBackground(SpriteBatch sb, int palette, float brightness)
    {
        var src = A.S.Dirt[palette];
        var tint = new Color(brightness, brightness, brightness);
        for (int y = 0; y < GridSpace.ScreenHeight; y += 16)
        {
            for (int x = 0; x < GridSpace.ScreenWidth; x += 16)
            {
                sb.Draw(A.Sprites, new Rectangle(x, y, 16, 16), src, tint);
            }
        }
    }

    protected int Center => GridSpace.ScreenWidth / 2;
}
