namespace Garimpo.Core.Grid;

/// <summary>Coordenada inteira de uma célula da grade lógica.</summary>
public readonly record struct Cell(int X, int Y)
{
    public Cell Step(Direction d) => new(X + d.Dx(), Y + d.Dy());

    public int ManhattanTo(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public override string ToString() => $"({X},{Y})";
}
