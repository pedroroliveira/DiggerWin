namespace Garimpo.AssetGen;

/// <summary>
/// Pixel art original do Garimpo, desenhada em texto (um caractere por pixel) e
/// complementada por efeitos procedurais (explosões, fumaça, terra, túneis).
/// </summary>
public static class SpriteArt
{
    public static readonly Dictionary<char, Rgba> Palette = new()
    {
        ['K'] = Rgba.Hex("1A0F0A"), // contorno
        ['y'] = Rgba.Hex("F5C53A"), // amarelo
        ['Y'] = Rgba.Hex("B9831C"), // amarelo escuro
        ['h'] = Rgba.Hex("FFF1A8"), // brilho
        ['c'] = Rgba.Hex("7FD4FF"), // vidro
        ['C'] = Rgba.Hex("3A86C0"), // vidro escuro
        ['w'] = Rgba.Hex("FFFFFF"),
        ['g'] = Rgba.Hex("3C3C46"),
        ['G'] = Rgba.Hex("7C808C"),
        ['L'] = Rgba.Hex("C4C8D2"),
        ['t'] = Rgba.Hex("26262E"), // esteira
        ['r'] = Rgba.Hex("E0402A"),
        ['R'] = Rgba.Hex("8E2016"),
        ['o'] = Rgba.Hex("FF8A2A"),
        ['p'] = Rgba.Hex("9C3CC4"),
        ['P'] = Rgba.Hex("5E1E86"),
        ['q'] = Rgba.Hex("D58AF2"),
        ['e'] = Rgba.Hex("F4F4F4"), // branco dos olhos
        ['b'] = Rgba.Hex("3A5AE8"),
        ['B'] = Rgba.Hex("1C2A8E"),
        ['u'] = Rgba.Hex("92AEFF"),
        ['n'] = Rgba.Hex("23B04A"),
        ['N'] = Rgba.Hex("0E6A2C"),
        ['l'] = Rgba.Hex("8CF5A0"),
        ['m'] = Rgba.Hex("8C5A2C"),
        ['M'] = Rgba.Hex("5A3418"),
        ['d'] = Rgba.Hex("C08A4C"),
        ['$'] = Rgba.Hex("FFD23F"),
        ['z'] = Rgba.Hex("C9921A"),
        ['Z'] = Rgba.Hex("FFF3A0"),
        ['x'] = Rgba.Hex("000000"),
    };

    public static Image FromText(params string[] rows)
    {
        int w = rows[0].Length;
        var img = new Image(w, rows.Length);
        for (int y = 0; y < rows.Length; y++)
        {
            if (rows[y].Length != w)
            {
                throw new InvalidOperationException($"Linha {y} com largura {rows[y].Length}, esperado {w}: '{rows[y]}'");
            }

            for (int x = 0; x < w; x++)
            {
                char ch = rows[y][x];
                if (ch == '.')
                {
                    continue;
                }

                if (!Palette.TryGetValue(ch, out var c))
                {
                    throw new InvalidOperationException($"Cor desconhecida '{ch}' na linha {y}.");
                }

                img[x, y] = c;
            }
        }

        return img;
    }

    public static Image SwapColors(Image src, string from, string to)
    {
        var map = new Dictionary<Rgba, Rgba>();
        for (int i = 0; i < from.Length; i++)
        {
            map[Palette[from[i]]] = Palette[to[i]];
        }

        return src.Map(c => map.TryGetValue(c, out var n) ? n : c);
    }

    // ------------------------------------------------------------------ escavadeira (virada para a direita)
    public static readonly string[] Digger =
    {
        "................",
        "...KKKKKK.......",
        "..KccccwCK......",
        "..KccccCCK......",
        "..KcCCCCCK......",
        ".KKKKKKKKKKKK...",
        ".KhhhyyyyyyyKKL.",
        ".KhyyyyyyyyyKKLG",
        ".KyyyyyyyyyyKKGL",
        ".KYYYYYYYYYYKKLG",
        ".KKKKKKKKKKKKKG.",
        ".KttttttttttttK.",
        "KtLtGtLtGtLtGtK.",
        "KtGtLtGtLtGtLtK.",
        ".KttttttttttttK.",
        "..KKKKKKKKKKKK..",
    };

