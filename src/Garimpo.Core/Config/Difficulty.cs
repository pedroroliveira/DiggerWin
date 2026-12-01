namespace Garimpo.Core.Config;

/// <summary>
/// Parâmetros derivados do número da fase. Depois dos mapas iniciais os mapas se repetem
/// com estes valores crescendo, sempre presos a limites jogáveis.
/// </summary>
public readonly record struct Difficulty(
    int Level,
    float MonsterSpeed,
    int TotalMonsters,
    int MaxActive,
    float SpawnInterval,
    float ChaseAccuracy,
    float FuraoChance,
    int MaxFurao,
    float FuraoDuration,
    float BonusDuration,
    float FireCooldown,
    float GoldLifetime)
{
    public static Difficulty ForLevel(int levelNumber, GameConfig cfg)
    {
        int n = Math.Max(1, levelNumber) - 1; // 0 na primeira fase

        return new Difficulty(
            Level: n + 1,
            MonsterSpeed: MathF.Min(cfg.MonsterSpeedMax, cfg.MonsterSpeedBase + cfg.MonsterSpeedPerLevel * n),
            TotalMonsters: Math.Min(cfg.MonstersMax, cfg.MonstersBase + n / 2),
            MaxActive: Math.Min(cfg.MaxActiveMax, cfg.MaxActiveBase + n / 3),
            SpawnInterval: MathF.Max(cfg.SpawnIntervalMin, cfg.SpawnIntervalBase - 0.3f * n),
            ChaseAccuracy: MathF.Min(cfg.ChaseAccuracyMax, cfg.ChaseAccuracyBase + 0.04f * n),
            FuraoChance: MathF.Min(0.06f, 0.012f + 0.004f * n),
            MaxFurao: Math.Min(3, 1 + n / 4),
            FuraoDuration: 6f + MathF.Min(6f, 0.5f * n),
            BonusDuration: MathF.Max(cfg.BonusDurationMin, cfg.BonusDurationBase - cfg.BonusDurationPerLevel * n),
            FireCooldown: MathF.Min(cfg.FireCooldownMax, cfg.FireCooldownBase + cfg.FireCooldownPerLevel * n),
            GoldLifetime: cfg.GoldLifetimeSeconds);
    }
}
