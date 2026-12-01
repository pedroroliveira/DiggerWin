using System.Buffers.Binary;
using System.IO.Compression;

namespace Garimpo.AssetGen;

public readonly record struct Rgba(byte R, byte G, byte B, byte A)
{
    public static readonly Rgba Transparent = new(0, 0, 0, 0);

    public static Rgba Hex(string hex, byte alpha = 255)
    {
        hex = hex.TrimStart('#');
        return new Rgba(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..6], 16), alpha);
    }

    public Rgba Scale(float k) => new(Clamp(R * k), Clamp(G * k), Clamp(B * k), A);

    private static byte Clamp(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
}

/// <summary>Imagem RGBA simples com as operações necessárias para montar sprites.</summary>
public sealed class Image
{
    public Image(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new Rgba[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    public Rgba[] Pixels { get; }

    public Rgba this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height)
            {
                Pixels[y * Width + x] = value;
            }
        }
    }

    public bool IsOpaque(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height && this[x, y].A > 0;

    public Image Clone()
    {
        var img = new Image(Width, Height);
        Array.Copy(Pixels, img.Pixels, Pixels.Length);
        return img;
    }

    public void Blit(Image src, int dx, int dy)
    {
        for (int y = 0; y < src.Height; y++)
        {
            for (int x = 0; x < src.Width; x++)
            {
                var p = src[x, y];
                if (p.A > 0)
                {
                    this[dx + x, dy + y] = p;
                }
            }
        }
    }

    public Image FlipH()
    {
        var img = new Image(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                img[Width - 1 - x, y] = this[x, y];
            }
        }

        return img;
    }

    /// <summary>Rotação de 90° no sentido anti-horário (direita → cima).</summary>
    public Image RotateCcw()
    {
        var img = new Image(Height, Width);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                img[y, Width - 1 - x] = this[x, y];
            }
        }

        return img;
    }

    /// <summary>Rotação de 90° no sentido horário (direita → baixo).</summary>
    public Image RotateCw()
    {
        var img = new Image(Height, Width);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                img[Height - 1 - y, x] = this[x, y];
            }
        }

        return img;
    }

    public Image Map(Func<Rgba, Rgba> f)
    {
        var img = new Image(Width, Height);
        for (int i = 0; i < Pixels.Length; i++)
        {
            img.Pixels[i] = Pixels[i].A > 0 ? f(Pixels[i]) : Pixels[i];
        }

        return img;
    }

    public Image Shift(int dx, int dy)
    {
        var img = new Image(Width, Height);
        img.Blit(this, dx, dy);
        return img;
    }

    public Image ScaleNearest(int factor)
    {
        var img = new Image(Width * factor, Height * factor);
        for (int y = 0; y < img.Height; y++)
        {
            for (int x = 0; x < img.Width; x++)
            {
                img[x, y] = this[x / factor, y / factor];
            }
        }

        return img;
    }

    public void FillRect(int x0, int y0, int w, int h, Rgba c)
    {
        for (int y = y0; y < y0 + h; y++)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                this[x, y] = c;
            }
        }
    }
}

/// <summary>Codificador PNG mínimo (RGBA 8 bits, sem filtros), suficiente para o pipeline do MonoGame.</summary>
public static class Png
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void Save(string path, Image img)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, Encode(img));
    }

    public static byte[] Encode(Image img)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), img.Width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), img.Height);
        ihdr[8] = 8;  // bits por canal
        ihdr[9] = 6;  // RGBA
        WriteChunk(ms, "IHDR", ihdr);

        var raw = new byte[img.Height * (1 + img.Width * 4)];
        int o = 0;
        for (int y = 0; y < img.Height; y++)
        {
            raw[o++] = 0; // filtro "None"
            for (int x = 0; x < img.Width; x++)
            {
                var p = img[x, y];
                raw[o++] = p.R;
                raw[o++] = p.G;
                raw[o++] = p.B;
                raw[o++] = p.A;
            }
        }

        using (var z = new MemoryStream())
        {
            using (var zs = new ZLibStream(z, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                zs.Write(raw);
            }

            WriteChunk(ms, "IDAT", z.ToArray());
        }

        WriteChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        uint crc = 0xFFFFFFFFu;
        crc = Update(crc, typeBytes);
        crc = Update(crc, data);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc ^ 0xFFFFFFFFu);
        s.Write(crcBytes);
    }

    private static uint Update(uint crc, byte[] data)
    {
        foreach (byte b in data)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}

/// <summary>Ícone .ico com imagens PNG embutidas (formato aceito pelo Windows Vista em diante).</summary>
public static class Ico
{
    public static void Save(string path, params Image[] images)
    {
        var pngs = images.Select(Png.Encode).ToArray();
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)images.Length);
        int offset = 6 + 16 * images.Length;
        for (int i = 0; i < images.Length; i++)
        {
            w.Write((byte)(images[i].Width >= 256 ? 0 : images[i].Width));
            w.Write((byte)(images[i].Height >= 256 ? 0 : images[i].Height));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(pngs[i].Length);
            w.Write(offset);
            offset += pngs[i].Length;
        }

        foreach (var png in pngs)
        {
            w.Write(png);
        }
    }
}
