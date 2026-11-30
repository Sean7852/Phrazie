using Phrazie.Desktop.Database;

namespace Phrazie.Tests.Database;

/// <summary>
/// A throw-away SQLite database in the temp folder. Never touches the user's real library.
/// </summary>
public sealed class TempDatabase : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phrazie-db-tests-").FullName;

    public string Path => System.IO.Path.Combine(_dir, "phrazie.db");

    public LocalDatabase Db { get; private set; }
    public SqliteCollectionRepository Collections { get; private set; }
    public SqliteClipRepository       Clips       { get; private set; }

    public TempDatabase()
    {
        Db          = new LocalDatabase(Path);
        Collections = new SqliteCollectionRepository(Db);
        Clips       = new SqliteClipRepository(Db);
    }

    /// <summary>Closes and reopens the file, like quitting and restarting the app.</summary>
    public void Reopen()
    {
        Db.Dispose();
        Db          = new LocalDatabase(Path);
        Collections = new SqliteCollectionRepository(Db);
        Clips       = new SqliteClipRepository(Db);
    }

    public Task<long> CountAsync(string table) =>
        Db.QueryAsync(conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
            return (long)cmd.ExecuteScalar()!;
        });

    public void Dispose()
    {
        Db.Dispose();
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }
}
