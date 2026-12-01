using Garimpo.Core.Config;
using Garimpo.Core.Grid;
using Garimpo.Core.Maps;

namespace Garimpo.Core.Tests;

public class MapTests
{
    private static string MapsDir => Path.Combine(AppContext.BaseDirectory, "Maps");

    private const string ValidTerrain =
        "........\n" +
        "########\n" +
        "########\n";

    private static string Build(string terrain, string objects, string header = "nome: teste") =>
        $"{header}\n[terreno]\n{terrain}[objetos]\n{objects}";

    private static MapValidationException Invalid(string text, int width = 8, int height = 3) =>
        Assert.Throws<MapValidationException>(() => MapParser.Parse(text, "t.txt", width, height));

    [Fact]
    public void All_shipped_maps_are_valid_and_there_are_at_least_eight()
    {
        var lib = MapLibrary.LoadFromDirectory(MapsDir);
        Assert.True(lib.Count >= 8);
        Assert.Equal(lib.Count, lib.Maps.Select(m => m.Name).Distinct().Count());
        foreach (var map in lib.Maps)
        {
            Assert.Equal(GridSpace.Columns, map.Width);
            Assert.Equal(GridSpace.Rows, map.Height);
            Assert.True(map.Emeralds.Count >= 20, $"{map.Name}: poucas esmeraldas");
            Assert.True(map.Bags.Count >= 3, $"{map.Name}: poucos sacos");
            Assert.InRange(map.MonsterEntries.Count, 1, MapParser.MaxEntries);
        }
    }

    [Fact]
    public void Shipped_maps_have_distinct_layouts()
    {
        var lib = MapLibrary.LoadFromDirectory(MapsDir);
        var signatures = lib.Maps.Select(m =>
            string.Join(",", m.Emeralds) + "|" + string.Join(",", m.Bags) + "|" + string.Join(",", m.MonsterEntries)).ToList();
        Assert.Equal(signatures.Count, signatures.Distinct().Count());
    }

    [Fact]
    public void Levels_cycle_through_the_maps()
    {
        var lib = MapLibrary.LoadFromDirectory(MapsDir);
        Assert.Same(lib.Maps[0], lib.ForLevel(1));
        Assert.Same(lib.Maps[0], lib.ForLevel(lib.Count + 1));
        Assert.Same(lib.Maps[2], lib.ForLevel(lib.Count * 2 + 3));
    }

    [Fact]
    public void Parses_a_valid_map_and_defaults_the_cherry_to_the_first_entry()
    {
        var map = MapParser.Parse(Build(ValidTerrain, "P.....M.\n..E..$..\n........\n"), "t.txt", 8, 3);
        Assert.Equal("teste", map.Name);
        Assert.Equal(new Cell(0, 0), map.PlayerStart);
        Assert.Equal(new Cell(6, 0), map.CherryCell);
        Assert.Single(map.Emeralds);
        Assert.Single(map.Bags);
        Assert.True(map.IsTunnel(3, 0));
        Assert.False(map.IsTunnel(3, 1));
    }

    [Fact]
    public void Detects_invalid_symbols_with_line_and_column()
    {
        var ex = Invalid(Build("........\n###X####\n########\n", "P.....M.\n..E..$..\n...?....\n"));
        Assert.Contains(ex.Errors, e => e.Contains("'X'") && e.Contains(":4"));
        Assert.Contains(ex.Errors, e => e.Contains("'?'"));
    }

    [Fact]
    public void Detects_missing_player_start()
    {
        var ex = Invalid(Build(ValidTerrain, "......M.\n..E.....\n........\n"));
        Assert.Contains(ex.Errors, e => e.Contains("(P) ausente"));
    }

    [Fact]
    public void Detects_duplicate_player_start_and_missing_entry()
    {
        var ex = Invalid(Build(ValidTerrain, "P......P\n..E.....\n........\n"));
        Assert.Contains(ex.Errors, e => e.Contains("mais de uma posição inicial"));
        Assert.Contains(ex.Errors, e => e.Contains("nenhuma entrada"));
    }

