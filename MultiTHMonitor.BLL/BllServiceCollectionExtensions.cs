using Microsoft.Extensions.DependencyInjection;
using MultiTHMonitor.BLL.Initializers;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.BLL.Services;
using MultiTHMonitor.Communication.Modbus;

namespace MultiTHMonitor.BLL;

/// <summary>
/// BLL 层依赖注入注册扩展。
/// </summary>
public static class BllServiceCollectionExtensions
{
    public static IServiceCollection AddBll(this IServiceCollection services)
    {
        services.AddSingleton<IMonitorService, MonitorService>();
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<IMenuService, MenuService>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IDeviceService, DeviceService>();
        services.AddSingleton<IGroupService, GroupService>();
        services.AddSingleton<IVariableService, VariableService>();
        // 当前登录用户会话（登录后写入，日志服务自动取操作人）
        services.AddSingleton<ICurrentUserService, CurrentUserService>();
        services.AddSingleton<ILogService, LogService>();
        // 报警信息日志服务（单例）：记录设备高低限超限与恢复
        services.AddSingleton<IAlarmLogService, AlarmLogService>();

        // 配方管理服务（单例）：配方主/子表增删改查，启用配方写入 PLC
        services.AddSingleton<IRecipeService, RecipeService>();

        // 历史趋势服务（单例）：采样记录落库、分桶聚合查询、报警事件解析与 CSV 导出
        services.AddSingleton<IHistoryService, HistoryService>();

        // Modbus TCP 通信客户端（单例，保存配置时建立连接、取消配置时断开）
        services.AddSingleton<IModbusTcpClient, ModbusTcpClient>();

        // 实时采集服务（单例）：连接成功后自动轮询保持寄存器并解析推送
        services.AddSingleton<IModbusAcquisitionService, ModbusAcquisitionService>();

        services.AddSingleton<DatabaseInitializer>();
        return services;
    }
}
