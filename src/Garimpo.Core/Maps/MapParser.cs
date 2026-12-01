using Garimpo.Core.Grid;

namespace Garimpo.Core.Maps;

/// <summary>
/// Lê o formato texto dos mapas. Estrutura:
/// <code>
/// ; comentário
/// nome: Primeiro Veio
/// [terreno]      (11 linhas × 20 colunas)
///   #  terra      .  túnel
/// [objetos]      (11 linhas × 20 colunas)
///   .  nada       E  esmeralda      $  saco de ouro
///   P  início     M  entrada dos monstros (1 a 4)
///   C  cereja (opcional; padrão = primeira entrada)
/// </code>
/// Todos os problemas encontrados são acumulados e reportados juntos.
/// </summary>
public static class MapParser
{
    public const char DirtSymbol = '#';
    public const char TunnelSymbol = '.';

    public const char EmptySymbol = '.';
    public const char EmeraldSymbol = 'E';
    public const char BagSymbol = '$';
    public const char PlayerSymbol = 'P';
    public const char EntrySymbol = 'M';
    public const char CherrySymbol = 'C';

    public const int MaxEntries = 4;

    /// <summary>Distância Manhattan mínima entre o início do jogador e qualquer entrada.</summary>
    public const int MinEntryDistance = 4;

    public static MapDefinition Parse(string text, string source, int width = GridSpace.Columns, int height = GridSpace.Rows)
    {
        var errors = new List<string>();
        string? name = null;
        var terrain = new List<(string Line, int LineNo)>();
        var objects = new List<(string Line, int LineNo)>();
        List<(string Line, int LineNo)>? current = null;
        bool sawTerrain = false, sawObjects = false;

        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            int lineNo = i + 1;
            string trimmed = lines[i].Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(';'))
            {
                continue;
            }

            if (trimmed.StartsWith('['))
            {
                switch (trimmed.ToLowerInvariant())
                {
                    case "[terreno]":
                        if (sawTerrain)
                        {
                            errors.Add($"{source}:{lineNo}: seção [terreno] repetida.");
                        }

                        sawTerrain = true;
                        current = terrain;
                        break;
                    case "[objetos]":
                        if (sawObjects)
                        {
                            errors.Add($"{source}:{lineNo}: seção [objetos] repetida.");
                        }

                        sawObjects = true;
                        current = objects;
                        break;
                    default:
                        errors.Add($"{source}:{lineNo}: seção desconhecida '{trimmed}'. Use [terreno] ou [objetos].");
                        current = null;
                        break;
                }

                continue;
            }

            if (current is null)
            {
                int colon = trimmed.IndexOf(':');
                if (colon > 0)
                {
                    string key = trimmed[..colon].Trim().ToLowerInvariant();
                    string value = trimmed[(colon + 1)..].Trim();
                    if (key == "nome")
                    {
                        name = value;
                    }
                    else
                    {
                        errors.Add($"{source}:{lineNo}: chave de cabeçalho desconhecida '{key}'.");
                    }
                }
                else
                {
                    errors.Add($"{source}:{lineNo}: linha fora de seção: '{trimmed}'.");
                }

                continue;
            }