    /// <summary>Segundo quadro: broca girando (cinzas trocados) e esteira avançando.</summary>
    public static Image DiggerFrame(int frame)
    {
        var img = FromText(Digger);
        if (frame == 0)
        {
            return img;
        }

        var light = Palette['L'];
        var mid = Palette['G'];
        for (int y = 6; y <= 10; y++)
        {
            for (int x = 14; x <= 15; x++)
            {
                if (img[x, y] == light)
                {
                    img[x, y] = mid;
                }
                else if (img[x, y] == mid)
                {
                    img[x, y] = light;
                }
            }
        }

        for (int x = 0; x < 16; x++)
        {
            (img[x, 12], img[x, 13]) = (img[x, 13], img[x, 12]);
        }

        return img;
    }

    /// <summary>Lâmpada de "disparo pronto" sobre a cabine (branca; tingida em tempo de execução).</summary>
    public static Image DiggerLamp()
    {
        var img = new Image(16, 16);
        img[5, 0] = Palette['w'];
        img[6, 0] = Palette['w'];
        return img;
    }

    public static readonly string[] LifeIcon =
    {
        "..KKKK.....",
        "..KccK.....",
        "KKKKKKKKK..",
        "KyyyyyyyKL.",
        "KYYYYYYYKLL",
        "KKKKKKKKKL.",
        "KtLtLtLtK..",
        ".KKKKKKK...",
    };

    // ------------------------------------------------------------------ Olhudo (persegue pelos túneis)
    public static readonly string[] Olhudo =
    {
        "................",
        ".....KKKKKK.....",
        "...KKppppppKK...",
        "..KpqqppppqqpK..",
        ".KpeeeeppeeeepK.",
        ".KpeeeeppeeeepK.",
        "KppeeeeppeeeeppK",
        "KppeeeeppeeeeppK",
        "KppppppppppppppK",
        "KpppKwKwKwKwpppK",
        "KpppKKKKKKKKpppK",
        ".KppppppppppppK.",
        ".KPppppppppppPK.",
        "..KPPPPPPPPPPK..",
        "..KK.KK..KK.KK..",
        "................",
    };

    public static Image OlhudoFrame(int frame)
    {
        var img = FromText(Olhudo);
        if (frame == 1)
        {
            // Pés alternados e corpo levemente achatado.
            for (int x = 0; x < 16; x++)
            {
                img[x, 14] = Rgba.Transparent;
            }

            foreach (int x in new[] { 1, 2, 5, 6, 9, 10, 13, 14 })
            {
                img[x, 14] = Palette['K'];
            }
        }

        return img;
    }

    // ------------------------------------------------------------------ Furão (escava)
    public static readonly string[] Furao =
    {
        "................",
        "..KK........KK..",
        ".KoK.KKKKKK.KoK.",
        ".KoKKrrrrrrKKoK.",
        "..KrrKrrrrKrrK..",
        ".KrrrKKrrKKrrrK.",
        ".KreeeeKKeeeerK.",
        "KrreeeeKKeeeerrK",
        "KrreeeerreeeerrK",
        "KrrrrrrrrrrrrrrK",
        "KrKwKwKwKwKwKwrK",
        "KRrrKKKKKKKKrrRK",
        ".KRRrrrrrrrrRRK.",
        "KyKKRRRRRRRRKKyK",
        "KyyK.KK..KK.KyyK",
        ".KK..........KK.",
    };

    public static Image FuraoFrame(int frame)
    {
        if (frame == 0)
        {
            return FromText(Furao);
        }

        var rows = (string[])Furao.Clone();
        rows[10] = "KrwKwKwKwKwKwKrK";
        rows[13] = "KyyKRRRRRRRRKyyK";
        rows[14] = ".KyK.KK..KK.KyK.";
        rows[15] = "..K..........K..";
        return FromText(rows);
    }

