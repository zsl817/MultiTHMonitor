using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using MultiTHMonitor.Core.Configs;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.DAL.Repositories;

/// <summary>
/// 历史趋势数据仓储实现：原生 SQL + Microsoft.Data.Sqlite，每次操作新建连接保证线程安全。
/// </summary>
public sealed class HistoryRepository : IHistoryRepository
{
    /// <summary>单条 INSERT 语句携带的最大行数（4 参数/行，避免超过 SQLite 参数上限）。</summary>
    private const int InsertChunkSize = 400;

    /// <summary>报警日志来源过滤值（与 IAlarmLogService.Source 保持一致）。</summary>
    private const string AlarmLogSource = "设备报警";

    private readonly string _connectionString;

    public HistoryRepository()
    {
        _connectionString = DalServiceCollectionExtensions.BuildConnectionString(AppConfiguration.ConnectionStrings);
    }

    public async Task<int> InsertBatchAsync(IReadOnlyList<HistorySampleEntity> rows, CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return 0;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        int inserted = 0;
        for (int offset = 0; offset < rows.Count; offset += InsertChunkSize)
        {
            int count = Math.Min(InsertChunkSize, rows.Count - offset);
            var sql = new StringBuilder("INSERT INTO \"HistorySamples\" (\"SampleTime\", \"ModuleNo\", \"Temperature\", \"Humidity\") VALUES ");
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            for (int i = 0; i < count; i++)
            {
                var row = rows[offset + i];
                if (i > 0)
                {
                    sql.Append(',');
                }

                sql.Append($"(@t{i}, @m{i}, @tp{i}, @h{i})");
                cmd.Parameters.AddWithValue($"@t{i}", row.SampleTime);
                cmd.Parameters.AddWithValue($"@m{i}", row.ModuleNo);
                cmd.Parameters.AddWithValue($"@tp{i}", row.Temperature);
                cmd.Parameters.AddWithValue($"@h{i}", row.Humidity);
            }

            cmd.CommandText = sql.ToString();
            inserted += await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return inserted;
    }

    public async Task<IReadOnlyList<HistoryBucketRow>> QueryBucketsAsync(
        long fromUnix, long toUnix, int bucketSeconds, IReadOnlyList<int> moduleNos,
        CancellationToken cancellationToken = default)
    {
        var result = new List<HistoryBucketRow>();
        if (moduleNos.Count == 0 || bucketSeconds <= 0 || fromUnix >= toUnix)
        {
            return result;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT ""ModuleNo"",
       ""SampleTime"" / @bucket AS Bucket,
       AVG(""Temperature""), MIN(""Temperature""), MAX(""Temperature""),
       AVG(""Humidity""),    MIN(""Humidity""),    MAX(""Humidity""),
       COUNT(*)
FROM ""HistorySamples""
WHERE ""SampleTime"" >= @from AND ""SampleTime"" < @to AND " + BuildModuleInClause(cmd, moduleNos) + @"
GROUP BY ""ModuleNo"", ""SampleTime"" / @bucket
ORDER BY ""ModuleNo"", Bucket";
        cmd.Parameters.AddWithValue("@bucket", bucketSeconds);
        cmd.Parameters.AddWithValue("@from", fromUnix);
        cmd.Parameters.AddWithValue("@to", toUnix);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new HistoryBucketRow(
                reader.GetInt32(0),
                reader.GetInt64(1),
                reader.GetDouble(2),
                reader.GetDouble(3),
                reader.GetDouble(4),
                reader.GetDouble(5),
                reader.GetDouble(6),
                reader.GetDouble(7),
                reader.GetInt32(8)));
        }

        return result;
    }

    public async Task<IReadOnlyList<HistoryRawRow>> QueryRawAsync(
        long fromUnix, long toUnix, IReadOnlyList<int> moduleNos,
        CancellationToken cancellationToken = default)
    {
        var result = new List<HistoryRawRow>();
        if (moduleNos.Count == 0 || fromUnix >= toUnix)
        {
            return result;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT ""SampleTime"", ""ModuleNo"", ""Temperature"", ""Humidity""
FROM ""HistorySamples""
WHERE ""SampleTime"" >= @from AND ""SampleTime"" < @to AND " + BuildModuleInClause(cmd, moduleNos) + @"
ORDER BY ""SampleTime"" ASC, ""ModuleNo"" ASC";
        cmd.Parameters.AddWithValue("@from", fromUnix);
        cmd.Parameters.AddWithValue("@to", toUnix);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new HistoryRawRow(
                reader.GetInt64(0),
                reader.GetInt32(1),
                reader.GetDouble(2),
                reader.GetDouble(3)));
        }

        return result;
    }

    public async Task<IReadOnlyList<HistoryAlarmLogRow>> QueryAlarmLogsAsync(
        DateTime fromLocal, DateTime toLocal,
        CancellationToken cancellationToken = default)
    {
        var result = new List<HistoryAlarmLogRow>();

        // Logs.CreatedAt 由 EF 存为本地时间文本（yyyy-MM-dd HH:mm:ss.fffffff），按字典序范围过滤即可。
        string fromText = fromLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        string toText = toLocal.AddSeconds(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT ""Id"", ""Level"", ""Message"", ""CreatedAt""
FROM ""Logs""
WHERE ""Source"" = @source AND ""CreatedAt"" >= @from AND ""CreatedAt"" < @to
ORDER BY ""CreatedAt"" ASC, ""Id"" ASC";
        cmd.Parameters.AddWithValue("@source", AlarmLogSource);
        cmd.Parameters.AddWithValue("@from", fromText);
        cmd.Parameters.AddWithValue("@to", toText);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string timeText = reader.GetString(3);
            if (!TryParseLogTime(timeText, out var createdAt))
            {
                continue;
            }

            result.Add(new HistoryAlarmLogRow(
                reader.GetInt64(0),
                reader.GetInt32(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                createdAt));
        }

        return result;
    }

    public async Task<int> DeleteBeforeAsync(long cutoffUnix, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM \"HistorySamples\" WHERE \"SampleTime\" < @cutoff";
        cmd.Parameters.AddWithValue("@cutoff", cutoffUnix);
        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>构造 ModuleNo IN (...) 参数子句并绑定参数（调用方已添加主参数）。</summary>
    private static string BuildModuleInClause(SqliteCommand cmd, IReadOnlyList<int> moduleNos)
    {
        var names = new List<string>(moduleNos.Count);
        for (int i = 0; i < moduleNos.Count; i++)
        {
            string name = $"@mod{i}";
            names.Add(name);
            cmd.Parameters.AddWithValue(name, moduleNos[i]);
        }

        return "\"ModuleNo\" IN (" + string.Join(",", names) + ")";
    }

    /// <summary>解析 Logs.CreatedAt 文本为本地 DateTime（兼容毫秒位数不同与无小数秒的格式）。</summary>
    private static bool TryParseLogTime(string text, out DateTime value)
    {
        string[] formats =
        {
            "yyyy-MM-dd HH:mm:ss.fffffff",
            "yyyy-MM-dd HH:mm:ss.ffffff",
            "yyyy-MM-dd HH:mm:ss.fff",
            "yyyy-MM-dd HH:mm:ss",
        };

        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
        {
            return true;
        }

        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }
}
