using System.Text.Json;
using System.Text.Json.Serialization;

namespace Garimpo.Core.Persistence;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(UserSettings))]
[JsonSerializable(typeof(HighScoreTable))]
internal sealed partial class StorageJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Grava preferências e ranking em <c>%LOCALAPPDATA%\Garimpo</c>. Arquivos ausentes ou
/// inválidos são substituídos pelos padrões (o inválido é preservado como <c>.invalido</c>).
/// Falhas de escrita nunca derrubam o jogo.
/// </summary>
public sealed class GameStorage
{
    public const string SettingsFile = "settings.json";
    public const string HighScoresFile = "highscores.json";

    public GameStorage(string? folder = null)
    {
        Folder = string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder;
    }

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Garimpo");

    public string Folder { get; }

    /// <summary>Último problema encontrado (para log); nulo se tudo correu bem.</summary>
    public string? LastError { get; private set; }

    public UserSettings LoadSettings() =>
        Load(SettingsFile, StorageJsonContext.Default.UserSettings, static () => new UserSettings()).Sanitize();

    public bool SaveSettings(UserSettings settings) =>
        Save(SettingsFile, settings, StorageJsonContext.Default.UserSettings);

    public HighScoreTable LoadHighScores()
    {
        var table = Load(HighScoresFile, StorageJsonContext.Default.HighScoreTable, HighScoreTable.CreateDefault).Sanitize();
        return table.Entries.Count == 0 ? HighScoreTable.CreateDefault() : table;
    }

    public bool SaveHighScores(HighScoreTable table) =>
        Save(HighScoresFile, table, StorageJsonContext.Default.HighScoreTable);

    private T Load<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info, Func<T> fallback)
        where T : class
    {
        string path = Path.Combine(Folder, file);
        try
        {
            if (!File.Exists(path))
            {
                return fallback();
            }

            string json = File.ReadAllText(path);
            var value = JsonSerializer.Deserialize(json, info);
            if (value is null)
            {
                throw new JsonException("Conteúdo vazio.");
            }

            return value;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastError = $"{file}: {ex.Message}";
            TryPreserveInvalid(path);
            return fallback();
        }
    }

    private bool Save<T>(string file, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
    {
        string path = Path.Combine(Folder, file);
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(temp, JsonSerializer.Serialize(value, info));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastError = $"{file}: {ex.Message}";
            return false;
        }
    }

    private static void TryPreserveInvalid(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Copy(path, path + ".invalido", overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Melhor esforço apenas.
        }
    }
}
