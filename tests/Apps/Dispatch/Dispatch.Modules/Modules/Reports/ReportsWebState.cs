using System.Globalization;
using System.Text;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Reports;

public sealed partial class ReportsViewModel
{
    public string WebState
    {
        get
        {
            var sb = new StringBuilder();
            if (Period != ReportPeriod.Month)
                WebStateText.AppendPair(sb, "pe", Period.ToString());
            if (IsGrouped)
                WebStateText.AppendPair(sb, "g", "1");
            if (!IncludeWeekends)
                WebStateText.AppendPair(sb, "we", "0");
            if (Page > 1)
                WebStateText.AppendPair(sb, "p", Page.ToString(CultureInfo.InvariantCulture));
            if (Day is { } day)
                WebStateText.AppendPair(sb, "d", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (IsExportOpen)
                WebStateText.AppendPair(sb, "x", "1");
            if (Format != ExportFormat.Csv)
                WebStateText.AppendPair(sb, "f", Format.ToString());
            return sb.ToString();
        }
        set
        {
            var map = WebStateText.Parse(value);
            if (map.TryGetValue("pe", out var pe) && Enum.TryParse<ReportPeriod>(pe, out var period) && Enum.IsDefined(period))
                Period = period;
            if (map.TryGetValue("g", out var g))
                IsGrouped = string.Equals(g, "1", StringComparison.Ordinal);
            if (map.TryGetValue("we", out var we))
                IncludeWeekends = !string.Equals(we, "0", StringComparison.Ordinal);
            if (map.TryGetValue("p", out var p) && int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1)
                Page = page;
            if (map.TryGetValue("d", out var d) && DateOnly.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                Day = day;
            if (map.TryGetValue("x", out var x))
                IsExportOpen = string.Equals(x, "1", StringComparison.Ordinal);
            if (map.TryGetValue("f", out var f) && Enum.TryParse<ExportFormat>(f, out var format) && Enum.IsDefined(format))
                Format = format;
            OnPropertyChanged(string.Empty);
        }
    }
}
