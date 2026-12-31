using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Initializers;

/// <summary>
/// 数据库初始化器：首次启动时生成基础数据（菜单、管理员、演示账号与四季配方）。
/// 所有种子逻辑均幂等，可重复调用；已有数据不会被覆盖或重复插入。
/// </summary>
public class DatabaseInitializer
{
    private readonly IUserService _userService;
    private readonly IMenuService _menuService;
    private readonly IRecipeService _recipeService;
    private readonly IDeviceService _deviceService;
    private readonly IGroupService _groupService;
    private readonly IVariableService _variableService;

    public DatabaseInitializer(
        IUserService userService,
        IMenuService menuService,
        IRecipeService recipeService,
        IDeviceService deviceService,
        IGroupService groupService,
        IVariableService variableService)
    {
        _userService = userService;
        _menuService = menuService;
        _recipeService = recipeService;
        _deviceService = deviceService;
        _groupService = groupService;
        _variableService = variableService;
    }

    /// <summary>初始化种子数据（幂等，可重复调用）。</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await SeedMenusAsync(cancellationToken).ConfigureAwait(false);
        await SeedAdminAsync(cancellationToken).ConfigureAwait(false);
        await SeedDemoUsersAsync(cancellationToken).ConfigureAwait(false);
        await SeedCommConfigAsync(cancellationToken).ConfigureAwait(false);
        await SeedSeasonRecipesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>种子菜单数据。</summary>
    private async Task SeedMenusAsync(CancellationToken cancellationToken)
    {
        var existing = await _menuService.GetAllAsync(cancellationToken).ConfigureAwait(false);
        if (existing.Count > 0)
        {
            // 清理历史版本遗留的「系统日志」独立菜单（日志已改为集中监控页展示 + 用户管理弹窗查看）
            var obsolete = existing.FirstOrDefault(m => m.MenuCode == "Log");
            if (obsolete is not null)
            {
                await _menuService.DeleteAsync(obsolete.Id, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        var menus = new[]
        {
            new MenuEntity { MenuCode = "Monitor", Name = "集中监控", SortOrder = 1 },
            new MenuEntity { MenuCode = "Config",  Name = "参数设置", SortOrder = 2 },
            new MenuEntity { MenuCode = "Recipe",  Name = "配方管理", SortOrder = 3 },
            new MenuEntity { MenuCode = "Alarm",   Name = "报警查询", SortOrder = 4 },
            new MenuEntity { MenuCode = "Trend",   Name = "历史趋势", SortOrder = 5 },
            new MenuEntity { MenuCode = "User",    Name = "用户管理", SortOrder = 6 },
        };

        foreach (var menu in menus)
        {
            await _menuService.CreateAsync(menu, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>种子默认超级管理员账号 admin/admin。</summary>
    private async Task SeedAdminAsync(CancellationToken cancellationToken)
    {
        var admin = await _userService.GetByUserNameAsync("admin", cancellationToken).ConfigureAwait(false);
        if (admin is not null)
        {
            return;
        }

        await _userService.CreateAsync(new UserEntity
        {
            UserName = "admin",
            Password = "admin",
            DisplayName = "管理员",
            UserType = UserType.SuperAdmin,
            IsEnabled = true,
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 种子演示账号 operator / viewer（仅当账号不存在时创建），用于验证不同菜单权限看到的页面差异：
    /// operator 可见集中监控、配方管理、报警查询、历史趋势；viewer 仅可见报警查询、历史趋势。
    /// </summary>
    private async Task SeedDemoUsersAsync(CancellationToken cancellationToken)
    {
        var menus = await _menuService.GetAllAsync(cancellationToken).ConfigureAwait(false);
        var menuMap = menus
            .GroupBy(m => m.MenuCode)
            .ToDictionary(g => g.Key, g => g.First().Id);

        var demos = new[]
        {
            (UserName: "operator", DisplayName: "值班员", Remark: "现场值班：集中监控、配方下发、报警查询与历史趋势",
                Codes: new[] { "Monitor", "Recipe", "Alarm", "Trend" }),
            (UserName: "viewer", DisplayName: "查看员", Remark: "只读查看：报警查询与历史趋势",
                Codes: new[] { "Alarm", "Trend" }),
        };

        foreach (var demo in demos)
        {
            var existing = await _userService.GetByUserNameAsync(demo.UserName, cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                continue;
            }

            var menuIds = demo.Codes
                .Where(menuMap.ContainsKey)
                .Select(code => menuMap[code])
                .ToList();

            await _userService.CreateAsync(new UserEntity
            {
                UserName = demo.UserName,
                Password = "123456",
                DisplayName = demo.DisplayName,
                UserType = UserType.Normal,
                IsEnabled = true,
                Remark = demo.Remark,
            }, menuIds, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 种子春夏秋冬四套基础配方（仅当配方表为空时创建）。
    /// 温度高/低限基准与站点微调：2#、5# 偏高，3#、6# 偏低；湿度高/低限按站点偏移 0~±5%。
    /// 配方默认未启用，需在配方管理页手动点击「启用并写入 PLC」。
    /// </summary>
    private async Task SeedSeasonRecipesAsync(CancellationToken cancellationToken)
    {
        var existing = await _recipeService.GetRecipesAsync(cancellationToken).ConfigureAwait(false);
        if (existing.Count > 0)
        {
            return;
        }

        // (名称, 说明, 温度上限, 温度下限, 湿度上限, 湿度下限)
        var seasons = new[]
        {
            ("春季配方", "春季：气温回升、湿度适中，温度 18~26℃、湿度 45~75%，温湿度报警均启用", 26.0, 18.0, 75.0, 45.0),
            ("夏季配方", "夏季：高温高湿，温度 22~32℃、湿度 55~85%，温湿度报警均启用", 32.0, 22.0, 85.0, 55.0),
            ("秋季配方", "秋季：凉爽干燥，温度 15~25℃、湿度 35~70%，温湿度报警均启用", 25.0, 15.0, 70.0, 35.0),
            ("冬季配方", "冬季：低温干燥，温度 10~20℃、湿度 25~60%，温湿度报警均启用", 20.0, 10.0, 60.0, 25.0),
        };

        double[] tempOffset = { 0.0, 1.0, -1.0, 0.0, 1.0, -1.0 };
        double[] humiOffset = { 0.0, 5.0, -5.0, 3.0, -3.0, 0.0 };

        foreach (var (name, description, tempHigh, tempLow, humiHigh, humiLow) in seasons)
        {
            var items = new List<RecipeItemEntity>();
            for (int i = 0; i < 6; i++)
            {
                int moduleNo = i + 1;
                items.Add(new RecipeItemEntity
                {
                    ModuleNo = moduleNo,
                    StationName = $"{moduleNo}#站点",
                    TempHighLimit = Math.Round(tempHigh + tempOffset[i], 1),
                    TempLowLimit = Math.Round(tempLow + tempOffset[i], 1),
                    HumiHighLimit = Math.Round(humiHigh + humiOffset[i], 1),
                    HumiLowLimit = Math.Round(humiLow + humiOffset[i], 1),
                    TempAlarmEnabled = true,
                    HumiAlarmEnabled = true,
                });
            }

            await _recipeService.SaveAsync(new RecipeEntity
            {
                Name = name,
                Description = description,
            }, items, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 种子默认采集配置（仅当设备表为空时创建）：模拟从站 127.0.0.10:502、保持寄存器通信组与 86 个变量，
    /// 变量地址与《ModbusSlave_地址数据表》保持一致，使全新环境开箱即可采集。
    /// </summary>
    private async Task SeedCommConfigAsync(CancellationToken cancellationToken)
    {
        var devices = await _deviceService.GetAllAsync(cancellationToken).ConfigureAwait(false);
        if (devices.Count > 0)
        {
            return;
        }

        var device = await _deviceService.CreateAsync(new DeviceEntity
        {
            DeviceNo = "127.0.0.10",
            Name = "默认采集设备",
            Address = "127.0.0.10:502",
            IsEnabled = true,
            IsDefault = true,
            Remark = "Modbus TCP 模拟从站（mbslave）",
        }, cancellationToken).ConfigureAwait(false);

        var group = await _groupService.CreateAsync(new GroupEntity
        {
            GroupName = "实时数据",
            DeviceId = device.Id,
            DeviceName = device.Name,
            Start = 0,
            Length = 120,
            StoreArea = "保持寄存器(4x)",
            Remark = "地址 40001~40120，保持寄存器",
        }, cancellationToken).ConfigureAwait(false);

        foreach (var variable in BuildDefaultVariables(group.Id, group.GroupName))
        {
            await _variableService.CreateAsync(variable, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>构造默认 86 个变量定义（与地址数据表 / 模拟环境.mbs 对应）。</summary>
    private static List<VariableEntity> BuildDefaultVariables(long groupId, string groupName)
    {
        var list = new List<VariableEntity>();
        VariableEntity Add(string name, ushort start, string type, float scale = 1.0f, int bit = 0)
        {
            var entity = new VariableEntity
            {
                VariableName = name,
                Start = start,
                DataType = type,
                Scale = scale,
                Offset = 0.0f,
                OffsetOrLength = bit,
                GroupId = groupId,
                GroupName = groupName,
            };
            list.Add(entity);
            return entity;
        }

        // 1) 实时温湿度（Short ×0.1）：模块1温度/湿度 ~ 模块6温度/湿度，地址 0~11
        for (int m = 1; m <= 6; m++)
        {
            Add($"模块{m}温度", (ushort)((m - 1) * 2), "Short", 0.1f);
            Add($"模块{m}湿度", (ushort)((m - 1) * 2 + 1), "Short", 0.1f);
        }

        // 2) 报警状态字（地址 24~29，按位解析）：温度高 / 温度低 / 湿度高 / 湿度低 / 异常
        for (int m = 1; m <= 6; m++)
        {
            ushort start = (ushort)(23 + m);
            Add($"模块{m}温度高", start, "Bool", 1.0f, 0);
            Add($"模块{m}温度低", start, "Bool", 1.0f, 1);
            Add($"模块{m}湿度高", start, "Bool", 1.0f, 2);
            Add($"模块{m}湿度低", start, "Bool", 1.0f, 3);
            Add($"模块{m}异常", start, "Bool", 1.0f, 4);
        }

        // 3) 高低限值（Short ×0.1）：每模块 4 个，地址 36~59
        for (int m = 1; m <= 6; m++)
        {
            ushort baseAddr = (ushort)(36 + (m - 1) * 4);
            Add($"模块{m}温度高限", baseAddr, "Short", 0.1f);
            Add($"模块{m}温度低限", (ushort)(baseAddr + 1), "Short", 0.1f);
            Add($"模块{m}湿度高限", (ushort)(baseAddr + 2), "Short", 0.1f);
            Add($"模块{m}湿度低限", (ushort)(baseAddr + 3), "Short", 0.1f);
        }

        // 4) 温湿度报警启用（Bool，独立寄存器）：模块1~3 地址 74~79，模块4~6 地址 90~95
        for (int m = 1; m <= 6; m++)
        {
            ushort baseAddr = m <= 3 ? (ushort)(74 + (m - 1) * 2) : (ushort)(90 + (m - 4) * 2);
            Add($"模块{m}温度报警启用", baseAddr, "Bool");
            Add($"模块{m}湿度报警启用", (ushort)(baseAddr + 1), "Bool");
        }

        // 5) 设备串口 / 网络参数：地址 107~114
        Add("串口站地址", 107, "UInt16");
        Add("串口波特率", 108, "UInt16");
        Add("IP地址-1", 109, "UInt16");
        Add("IP地址-2", 110, "UInt16");
        Add("IP地址-3", 111, "UInt16");
        Add("IP地址-4", 112, "UInt16");
        Add("以太网端口号", 113, "UInt16");
        Add("以太网参数写入确认", 114, "UInt16");

        return list;
    }
}
