using Garimpo.Core.Config;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;
using Garimpo.Core.Simulation;

namespace Garimpo.Core.Tests;

public class ScoreKeeperTests
{
    private static (ScoreKeeper Score, EventLog Events) Create(GameConfig? cfg = null)
    {
        var events = new EventLog();
        return (new ScoreKeeper(cfg ?? GameConfig.Default, events), events);
    }

    [Fact]
    public void Starts_with_three_lives_including_the_active_one()
    {
        var (s, _) = Create();
        Assert.Equal(3, s.Lives);
        Assert.Equal(0, s.Score);
    }

    [Fact]
    public void Each_emerald_is_worth_25_points()
    {
        var (s, _) = Create();
        s.RegisterEmerald(0f);
        s.RegisterEmerald(5f);
        Assert.Equal(50, s.Score);
    }

    [Fact]
    public void Eight_emeralds_in_sequence_award_250_bonus_and_restart_the_count()
    {
        var (s, _) = Create();
        int bonus = 0;
        for (int i = 0; i < 8; i++)
        {
            bonus += s.RegisterEmerald(i * 0.3f);
        }

        Assert.Equal(250, bonus);
        Assert.Equal(8 * 25 + 250, s.Score);
        Assert.Equal(0, s.StreakCount);

        for (int i = 0; i < 8; i++)
        {
            bonus += s.RegisterEmerald(10f + i * 0.3f);
        }

        Assert.Equal(500, bonus);
    }

    [Fact]
    public void Streak_breaks_when_the_gap_exceeds_the_window()
    {
        var (s, _) = Create();
        for (int i = 0; i < 7; i++)
        {
            s.RegisterEmerald(i * 0.2f);
        }

        Assert.Equal(0, s.RegisterEmerald(1.2f + GameConfig.Default.EmeraldStreakWindow + 0.01f));
        Assert.Equal(1, s.StreakCount);
        Assert.Equal(8 * 25, s.Score);
    }

    [Fact]
    public void Losing_a_life_breaks_the_streak()
    {
        var (s, _) = Create();
        for (int i = 0; i < 5; i++)
        {
            s.RegisterEmerald(i * 0.1f);
        }

        s.LoseLife();
        Assert.Equal(0, s.StreakCount);
    }

    [Fact]
    public void Extra_life_every_20000_points()
    {
        var (s, events) = Create();
        s.AddPoints(19_999);
        Assert.Equal(3, s.Lives);

        s.AddPoints(1);
        Assert.Equal(4, s.Lives);
        Assert.Equal(1, events.CountOf(GameEventType.ExtraLife));

        s.AddPoints(40_000); // cruza 40.000 e 60.000 de uma vez
        Assert.Equal(6, s.Lives);
        Assert.Equal(80_000, s.NextExtraLifeAt);
    }

    [Fact]
    public void Lives_are_capped()
    {
        var (s, _) = Create();
        s.AddPoints(1_000_000);
        Assert.Equal(GameConfig.Default.MaxLives, s.Lives);
    }

    [Fact]
    public void Lose_life_consumes_exactly_one_and_never_goes_negative()
    {
        var (s, _) = Create();
        Assert.True(s.LoseLife());
        Assert.Equal(2, s.Lives);
        Assert.True(s.LoseLife());
        Assert.False(s.LoseLife());
        Assert.Equal(0, s.Lives);
        Assert.False(s.LoseLife());
        Assert.Equal(0, s.Lives);
    }
}

public class SessionLifecycleTests
{
    private static readonly string[] Terrain =
    {
        "..........",
        "##########",
        "##########",
        "##########",
    };

    private static readonly string[] Objects =
    {
        "P........M",
        "EEEEEEEE..",
        ".........E",
        "..........",
    };

    private static GameSession CreateSession(GameConfig? cfg = null)
    {
        var map = TestWorld.Map(Terrain, Objects);
        return new GameSession(cfg ?? TestWorld.QuietConfig, new MapLibrary(new[] { map }), seed: 3);
    }

    private static void Run(GameSession s, float seconds, PlayerInput input = default)
    {
        int steps = (int)MathF.Ceiling(seconds / s.Config.SimulationStep);
        for (int i = 0; i < steps; i++)
        {
            s.Update(s.Config.SimulationStep, input);
        }
    }

    private static void SkipIntro(GameSession s)
    {
        Run(s, s.Config.LevelIntroSeconds + 0.05f);
        Assert.Equal(SessionPhase.Playing, s.Phase);
    }

    [Fact]
    public void Collecting_eight_emeralds_in_a_row_awards_the_streak_bonus()
    {
        var s = CreateSession();
        SkipIntro(s);
        var digTime = 1f / (s.Config.PlayerSpeed * s.Config.PlayerDigSpeedFactor) + 0.02f;

        Run(s, digTime, new PlayerInput(Direction.Down, false));
        Run(s, digTime * 7 + 0.1f, new PlayerInput(Direction.Right, false));

        Assert.Equal(8 * 25 + 250, s.Score.Score);
        Assert.Equal(1, s.Events.CountOf(GameEventType.EmeraldStreak));
    }

