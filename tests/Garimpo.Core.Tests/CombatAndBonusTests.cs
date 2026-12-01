using Garimpo.Core.Grid;
using Garimpo.Core.Simulation;

namespace Garimpo.Core.Tests;

public class FireTests
{
    private static readonly string[] Terrain =
    {
        "..........",
        "##########",
        "##########",
    };

    private static readonly string[] Objects =
    {
        "P........M",
        "...E......",
        "..........",
    };

    [Fact]
    public void Only_one_projectile_at_a_time_and_cooldown_after_impact()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(0.05f, new PlayerInput(Direction.None, true));
        Assert.True(w.World.Shot.Active);
        Assert.False(w.World.CanFire);
        Assert.Equal(1, w.Events.CountOf(GameEventType.Shot));

        // Segurar o disparo não cria outro projétil enquanto o primeiro voa.
        w.RunUntil(() => !w.World.Shot.Active, new PlayerInput(Direction.None, true), 3f);
        Assert.Equal(1, w.Events.CountOf(GameEventType.Shot));
        Assert.Equal(1, w.Events.CountOf(GameEventType.ShotImpact));

        // Recarga
        Assert.False(w.World.CanFire);
        Assert.True(w.World.FireReadiness < 0.1f);
        w.Run(w.World.Difficulty.FireCooldown * 0.5f);
        Assert.False(w.World.CanFire);
        w.Run(w.World.Difficulty.FireCooldown * 0.6f);
        Assert.True(w.World.CanFire);
        Assert.Equal(1f, w.World.FireReadiness);

        w.Run(0.05f, new PlayerInput(Direction.None, true));
        Assert.Equal(2, w.Events.CountOf(GameEventType.Shot));
    }

    [Fact]
    public void Projectile_stops_at_dirt()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.Run(0.1f, Direction.Down); // vira para baixo (terra) — começa a escavar
        w.Run(0.01f, new PlayerInput(Direction.None, true));
        w.RunUntil(() => !w.World.Shot.Active, maxSeconds: 0.5f);

        var impact = w.Events.Items.Last(e => e.Type == GameEventType.ShotImpact).Position;
        Assert.True(impact.Y < 2 * 16, "o projétil não atravessa terra");
    }

    [Fact]
    public void Projectile_kills_monster_in_tunnel_for_250_points()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var monster = w.World.DebugAddMonster(new Cell(6, 0));
        w.Run(0.05f, new PlayerInput(Direction.None, true)); // jogador olha para a direita
        w.RunUntil(() => monster.State == MonsterState.Dying, maxSeconds: 2f);

        Assert.Equal(1, w.Events.CountOf(GameEventType.MonsterShot));
        Assert.Equal(250, w.Score.Score);
        Assert.False(w.World.Shot.Active);
        Assert.Equal(1, w.World.Spawner.Killed);
    }
}

public class BonusTests
{
    private static readonly string[] Terrain =
    {
        "..........",
        "##########",
        "##########",
        "..........",
    };

    private static readonly string[] Objects =
    {
        "P....M....",
        "...E......",
        "..........",
        "..........",
    };

    /// <summary>Monstro parado no túnel de baixo: conta como "já entrou" e mantém a fase em andamento.</summary>
    private static void ParkMonster(TestWorld w)
    {
        var m = w.World.DebugAddMonster(new Cell(9, 3), state: MonsterState.Spawning);
        m.Timer = 999f;
    }

    [Fact]
    public void Cherry_appears_only_after_all_planned_monsters_entered()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.World.Spawner.Spawned = w.World.Spawner.Total - 1;
        w.Run(0.5f);
        Assert.Equal(CherryState.Hidden, w.World.Cherry);

