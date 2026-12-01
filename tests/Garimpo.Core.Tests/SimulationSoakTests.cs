using Garimpo.Core.Config;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;
using Garimpo.Core.Simulation;

namespace Garimpo.Core.Tests;

/// <summary>
/// Partidas longas com entradas aleatórias em todos os mapas, verificando invariantes a cada passo.
/// Pega regressões que testes pontuais não alcançam (sobreposição de monstros, vidas, pontuação...).
/// </summary>
public class SimulationSoakTests
{
    private static string MapsDir => Path.Combine(AppContext.BaseDirectory, "Maps");

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(1, 6).Select(i => new object[] { i * 7919 });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Random_play_keeps_invariants(int seed)
    {
        var maps = MapLibrary.LoadFromDirectory(MapsDir);
        var cfg = GameConfig.Default;
        var session = new GameSession(cfg, maps, seed, startLevel: 1 + seed % maps.Count);
        var rng = new Random(seed);
        var dir = Direction.None;
        int lastScore = 0;
        int levelsSeen = 1;
        int lastLevel = session.LevelNumber;

        for (int step = 0; step < 60 * 240; step++)
        {
            if (step % 20 == 0)
            {
                dir = (Direction)rng.Next(0, 5);
            }

            session.Update(cfg.SimulationStep, new PlayerInput(dir, rng.Next(4) == 0));
            session.Events.Clear();

            if (session.IsGameOver)
            {
                session.StartNewGame(1 + rng.Next(maps.Count));
                lastScore = 0;
                lastLevel = session.LevelNumber;
                continue;
            }

            if (session.LevelNumber != lastLevel)
            {
                levelsSeen++;
                lastLevel = session.LevelNumber;
            }

            var w = session.World;
            Assert.InRange(session.Score.Lives, 0, cfg.MaxLives);
            Assert.True(session.Score.Score >= lastScore, "a pontuação nunca diminui");
            lastScore = session.Score.Score;

            AssertMonstersDoNotOverlap(w);
            AssertEntitiesInBounds(w);
            Assert.InRange(w.Spawner.Spawned, 0, w.Spawner.Total);
            Assert.InRange(w.EmeraldCount, 0, w.Map.Emeralds.Count);

            if (w.Player.Alive && !w.Player.IsMoving)
            {
                Assert.True(w.Terrain.IsOpen(w.Player.Motion.Cell), $"jogador parado em terra em {w.Player.Motion.Cell}");
            }

            foreach (var m in w.Monsters)
            {
                if (m.State != MonsterState.Dying && !m.Motion.IsMoving)
                {
                    Assert.True(w.Terrain.IsOpen(m.Motion.Cell), $"monstro parado em terra em {m.Motion.Cell}");
                }
            }
        }

        Assert.True(levelsSeen >= 1);
    }

    [Fact]
    public void Same_seed_and_inputs_produce_the_same_game()
    {
        static (int Score, int Lives, int Level, string Positions) Play(int seed)
        {
            var maps = MapLibrary.LoadFromDirectory(MapsDir);
            var cfg = GameConfig.Default;
            var s = new GameSession(cfg, maps, seed);
            var rng = new Random(1234);
            var d = Direction.None;
            for (int i = 0; i < 60 * 60; i++)
            {
                if (i % 15 == 0)
                {
                    d = (Direction)rng.Next(0, 5);
                }

                s.Update(cfg.SimulationStep, new PlayerInput(d, i % 30 == 0));
                if (s.IsGameOver)
                {
                    break;
                }
            }

            string pos = string.Join(";", s.World.Monsters.Select(m => $"{m.Id}:{m.Motion.Cell}:{m.Kind}")) + "|" + s.World.Player.Motion.Cell;
            return (s.Score.Score, s.Score.Lives, s.LevelNumber, pos);
        }

        Assert.Equal(Play(42), Play(42));
    }

    private static void AssertMonstersDoNotOverlap(World w)
    {
        var active = w.Monsters.Where(m => m.State != MonsterState.Dying).ToList();
        for (int i = 0; i < active.Count; i++)
        {
            for (int j = i + 1; j < active.Count; j++)
            {
                var a = active[i].Motion;
                var b = active[j].Motion;
                bool overlap = a.Occupies(b.Cell) || (b.IsMoving && a.Occupies(b.Target));
                Assert.False(overlap, $"monstros {active[i].Id} e {active[j].Id} ocupam a mesma célula");
            }
        }
    }

    private static void AssertEntitiesInBounds(World w)
    {
        Assert.True(w.Terrain.InBounds(w.Player.Motion.Cell));
        Assert.True(w.Terrain.InBounds(w.Player.Motion.Target));
        foreach (var m in w.Monsters)
        {
            Assert.True(w.Terrain.InBounds(m.Motion.Cell));
            Assert.True(w.Terrain.InBounds(m.Motion.Target));
        }

        foreach (var b in w.Bags)
        {
            Assert.True(w.Terrain.InBounds(b.Motion.Cell));
            Assert.True(w.Terrain.InBounds(b.Motion.Target));
        }
    }
}
