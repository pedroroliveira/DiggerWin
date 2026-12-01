using Garimpo.Core.Config;
using Garimpo.Core.Maps;

namespace Garimpo.Core.Simulation;

public enum SessionPhase
{
    /// <summary>Apresentação da fase (ou "PRONTO!" após uma morte); mundo congelado.</summary>
    LevelIntro,
    Playing,
    PlayerDying,
    LevelComplete,
    GameOver,
}

/// <summary>
/// Uma partida: sequência de fases, vidas e pontuação. Avança apenas por <see cref="Update"/>
/// com passo fixo; pausar = simplesmente não chamar <see cref="Update"/>.
/// </summary>
public sealed class GameSession
{
    private readonly Rng _rng;

    public GameSession(GameConfig config, MapLibrary maps, int seed, int startLevel = 1)
    {
        Config = config;
        Maps = maps;
        _rng = new Rng(seed);
        Score = new ScoreKeeper(config, Events);
        StartNewGame(startLevel);
    }

    public GameConfig Config { get; }

    public MapLibrary Maps { get; }

    public EventLog Events { get; } = new();

    public ScoreKeeper Score { get; }

    public World World { get; private set; } = null!;

    public int LevelNumber { get; private set; }

    public SessionPhase Phase { get; private set; }

    /// <summary>Tempo restante da fase de sessão atual (introdução, morte, conclusão).</summary>
    public float PhaseTimer { get; private set; }

    /// <summary>Tempo decorrido na fase de sessão atual.</summary>
    public float PhaseElapsed { get; private set; }

    /// <summary>A introdução atual é um "PRONTO!" após perder uma vida (não início de fase).</summary>
    public bool IsRespawnIntro { get; private set; }

    public bool IsGameOver => Phase == SessionPhase.GameOver;

    /// <summary>Reinicia a partida do zero: pontos, vidas, fase e mapa.</summary>
    public void StartNewGame(int startLevel = 1)
    {
        Score.Reset();
        LevelNumber = Math.Max(1, startLevel);
        LoadLevel();
    }

    public void Update(float dt, PlayerInput input)
    {
        PhaseElapsed += dt;
        switch (Phase)
        {
            case SessionPhase.LevelIntro:
                PhaseTimer -= dt;
                if (PhaseTimer <= 0f)
                {
                    EnterPhase(SessionPhase.Playing, 0f);
                }

                break;

            case SessionPhase.Playing:
                World.Update(dt, input);
                if (World.PlayerDead)
                {
                    // Única transição Playing → PlayerDying: a vida é consumida exatamente uma vez.
                    Score.LoseLife();
                    EnterPhase(SessionPhase.PlayerDying, Config.DeathSeconds);
                }
                else if (World.IsComplete)
                {
                    EnterPhase(SessionPhase.LevelComplete, Config.LevelCompleteSeconds);
                }

                break;

            case SessionPhase.PlayerDying:
                PhaseTimer -= dt;
                if (PhaseTimer <= 0f)
                {
                    if (Score.Lives > 0)
                    {
                        World.RespawnAfterDeath();
                        IsRespawnIntro = true;
                        EnterPhase(SessionPhase.LevelIntro, Config.RespawnIntroSeconds);
                        Events.Emit(GameEventType.PlayerRespawned, World.Player.Motion.Center);
                    }
                    else
                    {
                        EnterPhase(SessionPhase.GameOver, 0f);
                        Events.Emit(GameEventType.GameOver);
                    }
                }

                break;

            case SessionPhase.LevelComplete:
                PhaseTimer -= dt;
                if (PhaseTimer <= 0f)
                {
                    LevelNumber++;
                    LoadLevel();
                }

                break;

            case SessionPhase.GameOver:
                break;
        }
    }

    /// <summary>Carrega uma fase específica mantendo pontos e vidas (ferramenta de depuração).</summary>
    public void DebugLoadLevel(int levelNumber)
    {
        LevelNumber = Math.Max(1, levelNumber);
        LoadLevel();
    }

    /// <summary>Força o fim de jogo (ferramenta de depuração / teste automático).</summary>
    public void DebugForceGameOver()
    {
        Score.DebugSetLives(1);
        if (Phase != SessionPhase.Playing)
        {
            EnterPhase(SessionPhase.Playing, 0f);
        }

        World.DebugKillPlayer();
    }

    private void LoadLevel()
    {
        World = new World(Maps.ForLevel(LevelNumber), LevelNumber, Config, Score, Events, _rng);
        IsRespawnIntro = false;
        EnterPhase(SessionPhase.LevelIntro, Config.LevelIntroSeconds);
        Events.Emit(GameEventType.LevelStarted);
    }

    private void EnterPhase(SessionPhase phase, float duration)
    {
        Phase = phase;
        PhaseTimer = duration;
        PhaseElapsed = 0f;
    }
}
