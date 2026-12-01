using Garimpo.Audio;
using Garimpo.Input;
using Garimpo.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Screens;

/// <summary>Ranking local com dez posições.</summary>
public sealed class RankingScreen : Screen
{
    private readonly int _highlight;
    private readonly bool _fromGameOver;

    public RankingScreen(GarimpoGame game, int highlight, bool fromGameOver)
        : base(game)
    {
        _highlight = highlight;
        _fromGameOver = fromGameOver;
    }

    public override void Update(float dt)
    {
        var input = Game.Input;
        if (_fromGameOver && input.Pressed(InputAction.Restart))
        {
            Game.Audio.Play(Sfx.MenuSelect);
            Game.SetScreen(new GameplayScreen(Game, 1, Game.Options.Seed ?? Environment.TickCount));
            return;
        }

        if (input.Pressed(InputAction.Confirm) || input.Pressed(InputAction.Back) || input.Pressed(InputAction.Fire))
        {
            Game.Audio.Play(Sfx.MenuSelect);
            Game.SetScreen(new TitleScreen(Game));
        }
    }

    public override void Draw(SpriteBatch sb)
    {
        DirtBackground(sb, 1, 0.4f);
        Font.DrawCentered(sb, "RANKING", Center, 10, UiColors.Gold, scale: 2);
        var panel = new Rectangle(52, 38, 216, 128);
        Panel(sb, panel);
        Font.Draw(sb, "POS", panel.X + 8, panel.Y + 4, UiColors.Dim);
        Font.Draw(sb, "NOME", panel.X + 40, panel.Y + 4, UiColors.Dim);
        Font.Draw(sb, "PONTOS", panel.X + 94, panel.Y + 4, UiColors.Dim);
        Font.Draw(sb, "FASE", panel.X + 172, panel.Y + 4, UiColors.Dim);

        var entries = Game.HighScores.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            int y = panel.Y + 17 + i * 11;
            bool hl = i == _highlight;
            if (hl && ((int)(Game.Time * 4f) & 1) == 0)
            {
                Rect(sb, new Rectangle(panel.X + 3, y - 1, panel.Width - 6, 11), UiColors.Gold * 0.25f);
            }

            var color = hl ? UiColors.Gold : i == 0 ? UiColors.Emerald : UiColors.Text;
            Font.DrawNumber(sb, i + 1, 2, panel.X + 11, y, color);
            Font.Draw(sb, entries[i].Initials, panel.X + 40, y, color);
            Font.DrawNumber(sb, entries[i].Score, 7, panel.X + 94, y, color);
            Font.DrawNumber(sb, entries[i].Level, 2, panel.X + 178, y, color);
        }

        Font.DrawCentered(sb, _fromGameOver ? "R NOVA PARTIDA   ENTER MENU" : "ENTER/ESC VOLTAR", Center, 176, UiColors.Dim);
    }
}
