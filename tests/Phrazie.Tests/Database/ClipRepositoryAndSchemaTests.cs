using Microsoft.Data.Sqlite;
using Phrazie.Core.Models;
using Phrazie.Desktop.Database;

namespace Phrazie.Tests.Database;

public sealed class ClipRepositoryTests : IDisposable
{
    private readonly TempDatabase _t = new();
    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Added_clips_come_back_sorted_by_name_with_all_fields()
    {
        await _t.Clips.AddAsync(new Clip { DisplayName = "tunnel", FilePath = "/v/t.mp4", Duration = TimeSpan.FromSeconds(8) });
        await _t.Clips.AddAsync(new Clip { DisplayName = "lasers", FilePath = "/v/l.mp4", IsEnabled = false });

        var all = await _t.Clips.GetAllAsync();

        Assert.Equal(["lasers", "tunnel"], all.Select(c => c.DisplayName));
        Assert.False(all[0].IsEnabled);
        Assert.True(all[1].IsEnabled);
        Assert.Equal(TimeSpan.FromSeconds(8), all[1].Duration);
        Assert.Equal("/v/t.mp4", all[1].FilePath);
    }

    [Fact]
    public async Task Update_changes_name_path_and_enabled()
    {
        var clip = new Clip { DisplayName = "a", FilePath = "/v/a.mp4" };
        await _t.Clips.AddAsync(clip);

        clip.DisplayName = "renamed";
        clip.FilePath    = "/moved/a.mp4";
        clip.IsEnabled   = false;
        await _t.Clips.UpdateAsync(clip);

        var loaded = Assert.Single(await _t.Clips.GetAllAsync());
        Assert.Equal("renamed", loaded.DisplayName);
        Assert.Equal("/moved/a.mp4", loaded.FilePath);
        Assert.False(loaded.IsEnabled);
    }

    [Fact]
    public async Task Adding_the_same_clip_twice_does_not_duplicate_it()
    {
        var clip = new Clip { DisplayName = "a", FilePath = "/v/a.mp4" };
        await _t.Clips.AddAsync(clip);
        await _t.Clips.AddAsync(clip);
        Assert.Single(await _t.Clips.GetAllAsync());
    }

    [Fact]
    public async Task Deleting_a_clip_removes_it_from_every_state()
    {
        var c = await _t.Collections.CreateAsync("Set");
        var clip = new Clip { DisplayName = "a", FilePath = "/v/a.mp4" };
        c.States[0].Clips.Add(clip);
        await _t.Collections.UpdateAsync(c);

        await _t.Clips.DeleteAsync(clip.Id);

        Assert.Empty(await _t.Clips.GetAllAsync());
        Assert.Empty((await _t.Collections.GetByIdAsync(c.Id))!.States[0].Clips);
    }
}

public sealed class SchemaTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phrazie-schema-tests-").FullName;
    private string DbPath => Path.Combine(_dir, "phrazie.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Creates_the_database_file_and_folder_if_missing()
    {
        var nested = Path.Combine(_dir, "a", "b", "phrazie.db");
        using var db = new LocalDatabase(nested);
        Assert.True(File.Exists(nested));
    }

    [Fact]
    public async Task Old_database_without_is_enabled_is_migrated_without_losing_clips()
    {
        // A v1 database, as shipped before clips could be disabled.
        using (var conn = new SqliteConnection($"Data Source={DbPath};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE clips (id TEXT PRIMARY KEY, file_path TEXT NOT NULL,
                                    display_name TEXT NOT NULL, duration_ticks INTEGER NOT NULL DEFAULT 0);
                INSERT INTO clips VALUES ('11111111-1111-1111-1111-111111111111', '/v/old.mp4', 'old clip', 0);
                """;
            cmd.ExecuteNonQuery();
        }

        using var db = new LocalDatabase(DbPath);
        var clips = await new SqliteClipRepository(db).GetAllAsync();

        var clip = Assert.Single(clips);
        Assert.Equal("old clip", clip.DisplayName);
        Assert.True(clip.IsEnabled); // existing clips default to enabled
    }

    [Fact]
    public async Task Opening_an_existing_database_twice_is_harmless()
    {
        using (var db = new LocalDatabase(DbPath))
            await new SqliteCollectionRepository(db).CreateAsync("Set");

        using var again = new LocalDatabase(DbPath);
        Assert.Single(await new SqliteCollectionRepository(again).GetAllAsync());
    }

    [Fact]
    public async Task Foreign_keys_are_enforced()
    {
        using var db = new LocalDatabase(DbPath);
        var ex = await Assert.ThrowsAsync<SqliteException>(() => db.ExecuteAsync(conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO states (id, collection_id, name) VALUES ('s', 'no-such-collection', 'x')";
            cmd.ExecuteNonQuery();
        }));
        Assert.Contains("FOREIGN KEY", ex.Message);
    }
}
