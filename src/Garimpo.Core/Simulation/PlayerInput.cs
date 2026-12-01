using Garimpo.Core.Grid;

namespace Garimpo.Core.Simulation;

/// <summary>Intenção do jogador num passo de simulação (independente de teclado).</summary>
public readonly record struct PlayerInput(Direction Direction, bool Fire)
{
    public static PlayerInput None => default;
}
