using Garimpo.Audio;
using Garimpo.Core.Persistence;
using Garimpo.Input;
using Garimpo.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Screens;

/// <summary>Preferências de áudio e apresentação; cada alteração é aplicada e gravada na hora.</summary>
public sealed class OptionsScreen : Screen
{
    private static readonly string[] Labels = { "ÁUDIO", "MÚSICA", "EFEITOS", "TELA CHEIA", "ESCALA DA JANELA", "MOSTRAR FPS", "VOLTAR" };
    private static readonly string[] VolumeBars = BuildBars();
    private static readonly string[] ScaleTexts = { "1X", "2X", "3X", "4X", "5X", "6X", "7X", "8X" };
    private int _selected;

    public OptionsScreen(GarimpoGame game)
        : base(game)
    {
    }

    public override void Update(float dt)
    {
        var input = Game.Input;
        if (input.Pressed(InputAction.Up))
        {
            _selected = (_selected + Labels.Length - 1) % Labels.Length;
            Game.Audio.Play(Sfx.MenuMove);
        }

        if (input.Pressed(InputAction.Down))
        {
            _selected = (_selected + 1) % Labels.Length;
            Game.Audio.Play(Sfx.MenuMove);
        }

        int delta = input.Pressed(InputAction.Left) ? -1 : input.Pressed(InputAction.Right) ? 1 : 0;
        bool activate = input.Pressed(InputAction.Confirm) || input.Pressed(InputAction.Fire);
        if (delta != 0 || activate)
        {
            Change(delta == 0 ? 1 : delta, activate);
        }

        if (input.Pressed(InputAction.Back))
        {
            Game.Audio.Play(Sfx.MenuSelect);
            Game.SetScreen(new TitleScreen(Game));
        }
    }

    private void Change(int delta, bool activate)
    {
        var s = Game.Settings;
        switch (_selected)
        {
            case 0:
                s.AudioEnabled = !s.AudioEnabled;
                break;
            case 1:
                s.MusicVolume = Math.Clamp(s.MusicVolume + delta, 0, UserSettings.MaxVolume);
                break;
            case 2:
                s.SfxVolume = Math.Clamp(s.SfxVolume + delta, 0, UserSettings.MaxVolume);
                break;
            case 3:
                Game.ToggleFullscreen();
                return;
            case 4:
                {
                    int max = Rendering.DisplayManager.MaxWindowScale;
                    int next = s.WindowScale + delta;
                    s.WindowScale = next < 1 ? max : next > max ? 1 : next;
                    Game.Display.SetWindowScale(s.WindowScale);
                    break;
                }

            case 5:
                s.ShowFps = !s.ShowFps;
                break;
            case 6:
                if (activate)
                {
                    Game.Audio.Play(Sfx.MenuSelect);
                    Game.SetScreen(new TitleScreen(Game));
                }

                return;
        }

        Game.Audio.Apply(s);
        Game.SaveSettings();
        Game.Audio.Play(Sfx.MenuSelect);
    }

    public override void Draw(SpriteBatch sb)
    {
        DirtBackground(sb, 2, 0.4f);
        Font.DrawCentered(sb, "OPÇÕES", Center, 14, UiColors.Gold, scale: 2);
        var panel = new Rectangle(28, 44, 264, 100);
        Panel(sb, panel);

        var s = Game.Settings;
        for (int i = 0; i < Labels.Length; i++)
        {
            int y = panel.Y + 6 + i * 13;
            bool sel = i == _selected;
            var color = sel ? UiColors.Gold : UiColors.Text;
            if (sel)
            {
                Font.Draw(sb, ">", panel.X + 6, y, UiColors.Gold);
            }

            Font.Draw(sb, Labels[i], panel.X + 16, y, color);
            string? value = i switch
            {
                0 => !Game.Audio.Available ? "INDISPONÍVEL" : s.AudioEnabled ? "LIGADO" : "DESLIGADO",
                1 => VolumeBars[s.MusicVolume],
                2 => VolumeBars[s.SfxVolume],
                3 => Game.Display.IsFullscreen ? "SIM" : "NÃO",
                4 => ScaleTexts[Math.Clamp(s.WindowScale, 1, ScaleTexts.Length) - 1],
                5 => s.ShowFps ? "SIM" : "NÃO",
                _ => null,
            };
            if (value is not null)
            {
                Font.Draw(sb, value, panel.X + 136, y, sel ? Color.White : UiColors.Dim);
            }
        }

        Font.DrawCentered(sb, "↑↓ ESCOLHER   ←→ ALTERAR   ESC VOLTAR", Center, 152, UiColors.Dim);
        Font.DrawCentered(sb, "PREFERÊNCIAS SALVAS AUTOMATICAMENTE", Center, 166, UiColors.Dim);
    }

    private static string[] BuildBars()
    {
        var bars = new string[UserSettings.MaxVolume + 1];
        for (int v = 0; v <= UserSettings.MaxVolume; v++)
        {
            bars[v] = new string('■', v) + new string('□', UserSettings.MaxVolume - v);
        }

        return bars;
    }
}
