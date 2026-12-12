using System.Globalization;
using System.Text;
using Dispatch.Shared;

namespace Dispatch.Modules.Technicians;

public sealed partial class TechniciansViewModel
{
    public string WebState
    {
        get
        {
            var sb = new StringBuilder();
            WebStateText.AppendIfNonDefault(sb, "sk", Skill, "all");
            WebStateText.AppendIfNonDefault(sb, "q", Search, string.Empty);
            if (ShowOffDuty)
                WebStateText.AppendPair(sb, "off", "1");
            if (Page > 1)
                WebStateText.AppendPair(sb, "p", Page.ToString(CultureInfo.InvariantCulture));
            if (SelectedId is { } id)
                WebStateText.AppendPair(sb, "id", id.ToString("N"));
            if (Availability != AvailabilityView.Today)
                WebStateText.AppendPair(sb, "av", Availability.ToString());
            if (StartsBefore is { } time)
                WebStateText.AppendPair(sb, "sb", time.ToString("HH:mm", CultureInfo.InvariantCulture));
            if (IsAssignSheetOpen)
                WebStateText.AppendPair(sb, "as", "1");
            if (Pinned.Count > 0)
                WebStateText.AppendPair(sb, "pin", string.Join(',', Pinned.Select(static pin => pin.ToString("N")).Order(StringComparer.Ordinal)));
            return sb.ToString();
        }
        set
        {
            var map = WebStateText.Parse(value);
            if (map.TryGetValue("sk", out var sk) && Skills.Contains(sk))
                Skill = sk;
            if (map.TryGetValue("q", out var q))
                Search = q;
            if (map.TryGetValue("off", out var off))
                ShowOffDuty = string.Equals(off, "1", StringComparison.Ordinal);
            if (map.TryGetValue("p", out var p) && int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1)
                Page = page;
            if (map.TryGetValue("id", out var id) && Guid.TryParseExact(id, "N", out var selected))
                SelectedId = selected;
            if (map.TryGetValue("av", out var av) && Enum.TryParse<AvailabilityView>(av, out var view) && Enum.IsDefined(view))
                Availability = view;
            if (map.TryGetValue("sb", out var sb) && TimeOnly.TryParseExact(sb, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                StartsBefore = time;
            if (map.TryGetValue("as", out var assign))
                IsAssignSheetOpen = string.Equals(assign, "1", StringComparison.Ordinal);
            if (map.TryGetValue("pin", out var pin))
            {
                Pinned.Clear();
                foreach (var part in pin.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (Guid.TryParseExact(part, "N", out var pinned))
                        Pinned.Add(pinned);
                }
            }

            OnPropertyChanged(string.Empty);
        }
    }
}
