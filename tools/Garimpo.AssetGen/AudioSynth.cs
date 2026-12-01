namespace Garimpo.AssetGen;

public enum Wave
{
    Square,
    Triangle,
    Saw,
    Sine,
}

/// <summary>Buffer mono 22.050 Hz com osciladores simples de estética 8 bits.</summary>
public sealed class SoundBuffer
{
    public const int Rate = 22050;

    public SoundBuffer(double seconds, bool loop = false)
    {
        Data = new float[(int)Math.Round(seconds * Rate)];
        Loop = loop;
    }

    public float[] Data { get; }

    /// <summary>Em trilhas em laço, o que passa do fim volta ao começo (emenda sem estalo).</summary>
    public bool Loop { get; }

    private void Add(long index, float v)
    {
        if (Loop)
        {
            index %= Data.Length;
        }
        else if (index >= Data.Length)
        {
            return;
        }

        if (index >= 0)
        {
            Data[index] += v;
        }
    }

    private static double Envelope(int i, int n, double attack, double release)
    {
        double t = i / (double)Rate;
        double total = n / (double)Rate;
        double a = attack > 0 ? Math.Min(1, t / attack) : 1;
        double r = release > 0 ? Math.Min(1, (total - t) / release) : 1;
        return Math.Max(0, Math.Min(a, r));
    }

    public SoundBuffer Tone(double start, double dur, double f0, double f1, Wave wave, double vol,
        double attack = 0.004, double release = 0.03, double duty = 0.5, double vibHz = 0, double vibDepth = 0, bool linear = false)
    {
        long s0 = (long)Math.Round(start * Rate);
        int n = (int)Math.Round(dur * Rate);
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double u = i / (double)n;
            double f = linear ? f0 + (f1 - f0) * u : f0 * Math.Pow(f1 / f0, u);
            if (vibHz > 0)
            {
                f *= 1 + vibDepth * Math.Sin(2 * Math.PI * vibHz * i / Rate);
            }

            phase += f / Rate;
            phase -= Math.Floor(phase);
            double v = wave switch
            {
                Wave.Square => phase < duty ? 1 : -1,
                Wave.Triangle => 4 * Math.Abs(phase - 0.5) - 1,
                Wave.Saw => 2 * phase - 1,
                _ => Math.Sin(2 * Math.PI * phase),
            };
            Add(s0 + i, (float)(v * vol * Envelope(i, n, attack, release)));
        }

        return this;
    }

    /// <summary>Ruído de registrador de deslocamento com "amostra e segura" (timbre de chip).</summary>
    public SoundBuffer Noise(double start, double dur, double vol, double hold0 = 8000, double hold1 = 8000,
        double attack = 0.002, double release = 0.05, int seed = 1)
    {
        long s0 = (long)Math.Round(start * Rate);
        int n = (int)Math.Round(dur * Rate);
        uint lfsr = (uint)(0x4A5Bu + seed * 97);
        double acc = 0;
        double v = 0;
        for (int i = 0; i < n; i++)
        {
            double u = i / (double)n;
            double hold = hold0 * Math.Pow(hold1 / hold0, u);
            acc += hold / Rate;
            while (acc >= 1)
            {
                acc -= 1;
                uint bit = ((lfsr >> 0) ^ (lfsr >> 1)) & 1;
                lfsr = (lfsr >> 1) | (bit << 14);
                v = (lfsr & 1) != 0 ? 1 : -1;
            }

            Add(s0 + i, (float)(v * vol * Envelope(i, n, attack, release)));
        }

        return this;
    }

    /// <param name="peak">Pico desejado após normalização (0..1), para equilibrar efeitos e música.</param>
    public byte[] ToWav(float peak)
    {
        // Passa-baixa suave de um polo para arredondar os agudos do quadrado.
        var filtered = new float[Data.Length];
        float prev = Loop && Data.Length > 0 ? Data[^1] : 0f;
        float max = 1e-6f;
        for (int i = 0; i < Data.Length; i++)
        {
            prev += 0.55f * (Data[i] - prev);
            filtered[i] = prev;
            max = Math.Max(max, Math.Abs(prev));
        }

        float gain = peak / max;
        var outp = new short[Data.Length];
        for (int i = 0; i < Data.Length; i++)
        {
            outp[i] = (short)Math.Round(Math.Clamp(filtered[i] * gain, -1f, 1f) * 32000);
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int dataBytes = outp.Length * 2;
        w.Write("RIFF"u8.ToArray());
        w.Write(36 + dataBytes);
        w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray());
        w.Write(16);
        w.Write((short)1);      // PCM
        w.Write((short)1);      // mono
        w.Write(Rate);
        w.Write(Rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8.ToArray());
        w.Write(dataBytes);
        foreach (short s in outp)
        {
            w.Write(s);
        }

        w.Flush();
        return ms.ToArray();
    }
}

