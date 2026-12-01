using Garimpo.Core.Maps;

namespace Garimpo.Core.Grid;

/// <summary>
/// Fonte da verdade da transitabilidade. Cada célula é terra ou túnel e, entre duas células
/// vizinhas abertas, existe (ou não) uma passagem. Assim dois túneis paralelos em linhas
/// adjacentes continuam separados por uma parede fina de terra até alguém escavá-la —
/// e o desenho dos túneis é gerado exatamente a partir destes dados.
/// </summary>
public sealed class Terrain
{
    private readonly bool[] _open;
    private readonly bool[] _passRight; // passagem entre (x,y) e (x+1,y), indexada pela célula da esquerda
    private readonly bool[] _passDown;  // passagem entre (x,y) e (x,y+1), indexada pela célula de cima

    public Terrain(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Dimensões inválidas.");
        }

        Width = width;
        Height = height;
        _open = new bool[width * height];
        _passRight = new bool[width * height];
        _passDown = new bool[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Incrementado a cada alteração (útil para caches de desenho e testes).</summary>
    public int Revision { get; private set; }

    public static Terrain FromMap(MapDefinition map)
    {
        var t = new Terrain(map.Width, map.Height);
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                if (!map.IsTunnel(x, y))
                {
                    continue;
                }

                t._open[t.Index(x, y)] = true;
                // Túneis desenhados lado a lado no mapa já nascem conectados.
                if (x + 1 < map.Width && map.IsTunnel(x + 1, y))
                {
                    t._passRight[t.Index(x, y)] = true;
                }

                if (y + 1 < map.Height && map.IsTunnel(x, y + 1))
                {
                    t._passDown[t.Index(x, y)] = true;
                }
            }
        }

        return t;
    }

    public bool InBounds(Cell c) => (uint)c.X < (uint)Width && (uint)c.Y < (uint)Height;

    public int Index(Cell c) => c.Y * Width + c.X;

    public int Index(int x, int y) => y * Width + x;

    public bool IsOpen(Cell c) => InBounds(c) && _open[Index(c)];

    public bool HasPassage(Cell a, Direction d)
    {
        var b = a.Step(d);
        if (!InBounds(a) || !InBounds(b))
        {
            return false;
        }

        return d switch
        {
            Direction.Right => _passRight[Index(a)],
            Direction.Left => _passRight[Index(b)],
            Direction.Down => _passDown[Index(a)],
            Direction.Up => _passDown[Index(b)],
            _ => false,
        };
    }

    /// <summary>Pode-se ir de <paramref name="a"/> para a vizinha sem escavar?</summary>
    public bool CanTravel(Cell a, Direction d)
    {
        if (d == Direction.None)
        {
            return false;
        }

        var b = a.Step(d);
        return IsOpen(a) && IsOpen(b) && HasPassage(a, d);
    }

    public bool OpenCell(Cell c)
    {
        if (!InBounds(c) || _open[Index(c)])
        {
            return false;
        }

        _open[Index(c)] = true;
        Revision++;
        return true;
    }

    /// <summary>Abre as duas células e a passagem entre elas. Retorna verdadeiro se algo mudou.</summary>
    public bool Dig(Cell from, Direction d)
    {
        var to = from.Step(d);
        if (d == Direction.None || !InBounds(from) || !InBounds(to))
        {
            return false;
        }

        bool changed = false;
        if (!_open[Index(from)])
        {
            _open[Index(from)] = true;
            changed = true;
        }

        if (!_open[Index(to)])
        {
            _open[Index(to)] = true;
            changed = true;
        }

        ref bool pass = ref PassageRef(from, d);
        if (!pass)
        {
            pass = true;
            changed = true;
        }

        if (changed)
        {
            Revision++;
        }

        return changed;
    }

    /// <summary>Máscara de conexões (1=cima, 2=direita, 4=baixo, 8=esquerda) usada pelo desenho dos túneis.</summary>
    public int ConnectionMask(Cell c)
    {
        if (!IsOpen(c))
        {
            return 0;
        }

        int mask = 0;
        if (HasPassage(c, Direction.Up))
        {
            mask |= 1;
        }

        if (HasPassage(c, Direction.Right))
        {
            mask |= 2;
        }

        if (HasPassage(c, Direction.Down))
        {
            mask |= 4;
        }

        if (HasPassage(c, Direction.Left))
        {
            mask |= 8;
        }

        return mask;
    }

    public int CountOpenCells()
    {
        int n = 0;
        foreach (bool o in _open)
        {
            if (o)
            {
                n++;
            }
        }

        return n;
    }

    private ref bool PassageRef(Cell a, Direction d)
    {
        var b = a.Step(d);
        switch (d)
        {
            case Direction.Right:
                return ref _passRight[Index(a)];
            case Direction.Left:
                return ref _passRight[Index(b)];
            case Direction.Down:
                return ref _passDown[Index(a)];
            case Direction.Up:
                return ref _passDown[Index(b)];
            default:
                throw new ArgumentOutOfRangeException(nameof(d));
        }
    }
}
