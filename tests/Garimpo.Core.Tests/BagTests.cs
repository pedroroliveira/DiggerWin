using Garimpo.Core.Grid;
using Garimpo.Core.Simulation;

namespace Garimpo.Core.Tests;

public class BagTests
{
    // Saco em (3,1), túnel no topo e no fundo; jogador no canto inferior direito.
    private static readonly string[] Terrain =
    {
        "........",
        "########",
        "########",
        "########",
        "########",
        "........",
    };

    private static readonly string[] Objects =
    {
        "M.......",
        "...$....",
        "........",
        "........",
        "E.......",
        ".......P",
    };

    [Fact]
    public void Unsupported_bag_wobbles_before_falling()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var bag = w.World.Bags.Single();
        w.Run(0.2f);
        Assert.Equal(BagState.Rest, bag.State);

        w.World.Terrain.OpenCell(new Cell(3, 2));
        w.Run(w.Config.SimulationStep);
        Assert.Equal(BagState.Wobbling, bag.State);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BagWobble));

        w.Run(w.Config.BagWobbleSeconds * 0.5f);
        Assert.Equal(BagState.Wobbling, bag.State);
        Assert.Equal(new Cell(3, 1), bag.Motion.Cell);

        w.Run(w.Config.BagWobbleSeconds * 0.6f);
        Assert.Equal(BagState.Falling, bag.State);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BagFall));
    }

    [Fact]
    public void Short_fall_settles_without_breaking()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var bag = w.World.Bags.Single();
        w.World.Terrain.OpenCell(new Cell(3, 2)); // buraco de 1 célula

        w.RunUntil(() => bag.State is BagState.Settling or BagState.Rest && bag.StateTime > 0 && bag.Motion.Cell.Y == 2, maxSeconds: 3f);
        w.Run(0.5f);

        Assert.Equal(BagState.Rest, bag.State);
        Assert.Equal(new Cell(3, 2), bag.Motion.Cell);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BagLand));
        Assert.Equal(0, w.Events.CountOf(GameEventType.BagBreak));
        // A queda abriu passagem vertical entre as células percorridas.
        Assert.True(w.World.Terrain.CanTravel(new Cell(3, 1), Direction.Down));
    }

    [Fact]
    public void Long_fall_breaks_the_bag_and_gold_can_be_collected()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var bag = w.World.Bags.Single();
        w.World.Terrain.Dig(new Cell(3, 2), Direction.Down);
        w.World.Terrain.Dig(new Cell(3, 3), Direction.Down);
        w.World.Terrain.Dig(new Cell(3, 4), Direction.Down); // poço até o túnel do fundo

        w.RunUntil(() => bag.State == BagState.Gold, maxSeconds: 4f);
        Assert.Equal(new Cell(3, 5), bag.Motion.Cell);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BagBreak));

        int before = w.Score.Score;
        w.Run(w.CellTime * 4 + 0.1f, Direction.Left); // jogador vai de (7,5) até (3,5)
        Assert.Equal(before + w.Config.GoldPoints, w.Score.Score);
        Assert.Equal(1, w.Events.CountOf(GameEventType.GoldCollected));
        Assert.DoesNotContain(w.World.Bags, b => b.Id == bag.Id);
    }

    [Fact]
    public void Exposed_gold_vanishes_after_configured_time()
    {
        var cfg = TestWorld.QuietConfig with { GoldLifetimeSeconds = 1.0f };
        var w = TestWorld.Create(Terrain, Objects, cfg);
        var bag = w.World.Bags.Single();
        w.World.Terrain.Dig(new Cell(3, 2), Direction.Down);
        w.World.Terrain.OpenCell(new Cell(3, 3));
        w.RunUntil(() => bag.State == BagState.Gold, maxSeconds: 4f);

        w.Run(0.9f);
        Assert.Equal(BagState.Gold, bag.State);
        w.Run(0.2f);
        Assert.Empty(w.World.Bags);
        Assert.Equal(1, w.Events.CountOf(GameEventType.GoldVanished));
    }

    [Fact]
    public void Falling_bag_crushes_monster_exactly_once()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var bag = w.World.Bags.Single();
        var monster = w.World.DebugAddMonster(new Cell(3, 4), state: MonsterState.Spawning);
        monster.Timer = 999f; // fica parado
        w.World.Terrain.Dig(new Cell(3, 2), Direction.Down);
        w.World.Terrain.Dig(new Cell(3, 3), Direction.Down);

        w.RunUntil(() => bag.State == BagState.Gold, maxSeconds: 4f);
        w.Run(1f);

        Assert.Equal(1, w.Events.CountOf(GameEventType.MonsterCrushed));
        Assert.Equal(w.Config.MonsterKillPoints, w.Score.Score);
        Assert.Equal(1, w.World.Spawner.Killed);
        Assert.Empty(w.World.Monsters);
    }

    [Fact]
    public void Falling_bag_kills_the_player()
    {
        string[] objects =
        {
            "M.......",
            "...$....",
            "........",
            "........",
            "E.......",
            "...P....",
        };
        var w = TestWorld.Create(Terrain, objects);
        w.World.Terrain.Dig(new Cell(3, 2), Direction.Down);
        w.World.Terrain.Dig(new Cell(3, 3), Direction.Down);
        w.World.Terrain.Dig(new Cell(3, 4), Direction.Down);

        w.RunUntil(() => w.World.PlayerDead, maxSeconds: 4f);
        Assert.Equal(DeathCause.Bag, w.World.LastDeathCause);
        Assert.Equal(1, w.Events.CountOf(GameEventType.PlayerDied));
    }

    [Fact]
    public void Bag_on_top_of_another_falls_after_the_lower_one()
    {
        string[] objects =
        {
            "M.......",
            "...$....",
            "...$....",
            "........",
            "E.......",
            ".......P",
        };
        string[] terrain =
        {
            "........",
            "########",
            "########",
            "########",
            "########",
            "........",
        };
        var w = TestWorld.Create(terrain, objects);
        var upper = w.World.Bags.Single(b => b.Motion.Cell.Y == 1);
        var lower = w.World.Bags.Single(b => b.Motion.Cell.Y == 2);
        w.World.Terrain.Dig(new Cell(3, 3), Direction.Down);

        w.Run(w.Config.SimulationStep);
        Assert.Equal(BagState.Wobbling, lower.State);
        Assert.Equal(BagState.Rest, upper.State); // ainda apoiado no saco de baixo

        w.RunUntil(() => upper.State is BagState.Wobbling or BagState.Falling, maxSeconds: 3f);
        Assert.NotEqual(BagState.Rest, lower.State);
    }
}
