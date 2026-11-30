using Microsoft.Data.Sqlite;

namespace QuizApp.Api.Data;

/// <summary>
/// Pabrik koneksi SQLite + helper ADO.NET ringan (tanpa ORM agar hemat memori di server ARM64).
/// </summary>
public sealed class Db
{
    private readonly string _connectionString;

    public Db(string databasePath)
    {
        DatabasePath = databasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true
        }.ToString();
    }

    public string DatabasePath { get; }

    public SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        cmd.ExecuteNonQuery();
        return conn;
    }
}

public static class DbExtensions
{
    public static SqliteCommand Cmd(this SqliteConnection conn, string sql, object? args = null, SqliteTransaction? tx = null)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        if (tx != null) cmd.Transaction = tx;
        if (args != null)
        {
            foreach (var p in args.GetType().GetProperties())
            {
                cmd.Parameters.AddWithValue("@" + p.Name, p.GetValue(args) ?? DBNull.Value);
            }
        }
        return cmd;
    }

    public static int Exec(this SqliteConnection conn, string sql, object? args = null, SqliteTransaction? tx = null)
    {
        using var cmd = conn.Cmd(sql, args, tx);
        return cmd.ExecuteNonQuery();
    }

    public static long Insert(this SqliteConnection conn, string sql, object? args = null, SqliteTransaction? tx = null)
    {
        using var cmd = conn.Cmd(sql + "; SELECT last_insert_rowid();", args, tx);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public static T? Scalar<T>(this SqliteConnection conn, string sql, object? args = null, SqliteTransaction? tx = null)
    {
        using var cmd = conn.Cmd(sql, args, tx);
        var v = cmd.ExecuteScalar();
        if (v == null || v is DBNull) return default;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(v, target);
    }

    /// <summary>Menjalankan query dan mengembalikan setiap baris sebagai dictionary (nama kolom → nilai).</summary>
    public static List<Dictionary<string, object?>> Query(this SqliteConnection conn, string sql, object? args = null, SqliteTransaction? tx = null)
    {
        using var cmd = conn.Cmd(sql, args, tx);
        using var r = cmd.ExecuteReader();
        var list = new List<Dictionary<string, object?>>();
        while (r.Read())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < r.FieldCount; i++)
            {
                row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
            }
            list.Add(row);
        }
        return list;
    }

    public static Dictionary<string, object?>? QueryOne(this SqliteConnection conn, string sql, object? args = null, SqliteTransaction? tx = null)
        => conn.Query(sql, args, tx).FirstOrDefault();

    public static long L(this Dictionary<string, object?> row, string key)
        => row.TryGetValue(key, out var v) && v != null ? Convert.ToInt64(v) : 0;

    public static int I(this Dictionary<string, object?> row, string key)
        => row.TryGetValue(key, out var v) && v != null ? Convert.ToInt32(v) : 0;

    public static string S(this Dictionary<string, object?> row, string key)
        => row.TryGetValue(key, out var v) && v != null ? Convert.ToString(v) ?? "" : "";

    public static string? SN(this Dictionary<string, object?> row, string key)
        => row.TryGetValue(key, out var v) && v != null ? Convert.ToString(v) : null;
}
