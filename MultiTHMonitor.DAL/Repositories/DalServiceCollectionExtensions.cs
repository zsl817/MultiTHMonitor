using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MultiTHMonitor.Core.Configs;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.DAL.Repositories;

/// <summary>
/// DAL 层依赖注入注册扩展：统一注册 SQLite 上下文与泛型仓储。
/// </summary>
public static class DalServiceCollectionExtensions
{
    /// <summary>
    /// 注册数据访问层服务。连接串从配置文件（AppConfiguration.ConnectionStrings）读取。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="ensureCreated">是否在启动时自动建库（开发/单机场景常用）。</param>
    public static IServiceCollection AddDal(
        this IServiceCollection services,
        bool ensureCreated = true)
    {
        // 从配置文件读取数据库连接配置（含账号密码）。
        var connectionConfig = AppConfiguration.ConnectionStrings;

        // 以单例注册上下文：SQLite 单文件场景下共享一个连接工厂，避免多上下文竞争。
        services.AddDbContext<MonitorDbContext>(
            options => options.UseSqlite(BuildConnectionString(connectionConfig)),
            contextLifetime: ServiceLifetime.Singleton,
            optionsLifetime: ServiceLifetime.Singleton);

        // 泛型仓储：开放泛型注册，任意实体均可解析 IRepository<T>。
        services.AddSingleton(typeof(IRepository<>), typeof(Repository<>));

        // 历史趋势仓储：基于原生 SQL 的批量写入 / 分桶聚合 / 过期清理（独立连接，与 EF 上下文互不干扰）。
        services.AddSingleton<IHistoryRepository, HistoryRepository>();

        if (ensureCreated)
        {
            // 启动时自动建库：数据库文件不存在时创建；文件已存在则跳过（不新增表、不改结构）。
            // 实体/表结构变更后，手动删除 .db 文件，下次启动即按当前模型重建。
            using var initContext = new MonitorDbContext(connectionConfig);
            initContext.Database.EnsureCreated();
        }

        // 兼容旧库补丁：与 EnsureCreated 开关无关，每次启动都执行，保证已有库自动补齐新增表/字段。
        using (var patchContext = new MonitorDbContext(connectionConfig))
        {
            // 补齐日志表及操作人员字段（EnsureCreated 不会修改已存在的库结构）。
            EnsureLogSchema(patchContext);

            // 补齐配方主表 Recipes 与子表 RecipeItems。
            EnsureRecipeSchema(patchContext);

            // 补齐历史采样表 HistorySamples 及索引。
            EnsureHistorySchema(patchContext);

            // SQLite 并发优化：WAL 允许读写并行，busy_timeout 在写锁竞争时等待而非立即报 database is locked。
            EnsureSqlitePragmas(patchContext);
        }

        return services;
    }

