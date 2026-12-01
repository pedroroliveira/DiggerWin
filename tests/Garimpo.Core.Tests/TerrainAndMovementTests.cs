using Garimpo.Core.Grid;
using Garimpo.Core.Simulation;

namespace Garimpo.Core.Tests;

public class TerrainTests
{
    [Fact]
    public void Dig_opens_both_cells_and_the_passage()
    {
        var t = new Terrain(5, 5);
        Assert.False(t.CanTravel(new Cell(1, 1), Direction.Right));

        Assert.True(t.Dig(new Cell(1, 1), Direction.Right));

        Assert.True(t.IsOpen(new Cell(1, 1)));
        Assert.True(t.IsOpen(new Cell(2, 1)));
        Assert.True(t.CanTravel(new Cell(1, 1), Direction.Right));
        Assert.True(t.CanTravel(new Cell(2, 1), Direction.Left));
        Assert.False(t.Dig(new Cell(1, 1), Direction.Right)); // nada novo
    }

    [Fact]
    public void Parallel_tunnels_stay_separated_until_the_wall_is_dug()
    {
        var t = new Terrain(5, 5);
        t.Dig(new Cell(0, 1), Direction.Right);
        t.Dig(new Cell(0, 2), Direction.Right);

        Assert.True(t.IsOpen(new Cell(0, 1)) && t.IsOpen(new Cell(0, 2)));
        Assert.False(t.CanTravel(new Cell(0, 1), Direction.Down));

        t.Dig(new Cell(0, 1), Direction.Down);
        Assert.True(t.CanTravel(new Cell(0, 1), Direction.Down));
    }

    [Fact]
    public void Digging_out_of_bounds_is_ignored()
    {
        var t = new Terrain(3, 3);
        Assert.False(t.Dig(new Cell(0, 0), Direction.Up));
        Assert.False(t.CanTravel(new Cell(2, 2), Direction.Right));
        Assert.False(t.IsOpen(new Cell(-1, 0)));
    }

    [Fact]
    public void Connection_mask_matches_walkability_everywhere()
    {
        var t = new Terrain(6, 4);
        t.Dig(new Cell(0, 0), Direction.Right);
        t.Dig(new Cell(1, 0), Direction.Down);
        t.Dig(new Cell(1, 1), Direction.Right);
        t.Dig(new Cell(3, 3), Direction.Up);
        t.OpenCell(new Cell(5, 0));

        for (int y = 0; y < t.Height; y++)
        {
            for (int x = 0; x < t.Width; x++)
            {
                var c = new Cell(x, y);
                int mask = t.ConnectionMask(c);
                Assert.Equal(t.CanTravel(c, Direction.Up), (mask & 1) != 0);
                Assert.Equal(t.CanTravel(c, Direction.Right), (mask & 2) != 0);
                Assert.Equal(t.CanTravel(c, Direction.Down), (mask & 4) != 0);
                Assert.Equal(t.CanTravel(c, Direction.Left), (mask & 8) != 0);
            }
        }
    }

    [Fact]
    public void Grid_world_and_screen_conversions_are_consistent()
    {
        var c = new Cell(3, 4);
        var center = GridSpace.CellCenter(c);
        Assert.Equal(c, GridSpace.WorldToCell(center));
        Assert.Equal((3 * 16, GridSpace.HudHeight + 4 * 16), GridSpace.CellToScreen(c));
        Assert.Equal(GridSpace.CellToScreen(c), GridSpace.WorldToScreen(GridSpace.CellTopLeft(c)));

        var mid = GridSpace.MotionTopLeft(c, Direction.Right, 0.5f);
        Assert.Equal(new Vec2(3.5f * 16, 4 * 16), mid);
    }
}

public class PlayerMovementTests
{
    // P em (0,0) num túnel horizontal; terra abaixo.
    private static readonly string[] Terrain =
    {
        "........",
        "########",
        "########",
        "########",
    };

    private static readonly string[] Objects =
    {
        "P......M",
        "......E.",
        "........",
        "........",
    };

    /// <summary>Pressiona por um único passo e solta: a escavadeira completa o passo e para.</summary>
    private static void Tap(TestWorld w, Direction d)
    {
        w.World.Update(w.Config.SimulationStep, new PlayerInput(d, false));
        w.Run(0.4f);
    }

    [Fact]
    public void Moves_through_existing_tunnel_without_digging()
    {
        var w = TestWorld.Create(Terrain, Objects);
        Tap(w, Direction.Right);

        Assert.Equal(new Cell(1, 0), w.Player.Motion.Cell);
        Assert.False(w.Player.IsMoving);
        Assert.Equal(0, w.Events.CountOf(GameEventType.Dig));
    }

    [Fact]
    public void Movement_is_continuous_while_key_is_held_and_grid_aligned_when_released()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(w.CellTime * 2.5f, Direction.Right);
        Assert.True(w.Player.IsMoving);

