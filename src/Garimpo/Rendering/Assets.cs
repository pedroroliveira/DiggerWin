using System.Globalization;
using Garimpo.Core.Grid;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Rendering;

/// <summary>Recursos gráficos carregados uma única vez (nada é carregado durante o jogo).</summary>
public sealed class Assets
{
    private Assets(Texture2D sprites, SpriteSet set, BitmapFont font)
    {
        Sprites = sprites;
        S = set;
        Font = font;
    }

    public Texture2D Sprites { get; }

    public SpriteSet S { get; }

    public BitmapFont Font { get; }

    public static Assets Load(ContentManager content)
    {
        var sprites = content.Load<Texture2D>("Textures/sprites");
        var atlas = SpriteAtlas.Parse(ReadText("Data/sprites.atlas"));
        var fontTex = content.Load<Texture2D>("Textures/font");
        var font = BitmapFont.Parse(fontTex, ReadText("Data/font.txt"));
        return new Assets(sprites, new SpriteSet(atlas), font);
    }

    public static string ReadText(string relativeToContent)
    {
        using var stream = TitleContainer.OpenStream(Path.Combine("Content", relativeToContent));
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public sealed class SpriteAtlas
{
    private readonly Dictionary<string, Rectangle> _frames;

    private SpriteAtlas(Dictionary<string, Rectangle> frames) => _frames = frames;

    public static SpriteAtlas Parse(string text)
    {
        var frames = new Dictionary<string, Rectangle>(StringComparer.Ordinal);
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 5)
            {
                throw new InvalidDataException($"Linha inválida no atlas: '{line}'");
            }

            frames[p[0]] = new Rectangle(
                int.Parse(p[1], CultureInfo.InvariantCulture),
                int.Parse(p[2], CultureInfo.InvariantCulture),
                int.Parse(p[3], CultureInfo.InvariantCulture),
                int.Parse(p[4], CultureInfo.InvariantCulture));
        }

        return new SpriteAtlas(frames);
    }

    public Rectangle this[string name] =>
        _frames.TryGetValue(name, out var r) ? r : throw new KeyNotFoundException($"Sprite '{name}' ausente do atlas.");

    public Rectangle[] Frames(string prefix, int count)
    {
        var a = new Rectangle[count];
        for (int i = 0; i < count; i++)
        {
            a[i] = this[prefix + i.ToString(CultureInfo.InvariantCulture)];
        }

        return a;
    }
}

/// <summary>Retângulos já resolvidos de cada quadro (sem buscas por nome durante o desenho).</summary>
public sealed class SpriteSet
{
    public SpriteSet(SpriteAtlas a)
    {
        foreach (var d in DirectionExtensions.Cardinal)
        {
            string n = d.ToString().ToLowerInvariant();
            Digger[(int)d] = a.Frames($"digger_{n}_", 2);
            Lamp[(int)d] = a[$"lamp_{n}"];
        }

        Digger[0] = Digger[(int)Direction.Right];
        Lamp[0] = Lamp[(int)Direction.Right];
        DiggerDeath = a.Frames("digger_death_", 4);
        LifeIcon = a["life_icon"];
        Olhudo = a.Frames("olhudo_", 2);
        OlhudoScared = a.Frames("olhudo_scared_", 2);
        OlhudoFlash = a.Frames("olhudo_flash_", 2);
        Furao = a.Frames("furao_", 2);
        FuraoScared = a.Frames("furao_scared_", 2);
        FuraoFlash = a.Frames("furao_flash_", 2);
        Spawn = a.Frames("spawn_", 3);
        Pop = a.Frames("pop_", 3);
        Impact = a.Frames("impact_", 3);
        Emerald = a["emerald"];
        EmeraldIcon = a["emerald_icon"];
        Sparkle = a.Frames("sparkle_", 2);
        Bag = a["bag"];
        BagTiltLeft = a["bag_tilt_left"];
        BagTiltRight = a["bag_tilt_right"];
        BagFall = a["bag_fall"];
        BagSquash = a["bag_squash"];
        BagBurst = a.Frames("bag_burst_", 2);
        Gold = a["gold"];
        Cherry = a["cherry"];
        Shot = a.Frames("shot_", 2);
        Dirt = a.Frames("dirt_", 4);
        Tunnel = a.Frames("tunnel_", 16);
        Logo = a["logo"];
        var px = a["pixel"];
        Pixel = new Rectangle(px.X, px.Y, 1, 1);
    }

    public Rectangle[][] Digger { get; } = new Rectangle[5][];

    public Rectangle[] Lamp { get; } = new Rectangle[5];

    public Rectangle[] DiggerDeath { get; }

    public Rectangle LifeIcon { get; }

    public Rectangle[] Olhudo { get; }

    public Rectangle[] OlhudoScared { get; }

    public Rectangle[] OlhudoFlash { get; }

    public Rectangle[] Furao { get; }

    public Rectangle[] FuraoScared { get; }

    public Rectangle[] FuraoFlash { get; }

    public Rectangle[] Spawn { get; }

    public Rectangle[] Pop { get; }

    public Rectangle[] Impact { get; }

    public Rectangle Emerald { get; }

    public Rectangle EmeraldIcon { get; }

    public Rectangle[] Sparkle { get; }

    public Rectangle Bag { get; }

    public Rectangle BagTiltLeft { get; }

    public Rectangle BagTiltRight { get; }

    public Rectangle BagFall { get; }

    public Rectangle BagSquash { get; }

    public Rectangle[] BagBurst { get; }

    public Rectangle Gold { get; }

    public Rectangle Cherry { get; }

    public Rectangle[] Shot { get; }

    public Rectangle[] Dirt { get; }

    public Rectangle[] Tunnel { get; }

    public Rectangle Logo { get; }

    public Rectangle Pixel { get; }
}

/// <summary>Cores da interface.</summary>
public static class UiColors
{
    public static readonly Color Text = new(244, 234, 208);
    public static readonly Color Dim = new(160, 140, 112);
    public static readonly Color Gold = new(255, 210, 63);
    public static readonly Color Emerald = new(100, 236, 130);
    public static readonly Color Red = new(236, 76, 52);
    public static readonly Color Blue = new(130, 170, 255);
    public static readonly Color Orange = new(255, 150, 50);
    public static readonly Color Purple = new(214, 138, 242);
    public static readonly Color HudBack = new(22, 12, 8);
    public static readonly Color HudLine = new(120, 66, 28);
    public static readonly Color Panel = new(12, 6, 4, 225);
    public static readonly Color PanelBorder = new(200, 140, 60);
    public static readonly Color Shadow = new(0, 0, 0, 200);
}
