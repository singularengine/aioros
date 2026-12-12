using System.Text;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Overview;

public sealed partial class OverviewViewModel
{
    public string WebState
    {
        get
        {
            var sb = new StringBuilder();
            WebStateText.AppendIfNonDefault(sb, "r", Region, "all");
            if (Period != ReportPeriod.Week)
                WebStateText.AppendPair(sb, "pe", Period.ToString());
            if (IsAnnouncementOpen)
                WebStateText.AppendPair(sb, "a", "1");
            if (IsActivityExpanded)
                WebStateText.AppendPair(sb, "x", "1");
            return sb.ToString();
        }
        set
        {
            var map = WebStateText.Parse(value);
            if (map.TryGetValue("r", out var r) && (r == "all" || _data.Regions.Contains(r)))
                Region = r;
            if (map.TryGetValue("pe", out var pe) && Enum.TryParse<ReportPeriod>(pe, out var period) && Enum.IsDefined(period))
                Period = period;
            if (map.TryGetValue("a", out var a))
                IsAnnouncementOpen = string.Equals(a, "1", StringComparison.Ordinal);
            if (map.TryGetValue("x", out var x))
                IsActivityExpanded = string.Equals(x, "1", StringComparison.Ordinal);
            OnPropertyChanged(string.Empty);
        }
    }
}
