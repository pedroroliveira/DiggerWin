using Garimpo.Core.Grid;
using Garimpo.Core.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Rendering;

/// <summary>
/// Desenha a fase a partir do estado da simulação. Os túneis são gerados diretamente do
/// <see cref="Terrain"/> (células e passagens), então o que se vê é exatamente o que é transitável.
/// </summary>
public sealed class WorldRenderer
{
    private static readonly Color PupilColor = new(16, 8, 8);
    private readonly Assets _a;

    public WorldRenderer(Assets assets) => _a = assets;

    public bool ShowGrid { get; set; }

    public static int DirtPaletteFor(int levelNumber) => (Math.Max(1, levelNumber) - 1) % 4;

    public void Draw(SpriteBatch sb, GameSession session, float time, Effects fx)
    {
        var w = session.World;
        var shake = fx.ShakeOffset(time);
        int ox = GridSpace.FieldOriginX + shake.X;
        int oy = GridSpace.FieldOriginY + shake.Y;
        var tex = _a.Sprites;
        var s = _a.S;

        DrawTerrain(sb, w, ox, oy, DirtPaletteFor(session.LevelNumber));
        DrawPartialDig(sb, w.Player.Motion, w.Player.Digging && !w.Player.DigApplied, ox, oy);
        foreach (var m in w.Monsters)
        {
            DrawPartialDig(sb, m.Motion, m.Digging && !m.DigApplied && m.State == MonsterState.Active, ox, oy);
        }

        // Esmeraldas
        for (int y = 0; y < w.Terrain.Height; y++)
        {
            for (int x = 0; x < w.Terrain.Width; x++)
            {
                var c = new Cell(x, y);
                if (!w.HasEmerald(c))
                {
                    continue;
                }

                var dst = CellRect(c, ox, oy);
                sb.Draw(tex, dst, s.Emerald, Color.White);
                int phase = (int)(time * 6f) + x * 7 + y * 13;
                if (phase % 37 < 2)
                {
                    sb.Draw(tex, dst, s.Sparkle[phase % 2], Color.White);
                }
            }
        }

        // Cerejas
        if (w.Cherry == CherryState.Visible)
        {
            var dst = CellRect(w.CherryCell, ox, oy);
            dst.Y -= (int)(time * 4f) % 2;
            sb.Draw(tex, dst, s.Cherry, Color.White);
        }

        DrawBags(sb, w, ox, oy, time);
        DrawMonsters(sb, w, ox, oy, time);
        DrawPlayer(sb, session, ox, oy, time);

        if (w.Shot.Active)
        {
            var (sx, sy) = GridSpace.WorldToScreen(w.Shot.Position);
            sb.Draw(tex, new Rectangle(sx - 8 + shake.X, sy - 8 + shake.Y, 16, 16), s.Shot[(int)(w.Shot.Age * 20f) & 1], Color.White);
        }

        fx.Draw(sb, _a, ox, oy);

        if (ShowGrid)
        {
            DrawDebugGrid(sb, w, ox, oy);
        }
    }

    private void DrawTerrain(SpriteBatch sb, World w, int ox, int oy, int palette)
    {
        var tex = _a.Sprites;
        var dirt = _a.S.Dirt[palette];
        for (int y = 0; y < w.Terrain.Height; y++)
        {
            for (int x = 0; x < w.Terrain.Width; x++)
            {
                var c = new Cell(x, y);
                var dst = CellRect(c, ox, oy);
                sb.Draw(tex, dst, dirt, Color.White);
                if (w.Terrain.IsOpen(c))
                {
                    sb.Draw(tex, dst, _a.S.Tunnel[w.Terrain.ConnectionMask(c)], Color.White);
                }
            }
        }
    }

    /// <summary>Terra sendo aberta neste instante: do limite da célula de origem até a frente da entidade.</summary>
    private void DrawPartialDig(SpriteBatch sb, GridMotion m, bool digging, int ox, int oy)
    {
        if (!digging || !m.IsMoving)
        {
            return;
        }

        var top = m.TopLeft;
        int cx = m.Cell.X * GridSpace.CellSize;
        int cy = m.Cell.Y * GridSpace.CellSize;
        Rectangle r;
        switch (m.Dir)
        {
            case Direction.Right:
                {
                    int x0 = cx + 15, x1 = (int)top.X + 14;
                    r = new Rectangle(x0, cy + 1, x1 - x0, 14);
                    break;
                }

            case Direction.Left:
                {
                    int x0 = (int)top.X + 2, x1 = cx + 1;
                    r = new Rectangle(x0, cy + 1, x1 - x0, 14);
                    break;
                }

            case Direction.Down:
                {
                    int y0 = cy + 15, y1 = (int)top.Y + 14;
                    r = new Rectangle(cx + 1, y0, 14, y1 - y0);
                    break;
                }

            default:
                {
                    int y0 = (int)top.Y + 2, y1 = cy + 1;
                    r = new Rectangle(cx + 1, y0, 14, y1 - y0);
                    break;
                }
        }

        if (r.Width > 0 && r.Height > 0)
        {
            r.Offset(ox, oy);
            sb.Draw(_a.Sprites, r, _a.S.Pixel, Color.Black);
        }
    }

