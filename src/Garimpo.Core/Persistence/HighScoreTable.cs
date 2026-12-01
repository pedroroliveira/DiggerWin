namespace Garimpo.Core.Persistence;

public sealed class HighScoreEntry
{
    public string Initials { get; set; } = "AAA";

    public int Score { get; set; }

    public int Level { get; set; } = 1;

    public DateTime Date { get; set; }
}

/// <summary>Ranking local com dez posições e iniciais de três letras.</summary>
public sealed class HighScoreTable
{
    public const int Capacity = 10;
    public const int InitialsLength = 3;

    public List<HighScoreEntry> Entries { get; set; } = new();

    public int TopScore => Entries.Count > 0 ? Entries[0].Score : 0;

    public static HighScoreTable CreateDefault()
    {
        string[] names = { "OLH", "FUR", "ESM", "OUR", "CAV", "TUN", "MIN", "PAS", "PIC", "BRO" };
        var table = new HighScoreTable();
        for (int i = 0; i < Capacity; i++)
        {
            table.Entries.Add(new HighScoreEntry
            {
                Initials = names[i],
                Score = (Capacity - i) * 1000,
                Level = Math.Max(1, (Capacity - i) / 3),
                Date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            });
        }

        return table;
    }

    public bool Qualifies(int score) =>
        score > 0 && (Entries.Count < Capacity || score > Entries[^1].Score);

    /// <summary>Insere mantendo a ordem (empates: o mais antigo fica acima). Retorna a posição (0..9) ou -1.</summary>
    public int Insert(string initials, int score, int level, DateTime date)
    {
        if (!Qualifies(score))
        {
            return -1;
        }

        var entry = new HighScoreEntry
        {
            Initials = NormalizeInitials(initials),
            Score = score,
            Level = Math.Max(1, level),
            Date = date,
        };

        int index = Entries.FindIndex(e => score > e.Score);
        if (index < 0)
        {
            index = Entries.Count;
        }

        Entries.Insert(index, entry);
        if (Entries.Count > Capacity)
        {
            Entries.RemoveRange(Capacity, Entries.Count - Capacity);
        }

        return index < Capacity ? index : -1;
    }

    /// <summary>Remove entradas inválidas, normaliza iniciais, ordena e limita a dez posições.</summary>
    public HighScoreTable Sanitize()
    {
        Entries ??= new List<HighScoreEntry>();
        Entries.RemoveAll(e => e is null || e.Score < 0);
        foreach (var e in Entries)
        {
            e.Initials = NormalizeInitials(e.Initials);
            e.Level = Math.Max(1, e.Level);
        }

        // Ordenação estável: preserva a ordem relativa dos empates.
        var sorted = Entries.Select((e, i) => (e, i))
            .OrderByDescending(t => t.e.Score)
            .ThenBy(t => t.i)
            .Select(t => t.e)
            .Take(Capacity)
            .ToList();
        Entries = sorted;
        return this;
    }

    public static string NormalizeInitials(string? initials)
    {
        Span<char> buf = stackalloc char[InitialsLength];
        int n = 0;
        foreach (char raw in initials ?? string.Empty)
        {
            char c = char.ToUpperInvariant(raw);
            if (c is >= 'A' and <= 'Z' && n < InitialsLength)
            {
                buf[n++] = c;
            }
        }

        while (n < InitialsLength)
        {
            buf[n++] = 'A';
        }

        return new string(buf);
    }
}