/// <summary>Notação simples para melodias: "A4:2 C5 - E5" (duração em colcheias; '-' pausa; '|' ignorado).</summary>
public static class Notes
{
    private static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    public static double Freq(string note)
    {
        int octave = note[^1] - '0';
        string name = note[..^1];
        int semi = Array.IndexOf(Names, name);
        if (semi < 0)
        {
            throw new ArgumentException($"Nota inválida: {note}");
        }

        int midi = 12 * (octave + 1) + semi;
        return 440.0 * Math.Pow(2, (midi - 69) / 12.0);
    }

    public static IEnumerable<(double StartEighth, double LenEighths, string? Note)> Parse(string seq)
    {
        double t = 0;
        foreach (string tok in seq.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (tok == "|")
            {
                continue;
            }

            string[] parts = tok.Split(':');
            double len = parts.Length > 1 ? double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 1;
            yield return (t, len, parts[0] == "-" ? null : parts[0]);
            t += len;
        }
    }

    public static void Play(SoundBuffer buf, string seq, double eighth, Wave wave, double vol, double duty = 0.5,
        double gate = 0.85, double startEighth = 0, double vibHz = 0, double vibDepth = 0, int octaveShift = 0)
    {
        foreach (var (start, len, note) in Parse(seq))
        {
            if (note is null)
            {
                continue;
            }

            double f = Freq(note) * Math.Pow(2, octaveShift);
            buf.Tone((startEighth + start) * eighth, len * eighth * gate, f, f, wave, vol,
                attack: 0.004, release: Math.Min(0.06, len * eighth * 0.4), duty: duty, vibHz: vibHz, vibDepth: vibDepth);
        }
    }
}