    [Fact]
    public void Detects_objects_overlapping_incompatible_terrain()
    {
        // P sobre terra e esmeralda sobre túnel
        var ex = Invalid(Build(ValidTerrain, "..E...M.\nP.......\n........\n"));
        Assert.Contains(ex.Errors, e => e.Contains("'P'") && e.Contains("sobreposto a terra"));
        Assert.Contains(ex.Errors, e => e.Contains("esmeralda") && e.Contains("sobreposta a túnel"));
    }

    [Fact]
    public void Detects_entry_overlapping_the_player_area()
    {
        var ex = Invalid(Build(ValidTerrain, "P.M.....\n..E.....\n........\n"));
        Assert.Contains(ex.Errors, e => e.Contains("próxima demais"));
    }

    [Fact]
    public void Detects_unsupported_bag()
    {
        string terrain = "........\n###.####\n###.####\n";
        var ex = Invalid(Build(terrain, "P..$..M.\n..E.....\n........\n"));
        Assert.Contains(ex.Errors, e => e.Contains("sem apoio"));
    }

    [Fact]
    public void Detects_wrong_dimensions_and_missing_sections()
    {
        var ex = Invalid("nome: x\n[terreno]\n.......\n########\n");
        Assert.Contains(ex.Errors, e => e.Contains("[objetos] ausente"));
        Assert.Contains(ex.Errors, e => e.Contains("7 colunas"));
        Assert.Contains(ex.Errors, e => e.Contains("2 linhas"));
    }

    [Fact]
    public void Library_reports_errors_from_every_file()
    {
        var files = new Dictionary<string, string>
        {
            ["a.txt"] = Build(ValidTerrain, "......M.\n..E.....\n........\n"),
            ["b.txt"] = Build(ValidTerrain, "P.....M.\n........\n........\n"),
        };
        var ex = Assert.Throws<MapValidationException>(() =>
            MapLibrary.Load("a.txt\nb.txt\n", f => files[f].Replace("\n[", "\n[")));
        Assert.Contains(ex.Errors, e => e.StartsWith("a.txt"));
        Assert.Contains(ex.Errors, e => e.StartsWith("b.txt"));
    }
}

public class DifficultyTests
{
    [Fact]
    public void Difficulty_grows_with_level()
    {
        var cfg = GameConfig.Default;
        var d1 = Difficulty.ForLevel(1, cfg);
        var d9 = Difficulty.ForLevel(9, cfg);
        Assert.True(d9.MonsterSpeed > d1.MonsterSpeed);
        Assert.True(d9.TotalMonsters > d1.TotalMonsters);
        Assert.True(d9.SpawnInterval < d1.SpawnInterval);
        Assert.True(d9.BonusDuration < d1.BonusDuration);
        Assert.True(d9.FireCooldown > d1.FireCooldown);
        Assert.Equal(cfg.MonstersBase, d1.TotalMonsters);
    }

    [Fact]
    public void Difficulty_is_clamped_to_playable_limits()
    {
        var cfg = GameConfig.Default;
        var d = Difficulty.ForLevel(500, cfg);
        Assert.True(d.MonsterSpeed < cfg.PlayerSpeed, "o jogador continua mais rápido que os monstros");
        Assert.Equal(cfg.MonsterSpeedMax, d.MonsterSpeed);
        Assert.Equal(cfg.MonstersMax, d.TotalMonsters);
        Assert.Equal(cfg.MaxActiveMax, d.MaxActive);
        Assert.Equal(cfg.SpawnIntervalMin, d.SpawnInterval);
        Assert.Equal(cfg.BonusDurationMin, d.BonusDuration);
        Assert.Equal(cfg.FireCooldownMax, d.FireCooldown);
        Assert.True(d.ChaseAccuracy < 1f);
    }
}
