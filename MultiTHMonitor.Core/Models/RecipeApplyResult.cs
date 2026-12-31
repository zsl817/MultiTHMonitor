namespace MultiTHMonitor.Core.Models;

/// <summary>
/// 配方写入 PLC 的结果：是否成功、已写入参数个数、总数与说明信息。
/// </summary>
/// <param name="Success">是否全部写入成功。</param>
/// <param name="WrittenCount">已成功写入的寄存器个数。</param>
/// <param name="TotalCount">本次计划写入的寄存器总数。</param>
/// <param name="Message">结果说明（成功为“写入成功”，失败为具体原因）。</param>
public sealed record RecipeApplyResult(bool Success, int WrittenCount, int TotalCount, string Message)
{
    /// <summary>全部写入成功。</summary>
    public static RecipeApplyResult Ok(int written) => new(true, written, written, "写入成功");

    /// <summary>写入失败。</summary>
    public static RecipeApplyResult Fail(string message, int written = 0, int total = 0)
        => new(false, written, total, message);
}
