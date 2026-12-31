using System.IO;
using System.Text.Json;

namespace MultiTHMonitor.Core.Configs;

/// <summary>
/// 应用配置总入口：统一负责加载与解析主项目下的 appsettings.json，
/// 对外暴露各配置节（数据库、种子数据等）。
/// <para>
/// 后续新增配置项只需两步：
/// 1. 在 appsettings.json 中新增一个节点；
/// 2. 在本类中新增一个对应的配置模型类 + 一个懒加载属性，复用 <see cref="Load{T}(string)"/> 即可。
/// </para>
/// </summary>
public static class AppConfiguration
{
    /// <summary>配置文件名（位于程序运行目录，exe 同级）。</summary>
    private const string ConfigFileName = "appsettings.json";

    /// <summary>顶层 JSON 文档缓存（懒加载一次）。</summary>
    private static JsonElement? _root;

    /// <summary>反序列化选项：跳过注释。</summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    // ===== 各配置节 =====

    /// <summary>数据库初始化配置。</summary>
    public static DatabaseConfig Database => Load<DatabaseConfig>("Database");

    /// <summary>数据库连接串配置。</summary>
    public static ConnectionStringsConfig ConnectionStrings => Load<ConnectionStringsConfig>("ConnectionStrings");

    /// <summary>历史趋势记录配置。</summary>
    public static HistoryConfig History => Load<HistoryConfig>("History");

    // ===== 统一解析逻辑（后续新增配置节直接复用） =====

    /// <summary>
    /// 读取指定节点并反序列化为配置对象。
    /// 节点缺失、文件缺失或解析失败时返回默认实例（不阻塞启动）。
    /// </summary>
    /// <typeparam name="T">配置模型类型。</typeparam>
    /// <param name="section">JSON 节点名，如 "Database"。</param>
    private static T Load<T>(string section) where T : new()
    {
        var root = GetRoot();
        if (root is null)
        {
            return new T();
        }

        try
        {
            if (root.Value.TryGetProperty(section, out var node))
            {
                var result = node.Deserialize<T>(Options);
                if (result is not null)
                {
                    return result;
                }
            }
        }
        catch
        {
            // 解析失败回退默认值，保证应用可启动。
        }

        return new T();
    }

    /// <summary>读取并缓存顶层 JSON 文档。</summary>
    private static JsonElement? GetRoot()
    {
        if (_root is not null)
        {
            return _root;
        }

        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, ConfigFileName);
            if (!File.Exists(path))
            {
                return null;
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
            });
            _root = doc.RootElement.Clone();
        }
        catch
        {
            // 文件读取或解析失败时返回 null，由 Load 回退默认值。
        }

        return _root;
    }
}
