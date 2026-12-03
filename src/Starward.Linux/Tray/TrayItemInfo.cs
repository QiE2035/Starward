namespace Starward.Linux.Tray;

/// <summary>
/// 托盘项在 StatusNotifierItem 协议中对外暴露的静态属性。
/// </summary>
public sealed record TrayItemInfo(
    string Id,
    string Title,
    string IconName = "starward",
    string Status = "Active",
    string Category = "ApplicationStatus",
    string MenuPath = "/MenuBar",
    bool ItemIsMenu = false)
{
    public static TrayItemInfo Default { get; } = new("starward", "Starward");
}
