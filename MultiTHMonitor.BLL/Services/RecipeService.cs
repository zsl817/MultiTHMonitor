using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Communication.Modbus;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 配方管理服务实现：
/// <para>· 主表 Recipes 存配方名称 / 说明 / 启用标记，子表 RecipeItems 存 6 个站点的高低限与报警启用；</para>
/// <para>· 所有寄存器地址均来自变量表（模块N温度高限 / 温度低限 / 湿度高限 / 湿度低限 / 温度报警启用 / 湿度报警启用），不写死地址；</para>
/// <para>· 启用配方时按变量表换算后逐项写入（06H 预置单寄存器），全部成功才标记启用并自动停用其它配方。</para>
/// </summary>
public sealed class RecipeService : IRecipeService
{
    private readonly IRepository<RecipeEntity> _recipeRepository;
    private readonly IRepository<RecipeItemEntity> _itemRepository;
    private readonly IVariableService _variableService;
    private readonly IModbusTcpClient _modbusTcp;

    /// <summary>串行化配方写入 / 写入 PLC 操作，避免并发修改子表或交错写寄存器。</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    public RecipeService(
        IRepository<RecipeEntity> recipeRepository,
        IRepository<RecipeItemEntity> itemRepository,
        IVariableService variableService,
        IModbusTcpClient modbusTcp)
    {
        _recipeRepository = recipeRepository;
        _itemRepository = itemRepository;
        _variableService = variableService;
        _modbusTcp = modbusTcp;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RecipeEntity>> GetRecipesAsync(CancellationToken cancellationToken = default)
        => (await _recipeRepository.FindAsync(orderBy: q => q.OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id), cancellationToken: cancellationToken).ConfigureAwait(false))
            .ToList();

    /// <inheritdoc />
    public async Task<RecipeEntity?> GetRecipeAsync(long id, CancellationToken cancellationToken = default)
    {
        var recipe = (await _recipeRepository.FindAsync(x => x.Id == id, cancellationToken: cancellationToken).ConfigureAwait(false))
            .FirstOrDefault();
        if (recipe is null)
        {
            return null;
        }

        recipe.Items = (await _itemRepository.FindAsync(x => x.RecipeId == id, cancellationToken: cancellationToken).ConfigureAwait(false))
            .OrderBy(x => x.ModuleNo)
            .ToList();
        return recipe;
    }

    /// <inheritdoc />
    public async Task<RecipeEntity> SaveAsync(RecipeEntity recipe, IReadOnlyList<RecipeItemEntity> items, CancellationToken cancellationToken = default)
    {
        var name = (recipe.Name ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw new InvalidOperationException("配方名称不能为空");
        }

        if (name.Length > 50)
        {
            throw new InvalidOperationException("配方名称不能超过 50 个字符");
        }

        var description = (recipe.Description ?? string.Empty).Trim();
        if (description.Length > 200)
        {
            throw new InvalidOperationException("配方说明不能超过 200 个字符");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var all = await _recipeRepository.GetAllAsync(cancellationToken).ConfigureAwait(false);
            if (all.Any(r => r.Id != recipe.Id && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"配方名称「{name}」已存在，请换一个名称");
            }

            var now = DateTime.Now;
            long recipeId = recipe.Id;

            if (recipeId <= 0)
            {
                // 新建：默认未启用，需用户手动点击启用后才写入 PLC
                var entity = new RecipeEntity
                {
                    Name = name,
                    Description = description,
                    IsEnabled = false,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                await _recipeRepository.AddAsync(entity, cancellationToken).ConfigureAwait(false);
                await _recipeRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                recipeId = entity.Id;
            }
            else
            {
                var existing = await _recipeRepository.GetByIdAsync(recipeId, cancellationToken).ConfigureAwait(false);
                if (existing is null)
                {
                    throw new InvalidOperationException("配方不存在或已被删除");
                }

                existing.Name = name;
                existing.Description = description;
                existing.UpdatedAt = now;
                await _recipeRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                // 覆盖旧子表：按主键逐条删除（避免游离实体与已跟踪实体冲突）
                var oldItems = await _itemRepository.FindAsync(x => x.RecipeId == recipeId, cancellationToken: cancellationToken).ConfigureAwait(false);
                foreach (var old in oldItems)
                {
                    _itemRepository.Remove(old.Id);
                }

                await _itemRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            var newItems = items
                .OrderBy(i => i.ModuleNo)
                .Select(i => new RecipeItemEntity
                {
                    RecipeId = recipeId,
                    ModuleNo = i.ModuleNo,
                    StationName = string.IsNullOrWhiteSpace(i.StationName) ? $"{i.ModuleNo}#站点" : i.StationName.Trim(),
                    TempHighLimit = i.TempHighLimit,
                    TempLowLimit = i.TempLowLimit,
                    HumiHighLimit = i.HumiHighLimit,
                    HumiLowLimit = i.HumiLowLimit,
                    TempAlarmEnabled = i.TempAlarmEnabled,
                    HumiAlarmEnabled = i.HumiAlarmEnabled,
                })
                .ToList();

            if (newItems.Count > 0)
            {
                _itemRepository.AddRange(newItems);
                await _itemRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            var saved = await GetRecipeAsync(recipeId, cancellationToken).ConfigureAwait(false);
            return saved ?? throw new InvalidOperationException("保存配方失败");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var items = await _itemRepository.FindAsync(x => x.RecipeId == id, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (items.Count > 0)
            {
                foreach (var item in items)
                {
                    _itemRepository.Remove(item.Id);
                }

                await _itemRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            _recipeRepository.Remove(id);
            await _recipeRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<RecipeApplyResult> ApplyToPlcAsync(long id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ApplyCoreAsync(id, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<RecipeApplyResult> EnableAsync(long id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var recipe = (await _recipeRepository.FindAsync(x => x.Id == id, cancellationToken: cancellationToken).ConfigureAwait(false))
                .FirstOrDefault();
            if (recipe is null)
            {
                return RecipeApplyResult.Fail("配方不存在或已被删除");
            }

            // 先写 PLC，全部写入成功后才切换启用标记
            var apply = await ApplyCoreAsync(id, cancellationToken).ConfigureAwait(false);
            if (!apply.Success)
            {
                return apply;
            }

            var now = DateTime.Now;
            var all = await _recipeRepository.GetAllAsync(cancellationToken).ConfigureAwait(false);
            foreach (var r in all)
            {
                bool shouldEnable = r.Id == id;
                if (r.IsEnabled == shouldEnable)
                {
                    continue;
                }

                // GetByIdAsync 基于 Find，返回的始终是上下文中的同一实例，避免跟踪冲突
                var tracked = await _recipeRepository.GetByIdAsync(r.Id, cancellationToken).ConfigureAwait(false);
                if (tracked is null)
                {
                    continue;
                }

                tracked.IsEnabled = shouldEnable;
                tracked.UpdatedAt = now;
            }

            await _recipeRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return apply;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task DisableAsync(long id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var tracked = await _recipeRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
            if (tracked is null || !tracked.IsEnabled)
            {
                return;
            }

            tracked.IsEnabled = false;
            tracked.UpdatedAt = DateTime.Now;
            await _recipeRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    // ============================ 写入 PLC ============================

    /// <summary>一次待写入的寄存器项。</summary>
    /// <param name="Label">中文说明（用于失败提示），如“1#站点温度高限”。</param>
    /// <param name="Variable">变量定义（提供寄存器地址 / 数据类型 / 位偏移）。</param>
    /// <param name="Value">待写入的原始值（Bool 时 0/1）。</param>
    /// <param name="IsBool">是否 Bool 变量（位偏移大于 0 时需读改写）。</param>
    private sealed record PlannedWrite(string Label, VariableEntity Variable, ushort Value, bool IsBool);

    /// <summary>执行写入计划：先校验变量与换算，全部通过后逐项写入 PLC。</summary>
    private async Task<RecipeApplyResult> ApplyCoreAsync(long id, CancellationToken cancellationToken)
    {
        if (!_modbusTcp.IsConnected)
        {
            return RecipeApplyResult.Fail("未连接 PLC，无法写入配方");
        }

        var items = (await _itemRepository.FindAsync(x => x.RecipeId == id, cancellationToken: cancellationToken).ConfigureAwait(false))
            .OrderBy(x => x.ModuleNo)
            .ToList();
        if (items.Count == 0)
        {
            return RecipeApplyResult.Fail("配方没有站点参数，无法写入 PLC");
        }

        var variables = await _variableService.GetAllAsync(cancellationToken).ConfigureAwait(false);
        var map = new Dictionary<string, VariableEntity>(StringComparer.Ordinal);
        foreach (var v in variables)
        {
            map.TryAdd(v.VariableName, v);
        }

        // 1) 生成写入计划（变量缺失 / 换算失败时直接返回，不做任何写入）
        var plan = new List<PlannedWrite>();

        bool AddLimit(int moduleNo, string stationName, string suffix, string label, double value, out string error)
        {
            var name = $"模块{moduleNo}{suffix}";
            if (!map.TryGetValue(name, out var variable))
            {
                error = $"变量表中未找到「{name}」";
                return false;
            }

            var raw = ConvertToRaw(variable, value, out var convError);
            if (raw is null)
            {
                error = $"{stationName}{label} 无法换算：{convError}";
                return false;
            }

            plan.Add(new PlannedWrite($"{stationName}{label}", variable, raw.Value, false));
            error = string.Empty;
            return true;
        }

        bool AddBool(int moduleNo, string stationName, string suffix, string label, bool value, out string error)
        {
            var name = $"模块{moduleNo}{suffix}";
            if (!map.TryGetValue(name, out var variable))
            {
                error = $"变量表中未找到「{name}」";
                return false;
            }

            plan.Add(new PlannedWrite($"{stationName}{label}", variable, value ? (ushort)1 : (ushort)0, true));
            error = string.Empty;
            return true;
        }

        foreach (var item in items)
        {
            if (!AddLimit(item.ModuleNo, item.StationName, "温度高限", "温度高限", item.TempHighLimit, out var err)
                || !AddLimit(item.ModuleNo, item.StationName, "温度低限", "温度低限", item.TempLowLimit, out err)
                || !AddLimit(item.ModuleNo, item.StationName, "湿度高限", "湿度高限", item.HumiHighLimit, out err)
                || !AddLimit(item.ModuleNo, item.StationName, "湿度低限", "湿度低限", item.HumiLowLimit, out err)
                || !AddBool(item.ModuleNo, item.StationName, "温度报警启用", "温度报警启用", item.TempAlarmEnabled, out err)
                || !AddBool(item.ModuleNo, item.StationName, "湿度报警启用", "湿度报警启用", item.HumiAlarmEnabled, out err))
            {
                return RecipeApplyResult.Fail(err);
            }
        }

        // 2) 逐项写入（后台线程执行，避免阻塞 UI）；整个写入计划持有 PLC 写闸门，
        //    与参数设置页的手工写入互斥，避免配方只写了一半被单点写入覆盖
        int written = 0;
        await PlcWriteGate.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var write in plan)
            {
                cancellationToken.ThrowIfCancellationRequested();
                bool ok = await Task.Run(() => ExecuteWrite(write), CancellationToken.None).ConfigureAwait(false);
                if (!ok)
                {
                    return RecipeApplyResult.Fail(
                        $"写入「{write.Label}」失败（寄存器 {write.Variable.Start}），已写入 {written}/{plan.Count} 个参数",
                        written,
                        plan.Count);
                }

                written++;
            }
        }
        finally
        {
            PlcWriteGate.Gate.Release();
        }

        return RecipeApplyResult.Ok(written);
    }

    /// <summary>执行单项写入：限值直接 06H 写寄存器；Bool 变量位偏移为 0 直接写 0/1，大于 0 时读寄存器按位改再写回。</summary>
    private bool ExecuteWrite(PlannedWrite write)
    {
        if (!write.IsBool)
        {
            return _modbusTcp.WriteSingleRegister(write.Variable.Start, write.Value);
        }

        bool flag = write.Value != 0;
        int bit = write.Variable.OffsetOrLength;
        if (bit <= 0)
        {
            return _modbusTcp.WriteSingleRegister(write.Variable.Start, flag ? (ushort)1 : (ushort)0);
        }

        byte[]? bytes = _modbusTcp.ReadOutputRegisters(write.Variable.Start, 1);
        if (bytes is null || bytes.Length < 2)
        {
            return false;
        }

        ushort current = (ushort)((bytes[0] << 8) | bytes[1]);
        ushort mask = (ushort)(1 << bit);
        ushort updated = flag ? (ushort)(current | mask) : (ushort)(current & ~mask);
        return _modbusTcp.WriteSingleRegister(write.Variable.Start, updated);
    }

    /// <summary>把工程值按变量的比例 / 偏移换算成寄存器原始值，并校验数据类型范围。</summary>
    private static ushort? ConvertToRaw(VariableEntity variable, double engineeringValue, out string error)
    {
        error = string.Empty;

        double scale = variable.Scale == 0 ? 1d : variable.Scale;
        double raw = Math.Round((engineeringValue - variable.Offset) / scale, MidpointRounding.AwayFromZero);

        string type = variable.DataType?.Trim() ?? string.Empty;

        if (type.Equals("Short", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Int16", StringComparison.OrdinalIgnoreCase))
        {
            if (raw < short.MinValue || raw > short.MaxValue)
            {
                error = $"数值超出 Short 可写范围（原始值 {short.MinValue} ~ {short.MaxValue}）";
                return null;
            }

            return unchecked((ushort)(short)raw);
        }

        if (type.Equals("UInt16", StringComparison.OrdinalIgnoreCase)
            || type.Equals("UShort", StringComparison.OrdinalIgnoreCase))
        {
            if (raw < 0 || raw > ushort.MaxValue)
            {
                error = "数值超出 UInt16 可写范围（原始值 0 ~ 65535）";
                return null;
            }

            return (ushort)raw;
        }

        if (type.Equals("Bool", StringComparison.OrdinalIgnoreCase))
        {
            return engineeringValue != 0 ? (ushort)1 : (ushort)0;
        }

        error = $"不支持的数据类型：{variable.DataType}";
        return null;
    }
}
