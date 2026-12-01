using Garimpo.Core.Config;
using Garimpo.Core.Grid;

namespace Garimpo.Core.Simulation;

/// <summary>Pontuação, vidas, vidas extras e a sequência de esmeraldas.</summary>
public sealed class ScoreKeeper
{
    private readonly GameConfig _cfg;
    private readonly EventLog _events;
    private float _lastEmeraldTime = float.NegativeInfinity;

    public ScoreKeeper(GameConfig config, EventLog events)
    {
        _cfg = config;
        _events = events;
        Reset();
    }

    public int Score { get; private set; }

    /// <summary>Vidas restantes, incluindo a ativa.</summary>
    public int Lives { get; private set; }

    public int NextExtraLifeAt { get; private set; }

    public int StreakCount { get; private set; }

    public void Reset()
    {
        Score = 0;
        Lives = _cfg.StartLives;
        NextExtraLifeAt = _cfg.ExtraLifeEvery;
        StreakCount = 0;
        _lastEmeraldTime = float.NegativeInfinity;
    }

    public void AddPoints(int points, Vec2 where = default)
    {
        if (points <= 0)
        {
            return;
        }

        Score += points;
        while (Score >= NextExtraLifeAt)
        {
            NextExtraLifeAt += _cfg.ExtraLifeEvery;
            if (Lives < _cfg.MaxLives)
            {
                Lives++;
                _events.Emit(GameEventType.ExtraLife, where);
            }
        }
    }

    /// <summary>
    /// Registra uma esmeralda coletada no instante <paramref name="now"/> (tempo de simulação).
    /// A sequência continua se a anterior foi coletada há no máximo
    /// <see cref="GameConfig.EmeraldStreakWindow"/> segundos. Ao completar
    /// <see cref="GameConfig.EmeraldStreakLength"/> esmeraldas concede o bônus e recomeça a contagem.
    /// Retorna o bônus concedido (0 se nenhum).
    /// </summary>
    public int RegisterEmerald(float now, Vec2 where = default)
    {
        if (now - _lastEmeraldTime > _cfg.EmeraldStreakWindow)
        {
            StreakCount = 0;
        }

        _lastEmeraldTime = now;
        StreakCount++;
        AddPoints(_cfg.EmeraldPoints, where);

        if (StreakCount >= _cfg.EmeraldStreakLength)
        {
            StreakCount = 0;
            AddPoints(_cfg.EmeraldStreakBonus, where);
            return _cfg.EmeraldStreakBonus;
        }

        return 0;
    }

    public void BreakStreak()
    {
        StreakCount = 0;
        _lastEmeraldTime = float.NegativeInfinity;
    }

    /// <summary>Consome exatamente uma vida. Retorna verdadeiro se ainda restam vidas.</summary>
    public bool LoseLife()
    {
        if (Lives > 0)
        {
            Lives--;
        }

        BreakStreak();
        return Lives > 0;
    }

    /// <summary>Somente para ferramentas de depuração/testes.</summary>
    internal void DebugSetLives(int lives) => Lives = Math.Clamp(lives, 0, _cfg.MaxLives);
}