/// <summary>Todos os sons do jogo: efeitos e duas trilhas originais.</summary>
public static class SoundDesigns
{
    public static IEnumerable<(string Name, SoundBuffer Buffer)> All()
    {
        yield return ("dig", new SoundBuffer(0.07)
            .Noise(0, 0.06, 0.22, 3000, 1200, release: 0.04)
            .Tone(0, 0.04, 190, 140, Wave.Square, 0.08));

        yield return ("emerald", new SoundBuffer(0.16)
            .Tone(0, 0.05, 1318.5, 1318.5, Wave.Square, 0.2, duty: 0.5)
            .Tone(0.05, 0.1, 1975.5, 1975.5, Wave.Square, 0.18, duty: 0.5, release: 0.07));

        var streak = new SoundBuffer(0.4);
        string[] up = { "C6", "E6", "G6", "C7", "E7" };
        for (int i = 0; i < up.Length; i++)
        {
            streak.Tone(i * 0.055, 0.07, Notes.Freq(up[i]), Notes.Freq(up[i]), Wave.Square, 0.17, duty: 0.25);
        }

        streak.Tone(0.27, 0.12, Notes.Freq("C7"), Notes.Freq("C7"), Wave.Triangle, 0.2, release: 0.1);
        yield return ("streak", streak);

        yield return ("gold", new SoundBuffer(0.4)
            .Tone(0, 0.07, Notes.Freq("B5"), Notes.Freq("B5"), Wave.Square, 0.18)
            .Tone(0.07, 0.3, Notes.Freq("E6"), Notes.Freq("E6"), Wave.Square, 0.18, release: 0.25)
            .Tone(0.07, 0.3, Notes.Freq("G#6"), Notes.Freq("G#6"), Wave.Triangle, 0.12, release: 0.25));

        yield return ("bag_wobble", new SoundBuffer(0.35)
            .Tone(0, 0.35, 210, 230, Wave.Square, 0.1, duty: 0.3, vibHz: 18, vibDepth: 0.12, release: 0.08));

        yield return ("bag_fall", new SoundBuffer(0.55)
            .Tone(0, 0.55, 900, 200, Wave.Square, 0.1, duty: 0.25, linear: true, release: 0.08));

        yield return ("bag_land", new SoundBuffer(0.16)
            .Noise(0, 0.12, 0.3, 900, 300, release: 0.08)
            .Tone(0, 0.14, 120, 55, Wave.Sine, 0.45, release: 0.1));

        yield return ("bag_break", new SoundBuffer(0.45)
            .Noise(0, 0.4, 0.32, 5000, 500, release: 0.3)
            .Tone(0, 0.25, 330, 110, Wave.Square, 0.1, release: 0.15)
            .Tone(0.12, 0.25, Notes.Freq("E6"), Notes.Freq("E6"), Wave.Triangle, 0.08, release: 0.2));

        yield return ("shot", new SoundBuffer(0.2)
            .Tone(0, 0.18, 1500, 280, Wave.Square, 0.15, duty: 0.5, release: 0.08)
            .Noise(0, 0.05, 0.1, 9000, 4000));

        yield return ("shot_hit", new SoundBuffer(0.15)
            .Noise(0, 0.13, 0.28, 6000, 700, release: 0.1));

        yield return ("monster_spawn", new SoundBuffer(0.35)
            .Tone(0, 0.32, 180, 620, Wave.Triangle, 0.22, vibHz: 22, vibDepth: 0.06)
            .Tone(0, 0.32, 360, 1240, Wave.Square, 0.05, duty: 0.25));

        yield return ("monster_die", new SoundBuffer(0.4)
            .Tone(0, 0.34, 820, 110, Wave.Square, 0.15, vibHz: 30, vibDepth: 0.1, release: 0.12)
            .Noise(0, 0.12, 0.12, 4000, 1500));

        var eat = new SoundBuffer(0.25);
        string[] eatNotes = { "G5", "C6", "E6", "G6" };
        for (int i = 0; i < eatNotes.Length; i++)
        {
            eat.Tone(i * 0.045, 0.06, Notes.Freq(eatNotes[i]), Notes.Freq(eatNotes[i]), Wave.Square, 0.18, duty: 0.25);
        }

        yield return ("monster_eat", eat);

        yield return ("monster_morph", new SoundBuffer(0.4)
            .Tone(0, 0.18, 150, 320, Wave.Saw, 0.12)
            .Tone(0.18, 0.18, 320, 140, Wave.Saw, 0.12, release: 0.08));

        var die = new SoundBuffer(1.35);
        string[] dieNotes = { "E5", "D#5", "D5", "C#5", "C5", "B4", "A#4", "A4" };
        for (int i = 0; i < dieNotes.Length; i++)
        {
            double f = Notes.Freq(dieNotes[i]);
            die.Tone(i * 0.1, 0.11, f, f * 0.97, Wave.Square, 0.17, duty: 0.5, vibHz: 12, vibDepth: 0.02);
        }

        die.Tone(0.8, 0.5, Notes.Freq("A3"), Notes.Freq("A2"), Wave.Triangle, 0.3, release: 0.3);
        die.Noise(0.8, 0.4, 0.12, 1500, 200, release: 0.3);
        yield return ("player_die", die);

        var cherry = new SoundBuffer(0.75);
        string[] fan = { "C5", "E5", "G5", "C6" };
        for (int i = 0; i < fan.Length; i++)
        {
            cherry.Tone(i * 0.07, 0.08, Notes.Freq(fan[i]), Notes.Freq(fan[i]), Wave.Square, 0.17, duty: 0.25);
        }

        cherry.Tone(0.3, 0.12, Notes.Freq("G5"), Notes.Freq("G5"), Wave.Square, 0.17, duty: 0.25);
        cherry.Tone(0.42, 0.3, Notes.Freq("C6"), Notes.Freq("C6"), Wave.Square, 0.17, duty: 0.25, vibHz: 7, vibDepth: 0.01, release: 0.15);
        cherry.Tone(0.42, 0.3, Notes.Freq("C4"), Notes.Freq("C4"), Wave.Triangle, 0.3, release: 0.15);
        yield return ("cherry", cherry);

        yield return ("bonus_warn", new SoundBuffer(0.26)
            .Tone(0, 0.08, 880, 880, Wave.Square, 0.16)
            .Tone(0.14, 0.08, 880, 880, Wave.Square, 0.16));

        yield return ("bonus_end", new SoundBuffer(0.25)
            .Tone(0, 0.1, Notes.Freq("C6"), Notes.Freq("C6"), Wave.Square, 0.14, duty: 0.25)
            .Tone(0.1, 0.14, Notes.Freq("G5"), Notes.Freq("G5"), Wave.Square, 0.14, duty: 0.25, release: 0.1));

        var life = new SoundBuffer(0.75);
        string[] lifeNotes = { "G5", "B5", "D6", "G6" };
        for (int i = 0; i < lifeNotes.Length; i++)
        {
            life.Tone(i * 0.08, 0.09, Notes.Freq(lifeNotes[i]), Notes.Freq(lifeNotes[i]), Wave.Square, 0.17, duty: 0.25);
        }

        life.Tone(0.32, 0.4, Notes.Freq("G6"), Notes.Freq("G6"), Wave.Square, 0.15, duty: 0.25, vibHz: 9, vibDepth: 0.015, release: 0.2);
        life.Tone(0.32, 0.4, Notes.Freq("G4"), Notes.Freq("G4"), Wave.Triangle, 0.25, release: 0.2);
        yield return ("extra_life", life);

        var start = new SoundBuffer(0.5);
        string[] st = { "A4", "C5", "E5", "A5" };
        for (int i = 0; i < st.Length; i++)
        {
            start.Tone(i * 0.09, 0.1, Notes.Freq(st[i]), Notes.Freq(st[i]), Wave.Square, 0.16, duty: 0.25);
        }

        yield return ("level_start", start);

        var done = new SoundBuffer(1.6);
        Notes.Play(done, "C5 E5 G5 C6:2 - G5 C6 E6:4", 0.11, Wave.Square, 0.16, duty: 0.25);
        Notes.Play(done, "C3:4 G3:4 C4:4", 0.11, Wave.Triangle, 0.3);
        yield return ("level_complete", done);

        var over = new SoundBuffer(1.6);
        Notes.Play(over, "A4:2 G4:2 F4:2 E4:6", 0.13, Wave.Square, 0.15, duty: 0.5, vibHz: 6, vibDepth: 0.01);
        Notes.Play(over, "A2:6 E2:6", 0.13, Wave.Triangle, 0.3);
        yield return ("game_over", over);

        yield return ("menu_move", new SoundBuffer(0.04).Tone(0, 0.035, 660, 660, Wave.Square, 0.1, release: 0.015));
        yield return ("menu_select", new SoundBuffer(0.12).Tone(0, 0.1, 880, 1320, Wave.Square, 0.13, release: 0.03));
        yield return ("pause", new SoundBuffer(0.18)
            .Tone(0, 0.08, 523, 523, Wave.Square, 0.12)
            .Tone(0.08, 0.09, 392, 392, Wave.Square, 0.12));

        yield return ("music_main", MainTheme());
        yield return ("music_bonus", BonusTheme());
    }

