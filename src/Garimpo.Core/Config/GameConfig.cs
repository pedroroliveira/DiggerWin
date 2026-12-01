namespace Garimpo.Core.Config;

/// <summary>
/// Todos os tempos, velocidades e pontuações ajustáveis do jogo, num só lugar.
/// Velocidades em células por segundo; tempos em segundos.
/// É um <c>record</c> para que testes criem variações com <c>with { ... }</c>.
/// </summary>
public sealed record GameConfig
{
    public static GameConfig Default { get; } = new();

    // ---------------------------------------------------------------- simulação
    /// <summary>Passo fixo da simulação (60 Hz).</summary>
    public float SimulationStep { get; init; } = 1f / 60f;

    /// <summary>Maior intervalo de quadro aceito; evita "saltos" após travamentos ou retomadas.</summary>
    public float MaxFrameDelta { get; init; } = 0.1f;

    // ---------------------------------------------------------------- jogador
    public float PlayerSpeed { get; init; } = 5.0f;

    /// <summary>Multiplicador de velocidade ao abrir terra nova.</summary>
    public float PlayerDigSpeedFactor { get; init; } = 0.8f;

    /// <summary>Multiplicador de velocidade ao empurrar um saco.</summary>
    public float PushSpeedFactor { get; init; } = 0.7f;

    /// <summary>
    /// Tolerância de curva: se uma direção perpendicular for pedida até esta fração do passo,
    /// a escavadeira volta suavemente à célula de origem e faz a curva lá.
    /// </summary>
    public float TurnTolerance { get; init; } = 0.35f;

    /// <summary>Por quanto tempo uma curva pedida antes da hora fica memorizada.</summary>
    public float TurnBufferSeconds { get; init; } = 0.25f;

    // ---------------------------------------------------------------- disparo
    public float ProjectileSpeed { get; init; } = 12f;

    public float FireCooldownBase { get; init; } = 1.2f;

    public float FireCooldownPerLevel { get; init; } = 0.12f;

    public float FireCooldownMax { get; init; } = 3.0f;

    // ---------------------------------------------------------------- sacos e ouro
    public float BagWobbleSeconds { get; init; } = 0.9f;

    public float BagFallSpeed { get; init; } = 7f;

    /// <summary>Queda mínima (em células) para o saco romper. Quedas menores apenas o estabilizam.</summary>
    public int BagBreakMinFallCells { get; init; } = 2;

    public float BagSettleSeconds { get; init; } = 0.25f;

    public float GoldLifetimeSeconds { get; init; } = 9f;

    /// <summary>Nos últimos segundos o ouro pisca para avisar que vai sumir.</summary>
    public float GoldBlinkSeconds { get; init; } = 2.5f;

    // ---------------------------------------------------------------- monstros
    public float MonsterSpeedBase { get; init; } = 3.2f;

    public float MonsterSpeedPerLevel { get; init; } = 0.15f;

    public float MonsterSpeedMax { get; init; } = 4.7f;

    /// <summary>Furão anda um pouco mais devagar e ainda mais devagar escavando.</summary>
    public float FuraoSpeedFactor { get; init; } = 0.95f;

    public float FuraoDigSpeedFactor { get; init; } = 0.7f;

    /// <summary>Durante o bônus os monstros fogem mais devagar.</summary>
    public float FleeSpeedFactor { get; init; } = 0.75f;

    public float FleeAccuracy { get; init; } = 0.85f;

    public float FirstSpawnDelay { get; init; } = 1.5f;

    public float SpawnRetrySeconds { get; init; } = 0.3f;

    public float MonsterSpawnSeconds { get; init; } = 0.6f;

    public float MonsterDeathSeconds { get; init; } = 0.45f;

    public float TransformSeconds { get; init; } = 0.5f;

    /// <summary>Tempo parado sem saída até um Olhudo virar Furão.</summary>
    public float MonsterStuckSeconds { get; init; } = 1.2f;

    /// <summary>Distância (px, por eixo) entre centros para considerar contato com o jogador.</summary>
    public float ContactDistance { get; init; } = 11f;

    // ---------------------------------------------------------------- bônus
    public float BonusDurationBase { get; init; } = 10f;

    public float BonusDurationPerLevel { get; init; } = 0.4f;

    public float BonusDurationMin { get; init; } = 5f;

    public float BonusWarningSeconds { get; init; } = 2.5f;

    // ---------------------------------------------------------------- pontuação e vidas
    public int EmeraldPoints { get; init; } = 25;

    /// <summary>Bônus por uma sequência de <see cref="EmeraldStreakLength"/> esmeraldas.</summary>
    public int EmeraldStreakBonus { get; init; } = 250;

    public int EmeraldStreakLength { get; init; } = 8;

    /// <summary>
    /// Regra de continuidade da sequência: cada esmeralda precisa ser coletada até este tempo
    /// (segundos de simulação) depois da anterior. Morrer também zera a sequência.
    /// </summary>
    public float EmeraldStreakWindow { get; init; } = 1.0f;

    public int GoldPoints { get; init; } = 500;

    public int MonsterKillPoints { get; init; } = 250;

    public int CherryPoints { get; init; } = 1000;

    /// <summary>Monstros capturados por contato no bônus: 200, 400, 800, 1600...</summary>
    public int BonusEatBasePoints { get; init; } = 200;

    public int ExtraLifeEvery { get; init; } = 20000;

    /// <summary>Vidas totais no início, incluindo a ativa.</summary>
    public int StartLives { get; init; } = 3;

    public int MaxLives { get; init; } = 9;

    // ---------------------------------------------------------------- transições
    public float LevelIntroSeconds { get; init; } = 1.6f;

    public float RespawnIntroSeconds { get; init; } = 1.2f;

    public float DeathSeconds { get; init; } = 1.8f;

    public float LevelCompleteSeconds { get; init; } = 2.2f;

    // ---------------------------------------------------------------- progressão
    public int MonstersBase { get; init; } = 5;

    public int MonstersMax { get; init; } = 10;

    public int MaxActiveBase { get; init; } = 3;

    public int MaxActiveMax { get; init; } = 5;

    public float SpawnIntervalBase { get; init; } = 5f;

    public float SpawnIntervalMin { get; init; } = 2f;

    public float ChaseAccuracyBase { get; init; } = 0.6f;

    public float ChaseAccuracyMax { get; init; } = 0.92f;
}