    /// <summary>Versão assustada (bônus): corpo azul.</summary>
    public static Image Scared(Image src) => SwapColors(src, "pPqrRoy", "bBubBuu");

    /// <summary>Versão piscando (fim do bônus): corpo branco.</summary>
    public static Image Flash(Image src) =>
        src.Map(c => c == Palette['K'] ? Palette['G'] : c == Palette['e'] ? Palette['L'] : Palette['w']);

    // ------------------------------------------------------------------ esmeralda
    public static readonly string[] Emerald =
    {
        "................",
        "................",
        "................",
        ".....KKKKKK.....",
        "....KlllnnnK....",
        "...KlwlnnnnNK...",
        "..KllnnnnnnNNK..",
        "..KNnnnnnnnnNK..",
        "...KNnnnnnnNK...",
        "....KNNnnNNK....",
        ".....KNNNNK.....",
        "......KNNK......",
        ".......KK.......",
        "................",
        "................",
        "................",
    };

    public static Image Sparkle(int frame)
    {
        var img = new Image(16, 16);
        var w = Palette['w'];
        if (frame == 0)
        {
            img[5, 4] = w;
            img[4, 5] = w;
            img[5, 5] = w;
            img[6, 5] = w;
            img[5, 6] = w;
        }
        else
        {
            img[5, 3] = w;
            img[3, 5] = w;
            img[5, 5] = w;
            img[7, 5] = w;
            img[5, 7] = w;
        }

        return img;
    }

    public static readonly string[] EmeraldIcon =
    {
        ".KKKKK.",
        "KllnnNK",
        "KlnnnNK",
        ".KnnNK.",
        "..KNK..",
        "...K...",
    };

    // ------------------------------------------------------------------ saco de ouro e ouro
    public static readonly string[] Bag =
    {
        "................",
        "......KKKK......",
        ".....KmddmK.....",
        "......KzzK......",
        ".....KmmmmK.....",
        "....KdmmmmmK....",
        "...KdmmmmmmmK...",
        "..KdmmmmmmmmmK..",
        "..KdmmmmmmmmmK..",
        ".KdmmmmmmmmmmMK.",
        ".KdmmmmmmmmmmMK.",
        ".KmmmmmmmmmmmMK.",
        ".KMmmmmmmmmmMMK.",
        "..KMMmmmmmmMMK..",
        "...KKKKKKKKKK...",
        "................",
    };

    private static readonly string[] DollarSign =
    {
        "..#..",
        ".####",
        "#.#..",
        ".###.",
        "..#.#",
        "####.",
        "..#..",
    };

    public static Image BagImage()
    {
        var img = FromText(Bag);
        for (int y = 0; y < DollarSign.Length; y++)
        {
            for (int x = 0; x < DollarSign[y].Length; x++)
            {
                if (DollarSign[y][x] == '#')
                {
                    img[5 + x, 6 + y] = Palette['$'];
                }
            }
        }

        return img;
    }

    /// <summary>Inclinação para o balanço: linhas de cima deslocadas.</summary>
    public static Image BagTilt(int dir)
    {
        var src = BagImage();
        var img = new Image(16, 16);
        for (int y = 0; y < 16; y++)
        {
            int shift = y < 6 ? dir : y < 10 ? (y % 2 == 0 ? dir : 0) : 0;
            for (int x = 0; x < 16; x++)
            {
                if (src[x, y].A > 0)
                {
                    img[x + shift, y] = src[x, y];
                }
            }
        }

        return img;
    }

    public static Image BagFalling()
    {
        var img = BagImage();
        var l = Palette['L'];
        img[2, 1] = l;
        img[2, 2] = l;
        img[13, 1] = l;
        img[13, 2] = l;
        img[3, 4] = l;
        img[12, 4] = l;
        return img;
    }