    /// <summary>Tema principal original em lá menor, 132 BPM, oito compassos em laço.</summary>
    private static SoundBuffer MainTheme()
    {
        const double bpm = 132;
        double eighth = 60.0 / bpm / 2;
        const int bars = 8;
        var buf = new SoundBuffer(bars * 8 * eighth, loop: true);

        string lead =
            "A4:2 C5:2 E5 D5 C5 A4 | G4:2 B4:2 D5 C5 B4 G4 | F4:2 A4:2 C5 B4 A4 F4 | E4 G#4 B4 E5 D5 C5 B4 G#4 | " +
            "A4 C5 E5 A5 G5 E5 C5 E5 | F5 E5 D5 C5 B4 C5 D5 B4 | C5 D5 E5 C5 A4 B4 C5 A4 | E5:2 E5 - G#4:2 A4:2";
        Notes.Play(buf, lead, eighth, Wave.Square, 0.13, duty: 0.25, gate: 0.8, vibHz: 5.5, vibDepth: 0.004);

        // Eco suave uma oitava abaixo, atrasado uma colcheia (dá corpo sem copiar nada).
        Notes.Play(buf, lead, eighth, Wave.Triangle, 0.06, gate: 0.6, startEighth: 1, octaveShift: -1);

        string bass =
            "A2:2 A3:2 A2:2 A3:2 | G2:2 G3:2 G2:2 G3:2 | F2:2 F3:2 F2:2 F3:2 | E2:2 E3:2 E2:2 G#2:2 | " +
            "A2:2 A3:2 A2:2 A3:2 | D2:2 D3:2 D2:2 D3:2 | A2:2 A3:2 C3:2 A2:2 | E2:2 E3:2 E2:2 E3:2";
        Notes.Play(buf, bass, eighth, Wave.Triangle, 0.3, gate: 0.9);

        for (int i = 0; i < bars * 8; i++)
        {
            double t = i * eighth;
            if (i % 4 == 0)
            {
                buf.Tone(t, 0.09, 140, 45, Wave.Sine, 0.45, release: 0.06); // bumbo
            }
            else if (i % 4 == 2)
            {
                buf.Noise(t, 0.08, 0.13, 7000, 3000, release: 0.06, seed: i); // caixa
            }

            if (i % 2 == 1)
            {
                buf.Noise(t, 0.025, 0.05, 15000, 15000, release: 0.02, seed: i); // chimbal
            }
        }

        return buf;
    }

