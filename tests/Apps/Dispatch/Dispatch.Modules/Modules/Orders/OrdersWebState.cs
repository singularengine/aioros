using System.Globalization;
using System.Text;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Orders;

public sealed partial class OrdersViewModel
{
    public string WebState
    {
        get
        {
            var sb = new StringBuilder();
            if (Status is { } status)
                WebStateText.AppendPair(sb, "st", status.ToString());
            if (MinimumPriority is { } priority)
                WebStateText.AppendPair(sb, "pr", priority.ToString());
            WebStateText.AppendIfNonDefault(sb, "q", Search, string.Empty);
            if (PlacedFrom is { } from)
                WebStateText.AppendPair(sb, "from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (Page > 1)
                WebStateText.AppendPair(sb, "p", Page.ToString(CultureInfo.InvariantCulture));
            if (SelectedNumber is { } number)
                WebStateText.AppendPair(sb, "o", number.ToString(CultureInfo.InvariantCulture));
            if (IsDetailOpen)
                WebStateText.AppendPair(sb, "d", "1");
            if (IsConfirmOpen)
                WebStateText.AppendPair(sb, "cf", "1");
            if (Marked.Count > 0)
                WebStateText.AppendPair(sb, "m", string.Join(',', Marked.Select(static mark => mark.ToString(CultureInfo.InvariantCulture))));
            return sb.ToString();
        }
        set
        {
            var map = WebStateText.Parse(value);
            if (map.TryGetValue("st", out var st) && Enum.TryParse<OrderStatus>(st, out var status) && Enum.IsDefined(status))
                Status = status;
            if (map.TryGetValue("pr", out var pr) && Enum.TryParse<Priority>(pr, out var priority) && Enum.IsDefined(priority))
                MinimumPriority = priority;
            if (map.TryGetValue("q", out var q))
                Search = q;
            if (map.TryGetValue("from", out var from) && DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var placed))
                PlacedFrom = placed;
            if (map.TryGetValue("p", out var p) && int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1)
                Page = page;
            if (map.TryGetValue("o", out var o) && int.TryParse(o, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                SelectedNumber = number;
            if (map.TryGetValue("d", out var d))
                IsDetailOpen = string.Equals(d, "1", StringComparison.Ordinal);
            if (map.TryGetValue("cf", out var cf))
                IsConfirmOpen = string.Equals(cf, "1", StringComparison.Ordinal);
            if (map.TryGetValue("m", out var m))
            {
                Marked.Clear();
                foreach (var part in m.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mark) && !Marked.Contains(mark))
                        Marked.Add(mark);
                }
            }

            OnPropertyChanged(string.Empty);
        }
    }
}
