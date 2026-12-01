namespace Garimpo.Core.Maps;

/// <summary>Conjunto ordenado de mapas; as fases percorrem a lista e recomeçam com dificuldade maior.</summary>
public sealed class MapLibrary
{
    public const string IndexFileName = "maps.txt";

    public MapLibrary(IReadOnlyList<MapDefinition> maps)
    {
        if (maps.Count == 0)
        {
            throw new ArgumentException("A biblioteca precisa de pelo menos um mapa.", nameof(maps));
        }

        Maps = maps;
    }

    public IReadOnlyList<MapDefinition> Maps { get; }

    public int Count => Maps.Count;

    public MapDefinition ForLevel(int levelNumber) => Maps[(Math.Max(1, levelNumber) - 1) % Maps.Count];

    /// <summary>
    /// Carrega a partir do índice (um nome de arquivo por linha, ';' comenta) usando
    /// <paramref name="readFile"/> para obter o texto de cada arquivo. Erros de todos os
    /// arquivos são reunidos numa única <see cref="MapValidationException"/>.
    /// </summary>
    public static MapLibrary Load(string indexText, Func<string, string> readFile)
    {
        var maps = new List<MapDefinition>();
        var errors = new List<string>();
        foreach (string raw in indexText.Replace("\r\n", "\n").Split('\n'))
        {
            string file = raw.Trim();
            if (file.Length == 0 || file.StartsWith(';'))
            {
                continue;
            }

            try
            {
                maps.Add(MapParser.Parse(readFile(file), file));
            }
            catch (MapValidationException ex)
            {
                errors.AddRange(ex.Errors);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{file}: não foi possível ler o arquivo ({ex.Message}).");
            }
        }

        if (maps.Count == 0 && errors.Count == 0)
        {
            errors.Add($"{IndexFileName}: nenhum mapa listado.");
        }

        if (errors.Count > 0)
        {
            throw new MapValidationException(errors);
        }

        return new MapLibrary(maps);
    }

    public static MapLibrary LoadFromDirectory(string directory) =>
        Load(File.ReadAllText(Path.Combine(directory, IndexFileName)), f => File.ReadAllText(Path.Combine(directory, f)));
}
