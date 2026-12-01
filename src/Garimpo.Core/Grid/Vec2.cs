namespace Garimpo.Core.Grid;

/// <summary>Vetor 2D em coordenadas de mundo (pixels lógicos relativos ao campo de jogo).</summary>
public readonly record struct Vec2(float X, float Y)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);

    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);

    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);

    public static Vec2 FromDirection(Direction d) => new(d.Dx(), d.Dy());
}
