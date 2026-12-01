using System.Globalization;
using Garimpo.Core.Persistence;

namespace Garimpo;

/// <summary>
/// Opções de linha de comando:
/// <list type="bullet">
/// <item><c>--autotest &lt;pasta&gt;</c> roteiro automático com capturas de tela, medição de desempenho e log; encerra sozinho.</item>
/// <item><c>--autotest-fullscreen</c> inclui alternância de tela cheia no roteiro automático.</item>
/// <item><c>--data-dir &lt;pasta&gt;</c> grava preferências e ranking em outra pasta.</item>
/// <item><c>--no-audio</c> simula áudio indisponível.</item>
/// <item><c>--level &lt;n&gt;</c> começa a partida na fase n.</item>
/// <item><c>--seed &lt;n&gt;</c> semente fixa (partidas reproduzíveis).</item>
/// </list>
/// </summary>
public sealed class LaunchOptions
{
    public bool AutoTest { get; private set; }

    public bool AutoTestFullscreen { get; private set; }

    public string? AutoTestDir { get; private set; }

    public string? DataDir { get; private set; }

    public bool NoAudio { get; private set; }

    public int StartLevel { get; private set; } = 1;

    public int? Seed { get; private set; }

    public string DataFolder => DataDir ?? (AutoTestDir is not null ? Path.Combine(AutoTestDir, "data") : GameStorage.DefaultFolder);

    public static LaunchOptions Parse(string[] args)
    {
        var o = new LaunchOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a)
            {
                case "--autotest":
                    o.AutoTest = true;
                    o.AutoTestDir = Path.GetFullPath(Next() ?? "autotest");
                    break;
                case "--autotest-fullscreen":
                    o.AutoTestFullscreen = true;
                    break;
                case "--data-dir":
                    o.DataDir = Next() is { } d ? Path.GetFullPath(d) : null;
                    break;
                case "--no-audio":
                    o.NoAudio = true;
                    break;
                case "--level":
                    if (int.TryParse(Next(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                    {
                        o.StartLevel = Math.Clamp(level, 1, 999);
                    }

                    break;
                case "--seed":
                    if (int.TryParse(Next(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                    {
                        o.Seed = seed;
                    }

                    break;
            }
        }

        return o;
    }
}

public static class CrashLog
{
    public static string Write(LaunchOptions options, Exception ex)
    {
        try
        {
            string dir = options.AutoTestDir ?? options.DataFolder;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "erro.log");
            File.AppendAllText(path, $"[{DateTime.Now:O}] {ex}{Environment.NewLine}{Environment.NewLine}");
            return path;
        }
        catch (Exception inner) when (inner is IOException or UnauthorizedAccessException)
        {
            return "(não foi possível gravar o log)";
        }
    }
}
