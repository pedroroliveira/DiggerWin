using Garimpo.Core.Grid;
using Garimpo.Core.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Rendering;

/// <summary>Faixa superior: pontuação, recorde, fase, vidas, disparo, bônus e esmeraldas restantes.</summary>
public sealed class HudRenderer
{
    private readonly Assets _a;

    public HudRenderer(Assets assets) => _a = assets;

    public void Draw(SpriteBatch sb, GameSession session, int record, float time)
    {
        var tex = _a.Sprites;
        var px = _a.S.Pixel;
        var font = _a.Font;
        var w = session.World;
        int score = session.Score.Score;

        sb.Draw(tex, new Rectangle(0, 0, GridSpace.ScreenWidth, GridSpace.HudHeight - 1), px, UiColors.HudBack);
        sb.Draw(tex, new Rectangle(0, GridSpace.HudHeight - 1, GridSpace.ScreenWidth, 1), px, UiColors.HudLine);

        // Linha 1
        font.Draw(sb, "PONTOS", 4, 0, UiColors.Dim);
        font.DrawNumber(sb, score, 7, 46, 0, UiColors.Text);
        font.Draw(sb, "RECORDE", 118, 0, UiColors.Dim);
        font.DrawNumber(sb, Math.Max(record, score), 7, 166, 0, score > record && record > 0 ? UiColors.Gold : UiColors.Text);
        font.Draw(sb, "FASE", 262, 0, UiColors.Dim);
        font.DrawNumber(sb, session.LevelNumber, 2, 292, 0, UiColors.Text);

        // Linha 2: vidas (incluindo a ativa)
        int lives = session.Score.Lives;
        int shown = Math.Min(lives, 6);
        for (int i = 0; i < shown; i++)
        {
            sb.Draw(tex, new Rectangle(4 + i * 13, 13, _a.S.LifeIcon.Width, _a.S.LifeIcon.Height), _a.S.LifeIcon, Color.White);
        }

        if (lives > shown)
        {
            font.Draw(sb, "+", 4 + shown * 13, 11, UiColors.Text);
            font.DrawNumber(sb, lives - shown, 1, 10 + shown * 13, 11, UiColors.Text);
        }

        // Disparo
        font.Draw(sb, "TIRO", 92, 11, UiColors.Dim);
        DrawBar(sb, 118, 14, 36, w.FireReadiness,
            w.CanFire ? Color.Lerp(UiColors.Emerald, Color.White, 0.3f + 0.3f * MathF.Sin(time * 8f)) : UiColors.Orange);

        // Bônus
        if (w.BonusActive)
        {
            bool blink = w.BonusWarning && ((int)(time * 8f) & 1) == 0;
            font.Draw(sb, "BÔNUS", 166, 11, blink ? UiColors.Red : UiColors.Gold);
            float frac = w.BonusTimeLeft / Math.Max(0.01f, w.Difficulty.BonusDuration);
            DrawBar(sb, 198, 14, 66, frac, w.BonusWarning ? UiColors.Red : UiColors.Gold);
        }
        else if (w.Cherry == CherryState.Visible && ((int)(time * 3f) & 1) == 0)
        {
            font.Draw(sb, "CEREJAS!", 178, 11, UiColors.Red);
        }

        // Esmeraldas restantes
        sb.Draw(tex, new Rectangle(280, 14, _a.S.EmeraldIcon.Width, _a.S.EmeraldIcon.Height), _a.S.EmeraldIcon, Color.White);
        font.DrawNumber(sb, w.EmeraldCount, 2, 290, 11, UiColors.Emerald);
    }

    private void DrawBar(SpriteBatch sb, int x, int y, int width, float fraction, Color color)
    {
        var tex = _a.Sprites;
        var px = _a.S.Pixel;
        sb.Draw(tex, new Rectangle(x - 1, y - 1, width + 2, 7), px, UiColors.HudLine);
        sb.Draw(tex, new Rectangle(x, y, width, 5), px, Color.Black);
        int fill = (int)MathF.Round(width * Math.Clamp(fraction, 0f, 1f));
        if (fill > 0)
        {
            sb.Draw(tex, new Rectangle(x, y, fill, 5), px, color);
            sb.Draw(tex, new Rectangle(x, y, fill, 1), px, Color.White * 0.35f);
        }
    }
}
