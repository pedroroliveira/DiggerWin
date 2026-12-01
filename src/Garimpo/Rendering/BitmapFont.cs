using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Rendering;

/// <summary>
/// Fonte bitmap monoespaçada (células 6×10) carregada do pipeline de conteúdo.
/// Minúsculas são exibidas como maiúsculas. Números são desenhados sem criar strings.
/// </summary>
public sealed class BitmapFont
{
    private readonly Texture2D _texture;
    private readonly Rectangle[] _ascii = new Rectangle[128];
    private readonly Dictionary<char, Rectangle> _extra = new();

    private BitmapFont(Texture2D texture, int cellW, int cellH)
    {
        _texture = texture;
        CellWidth = cellW;
        LineHeight = cellH;
    }

    public int CellWidth { get; }

    public int LineHeight { get; }

    /// <summary>Linhas vazias acima do corpo das letras (espaço para acentos).</summary>
    public const int TopPadding = 2;

    public static BitmapFont Parse(Texture2D texture, string spec)
    {
        string[] lines = spec.Replace("\r", string.Empty).Split('\n');
        string[] head = lines[0].Split(' ');
        int cw = int.Parse(head[0], CultureInfo.InvariantCulture);
        int ch = int.Parse(head[1], CultureInfo.InvariantCulture);
        int cols = int.Parse(head[2], CultureInfo.InvariantCulture);
        string order = lines[1];

        var font = new BitmapFont(texture, cw, ch);
        for (int i = 0; i < order.Length; i++)
        {
            var r = new Rectangle((i % cols) * cw, (i / cols) * ch, cw, ch);
            char c = order[i];
            if (c < 128)
            {
                font._ascii[c] = r;
            }
            else
            {
                font._extra[c] = r;
            }
        }

        return font;
    }

    public Rectangle Glyph(char c)
    {
        if (c >= 'a' && c <= 'z')
        {
            c = (char)(c - 32);
        }
        else if (c >= 128)
        {
            c = char.ToUpperInvariant(c);
        }

        if (c < 128)
        {
            var r = _ascii[c];
            return r.Width > 0 ? r : _ascii['?'];
        }

        return _extra.TryGetValue(c, out var e) ? e : _ascii['?'];
    }

    public int Measure(string text, int scale = 1) => text.Length * CellWidth * scale;

    public void Draw(SpriteBatch sb, string text, int x, int y, Color color, int scale = 1)
    {
        int cx = x;
        foreach (char c in text)
        {
            if (c != ' ')
            {
                sb.Draw(_texture, new Rectangle(cx, y, CellWidth * scale, LineHeight * scale), Glyph(c), color);
            }

            cx += CellWidth * scale;
        }
    }

    public void DrawShadowed(SpriteBatch sb, string text, int x, int y, Color color, int scale = 1)
    {
        Draw(sb, text, x + scale, y + scale, UiColors.Shadow, scale);
        Draw(sb, text, x, y, color, scale);
    }

    public void DrawCentered(SpriteBatch sb, string text, int centerX, int y, Color color, int scale = 1, bool shadow = true)
    {
        int x = centerX - Measure(text, scale) / 2;
        if (shadow)
        {
            DrawShadowed(sb, text, x, y, color, scale);
        }
        else
        {
            Draw(sb, text, x, y, color, scale);
        }
    }

    /// <summary>Desenha um inteiro com zeros à esquerda, sem alocar.</summary>
    public void DrawNumber(SpriteBatch sb, int value, int minDigits, int x, int y, Color color, int scale = 1)
    {
        value = Math.Max(0, value);
        int digits = 1;
        for (int v = value; v >= 10; v /= 10)
        {
            digits++;
        }

        digits = Math.Max(digits, minDigits);
        int cx = x + (digits - 1) * CellWidth * scale;
        for (int i = 0; i < digits; i++)
        {
            int d = value % 10;
            value /= 10;
            sb.Draw(_texture, new Rectangle(cx, y, CellWidth * scale, LineHeight * scale), _ascii['0' + d], color);
            cx -= CellWidth * scale;
        }
    }
}