    /// <summary>
    /// 启用 SQLite WAL 日志模式与写锁等待超时（旧库首次启动时生效并持久化在库文件中）。
    /// 历史采样落盘（独立连接）与 EF 日志/业务写入并发时，避免读写互相阻塞导致 database is locked。
    /// </summary>
    private static void EnsureSqlitePragmas(MonitorDbContext context)
    {
        try
        {
            var connection = context.Database.GetDbConnection();
            connection.Open();
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
                cmd.ExecuteNonQuery();
            }
            finally
            {
                connection.Close();
            }
        }
        catch
        {
            // 优化项失败不影响程序启动
        }
    }

    /// <summary>
    /// 保证历史采样表 HistorySamples 及索引存在（旧库启动时平滑建表，失败不影响启动流程）。
    /// </summary>
    private static void EnsureHistorySchema(MonitorDbContext context)
    {
        try
        {
            var connection = context.Database.GetDbConnection();
            connection.Open();
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS ""HistorySamples"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_HistorySamples"" PRIMARY KEY AUTOINCREMENT,
    ""SampleTime"" INTEGER NOT NULL,
    ""ModuleNo"" INTEGER NOT NULL,
    ""Temperature"" REAL NOT NULL,
    ""Humidity"" REAL NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_HistorySamples_ModuleNo_SampleTime"" ON ""HistorySamples"" (""ModuleNo"", ""SampleTime"");
CREATE INDEX IF NOT EXISTS ""IX_HistorySamples_SampleTime"" ON ""HistorySamples"" (""SampleTime"");";
                cmd.ExecuteNonQuery();
            }
            finally
            {
                connection.Close();
            }
        }
        catch
        {
            // 兼容补丁失败不影响程序启动
        }
    }

    /// <summary>
    /// 保证配方主表 Recipes 与子表 RecipeItems 存在（旧库启动时平滑建表，失败不影响启动流程）。
    /// </summary>
    private static void EnsureRecipeSchema(MonitorDbContext context)
    {
        try
        {
            var connection = context.Database.GetDbConnection();
            connection.Open();
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS ""Recipes"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Recipes"" PRIMARY KEY AUTOINCREMENT,
    ""Name"" TEXT NOT NULL,
    ""Description"" TEXT NOT NULL,
    ""IsEnabled"" INTEGER NOT NULL,
    ""CreatedAt"" TEXT NOT NULL,
    ""UpdatedAt"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_Recipes_Name"" ON ""Recipes"" (""Name"");
CREATE TABLE IF NOT EXISTS ""RecipeItems"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_RecipeItems"" PRIMARY KEY AUTOINCREMENT,
    ""RecipeId"" INTEGER NOT NULL,
    ""ModuleNo"" INTEGER NOT NULL,
    ""StationName"" TEXT NOT NULL,
    ""TempHighLimit"" REAL NOT NULL,
    ""TempLowLimit"" REAL NOT NULL,
    ""HumiHighLimit"" REAL NOT NULL,
    ""HumiLowLimit"" REAL NOT NULL,
    ""TempAlarmEnabled"" INTEGER NOT NULL,
    ""HumiAlarmEnabled"" INTEGER NOT NULL,
    CONSTRAINT ""FK_RecipeItems_Recipes_RecipeId"" FOREIGN KEY (""RecipeId"") REFERENCES ""Recipes"" (""Id"") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ""IX_RecipeItems_RecipeId"" ON ""RecipeItems"" (""RecipeId"");";
                cmd.ExecuteNonQuery();
            }
            finally
            {
                connection.Close();
            }
        }
        catch
        {
            // 兼容补丁失败不影响程序启动
        }
    }

    /// <summary>
    /// 保证日志表存在且包含操作人员字段（OperatorId / OperatorName）。
    /// 旧版本数据库启动时平滑升级，失败不影响启动流程。
    /// </summary>
    private static void EnsureLogSchema(MonitorDbContext context)
    {
        try
        {
            var connection = context.Database.GetDbConnection();
            connection.Open();
            try
            {
                var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "PRAGMA table_info(\"Logs\")";
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        columns.Add(reader.GetString(1));
                    }
                }

                using var alter = connection.CreateCommand();
                if (columns.Count == 0)
                {
                    // 旧库还没有日志表：按当前实体模型建表
                    alter.CommandText = @"
CREATE TABLE IF NOT EXISTS ""Logs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Logs"" PRIMARY KEY AUTOINCREMENT,
    ""Level"" INTEGER NOT NULL,
    ""Message"" TEXT NOT NULL,
    ""Source"" TEXT NOT NULL,
    ""OperatorId"" INTEGER NULL,
    ""OperatorName"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ""IX_Logs_CreatedAt"" ON ""Logs"" (""CreatedAt"");";
                    alter.ExecuteNonQuery();
                    return;
                }

                if (!columns.Contains("OperatorId"))
                {
                    alter.CommandText = "ALTER TABLE \"Logs\" ADD COLUMN \"OperatorId\" INTEGER NULL";
                    alter.ExecuteNonQuery();
                }

                if (!columns.Contains("OperatorName"))
                {
                    alter.CommandText = "ALTER TABLE \"Logs\" ADD COLUMN \"OperatorName\" TEXT NOT NULL DEFAULT ''";
                    alter.ExecuteNonQuery();
                }
            }
            finally
            {
                connection.Close();
            }
        }
        catch
        {
            // 兼容补丁失败不影响程序启动
        }
    }

    internal static string BuildConnectionString(ConnectionStringsConfig config)
    {
        var path = string.IsNullOrWhiteSpace(config.DataSource)
            ? Core.Constants.AppConst.DefaultDatabasePath
            : config.DataSource;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
        {
            DataSource = path,
            Password = string.IsNullOrEmpty(config.Password) ? string.Empty : config.Password,
            DefaultTimeout = 30,
        }.ToString();
    }
}