        w.Run(0.3f); // soltou: completa o passo e para alinhado
        Assert.False(w.Player.IsMoving);
        Assert.Equal(new Cell(3, 0), w.Player.Motion.Cell);
        Assert.Equal(0f, w.Player.Motion.Progress);
    }

    [Fact]
    public void Digging_removes_dirt_and_the_tunnel_stays_open()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var below = new Cell(0, 1);
        Assert.False(w.World.Terrain.IsOpen(below));

        Tap(w, Direction.Down);

        Assert.Equal(below, w.Player.Motion.Cell);
        Assert.True(w.World.Terrain.CanTravel(new Cell(0, 0), Direction.Down));
        Assert.Equal(1, w.Events.CountOf(GameEventType.Dig));

        // Ir e voltar pelo túnel já aberto não escava de novo.
        Tap(w, Direction.Up);
        Tap(w, Direction.Down);
        Assert.Equal(1, w.Events.CountOf(GameEventType.Dig));
        Assert.True(w.World.Terrain.IsOpen(below));
        Assert.Equal(below, w.Player.Motion.Cell);
    }

    [Fact]
    public void Player_respects_borders_but_turns_to_face_the_pressed_direction()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(0.3f, Direction.Up);
        Assert.Equal(new Cell(0, 0), w.Player.Motion.Cell);
        Assert.Equal(Direction.Up, w.Player.Facing);

        w.Run(0.3f, Direction.Left);
        Assert.Equal(new Cell(0, 0), w.Player.Motion.Cell);
        Assert.Equal(Direction.Left, w.Player.Facing);
    }

    [Fact]
    public void Reversal_is_immediate_and_smooth()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(0.1f, Direction.Right); // ~metade do passo
        float x = w.Player.Motion.TopLeft.X;
        Assert.True(x > 4f);

        w.World.Update(w.Config.SimulationStep, new PlayerInput(Direction.Left, false));
        Assert.Equal(Direction.Left, w.Player.Motion.Dir);
        Assert.True(MathF.Abs(w.Player.Motion.TopLeft.X - x) < 2f, "a inversão não pode causar salto");

        w.Run(0.3f, Direction.Left);
        Assert.Equal(new Cell(0, 0), w.Player.Motion.Cell);
    }

    [Fact]
    public void Late_turn_is_buffered_and_applied_at_the_next_cell()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(0.13f, Direction.Right); // passou da tolerância
        Assert.True(w.Player.Motion.Progress > w.Config.TurnTolerance);

        w.World.Update(w.Config.SimulationStep, new PlayerInput(Direction.Down, false)); // toque rápido
        w.Run(0.4f);

        Assert.Equal(new Cell(1, 1), w.Player.Motion.Cell);
        Assert.True(w.World.Terrain.CanTravel(new Cell(1, 0), Direction.Down));
        Assert.False(w.World.Terrain.IsOpen(new Cell(2, 1)));
    }

    [Fact]
    public void Early_turn_goes_back_to_origin_and_turns_there()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(0.03f, Direction.Right); // bem no começo do passo
        Assert.True(w.Player.Motion.Progress <= w.Config.TurnTolerance);

        float maxX = 0f;
        for (int i = 0; i < 15; i++)
        {
            w.World.Update(w.Config.SimulationStep, new PlayerInput(Direction.Down, false));
            maxX = MathF.Max(maxX, w.Player.Motion.TopLeft.X);
        }

        w.Run(0.3f);
        Assert.Equal(new Cell(0, 1), w.Player.Motion.Cell);
        Assert.True(maxX < 16f, "não deve chegar à célula seguinte antes da curva");
    }

    [Fact]
    public void Bag_blocks_vertical_movement()
    {
        string[] objects =
        {
            "P......M",
            "..$...E.",
            "........",
            "........",
        };
        var w = TestWorld.Create(Terrain, objects);
        Tap(w, Direction.Right);
        Tap(w, Direction.Right);
        Assert.Equal(new Cell(2, 0), w.Player.Motion.Cell);

        w.Run(0.5f, Direction.Down);
        Assert.Equal(new Cell(2, 0), w.Player.Motion.Cell);
        Assert.False(w.World.Terrain.IsOpen(new Cell(2, 1)));
        Assert.Equal(Direction.Down, w.Player.Facing);
    }

    [Fact]
    public void Player_pushes_bag_horizontally_when_there_is_room()
    {
        string[] objects =
        {
            "P.$....M",
            "......E.",
            "........",
            "........",
        };
        var w = TestWorld.Create(Terrain, objects);
        var bag = w.World.Bags.Single();

        Tap(w, Direction.Right);
        Tap(w, Direction.Right);

        Assert.Equal(new Cell(3, 0), bag.Motion.Cell);
        Assert.Equal(new Cell(2, 0), w.Player.Motion.Cell);
        Assert.Equal(BagState.Rest, bag.State);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BagPushed));
    }

    [Fact]
    public void Push_is_blocked_by_another_bag()
    {
        string[] objects =
        {
            "P.$$...M",
            "......E.",
            "........",
            "........",
        };
        var w = TestWorld.Create(Terrain, objects);
        w.Run(1.5f, Direction.Right);

        Assert.Equal(new Cell(1, 0), w.Player.Motion.Cell);
        Assert.All(w.World.Bags, b => Assert.Equal(BagState.Rest, b.State));
        Assert.Contains(w.World.Bags, b => b.Motion.Cell == new Cell(2, 0));
    }

    [Fact]
    public void Push_is_blocked_at_the_border()
    {
        string[] terrain =
        {
            "........",
            "########",
            "########",
            "........",
        };
        string[] objects =
        {
            "M....P.$",
            "..E.....",
            "........",
            "........",
        };
        var w = TestWorld.Create(terrain, objects);
        w.Run(1.0f, Direction.Right);
        Assert.Equal(new Cell(6, 0), w.Player.Motion.Cell);
        Assert.Equal(new Cell(7, 0), w.World.Bags.Single().Motion.Cell);
    }
}
