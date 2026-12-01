using Garimpo.Core.Persistence;

namespace Garimpo.Core.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "garimpo-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_files_load_defaults()
    {
        var storage = new GameStorage(_dir);
        var settings = storage.LoadSettings();
        var scores = storage.LoadHighScores();

        Assert.True(settings.AudioEnabled);
        Assert.Equal(3, settings.WindowScale);
        Assert.Equal(HighScoreTable.Capacity, scores.Entries.Count);
        Assert.Null(storage.LastError);
    }

    [Fact]
    public void Settings_and_scores_round_trip()
    {
        var storage = new GameStorage(_dir);
        var settings = new UserSettings { AudioEnabled = false, MusicVolume = 2, SfxVolume = 9, Fullscreen = true, WindowScale = 4 };
        Assert.True(storage.SaveSettings(settings));

        var table = HighScoreTable.CreateDefault();
        int rank = table.Insert("xyz", 123_456, 7, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(0, rank);
        Assert.True(storage.SaveHighScores(table));

        var again = new GameStorage(_dir);
        var s2 = again.LoadSettings();
        Assert.False(s2.AudioEnabled);
        Assert.Equal(2, s2.MusicVolume);
        Assert.Equal(9, s2.SfxVolume);
        Assert.True(s2.Fullscreen);
        Assert.Equal(4, s2.WindowScale);

        var t2 = again.LoadHighScores();
        Assert.Equal("XYZ", t2.Entries[0].Initials);
        Assert.Equal(123_456, t2.Entries[0].Score);
        Assert.Equal(7, t2.Entries[0].Level);
        Assert.Equal(HighScoreTable.Capacity, t2.Entries.Count);
    }

    [Fact]
    public void Corrupt_files_restore_defaults_and_keep_a_copy()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, GameStorage.SettingsFile), "{ isto não é json");
        File.WriteAllText(Path.Combine(_dir, GameStorage.HighScoresFile), "[1,2,3]");

        var storage = new GameStorage(_dir);
        var settings = storage.LoadSettings();
        var scores = storage.LoadHighScores();

        Assert.True(settings.AudioEnabled);
        Assert.Equal(HighScoreTable.Capacity, scores.Entries.Count);
        Assert.NotNull(storage.LastError);
        Assert.True(File.Exists(Path.Combine(_dir, GameStorage.SettingsFile + ".invalido")));
    }

    [Fact]
    public void Out_of_range_values_are_sanitized()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, GameStorage.SettingsFile),
            "{\"musicVolume\": 99, \"sfxVolume\": -4, \"windowScale\": 0}");
        File.WriteAllText(Path.Combine(_dir, GameStorage.HighScoresFile),
            "{\"entries\":[{\"initials\":\"a1b2c3d\",\"score\":50,\"level\":0},{\"initials\":null,\"score\":900},{\"initials\":\"zz\",\"score\":-5}]}");

        var storage = new GameStorage(_dir);
        var s = storage.LoadSettings();
        Assert.Equal(UserSettings.MaxVolume, s.MusicVolume);
        Assert.Equal(0, s.SfxVolume);
        Assert.Equal(UserSettings.MinWindowScale, s.WindowScale);

        var t = storage.LoadHighScores();
        Assert.Equal(2, t.Entries.Count);
        Assert.Equal(900, t.Entries[0].Score);
        Assert.Equal("AAA", t.Entries[0].Initials);
        Assert.Equal("ABC", t.Entries[1].Initials);
        Assert.Equal(1, t.Entries[1].Level);
    }

    [Fact]
    public void High_score_table_keeps_ten_sorted_entries()
    {
        var t = HighScoreTable.CreateDefault();
        int lowest = t.Entries[^1].Score;
        Assert.False(t.Qualifies(lowest));
        Assert.True(t.Qualifies(lowest + 1));

        int rank = t.Insert("abc", 5_500, 3, DateTime.UtcNow);
        Assert.Equal(5, rank);
        Assert.Equal(HighScoreTable.Capacity, t.Entries.Count);
        Assert.True(t.Entries.Zip(t.Entries.Skip(1)).All(p => p.First.Score >= p.Second.Score));

        Assert.Equal(-1, t.Insert("low", 1, 1, DateTime.UtcNow));
        Assert.Equal("ABC", t.Entries[5].Initials);
    }
}
