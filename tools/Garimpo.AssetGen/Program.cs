using System.Globalization;
using System.Text;
using Garimpo.AssetGen;

// Uso: dotnet run --project tools/Garimpo.AssetGen [-- <raiz-do-repositório>]
string root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRepoRoot();
string content = Path.Combine(root, "src", "Garimpo", "Content");
string preview = Path.Combine(root, "artifacts", "preview");
Directory.CreateDirectory(Path.Combine(content, "Textures"));
Directory.CreateDirectory(Path.Combine(content, "Sounds"));
Directory.CreateDirectory(Path.Combine(content, "Data"));
Directory.CreateDirectory(preview);

// ------------------------------------------------------------------ sprites
var sprites = new List<(string Name, Image Img)>();
void Add(string name, Image img) => sprites.Add((name, img));

string[] dirNames = { "up", "right", "down", "left" };
for (int f = 0; f < 2; f++)
{
    var right = SpriteArt.DiggerFrame(f);
    Add($"digger_right_{f}", right);
    Add($"digger_left_{f}", right.FlipH());
    Add($"digger_up_{f}", right.RotateCcw());
    Add($"digger_down_{f}", right.RotateCw());
}

var lamp = SpriteArt.DiggerLamp();
Add("lamp_right", lamp);
Add("lamp_left", lamp.FlipH());
Add("lamp_up", lamp.RotateCcw());
Add("lamp_down", lamp.RotateCw());
for (int f = 0; f < 4; f++)
{
    Add($"digger_death_{f}", SpriteArt.DiggerDeath(f));
}

Add("life_icon", SpriteArt.FromText(SpriteArt.LifeIcon));

for (int f = 0; f < 2; f++)
{
    var o = SpriteArt.OlhudoFrame(f);
    var u = SpriteArt.FuraoFrame(f);
    Add($"olhudo_{f}", o);
    Add($"olhudo_scared_{f}", SpriteArt.Scared(o));
    Add($"olhudo_flash_{f}", SpriteArt.Flash(o));
    Add($"furao_{f}", u);
    Add($"furao_scared_{f}", SpriteArt.Scared(u));
    Add($"furao_flash_{f}", SpriteArt.Flash(u));
}

for (int f = 0; f < 3; f++)
{
    Add($"spawn_{f}", SpriteArt.SpawnFx(f));
    Add($"pop_{f}", SpriteArt.MonsterPop(f));
    Add($"impact_{f}", SpriteArt.Impact(f));
}

Add("emerald", SpriteArt.FromText(SpriteArt.Emerald));
Add("emerald_icon", SpriteArt.FromText(SpriteArt.EmeraldIcon));
Add("sparkle_0", SpriteArt.Sparkle(0));
Add("sparkle_1", SpriteArt.Sparkle(1));
Add("bag", SpriteArt.BagImage());
Add("bag_tilt_left", SpriteArt.BagTilt(-1));
Add("bag_tilt_right", SpriteArt.BagTilt(1));
Add("bag_fall", SpriteArt.BagFalling());
Add("bag_squash", SpriteArt.BagSquash());
Add("bag_burst_0", SpriteArt.BagBurst(0));
Add("bag_burst_1", SpriteArt.BagBurst(1));
Add("gold", SpriteArt.GoldImage());
Add("cherry", SpriteArt.FromText(SpriteArt.Cherry));
Add("shot_0", SpriteArt.Fireball(0));
Add("shot_1", SpriteArt.Fireball(1));
for (int p = 0; p < SpriteArt.DirtPalettes.Length; p++)
{
    Add($"dirt_{p}", SpriteArt.Dirt(p));
}

for (int mask = 0; mask < 16; mask++)
{
    Add($"tunnel_{mask}", SpriteArt.Tunnel(mask));
}

Add("pixel", SpriteArt.Pixel());
Add("logo", BuildLogo());

