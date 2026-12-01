namespace Garimpo.Core.Grid;

/// <summary>
/// Deslocamento alinhado à grade: a entidade está sempre em uma célula de origem e,
/// quando em movimento, avança <see cref="Progress"/> (0..1) rumo à célula vizinha.
/// </summary>
public struct GridMotion
{
    public Cell Cell;
    public Direction Dir;
    public float Progress;

    public GridMotion(Cell cell)
    {
        Cell = cell;
        Dir = Direction.None;
        Progress = 0f;
    }

    public readonly bool IsMoving => Dir != Direction.None;

    public readonly Cell Target => Dir == Direction.None ? Cell : Cell.Step(Dir);

    /// <summary>Célula que contém o centro da entidade.</summary>
    public readonly Cell NearestCell => Progress < 0.5f ? Cell : Target;

    public readonly Vec2 TopLeft => GridSpace.MotionTopLeft(Cell, Dir, Progress);

    public readonly Vec2 Center => TopLeft + new Vec2(GridSpace.HalfCell, GridSpace.HalfCell);

    /// <summary>Verdadeiro se a entidade ocupa ou reservou a célula (origem ou destino do passo atual).</summary>
    public readonly bool Occupies(Cell c) => Cell == c || (Dir != Direction.None && Cell.Step(Dir) == c);

    public void Start(Direction d)
    {
        Dir = d;
        Progress = 0f;
    }

    public void Arrive()
    {
        Cell = Target;
        Dir = Direction.None;
        Progress = 0f;
    }

    /// <summary>Inverte o passo atual mantendo a posição visual (sem saltos).</summary>
    public void Reverse()
    {
        if (Dir == Direction.None)
        {
            return;
        }

        Cell = Cell.Step(Dir);
        Dir = Dir.Opposite();
        Progress = 1f - Progress;
    }

    /// <summary>Encerra o passo na célula mais próxima.</summary>
    public void SnapToNearest()
    {
        Cell = NearestCell;
        Dir = Direction.None;
        Progress = 0f;
    }
}
