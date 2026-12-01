using Garimpo.Core.Grid;

namespace Garimpo.Core.Simulation;

/// <summary>
/// Acontecimentos da simulação. A apresentação (áudio, partículas, textos) apenas os consome;
/// a lógica nunca depende de quem os escuta.
/// </summary>
public enum GameEventType
{
    LevelStarted,
    PlayerRespawned,
    Dig,
    EmeraldCollected,
    EmeraldStreak,
    EmeraldDestroyed,
    GoldCollected,
    GoldEatenByMonster,
    GoldVanished,
    BagPushed,
    BagWobble,
    BagFall,
    BagLand,
    BagBreak,
    Shot,
    ShotImpact,
    MonsterSpawned,
    MonsterShot,
    MonsterCrushed,
    MonsterEaten,
    MonsterTransformed,
    PlayerDied,
    CherryAppeared,
    CherryCollected,
    BonusStarted,
    BonusWarning,
    BonusEnded,
    ExtraLife,
    LevelComplete,
    GameOver,
}

public readonly record struct GameEvent(GameEventType Type, Vec2 Position, int Points);

/// <summary>Fila de eventos reutilizada (sem alocações por quadro).</summary>
public sealed class EventLog
{
    private readonly List<GameEvent> _items = new(64);

    public IReadOnlyList<GameEvent> Items => _items;

    public int Count => _items.Count;

    public void Emit(GameEventType type, Vec2 position = default, int points = 0) =>
        _items.Add(new GameEvent(type, position, points));

    public void Clear() => _items.Clear();

    public int CountOf(GameEventType type)
    {
        int n = 0;
        foreach (var e in _items)
        {
            if (e.Type == type)
            {
                n++;
            }
        }

        return n;
    }
}