    [Fact]
    public void Simultaneous_contacts_consume_a_single_life()
    {
        var s = CreateSession();
        SkipIntro(s);
        var start = s.World.Player.Motion.Cell;
        s.World.DebugAddMonster(start);
        s.World.DebugAddMonster(start.Step(Direction.Right));

        Run(s, s.Config.SimulationStep * 2);
        Assert.Equal(SessionPhase.PlayerDying, s.Phase);
        Assert.Equal(2, s.Score.Lives);
        Assert.Equal(1, s.Events.CountOf(GameEventType.PlayerDied));

        // Continuar simulando durante a animação de morte não consome mais vidas.
        Run(s, s.Config.DeathSeconds * 0.9f);
        Assert.Equal(2, s.Score.Lives);
    }

    [Fact]
    public void Respawn_keeps_score_and_dug_terrain_and_requeues_monsters()
    {
        var s = CreateSession();
        SkipIntro(s);
        var digTime = 1f / (s.Config.PlayerSpeed * s.Config.PlayerDigSpeedFactor) + 0.02f;
        Run(s, digTime, new PlayerInput(Direction.Down, false));
        int score = s.Score.Score;
        int emeralds = s.World.EmeraldCount;
        Assert.True(score > 0);

        var killer = s.World.DebugAddMonster(s.World.Player.Motion.Cell);
        int spawnedBefore = s.World.Spawner.Spawned;
        Run(s, s.Config.SimulationStep * 2);
        Assert.Equal(SessionPhase.PlayerDying, s.Phase);

        Run(s, s.Config.DeathSeconds + 0.05f);
        Assert.Equal(SessionPhase.LevelIntro, s.Phase);
        Assert.True(s.IsRespawnIntro);
        Assert.Equal(score, s.Score.Score);
        Assert.Equal(emeralds, s.World.EmeraldCount);
        Assert.True(s.World.Terrain.IsOpen(new Cell(0, 1)));
        Assert.Empty(s.World.Monsters);
        Assert.Equal(spawnedBefore - 1, s.World.Spawner.Spawned);
        Assert.True(s.World.Player.Alive);
        Assert.Equal(s.World.Map.PlayerStart, s.World.Player.Motion.Cell);
        Assert.Equal(MonsterState.Active, killer.State); // o monstro não foi "morto": voltou para a fila
    }

    [Fact]
    public void Three_deaths_end_the_game()
    {
        var s = CreateSession();
        for (int death = 1; death <= 3; death++)
        {
            Run(s, s.Config.RespawnIntroSeconds + s.Config.LevelIntroSeconds);
            Assert.Equal(SessionPhase.Playing, s.Phase);
            s.World.DebugAddMonster(s.World.Player.Motion.Cell);
            Run(s, s.Config.SimulationStep * 2);
            Assert.Equal(3 - death, s.Score.Lives);
            Run(s, s.Config.DeathSeconds + 0.05f);
        }

        Assert.Equal(SessionPhase.GameOver, s.Phase);
        Assert.Equal(1, s.Events.CountOf(GameEventType.GameOver));
        Assert.Equal(3, s.Events.CountOf(GameEventType.PlayerDied));
    }

    [Fact]
    public void Restarting_resets_score_lives_level_and_map()
    {
        var s = CreateSession();
        SkipIntro(s);
        var digTime = 1f / (s.Config.PlayerSpeed * s.Config.PlayerDigSpeedFactor) + 0.02f;
        Run(s, digTime * 3, new PlayerInput(Direction.Down, false));
        s.DebugForceGameOver();
        Run(s, s.Config.DeathSeconds + 0.1f);
        Assert.Equal(SessionPhase.GameOver, s.Phase);

        s.StartNewGame();

        Assert.Equal(0, s.Score.Score);
        Assert.Equal(s.Config.StartLives, s.Score.Lives);
        Assert.Equal(1, s.LevelNumber);
        Assert.Equal(SessionPhase.LevelIntro, s.Phase);
        Assert.False(s.World.Terrain.IsOpen(new Cell(0, 1)));
        Assert.Equal(s.World.Map.Emeralds.Count, s.World.EmeraldCount);
        Assert.Equal(s.World.Map.PlayerStart, s.World.Player.Motion.Cell);
    }

    [Fact]
    public void Completing_a_level_advances_to_the_next_one()
    {
        var s = CreateSession();
        SkipIntro(s);
        foreach (var e in s.World.Map.Emeralds)
        {
            s.World.DebugSetEmerald(e, false);
        }

        Run(s, s.Config.SimulationStep);
        Assert.Equal(SessionPhase.LevelComplete, s.Phase);
        Run(s, s.Config.LevelCompleteSeconds + 0.05f);
        Assert.Equal(2, s.LevelNumber);
        Assert.Equal(SessionPhase.LevelIntro, s.Phase);
    }
}
