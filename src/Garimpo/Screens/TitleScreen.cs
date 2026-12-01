using Garimpo.Audio;
using Garimpo.Core.Grid;
using Garimpo.Input;
using Garimpo.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Screens;

/// <summary>Menu inicial com controles, recorde e uma pequena cena animada.</summary>
public sealed class TitleScreen : Screen
{
    private static readonly string[] Items = { "JOGAR", "RANKING", "OPÇÕES", "SAIR" };
    private int _selected;
    private float _demoX = 70f;

    public TitleScreen(GarimpoGame game)
        : base(game)
    {
    }

    public int Selected => _selected;

    public override void OnEnter()
    {
        Game.Audio.PauseMusic(false);
        Game.Audio.SetMusic(MusicTrack.Main);
    }

    public override void Update(float dt)
    {
        var input = Game.Input;
        if (input.Pressed(InputAction.Up))
        {
            _selected = (_selected + Items.Length - 1) % Items.Length;
            Game.Audio.Play(Sfx.MenuMove);
        }

        if (input.Pressed(InputAction.Down))
        {
            _selected = (_selected + 1) % Items.Length;
            Game.Audio.Play(Sfx.MenuMove);
        }

        if (input.Pressed(InputAction.Confirm) || input.Pressed(InputAction.Fire))
        {
            Game.Audio.Play(Sfx.MenuSelect);
            Activate(_selected);
        }

        _demoX += 38f * dt;
        if (_demoX > GridSpace.ScreenWidth + 120)
        {
            _demoX = -40f;
        }
    }

    public void Activate(int item)
    {
        switch (item)
        {
            case 0:
                Game.SetScreen(new GameplayScreen(Game, Game.Options.StartLevel, Game.Options.Seed ?? Environment.TickCount));
                break;
            case 1:
                Game.SetScreen(new RankingScreen(Game, highlight: -1, fromGameOver: false));
                break;
            case 2:
                Game.SetScreen(new OptionsScreen(Game));
                break;
            case 3:
                Game.Exit();
                break;
        }
    }

    public override void Draw(SpriteBatch sb)
    {
        DirtBackground(sb, 0, 0.42f);
        float t = Game.Time;

        var logo = A.S.Logo;
        sb.Draw(A.Sprites, new Rectangle(Center - logo.Width / 2, 6 + (int)MathF.Round(MathF.Sin(t * 2f)), logo.Width, logo.Height), logo, Color.White);
        Font.DrawCentered(sb, "UMA AVENTURA NAS PROFUNDEZAS", Center, 45, UiColors.Dim);

        // Menu
        var menu = new Rectangle(Center - 56, 58, 112, 50);
        Panel(sb, menu);
        for (int i = 0; i < Items.Length; i++)
        {
            int y = menu.Y + 3 + i * 11;
            bool sel = i == _selected;
            var color = sel ? UiColors.Gold : UiColors.Text;
            Font.DrawCentered(sb, Items[i], Center, y, color, shadow: false);
            if (sel && ((int)(t * 3f) & 1) == 0)
            {
                int half = Font.Measure(Items[i]) / 2;
                Font.Draw(sb, ">", Center - half - 12, y, UiColors.Gold);
                Font.Draw(sb, "<", Center + half + 6, y, UiColors.Gold);
            }
        }

        // Controles
        var box = new Rectangle(8, 112, 304, 48);
        Panel(sb, box);
        Font.Draw(sb, "SETAS/WASD", 14, 114, UiColors.Gold);
        Font.Draw(sb, "MOVER", 80, 114, UiColors.Text);
        Font.Draw(sb, "ESPAÇO/F1", 14, 124, UiColors.Gold);
        Font.Draw(sb, "DISPARAR", 80, 124, UiColors.Text);
        Font.Draw(sb, "ENTER", 14, 134, UiColors.Gold);
        Font.Draw(sb, "CONFIRMAR", 80, 134, UiColors.Text);
        Font.Draw(sb, "P/ESC", 176, 114, UiColors.Gold);
        Font.Draw(sb, "PAUSA", 218, 114, UiColors.Text);
        Font.Draw(sb, "M", 176, 124, UiColors.Gold);
        Font.Draw(sb, "SOM", 218, 124, UiColors.Text);
        Font.Draw(sb, "F11", 176, 134, UiColors.Gold);
        Font.Draw(sb, "TELA CHEIA", 218, 134, UiColors.Text);
        Font.DrawCentered(sb, "PEGUE ESMERALDAS E OURO. CEREJA = CAÇA!", Center, 146, UiColors.Emerald, shadow: false);

        // Recorde
        var best = Game.HighScores.Entries.Count > 0 ? Game.HighScores.Entries[0] : null;
        if (best is not null)
        {
            Font.Draw(sb, "RECORDE", 86, 162, UiColors.Dim);
            Font.DrawNumber(sb, best.Score, 7, 134, 162, UiColors.Gold);
            Font.Draw(sb, best.Initials, 182, 162, UiColors.Text);
        }

        DrawDemoStrip(sb, t);
    }

    private void DrawDemoStrip(SpriteBatch sb, float t)
    {
        const int y = 178;
        var s = A.S;
        Rect(sb, new Rectangle(0, y - 2, GridSpace.ScreenWidth, 20), new Color(10, 5, 3));
        for (int x = 0; x < GridSpace.ScreenWidth; x += 16)
        {
            sb.Draw(A.Sprites, new Rectangle(x, y, 16, 16), s.Tunnel[2 | 8], Color.White);
        }

        int dig = (int)_demoX;
        for (int ex = 24; ex < GridSpace.ScreenWidth; ex += 48)
        {
            if (ex > dig + 8)
            {
                sb.Draw(A.Sprites, new Rectangle(ex, y, 16, 16), s.Emerald, Color.White);
            }
        }

        int frame = (int)(t * 10f) & 1;
        sb.Draw(A.Sprites, new Rectangle(dig, y, 16, 16), s.Digger[(int)Direction.Right][frame], Color.White);
        int mf = (int)(t * 6f) & 1;
        int ox = dig - 46; // Olhudo perseguindo (olhos para a direita)
        sb.Draw(A.Sprites, new Rectangle(ox, y, 16, 16), s.Olhudo[mf], Color.White);
        sb.Draw(A.Sprites, new Rectangle(ox + 5, y + 5, 2, 2), s.Pixel, Color.Black);
        sb.Draw(A.Sprites, new Rectangle(ox + 11, y + 5, 2, 2), s.Pixel, Color.Black);
        int fx = dig - 86; // Furão logo atrás
        sb.Draw(A.Sprites, new Rectangle(fx, y, 16, 16), s.Furao[mf], Color.White);
        sb.Draw(A.Sprites, new Rectangle(fx + 5, y + 7, 2, 2), s.Pixel, Color.Black);
        sb.Draw(A.Sprites, new Rectangle(fx + 11, y + 7, 2, 2), s.Pixel, Color.Black);
    }
}
