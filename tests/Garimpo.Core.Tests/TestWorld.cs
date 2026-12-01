using Garimpo.Core.Config;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;
using Garimpo.Core.Simulation;

namespace Garimpo.Core.Tests;

/// <summary>Monta fases pequenas a partir de desenhos em texto e avança a simulação.</summary>
internal sealed class TestWorld
{
    /// <summary>Configuração de teste: monstros só entram quando o teste quiser.</summary>
    public static readonly GameConfig QuietConfig = GameConfig.Default with { FirstSpawnDelay = 9999f };

    private TestWorld(World world, ScoreKeeper score, EventLog events)
    {
        World = world;
        Score = score;
        Events = events;
    }

    public World World { get; }

    public ScoreKeeper Score { get; }

    public EventLog Events { get; }

    public GameConfig Config => World.Config;

    public Player Player => World.Player;

    public static MapDefinition Map(string[] terrain, string[] objects)
    {
        string text = "nome: teste\n[terreno]\n" + string.Join("\n", terrain) + "\n[objetos]\n" + string.Join("\n", objects);
        return MapParser.Parse(text, "teste", terrain[0].Length, terrain.Length);
    }

    public static TestWorld Create(string[] terrain, string[] objects, GameConfig? config = null, int level = 1, int seed = 7)
    {
        var cfg = config ?? QuietConfig;
        var events = new EventLog();
        var score = new ScoreKeeper(cfg, events);
        var world = new World(Map(terrain, objects), level, cfg, score, events, new Rng(seed));
        return new TestWorld(world, score, events);
    }

    /// <summary>Executa passos fixos por <paramref name="seconds"/> segundos.</summary>
    public void Run(float seconds, PlayerInput input = default)
    {
        int steps = (int)MathF.Ceiling(seconds / Config.SimulationStep - 1e-4f);
        for (int i = 0; i < steps; i++)
        {
            World.Update(Config.SimulationStep, input);
        }
    }

    public void Run(float seconds, Direction direction, bool fire = false) => Run(seconds, new PlayerInput(direction, fire));

    /// <summary>Avança até a condição ser verdadeira (ou falha após o limite).</summary>
    public void RunUntil(Func<bool> condition, PlayerInput input = default, float maxSeconds = 10f)
    {
        float t = 0f;
        while (!condition())
        {
            Assert.True(t < maxSeconds, $"Condição não atingida em {maxSeconds}s.");
            World.Update(Config.SimulationStep, input);
            t += Config.SimulationStep;
        }
    }

    /// <summary>Tempo para percorrer uma célula de túnel com folga.</summary>
    public float CellTime => 1f / Config.PlayerSpeed + 0.02f;

    public float DigCellTime => 1f / (Config.PlayerSpeed * Config.PlayerDigSpeedFactor) + 0.02f;
}
