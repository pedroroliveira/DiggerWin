namespace Garimpo.Core.Grid;

/// <summary>
/// Ponto único de conversão entre os três espaços de coordenadas do jogo:
/// <list type="bullet">
/// <item><b>Grade</b>: <see cref="Cell"/> (coluna, linha) — fonte da verdade do terreno e das colisões.</item>
/// <item><b>Mundo</b>: <see cref="Vec2"/> em pixels lógicos a partir do canto do campo (0,0).</item>
/// <item><b>Tela</b>: pixels inteiros do quadro lógico 320×200 (campo deslocado pelo HUD).</item>
/// </list>
/// </summary>
public static class GridSpace
{
    public const int ScreenWidth = 320;
    public const int ScreenHeight = 200;
    public const int HudHeight = 24;

    public const int CellSize = 16;
    public const int Columns = 20;
    public const int Rows = 11;

    public const int FieldWidth = Columns * CellSize;   // 320
    public const int FieldHeight = Rows * CellSize;     // 176
    public const int FieldOriginX = 0;
    public const int FieldOriginY = HudHeight;          // 24

    public const float HalfCell = CellSize * 0.5f;

    public static Vec2 CellTopLeft(Cell c) => new(c.X * CellSize, c.Y * CellSize);

    public static Vec2 CellCenter(Cell c) => new(c.X * CellSize + HalfCell, c.Y * CellSize + HalfCell);

    /// <summary>Canto superior esquerdo de uma entidade que sai de <paramref name="c"/> na direção <paramref name="d"/>.</summary>
    public static Vec2 MotionTopLeft(Cell c, Direction d, float progress) =>
        new((c.X + d.Dx() * progress) * CellSize, (c.Y + d.Dy() * progress) * CellSize);

    public static Cell WorldToCell(Vec2 p) =>
        new((int)MathF.Floor(p.X / CellSize), (int)MathF.Floor(p.Y / CellSize));

    /// <summary>Converte coordenadas de mundo em pixel inteiro da tela lógica (arredondamento estável, sem "banker's rounding").</summary>
    public static (int X, int Y) WorldToScreen(Vec2 world) =>
        (FieldOriginX + (int)MathF.Floor(world.X + 0.5f), FieldOriginY + (int)MathF.Floor(world.Y + 0.5f));

    public static (int X, int Y) CellToScreen(Cell c) =>
        (FieldOriginX + c.X * CellSize, FieldOriginY + c.Y * CellSize);
}
