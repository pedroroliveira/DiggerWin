namespace Garimpo.Core.Simulation;

/// <summary>Gerador xorshift32 determinístico (mesma semente ⇒ mesma partida).</summary>
public sealed class Rng
{
    private uint _state;

    public Rng(int seed)
    {
        _state = (uint)seed ^ 0x9E3779B9u;
        if (_state == 0)
        {
            _state = 0x1234567u;
        }
    }

    public uint NextUInt()
    {
        uint x = _state;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _state = x;
        return x;
    }

    /// <summary>Valor em [0, 1).</summary>
    public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

    /// <summary>Inteiro em [0, max).</summary>
    public int Next(int max) => max <= 1 ? 0 : (int)(NextUInt() % (uint)max);

    public bool Chance(float probability) => NextFloat() < probability;
}