        ParkMonster(w); // o último monstro previsto entra na mina
        w.Run(w.Config.SimulationStep);
        Assert.Equal(CherryState.Visible, w.World.Cherry);
        Assert.Equal(1, w.Events.CountOf(GameEventType.CherryAppeared));
    }

    [Fact]
    public void Collecting_cherry_awards_points_and_starts_the_bonus()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.World.Spawner.Spawned = w.World.Spawner.Total - 1;
        ParkMonster(w);
        w.Run(w.CellTime * 5 + 0.1f, Direction.Right);

        Assert.Equal(CherryState.Taken, w.World.Cherry);
        Assert.Equal(1000, w.Score.Score);
        Assert.True(w.World.BonusActive);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BonusStarted));
    }

    [Fact]
    public void Monsters_caught_during_bonus_award_doubling_points()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var cell = w.Player.Motion.Cell;
        w.World.DebugStartBonus();
        w.World.DebugAddMonster(cell);
        w.World.DebugAddMonster(cell);
        w.World.DebugAddMonster(cell);

        w.Run(w.Config.SimulationStep);

        Assert.True(w.Player.Alive);
        Assert.Equal(200 + 400 + 800, w.Score.Score);
        Assert.Equal(new[] { 200, 400, 800 }, w.Events.Items.Where(e => e.Type == GameEventType.MonsterEaten).Select(e => e.Points));
    }

    [Fact]
    public void Bonus_ends_with_warning_and_monsters_go_back_to_hunting()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.World.DebugStartBonus();
        float duration = w.World.Difficulty.BonusDuration;

        w.Run(duration - w.Config.BonusWarningSeconds - 0.1f);
        Assert.True(w.World.BonusActive);
        Assert.False(w.World.BonusWarning);
        Assert.Equal(0, w.Events.CountOf(GameEventType.BonusWarning));

        w.Run(0.2f);
        Assert.True(w.World.BonusWarning);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BonusWarning));

        w.Run(w.Config.BonusWarningSeconds);
        Assert.False(w.World.BonusActive);
        Assert.Equal(1, w.Events.CountOf(GameEventType.BonusEnded));

        // Após o bônus, contato volta a ser fatal.
        w.World.DebugAddMonster(w.Player.Motion.Cell);
        w.Run(w.Config.SimulationStep);
        Assert.True(w.World.PlayerDead);
    }

    [Fact]
    public void Monsters_flee_during_bonus_and_chase_otherwise()
    {
        var cfg = TestWorld.QuietConfig with { FleeAccuracy = 1f, ChaseAccuracyBase = 1f, ChaseAccuracyMax = 1f };

        float DistanceAfter(bool bonus)
        {
            var w = TestWorld.Create(Terrain, Objects, cfg, seed: 11);
            if (bonus)
            {
                w.World.DebugStartBonus();
            }

            var m = w.World.DebugAddMonster(new Cell(4, 0));
            w.Run(1.0f);
            return m.Motion.Center.X - w.Player.Motion.Center.X;
        }

        float chasing = DistanceAfter(false);
        float fleeing = DistanceAfter(true);
        Assert.True(fleeing > 4 * 16, $"durante o bônus o monstro deveria fugir (dist {fleeing})");
        Assert.True(chasing < fleeing);
    }

    [Fact]
    public void Falling_bags_stay_dangerous_during_bonus()
    {
        string[] objects =
        {
            "M.........",
            "...$......",
            "......E...",
            "...P......",
        };
        var w = TestWorld.Create(Terrain, objects);
        w.World.DebugStartBonus();
        w.World.Terrain.Dig(new Cell(3, 2), Direction.Down); // tira o apoio do saco em (3,1)
        w.RunUntil(() => w.World.PlayerDead, maxSeconds: 3f);
        Assert.Equal(DeathCause.Bag, w.World.LastDeathCause);
    }
}

public class LevelCompletionTests
{
    private static readonly string[] Terrain =
    {
        "..........",
        "##########",
        "##########",
    };

    private static readonly string[] Objects =
    {
        "P........M",
        "...E......",
        "..........",
    };

    [Fact]
    public void Not_complete_while_planned_monsters_are_still_waiting_to_enter()
    {
        var w = TestWorld.Create(Terrain, Objects);
        Assert.Empty(w.World.Monsters);
        Assert.True(w.World.Spawner.Pending > 0);

        w.Run(1f);
        Assert.False(w.World.IsComplete);
    }

    [Fact]
    public void Complete_when_every_planned_monster_was_eliminated()
    {
        var w = TestWorld.Create(Terrain, Objects);
        var monsters = new List<Monster>();
        for (int i = 0; i < w.World.Spawner.Total; i++)
        {
            var m = w.World.DebugAddMonster(new Cell(9, 0), state: MonsterState.Spawning);
            m.Timer = 999f;
            monsters.Add(m);
        }

        Assert.Equal(0, w.World.Spawner.Pending);
        w.World.DebugStartBonus();
        foreach (var m in monsters.Take(monsters.Count - 1))
        {
            m.Motion = new GridMotion(w.Player.Motion.Cell);
            m.State = MonsterState.Active;
        }

        w.Run(w.Config.SimulationStep);
        w.Run(1f);
        Assert.False(w.World.IsComplete); // ainda resta um

        var last = monsters[^1];
        last.Motion = new GridMotion(w.Player.Motion.Cell);
        last.State = MonsterState.Active;
        w.Run(w.Config.SimulationStep);
        w.Run(1f);

        Assert.True(w.World.IsComplete);
        Assert.Equal(1, w.Events.CountOf(GameEventType.LevelComplete));
    }

    [Fact]
    public void Complete_when_no_emeralds_remain()
    {
        var w = TestWorld.Create(Terrain, Objects);
        w.RunUntil(() => w.Player.Motion.Cell == new Cell(3, 0), new PlayerInput(Direction.Right, false));
        w.Run(w.DigCellTime + 0.1f, Direction.Down);

        Assert.Equal(0, w.World.EmeraldCount);
        Assert.True(w.World.IsComplete);
    }
}
