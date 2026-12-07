using System.Data;
using System.Data.Common;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace QuizApp.Api.Data;

public enum DbProvider
{
    Sqlite,
    PostgreSql
}

/// <summary>
/// Pabrik koneksi database (PostgreSQL via Npgsql untuk produksi/skala Duel & Multi-Client,
/// serta SQLite sebagai fallback lokal/pengujian) + helper ADO.NET ringan tanpa ORM berat.
/// </summary>
public sealed class Db
{
    private readonly string _connectionString;

    public Db(string databasePath)
    {
        Provider = DbProvider.Sqlite;
        DatabasePath = databasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true
        }.ToString();
    }

    private Db(DbProvider provider, string connectionString, string displayTarget)
    {
        Provider = provider;
        _connectionString = connectionString;
        DatabasePath = displayTarget;
    }

    public static Db UsePostgreSql(string connectionString)
    {
        var normalized = NormalizePostgresConnectionString(connectionString);
        var csb = new NpgsqlConnectionStringBuilder(normalized);
        var target = $"{csb.Host}:{csb.Port}/{csb.Database}";
        return new Db(DbProvider.PostgreSql, csb.ConnectionString, target);
    }

    public DbProvider Provider { get; }
    public bool IsPostgreSql => Provider == DbProvider.PostgreSql;
    public string DatabasePath { get; }

    public DbConnection Open()
    {
        if (Provider == DbProvider.PostgreSql)
        {
            var pg = new NpgsqlConnection(_connectionString);
            pg.Open();
            return pg;
        }

        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        cmd.ExecuteNonQuery();
        return conn;
    }

    public static bool IsConstraintViolation(Exception ex)
    {
        if (ex is SqliteException se && se.SqliteErrorCode == 19) return true;
        if (ex is PostgresException pe && pe.SqlState is "23505" or "23503" or "23514" or "23502") return true;
        return false;
    }

    public static string NormalizePostgresConnectionString(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(trimmed);
            var userInfo = uri.UserInfo.Split(':', 2);
            var csb = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.Port > 0 ? uri.Port : 5432,
                Database = uri.AbsolutePath.TrimStart('/'),
                Username = Uri.UnescapeDataString(userInfo[0]),
                Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : ""
            };
            return csb.ConnectionString;
        }
        return trimmed;
    }
}

public static class DbExtensions
{
    public static DbCommand Cmd(this DbConnection conn, string sql, object? args = null, DbTransaction? tx = null)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        if (tx != null) cmd.Transaction = tx;
        if (args != null)
        {
            foreach (var p in args.GetType().GetProperties())
            {
                var param = cmd.CreateParameter();
                param.ParameterName = "@" + p.Name;
                var val = p.GetValue(args);
                if (val == null)
                {
                    param.Value = DBNull.Value;
                    var underlying = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                    param.DbType = underlying switch
                    {
                        var t when t == typeof(string) => DbType.String,
                        var t when t == typeof(int) => DbType.Int32,
                        var t when t == typeof(long) => DbType.Int64,
                        var t when t == typeof(double) => DbType.Double,
                        var t when t == typeof(decimal) => DbType.Decimal,
                        var t when t == typeof(bool) => DbType.Boolean,
                        _ => DbType.String
                    };
                }
                else
                {
                    param.Value = val;
                }
                cmd.Parameters.Add(param);
            }
        }
        return cmd;
    }

    public static int Exec(this DbConnection conn, string sql, object? args = null, DbTransaction? tx = null)
    {
        using var cmd = conn.Cmd(sql, args, tx);
        return cmd.ExecuteNonQuery();
    }

    public static long Insert(this DbConnection conn, string sql, object? args = null, DbTransaction? tx = null)
    {
        var finalSql = conn is NpgsqlConnection
            ? (sql.Contains("RETURNING", StringComparison.OrdinalIgnoreCase)
                ? sql
                : sql.TrimEnd().TrimEnd(';') + " RETURNING id;")
            : sql.TrimEnd().TrimEnd(';') + "; SELECT last_insert_rowid();";

        using var cmd = conn.Cmd(finalSql, args, tx);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public static T? Scalar<T>(this DbConnection conn, string sql, object? args = null, DbTransaction? tx = null)
    {
        using var cmd = conn.Cmd(sql, args, tx);
        var v = cmd.ExecuteScalar();
        if (v == null || v is DBNull) return default;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(v, target);
    }

    /// <summary>Menjalankan query dan mengembalikan setiap baris sebagai dictionary (nama kolom → nilai).</summary>
    public static List<Dictionary<string, object?>> Query(this DbConnection conn, string sql, object? args = null, DbTransaction? tx = null)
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

    public static Dictionary<string, object?>? QueryOne(this DbConnection conn, string sql, object? args = null, DbTransaction? tx = null)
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