    /// <summary>Tema do bônus: arpejos rápidos em lá maior, 168 BPM, quatro compassos em laço.</summary>
    private static SoundBuffer BonusTheme()
    {
        const double bpm = 168;
        double eighth = 60.0 / bpm / 2;
        const int bars = 4;
        var buf = new SoundBuffer(bars * 8 * eighth, loop: true);

        string lead = "A4 C#5 E5 A5 E5 C#5 A4 C#5 | B4 D5 F#5 B5 F#5 D5 B4 D5 | C#5 E5 A5 C#6 A5 E5 C#5 E5 | E5 G#5 B5 E6 B5:2 G#5:2";
        Notes.Play(buf, lead, eighth, Wave.Square, 0.12, duty: 0.125, gate: 0.7);
        string bass = "A2 A3 A2 A3 A2 A3 A2 A3 | B2 B3 B2 B3 B2 B3 B2 B3 | C#3 C#4 C#3 C#4 C#3 C#4 C#3 C#4 | E2 E3 E2 E3 E2 E3 G#2 G#3";
        Notes.Play(buf, bass, eighth, Wave.Triangle, 0.28, gate: 0.7);

        for (int i = 0; i < bars * 8; i++)
        {
            double t = i * eighth;
            if (i % 2 == 0)
            {
                buf.Tone(t, 0.06, 150, 50, Wave.Sine, 0.35, release: 0.04);
            }
            else
            {
                buf.Noise(t, 0.03, 0.06, 14000, 14000, release: 0.02, seed: i);
            }
        }

        return buf;
    }
}
