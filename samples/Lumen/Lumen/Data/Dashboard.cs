using Lumen.ViewModels;

namespace Lumen.Data;

/// <summary>The dashboard at one moment: what every visitor sees, the same for all.</summary>
public sealed record DashboardData(Kpi Revenue, Kpi Orders, Kpi Users, Kpi Conversion, Bar[] Bars, Order[] RecentOrders, double[] Traffic, string TrafficNow, string Updated);

public interface IDashboardFunctions
{
    Task<DashboardData> SnapshotAsync();
}