    public static Image BagSquash()
    {
        var src = BagImage();
        int[] rows = { -1, -1, -1, 1, 3, 4, 5, 6, 7, 9, 10, 11, 12, 12, 13, 14 };
        var img = new Image(16, 16);
        for (int y = 0; y < 16; y++)
        {
            if (rows[y] < 0)
            {
                continue;
            }

            for (int x = 0; x < 16; x++)
            {
                var p = src[x, rows[y]];
                if (p.A > 0)
                {
                    img[x, y] = p;
                }
            }
        }

        // alarga a base
        for (int y = 12; y < 15; y++)
        {
            if (img[1, y].A > 0)
            {
                img[0, y] = Palette['K'];
            }

            if (img[14, y].A > 0)
            {
                img[15, y] = Palette['K'];
            }
        }

        return img;
    }

    public static readonly string[] Gold =
    {
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "......KKK.......",
        ".....KZ$$K......",
        "....KZ$$$zK.....",
        "..KKK$$$$zzKK...",
        ".KZ$$K$$zzKZ$K..",
        "KZ$$$z$$$zz$$zK.",
        "KKKKKKKKKKKKKKK.",
        "................",
    };

    public static Image GoldImage()
    {
        var img = FromText(Gold);
        img[7, 6] = Palette['w'];
        img[6, 7] = Palette['Z'];
        img[8, 7] = Palette['Z'];
        img[12, 9] = Palette['w'];
        return img;
    }

    /// <summary>Rompimento: o saco rasga e o ouro aparece (quadro 0), fragmentos espalhados (quadro 1).</summary>
    public static Image BagBurst(int frame)
    {
        var rnd = new Random(77 + frame);
        if (frame == 0)
        {
            var img = BagImage();
            for (int y = 0; y < 6; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    img[x, y] = Rgba.Transparent;
                }
            }

            for (int i = 0; i < 26; i++)
            {
                int x = rnd.Next(3, 13), y = rnd.Next(6, 14);
                if (img[x, y].A > 0)
                {
                    img[x, y] = rnd.Next(3) == 0 ? Palette['Z'] : Palette['$'];
                }
            }

            for (int i = 0; i < 6; i++)
            {
                img[rnd.Next(2, 14), rnd.Next(1, 6)] = Palette['$'];
            }

            return img;
        }

        var g = GoldImage();
        for (int i = 0; i < 18; i++)
        {
            double a = rnd.NextDouble() * Math.PI * 2;
            double r = 5 + rnd.NextDouble() * 2.5;
            int x = (int)Math.Round(7.5 + Math.Cos(a) * r);
            int y = (int)Math.Round(8 + Math.Sin(a) * r * 0.8);
            g[x, y] = i % 3 == 0 ? Palette['$'] : i % 3 == 1 ? Palette['m'] : Palette['M'];
        }