            current.Add((trimmed, lineNo));
        }

        if (!sawTerrain)
        {
            errors.Add($"{source}: seção [terreno] ausente.");
        }

        if (!sawObjects)
        {
            errors.Add($"{source}: seção [objetos] ausente.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add($"{source}: cabeçalho 'nome:' ausente.");
        }

        CheckLayerSize(terrain, "terreno", source, width, height, errors);
        CheckLayerSize(objects, "objetos", source, width, height, errors);

        var tunnels = new bool[width * height];
        var objectGrid = new char[width * height];
        Array.Fill(objectGrid, EmptySymbol);

        // Terreno
        for (int y = 0; y < Math.Min(height, terrain.Count); y++)
        {
            var (line, lineNo) = terrain[y];
            for (int x = 0; x < Math.Min(width, line.Length); x++)
            {
                char ch = line[x];
                if (ch == TunnelSymbol)
                {
                    tunnels[y * width + x] = true;
                }
                else if (ch != DirtSymbol)
                {
                    errors.Add($"{source}:{lineNo}:{x + 1}: símbolo inválido '{ch}' no terreno (use '#' ou '.').");
                }
            }
        }

        // Objetos
        var emeralds = new List<Cell>();
        var bags = new List<Cell>();
        var entries = new List<Cell>();
        var players = new List<Cell>();
        var cherries = new List<Cell>();
        for (int y = 0; y < Math.Min(height, objects.Count); y++)
        {
            var (line, lineNo) = objects[y];
            for (int x = 0; x < Math.Min(width, line.Length); x++)
            {
                char ch = line[x];
                var cell = new Cell(x, y);
                switch (ch)
                {
                    case EmptySymbol:
                        continue;
                    case EmeraldSymbol:
                        emeralds.Add(cell);
                        break;
                    case BagSymbol:
                        bags.Add(cell);
                        break;
                    case PlayerSymbol:
                        players.Add(cell);
                        break;
                    case EntrySymbol:
                        entries.Add(cell);
                        break;
                    case CherrySymbol:
                        cherries.Add(cell);
                        break;
                    default:
                        errors.Add($"{source}:{lineNo}:{x + 1}: símbolo inválido '{ch}' nos objetos (use . E $ P M C).");
                        continue;
                }

                objectGrid[y * width + x] = ch;
            }
        }

        // Contagens
        if (players.Count == 0)
        {
            errors.Add($"{source}: posição inicial do jogador (P) ausente.");
        }
        else if (players.Count > 1)
        {
            errors.Add($"{source}: mais de uma posição inicial (P): {string.Join(" ", players)}.");
        }

        if (entries.Count == 0)
        {
            errors.Add($"{source}: nenhuma entrada de monstros (M).");
        }
        else if (entries.Count > MaxEntries)
        {
            errors.Add($"{source}: no máximo {MaxEntries} entradas de monstros (M); encontradas {entries.Count}.");
        }

        if (cherries.Count > 1)
        {
            errors.Add($"{source}: no máximo uma cereja (C).");
        }

        if (emeralds.Count == 0)
        {
            errors.Add($"{source}: o mapa precisa de pelo menos uma esmeralda (E).");
        }

        // Só é possível checar sobreposições se as camadas têm o tamanho certo.
        bool layersOk = terrain.Count == height && objects.Count == height &&
                        terrain.All(l => l.Line.Length == width) && objects.All(l => l.Line.Length == width);
        if (layersOk)
        {
            bool Tunnel(Cell c) => tunnels[c.Y * width + c.X];

            foreach (var c in players.Concat(entries).Concat(cherries))
            {
                if (!Tunnel(c))
                {
                    char sym = objectGrid[c.Y * width + c.X];
                    errors.Add($"{source}: objeto '{sym}' em {c} sobreposto a terra; P, M e C precisam estar em túnel.");
                }
            }

            foreach (var e in emeralds)
            {
                if (Tunnel(e))
                {
                    errors.Add($"{source}: esmeralda em {e} sobreposta a túnel; esmeraldas ficam na terra.");
                }
            }

            foreach (var b in bags)
            {
                if (!IsBagSupported(b))
                {
                    errors.Add($"{source}: saco em {b} sem apoio (há túnel logo abaixo) — cairia no início da fase.");
                }
            }

            foreach (var p in players)
            {
                foreach (var m in entries)
                {
                    if (p.ManhattanTo(m) < MinEntryDistance)
                    {
                        errors.Add($"{source}: entrada {m} sobreposta/próxima demais do início {p} (mínimo {MinEntryDistance} células).");
                    }
                }
            }

            bool IsBagSupported(Cell b)
            {
                for (int y = b.Y + 1; y <= height; y++)
                {
                    if (y == height)
                    {
                        return true; // fundo do mapa
                    }

                    var below = new Cell(b.X, y);
                    if (!Tunnel(below))
                    {
                        return true; // terra (com ou sem esmeralda)
                    }

                    if (objectGrid[below.Y * width + below.X] != BagSymbol)
                    {
                        return false;
                    }
                    // outro saco logo abaixo: depende do apoio dele
                }

                return true;
            }
        }

        if (errors.Count > 0)
        {
            throw new MapValidationException(errors);
        }

        var start = players[0];
        var cherry = cherries.Count > 0 ? cherries[0] : entries[0];
        return new MapDefinition(name!, source, width, height, tunnels, emeralds, bags, entries, start, cherry);
    }

    private static void CheckLayerSize(List<(string Line, int LineNo)> layer, string layerName, string source, int width, int height, List<string> errors)
    {
        if (layer.Count == 0)
        {
            return;
        }

        if (layer.Count != height)
        {
            errors.Add($"{source}: a camada [{layerName}] tem {layer.Count} linhas; esperado {height}.");
        }

        foreach (var (line, lineNo) in layer)
        {
            if (line.Length != width)
            {
                errors.Add($"{source}:{lineNo}: linha da camada [{layerName}] com {line.Length} colunas; esperado {width}.");
            }
        }
    }
}
