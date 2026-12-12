namespace Dispatch.Data;

public sealed record Kpi(string Label, string Value, string Trend);

public sealed record Activity(DateTimeOffset At, string Region, string Text);

public sealed record OverviewSnapshot(IReadOnlyList<string> Regions, IReadOnlyList<Kpi> Kpis, IReadOnlyList<Activity> Activity, string Announcement);

public interface IOverviewSource
{
    Task<OverviewSnapshot> LoadAsync(CancellationToken cancellationToken);
}
