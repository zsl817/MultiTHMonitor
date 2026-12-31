namespace MultiTHMonitor.Core.Models;

/// <summary>
/// 单个变量的解析结果。
/// </summary>
/// <param name="Name">变量名（与数据库 Variables.VariableName 一致）。</param>
/// <param name="RawValue">寄存器原始值（16 位无符号）；Bool 变量为其所在寄存器的原始字。</param>
/// <param name="Value">换算后的工程量：数值型 = 原始值 × Scale + Offset；Bool 型为 0 或 1。</param>
/// <param name="IsBitOn">仅 Bool 变量有意义：true 表示对应位为 1。</param>
public sealed record VariableReading(string Name, ushort RawValue, double Value, bool IsBitOn);

/// <summary>
/// 一次轮询得到的全部变量快照（按变量名索引）。
/// </summary>
public sealed class AcquisitionSnapshot
{
    /// <summary>本次采集的时间戳。</summary>
    public DateTime Timestamp { get; init; }

    /// <summary>变量名 → 解析结果。</summary>
    public IReadOnlyDictionary<string, VariableReading> Values { get; init; }
        = new Dictionary<string, VariableReading>();

    /// <summary>按变量名取值。</summary>
    public bool TryGet(string name, out VariableReading reading) => Values.TryGetValue(name, out reading!);

    /// <summary>按变量名取工程量（不存在时返回默认值）。</summary>
    public double GetValue(string name, double defaultValue = 0d)
        => Values.TryGetValue(name, out var reading) ? reading.Value : defaultValue;
}