var (sheet, atlasText) = Pack(sprites, 256);
Png.Save(Path.Combine(content, "Textures", "sprites.png"), sheet);
File.WriteAllText(Path.Combine(content, "Data", "sprites.atlas"), atlasText, new UTF8Encoding(false));
Png.Save(Path.Combine(preview, "sprites_x4.png"), Backdrop(sheet).ScaleNearest(4));

// ------------------------------------------------------------------ fonte
var font = FontArt.Build(out string order);
Png.Save(Path.Combine(content, "Textures", "font.png"), font);
File.WriteAllText(Path.Combine(content, "Data", "font.txt"),
    $"{FontArt.CellW} {FontArt.CellH} {FontArt.Columns}\n{order}\n", new UTF8Encoding(false));
Png.Save(Path.Combine(preview, "font_x4.png"), Backdrop(font).ScaleNearest(4));

// ------------------------------------------------------------------ sons
var soundNames = new List<string>();
foreach (var (name, buffer) in SoundDesigns.All())
{
    float peak = name.StartsWith("music", StringComparison.Ordinal) ? 0.8f : name is "dig" or "menu_move" ? 0.45f : 0.6f;
    File.WriteAllBytes(Path.Combine(content, "Sounds", name + ".wav"), buffer.ToWav(peak));
    soundNames.Add(name);
}

// ------------------------------------------------------------------ ícone
var icon = SpriteArt.DiggerFrame(0);
var icon32 = new Image(32, 32);
icon32.Blit(icon.ScaleNearest(2), 0, 0);
Ico.Save(Path.Combine(root, "src", "Garimpo", "Icon.ico"),
    icon,
    icon32,
    icon.ScaleNearest(3),
    icon.ScaleNearest(16));

// ------------------------------------------------------------------ Content.mgcb
WriteMgcb(content, soundNames);

Console.WriteLine($"Sprites: {sprites.Count} quadros -> Textures/sprites.png ({sheet.Width}x{sheet.Height})");
Console.WriteLine($"Fonte: {order.Length} glifos -> Textures/font.png");
Console.WriteLine($"Sons: {soundNames.Count} -> Sounds/*.wav");
Console.WriteLine($"Pré-visualização: {preview}");
return 0;

// ==================================================================================

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Garimpo.sln")))
    {
        dir = dir.Parent;
    }

    return dir?.FullName ?? throw new InvalidOperationException("Garimpo.sln não encontrado; informe a raiz do repositório.");
}

static Image BuildLogo()
{
    var text = FontArt.Render("GARIMPO", 4);
    int pad = 3;
    var img = new Image(text.Width + pad * 2 + 3, text.Height + pad * 2 + 3);
    var shadow = Rgba.Hex("3A1C08");
    var outline = Rgba.Hex("1A0F0A");
    Rgba[] grad =
    {
        Rgba.Hex("FFF3A0"), Rgba.Hex("FFE36A"), Rgba.Hex("FFD23F"), Rgba.Hex("F5B42A"),
        Rgba.Hex("E8902A"), Rgba.Hex("D06A22"), Rgba.Hex("B8501C"),
    };

    // sombra projetada
    for (int y = 0; y < text.Height; y++)
    {
        for (int x = 0; x < text.Width; x++)
        {
            if (text.IsOpaque(x, y))
            {
                img.FillRect(pad + x + 3, pad + y + 3, 1, 1, shadow);
            }
        }
    }

    // contorno
    for (int y = -2; y < text.Height + 2; y++)
    {
        for (int x = -2; x < text.Width + 2; x++)
        {
            if (text.IsOpaque(x, y))
            {
                continue;
            }

            bool near = false;
            for (int oy = -2; oy <= 2 && !near; oy++)
            {
                for (int ox = -2; ox <= 2; ox++)
                {
                    if (Math.Abs(ox) + Math.Abs(oy) <= 2 && text.IsOpaque(x + ox, y + oy))
                    {
                        near = true;
                        break;
                    }
                }
            }

            if (near)
            {
                img[pad + x, pad + y] = outline;
            }
        }
    }

    // preenchimento com degradê e brilho
    for (int y = 0; y < text.Height; y++)
    {
        var c = grad[Math.Min(grad.Length - 1, y * grad.Length / text.Height)];
        for (int x = 0; x < text.Width; x++)
        {
            if (text.IsOpaque(x, y))
            {
                bool highlight = !text.IsOpaque(x, y - 1) || !text.IsOpaque(x - 1, y);
                img[pad + x, pad + y] = highlight && y < text.Height / 2 ? Rgba.Hex("FFFFFF") : c;
            }
        }
    }

    return img;
}