    private void DrawBags(SpriteBatch sb, World w, int ox, int oy, float time)
    {
        var tex = _a.Sprites;
        var s = _a.S;
        foreach (var bag in w.Bags)
        {
            var dst = MotionRect(bag.Motion, ox, oy);
            Rectangle src;
            var color = Color.White;
            switch (bag.State)
            {
                case BagState.Wobbling:
                    src = ((int)(bag.StateTime * 12f) & 1) == 0 ? s.BagTiltLeft : s.BagTiltRight;
                    break;
                case BagState.Falling:
                    src = s.BagFall;
                    break;
                case BagState.Settling:
                    src = s.BagSquash;
                    break;
                case BagState.Gold:
                    if (bag.StateTime < 0.1f)
                    {
                        src = s.BagBurst[0];
                    }
                    else if (bag.StateTime < 0.28f)
                    {
                        src = s.BagBurst[1];
                    }
                    else
                    {
                        src = s.Gold;
                        if (bag.Timer < w.Config.GoldBlinkSeconds && ((int)(bag.Timer * 8f) & 1) == 0)
                        {
                            color = Color.White * 0.25f;
                        }
                    }

                    break;
                default:
                    src = s.Bag;
                    break;
            }

            sb.Draw(tex, dst, src, color);
        }
    }

    private void DrawMonsters(SpriteBatch sb, World w, int ox, int oy, float time)
    {
        var tex = _a.Sprites;
        var s = _a.S;
        bool scared = w.BonusActive;
        bool flash = w.BonusWarning && ((int)(time * 7f) & 1) == 0;
        foreach (var m in w.Monsters)
        {
            var dst = MotionRect(m.Motion, ox, oy);
            switch (m.State)
            {
                case MonsterState.Spawning:
                    {
                        float t = 1f - m.Timer / Math.Max(0.01f, w.Config.MonsterSpawnSeconds);
                        int f = Math.Clamp((int)(t * 3f), 0, 2);
                        sb.Draw(tex, dst, s.Spawn[f], Color.White);
                        if (t > 0.6f)
                        {
                            sb.Draw(tex, dst, s.Olhudo[0], Color.White * ((t - 0.6f) / 0.4f));
                        }

                        continue;
                    }

                case MonsterState.Dying:
                    {
                        float t = 1f - m.Timer / Math.Max(0.01f, w.Config.MonsterDeathSeconds);
                        sb.Draw(tex, dst, s.Pop[Math.Clamp((int)(t * 3f), 0, 2)], Color.White);
                        continue;
                    }
            }

            var kind = m.Kind;
            if (m.State == MonsterState.Transforming && ((int)(time * 16f) & 1) == 0)
            {
                kind = m.TransformTo;
            }

            int frame = (int)(m.AnimTime * 6f) & 1;
            Rectangle[] set = kind == MonsterKind.Olhudo
                ? (scared ? (flash ? s.OlhudoFlash : s.OlhudoScared) : s.Olhudo)
                : (scared ? (flash ? s.FuraoFlash : s.FuraoScared) : s.Furao);

            // Furão escavando treme um pouco.
            if (kind == MonsterKind.Furao && m.Digging)
            {
                dst.X += ((int)(time * 30f) & 1) == 0 ? 0 : 1;
            }

            sb.Draw(tex, dst, set[frame], Color.White);
            DrawPupils(sb, dst, kind, m.Facing, scared);
        }
    }

    private void DrawPupils(SpriteBatch sb, Rectangle dst, MonsterKind kind, Direction facing, bool scared)
    {
        int eyeTop = kind == MonsterKind.Olhudo ? 5 : 7;
        int dx = facing.Dx();
        int dy = facing.Dy();
        if (kind == MonsterKind.Furao && dy > 0)
        {
            dy = 0; // olhos baixos: não há espaço abaixo
        }

        int size = scared ? 1 : 2;
        int adj = scared ? 1 : 0;
        int y = dst.Y + eyeTop + dy + adj;
        sb.Draw(_a.Sprites, new Rectangle(dst.X + 4 + dx + adj, y, size, size), _a.S.Pixel, PupilColor);
        sb.Draw(_a.Sprites, new Rectangle(dst.X + 10 + dx + adj, y, size, size), _a.S.Pixel, PupilColor);
    }

