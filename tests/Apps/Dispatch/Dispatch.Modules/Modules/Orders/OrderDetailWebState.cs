using System.Globalization;
using System.Text;
using Dispatch.Shared;

namespace Dispatch.Modules.Orders;

public sealed partial class OrderDetailViewModel
{
    public string WebState
    {
        get
        {
            var sb = new StringBuilder();
            if (Tab != OrderTab.Summary)
                WebStateText.AppendPair(sb, "t", Tab.ToString());
            if (IsNoteSheetOpen)
                WebStateText.AppendPair(sb, "n", "1");
            if (TimelinePage > 1)
                WebStateText.AppendPair(sb, "tp", TimelinePage.ToString(CultureInfo.InvariantCulture));
            if (NewestFirst)
                WebStateText.AppendPair(sb, "nf", "1");
            return sb.ToString();
        }
        set
        {
            var map = WebStateText.Parse(value);
            if (map.TryGetValue("t", out var t) && Enum.TryParse<OrderTab>(t, out var tab) && Enum.IsDefined(tab))
                Tab = tab;
            if (map.TryGetValue("n", out var n))
                IsNoteSheetOpen = string.Equals(n, "1", StringComparison.Ordinal);
            if (map.TryGetValue("tp", out var tp) && int.TryParse(tp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1)
                TimelinePage = page;
            if (map.TryGetValue("nf", out var nf))
                NewestFirst = string.Equals(nf, "1", StringComparison.Ordinal);
            OnPropertyChanged(string.Empty);
        }
    }
}