static (Image Sheet, string Atlas) Pack(List<(string Name, Image Img)> items, int width)
{
    // Prateleiras: mais altos primeiro; 1 px de respiro entre quadros.
    var order = items.OrderByDescending(i => i.Img.Height).ThenByDescending(i => i.Img.Width).ToList();
    var placed = new List<(string Name, Image Img, int X, int Y)>();
    int x = 0, y = 0, shelf = 0;
    foreach (var (name, img) in order)
    {
        if (x + img.Width > width)
        {
            x = 0;
            y += shelf + 1;
            shelf = 0;
        }

        placed.Add((name, img, x, y));
        x += img.Width + 1;
        shelf = Math.Max(shelf, img.Height);
    }

    int height = y + shelf;
    height = (height + 15) / 16 * 16;
    var sheet = new Image(width, height);
    var sb = new StringBuilder();
    sb.AppendLine("# nome x y largura altura (gerado por Garimpo.AssetGen)");
    foreach (var (name, img, px, py) in placed.OrderBy(p => p.Name, StringComparer.Ordinal))
    {
        sheet.Blit(img, px, py);
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{name} {px} {py} {img.Width} {img.Height}"));
    }

    return (sheet, sb.ToString().Replace("\r\n", "\n"));
}

static Image Backdrop(Image src)
{
    var img = new Image(src.Width, src.Height);
    for (int y = 0; y < img.Height; y++)
    {
        for (int x = 0; x < img.Width; x++)
        {
            img[x, y] = ((x / 8 + y / 8) % 2 == 0) ? Rgba.Hex("2A2A33") : Rgba.Hex("1E1E26");
        }
    }

    img.Blit(src, 0, 0);
    return img;
}

static void WriteMgcb(string content, List<string> sounds)
{
    var sb = new StringBuilder();
    sb.Append("""

#----------------------------- Global Properties ----------------------------#

/outputDir:bin/$(Platform)
/intermediateDir:obj/$(Platform)
/platform:Windows
/config:
/profile:Reach
/compress:False

#-------------------------------- References --------------------------------#


#---------------------------------- Content ---------------------------------#
# Arquivo gerado por tools/Garimpo.AssetGen (scripts/generate-assets.ps1).

""");
    foreach (string tex in new[] { "Textures/sprites.png", "Textures/font.png" })
    {
        sb.Append($"""
#begin {tex}
/importer:TextureImporter
/processor:TextureProcessor
/processorParam:ColorKeyColor=255,0,255,255
/processorParam:ColorKeyEnabled=False
/processorParam:GenerateMipmaps=False
/processorParam:PremultiplyAlpha=True
/processorParam:ResizeToPowerOfTwo=False
/processorParam:MakeSquare=False
/processorParam:TextureFormat=Color
/build:{tex}


""");
    }

    foreach (string s in sounds.OrderBy(n => n, StringComparer.Ordinal))
    {
        sb.Append($"""
#begin Sounds/{s}.wav
/importer:WavImporter
/processor:SoundEffectProcessor
/processorParam:Quality=Best
/build:Sounds/{s}.wav


""");
    }

    var copies = new List<string> { "Data/sprites.atlas", "Data/font.txt" };
    string mapsDir = Path.Combine(content, "Maps");
    if (Directory.Exists(mapsDir))
    {
        copies.AddRange(Directory.GetFiles(mapsDir, "*.txt").Select(f => "Maps/" + Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal));
    }

    foreach (string c in copies)
    {
        sb.Append($"""
#begin {c}
/copy:{c}


""");
    }

    File.WriteAllText(Path.Combine(content, "Content.mgcb"), sb.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
}