    private void DrawPlayer(SpriteBatch sb, GameSession session, int ox, int oy, float time)
    {
        var w = session.World;
        var p = w.Player;
        var tex = _a.Sprites;
        var s = _a.S;
        var dst = MotionRect(p.Motion, ox, oy);

        if (!p.Alive)
        {
            float t = session.Phase == SessionPhase.PlayerDying ? session.PhaseElapsed : 99f;
            int frame = Math.Min(3, (int)(t / 0.22f));
            if (frame < 3 || ((int)(time * 4f) & 1) == 0 || t < 1.2f)
            {
                sb.Draw(tex, dst, s.DiggerDeath[frame], Color.White);
            }

            return;
        }

        // Pisca ao reaparecer.
        if (session.Phase == SessionPhase.LevelIntro && session.IsRespawnIntro && ((int)(time * 10f) & 1) == 0)
        {
            return;
        }

        int dir = (int)p.Facing;
        int animFrame = p.IsMoving ? (int)(p.AnimTime * (p.Digging ? 16f : 10f)) & 1 : 0;
        if (p.Digging && p.IsMoving)
        {
            // vibração da broca
            if (p.Facing.IsHorizontal())
            {
                dst.Y += ((int)(time * 28f) & 1);
            }
            else
            {
                dst.X += ((int)(time * 28f) & 1);
            }
        }

        sb.Draw(tex, dst, s.Digger[dir][animFrame], Color.White);

        // Lâmpada de disparo: verde pulsando = pronto; vermelho = recarregando.
        Color lamp = w.CanFire
            ? Color.Lerp(new Color(80, 255, 120), Color.White, 0.5f + 0.5f * MathF.Sin(time * 10f))
            : new Color(200, 40, 30);
        sb.Draw(tex, dst, s.Lamp[dir], lamp);
    }

    private void DrawDebugGrid(SpriteBatch sb, World w, int ox, int oy)
    {
        var tex = _a.Sprites;
        var px = _a.S.Pixel;
        var line = new Color(255, 255, 255, 40);
        for (int x = 0; x <= w.Terrain.Width; x++)
        {
            sb.Draw(tex, new Rectangle(ox + x * GridSpace.CellSize, oy, 1, w.Terrain.Height * GridSpace.CellSize), px, line);
        }

        for (int y = 0; y <= w.Terrain.Height; y++)
        {
            sb.Draw(tex, new Rectangle(ox, oy + y * GridSpace.CellSize, w.Terrain.Width * GridSpace.CellSize, 1), px, line);
        }

        // Passagens abertas (pontos verdes nas bordas) e reservas dos monstros (quadros vermelhos).
        for (int y = 0; y < w.Terrain.Height; y++)
        {
            for (int x = 0; x < w.Terrain.Width; x++)
            {
                var c = new Cell(x, y);
                int bx = ox + x * GridSpace.CellSize, by = oy + y * GridSpace.CellSize;
                if (w.Terrain.HasPassage(c, Direction.Right))
                {
                    sb.Draw(tex, new Rectangle(bx + 15, by + 7, 2, 2), px, Color.LimeGreen);
                }

                if (w.Terrain.HasPassage(c, Direction.Down))
                {
                    sb.Draw(tex, new Rectangle(bx + 7, by + 15, 2, 2), px, Color.LimeGreen);
                }
            }
        }

        foreach (var m in w.Monsters)
        {
            var t = m.Motion.Target;
            DrawOutline(sb, new Rectangle(ox + t.X * 16 + 2, oy + t.Y * 16 + 2, 12, 12), Color.Red * 0.8f);
        }

        var pc = w.Player.Motion.NearestCell;
        DrawOutline(sb, new Rectangle(ox + pc.X * 16 + 1, oy + pc.Y * 16 + 1, 14, 14), Color.Yellow * 0.8f);
    }

    public void DrawOutline(SpriteBatch sb, Rectangle r, Color c)
    {
        var px = _a.S.Pixel;
        sb.Draw(_a.Sprites, new Rectangle(r.X, r.Y, r.Width, 1), px, c);
        sb.Draw(_a.Sprites, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), px, c);
        sb.Draw(_a.Sprites, new Rectangle(r.X, r.Y, 1, r.Height), px, c);
        sb.Draw(_a.Sprites, new Rectangle(r.Right - 1, r.Y, 1, r.Height), px, c);
    }

    private static Rectangle CellRect(Cell c, int ox, int oy) =>
        new(ox + c.X * GridSpace.CellSize, oy + c.Y * GridSpace.CellSize, GridSpace.CellSize, GridSpace.CellSize);

    private static Rectangle MotionRect(GridMotion m, int ox, int oy)
    {
        var tl = m.TopLeft;
        return new Rectangle(ox + (int)MathF.Floor(tl.X + 0.5f), oy + (int)MathF.Floor(tl.Y + 0.5f), GridSpace.CellSize, GridSpace.CellSize);
    }
}
