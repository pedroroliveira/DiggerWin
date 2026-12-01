namespace Garimpo.Core.Grid;

/// <summary>Direções cardeais usadas por todas as entidades que se movem na grade.</summary>
public enum Direction : byte
{
    None = 0,
    Up = 1,
    Right = 2,
    Down = 3,
    Left = 4,
}

public static class DirectionExtensions
{
    /// <summary>Ordem fixa de avaliação (determinismo nas decisões dos monstros).</summary>
    public static readonly Direction[] Cardinal = { Direction.Up, Direction.Right, Direction.Down, Direction.Left };

    public static int Dx(this Direction d) => d switch
    {
        Direction.Right => 1,
        Direction.Left => -1,
        _ => 0,
    };

    public static int Dy(this Direction d) => d switch
    {
        Direction.Down => 1,
        Direction.Up => -1,
        _ => 0,
    };

    public static Direction Opposite(this Direction d) => d switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => Direction.None,
    };

    public static bool IsHorizontal(this Direction d) => d is Direction.Left or Direction.Right;

    public static bool IsVertical(this Direction d) => d is Direction.Up or Direction.Down;

    public static bool IsPerpendicularTo(this Direction a, Direction b) =>
        a != Direction.None && b != Direction.None && a.IsHorizontal() != b.IsHorizontal();
}