        return g;
    }

    // ------------------------------------------------------------------ cerejas
    public static readonly string[] Cherry =
    {
        "................",
        ".........KKK....",
        "........KnnnK...",
        ".......KNKKK....",
        "......KNK.KNK...",
        ".....KNK...KNK..",
        "....KNK.....KNK.",
        "..KKKKK...KKKKK.",
        ".KrwrrrK.KrwrrrK",
        ".KwrrrrK.KwrrrrK",
        ".KrrrrrK.KrrrrrK",
        ".KrrrrRK.KrrrrRK",
        ".KRrrRRK.KRrrRRK",
        "..KKKKK...KKKKK.",
        "................",
        "................",
    };

    // ------------------------------------------------------------------ efeitos procedurais
    private static Image Radial(int seed, Func<double, double, Random, Rgba?> shade)
    {
        var rnd = new Random(seed);
        var img = new Image(16, 16);
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                double dx = x - 7.5, dy = y - 7.5;
                double r = Math.Sqrt(dx * dx + dy * dy);
                double ang = Math.Atan2(dy, dx);
                var c = shade(r, ang, rnd);
                if (c is { } col)
                {
                    img[x, y] = col;
                }
            }
        }

        return img;
    }

    public static Image Fireball(int frame) => Radial(10 + frame, (r, a, rnd) =>
    {
        double wobble = 0.6 * Math.Sin(a * 5 + frame * 1.7);
        if (r < 1.6)
        {
            return Palette['w'];
        }

        if (r < 2.6 + wobble * 0.3)
        {
            return Palette['Z'];
        }

        if (r < 3.6 + wobble * 0.5)
        {
            return Palette['o'];
        }

        if (r < 4.6 + wobble && rnd.Next(3) == 0)
        {
            return Palette['r'];
        }

        return null;
    });

    public static Image Impact(int frame)
    {
        double ring = 2.5 + frame * 2.2;
        return Radial(30 + frame, (r, a, rnd) =>
        {
            if (Math.Abs(r - ring) < 0.9 && rnd.Next(4) != 0)
            {
                return frame == 0 ? Palette['w'] : frame == 1 ? Palette['Z'] : Palette['o'];
            }

            if (frame == 0 && r < 2)
            {
                return Palette['Z'];
            }

            return null;
        });
    }

    public static Image SpawnFx(int frame)
    {
        double ring = 6.5 - frame * 2.2;
        return Radial(50 + frame, (r, a, rnd) =>
        {
            if (Math.Abs(r - ring) < 0.8 && rnd.Next(3) != 0)
            {
                return rnd.Next(2) == 0 ? Palette['q'] : Palette['w'];
            }

            if (frame == 2 && r < 2.5)
            {
                return Palette['p'];
            }

            return null;
        });
    }

    public static Image MonsterPop(int frame) => Radial(70 + frame, (r, a, rnd) =>
    {
        switch (frame)
        {
            case 0:
                return r < 6.5 ? (r < 4 ? Palette['w'] : Palette['q']) : null;
            case 1:
                if (Math.Abs(r - 5) < 1.2 && rnd.Next(3) != 0)
                {
                    return rnd.Next(2) == 0 ? Palette['w'] : Palette['q'];
                }

                return r < 2 ? Palette['w'] : null;
            default:
                return Math.Abs(r - 7) < 0.8 && rnd.Next(4) == 0 ? Palette['q'] : null;
        }
    });

    public static Image DiggerDeath(int frame)
    {
        switch (frame)
        {
            case 0:
                return FromText(Digger).Map(_ => Palette['w']);
            case 1:
                return Radial(90, (r, a, rnd) =>
                {
                    double edge = 6.2 + Math.Sin(a * 7) * 1.0;
                    if (r < 2.5)
                    {
                        return Palette['w'];
                    }

                    if (r < 4.5)
                    {
                        return Palette['Z'];
                    }

                    if (r < edge)
                    {
                        return rnd.Next(4) == 0 ? Palette['r'] : Palette['o'];
                    }

                    return r < edge + 1.2 && rnd.Next(3) == 0 ? Palette['y'] : null;
                });
            case 2:
                return Radial(91, (r, a, rnd) =>
                {
                    double edge = 6.8 + Math.Sin(a * 5 + 1) * 0.9;
                    if (r < edge)
                    {
                        if (rnd.Next(7) == 0)
                        {
                            return null;
                        }

                        return r < 3 ? Palette['L'] : rnd.Next(3) == 0 ? Palette['g'] : Palette['G'];
                    }

                    return r < edge + 1.5 && rnd.Next(6) == 0 ? Palette['y'] : null;
                });
            default:
                {
                    // Destroços: pedaços da esteira e da carroceria, com um fio de fumaça.
                    var img = FromText(
                        "................",
                        "........L.......",
                        ".......G........",
                        "........G.......",
                        ".......L........",
                        "........G.......",
                        "................",
                        "................",
                        "................",
                        "................",
                        "......KK........",
                        "....KKyYK..KK...",
                        "...KyyYYKKKyYK..",
                        "..KtLtGtKtGtKK..",
                        ".KttttttttttttK.",
                        "..KKKKKKKKKKKK..");
                    return img;
                }
        }
    }

    // ------------------------------------------------------------------ terra e túneis
    public static readonly (string Name, string Base, string Dark, string Light, string Speck, string Red)[] DirtPalettes =
    {
        ("ferrugem", "8A4B1E", "5D2B0E", "B5652A", "D9822F", "9E2F1C"),
        ("argila", "8F2F1E", "5E160F", "B6492B", "D8743A", "6E1E2A"),
        ("ocre", "8E6420", "5C3E10", "B88A32", "D9A848", "9A4A1A"),
        ("noturna", "5E3438", "3A1C22", "84494A", "B0624E", "7A2A30"),
    };

    /// <summary>Ladrilho 16×16 repetível: estratos ondulados com pedrinhas e pontos avermelhados.</summary>
    public static Image Dirt(int paletteIndex)
    {
        var p = DirtPalettes[paletteIndex];
        var baseC = Rgba.Hex(p.Base);
        var dark = Rgba.Hex(p.Dark);
        var light = Rgba.Hex(p.Light);
        var speck = Rgba.Hex(p.Speck);
        var red = Rgba.Hex(p.Red);
        var img = new Image(16, 16);
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                int offset = (int)Math.Round(1.6 * Math.Sin(2 * Math.PI * x / 16.0) + 0.8 * Math.Sin(2 * Math.PI * x * 2 / 16.0 + 1.3));
                int band = ((y + offset) % 8 + 8) % 8;
                uint h = Hash(x, y, paletteIndex);
                double n = (h & 0xFFFF) / 65535.0;
                Rgba c = band switch
                {
                    0 => dark,
                    1 => n < 0.5 ? dark : baseC,
                    4 => n < 0.35 ? light : baseC,
                    5 => n < 0.15 ? red : baseC,
                    _ => baseC,
                };
                if (n > 0.955)
                {
                    c = speck;
                }
                else if (n < 0.035)
                {
                    c = dark;
                }
                else if (n > 0.90 && band is 2 or 3 or 6)
                {
                    c = red;
                }

                img[x, y] = c;
            }
        }

        return img;
    }

    private static uint Hash(int x, int y, int seed)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
        h = (h ^ (h >> 13)) * 1274126177u;
        return h ^ (h >> 16);
    }

    /// <summary>
    /// Máscara de túnel para uma combinação de conexões (1=cima, 2=direita, 4=baixo, 8=esquerda).
    /// Preto no interior (14×14) e nos lados conectados; sombra semitransparente na borda de terra.
    /// </summary>
    public static Image Tunnel(int mask)
    {
        var img = new Image(16, 16);
        var black = new Rgba(0, 0, 0, 255);
        bool up = (mask & 1) != 0, right = (mask & 2) != 0, down = (mask & 4) != 0, left = (mask & 8) != 0;

        bool Open(int x, int y)
        {
            if (x is >= 1 and <= 14 && y is >= 1 and <= 14)
            {
                // cantos arredondados onde nenhum dos dois lados conecta
                bool corner = (x == 1 || x == 14) && (y == 1 || y == 14);
                if (corner)
                {
                    bool vSide = y == 1 ? up : down;
                    bool hSide = x == 1 ? left : right;
                    return vSide || hSide;
                }

                return true;
            }

            if (y == 0 && up && x is >= 1 and <= 14)
            {
                return true;
            }

            if (y == 15 && down && x is >= 1 and <= 14)
            {
                return true;
            }

            if (x == 0 && left && y is >= 1 and <= 14)
            {
                return true;
            }

            if (x == 15 && right && y is >= 1 and <= 14)
            {
                return true;
            }

            return false;
        }

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                if (Open(x, y))
                {
                    img[x, y] = black;
                    continue;
                }

                bool nearOpen = false;
                for (int oy = -1; oy <= 1 && !nearOpen; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int nx = x + ox, ny = y + oy;
                        if (nx is >= 0 and < 16 && ny is >= 0 and < 16 && Open(nx, ny))
                        {
                            nearOpen = true;
                            break;
                        }
                    }
                }

                if (nearOpen)
                {
                    img[x, y] = new Rgba(0, 0, 0, 120);
                }
            }
        }

        return img;
    }

    public static Image Pixel()
    {
        var img = new Image(2, 2);
        img.FillRect(0, 0, 2, 2, new Rgba(255, 255, 255, 255));
        return img;
    }
}
