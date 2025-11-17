namespace Esop.Api.Models.Constants;

/// <summary>
/// 工作订单状态常量
/// </summary>
public static class WorkOrderStatus
{
    public const string Planned = "Planned";
    public const string Producing = "Producing";
    public const string Paused = "Paused";
    public const string Completed = "Completed";

    public static readonly string[] All = new[] { Planned, Producing, Paused, Completed };

    public static bool IsValid(string? value)
        => !string.IsNullOrWhiteSpace(value) && All.Contains(value, StringComparer.OrdinalIgnoreCase);
}
