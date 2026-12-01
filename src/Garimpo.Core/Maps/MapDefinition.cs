using Garimpo.Core.Grid;

namespace Garimpo.Core.Maps;

/// <summary>Mapa já validado, pronto para gerar uma fase.</summary>
public sealed class MapDefinition
{
    private readonly bool[] _tunnels;

    public MapDefinition(
        string name,
        string source,
        int width,
        int height,
        bool[] tunnels,
        IReadOnlyList<Cell> emeralds,
        IReadOnlyList<Cell> bags,
        IReadOnlyList<Cell> monsterEntries,
        Cell playerStart,
        Cell cherryCell)
    {
        if (tunnels.Length != width * height)
        {
            throw new ArgumentException("Tamanho da camada de terreno incompatível.", nameof(tunnels));
        }

        Name = name;
        Source = source;
        Width = width;
        Height = height;
        _tunnels = tunnels;
        Emeralds = emeralds;
        Bags = bags;
        MonsterEntries = monsterEntries;
        PlayerStart = playerStart;
        CherryCell = cherryCell;
    }

    public string Name { get; }

    public string Source { get; }

    public int Width { get; }

    public int Height { get; }

    public IReadOnlyList<Cell> Emeralds { get; }

    public IReadOnlyList<Cell> Bags { get; }

    public IReadOnlyList<Cell> MonsterEntries { get; }

    public Cell PlayerStart { get; }

    public Cell CherryCell { get; }

    public bool IsTunnel(int x, int y) => _tunnels[y * Width + x];
}
