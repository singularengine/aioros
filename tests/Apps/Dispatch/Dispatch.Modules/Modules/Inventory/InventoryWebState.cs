using System.Globalization;
using System.Text;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Inventory;

public sealed partial class InventoryViewModel
{
    public string WebState
    {
        get
        {
            var sb = new StringBuilder();
            WebStateText.AppendIfNonDefault(sb, "c", Category, "all");
            if (Level is { } level)
                WebStateText.AppendPair(sb, "l", level.ToString());
            WebStateText.AppendIfNonDefault(sb, "q", Search, string.Empty);
            if (!IsGrouped)
                WebStateText.AppendPair(sb, "g", "0");
            if (Page > 1)
                WebStateText.AppendPair(sb, "p", Page.ToString(CultureInfo.InvariantCulture));
            WebStateText.AppendIfNonDefault(sb, "s", SelectedSku, string.Empty);
            if (CheckedSkus.Count > 0)
                WebStateText.AppendPair(sb, "k", string.Join(',', CheckedSkus.Order(StringComparer.Ordinal)));
            if (Tab != InspectorTab.Details)
                WebStateText.AppendPair(sb, "t", Tab.ToString());
            if (IsEditorOpen)
                WebStateText.AppendPair(sb, "e", "1");
            if (IsPhotoOpen)
                WebStateText.AppendPair(sb, "ph", "1");
            WebStateText.AppendIfNonDefault(sb, "sq", SupplierSearch, string.Empty);
            if (SupplierPage > 1)
                WebStateText.AppendPair(sb, "sp", SupplierPage.ToString(CultureInfo.InvariantCulture));
            if (RestockPage > 1)
                WebStateText.AppendPair(sb, "rp", RestockPage.ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }
        set
        {
            var map = WebStateText.Parse(value);
            if (map.TryGetValue("c", out var c) && !string.IsNullOrWhiteSpace(c))
                Category = c;
            if (map.TryGetValue("l", out var l) && Enum.TryParse<StockLevel>(l, out var level) && Enum.IsDefined(level))
                Level = level;
            if (map.TryGetValue("q", out var q))
                Search = q;
            if (map.TryGetValue("g", out var g))
                IsGrouped = !string.Equals(g, "0", StringComparison.Ordinal);
            if (map.TryGetValue("p", out var p) && int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1)
                Page = page;
            if (map.TryGetValue("s", out var s) && _data.Items.Any(item => item.Sku == s))
                SelectedSku = s;
            if (map.TryGetValue("k", out var k))
            {
                CheckedSkus.Clear();
                foreach (var sku in k.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    CheckedSkus.Add(sku);
            }

            if (map.TryGetValue("t", out var t) && Enum.TryParse<InspectorTab>(t, out var tab) && Enum.IsDefined(tab))
                Tab = tab;
            if (map.TryGetValue("e", out var e))
                IsEditorOpen = string.Equals(e, "1", StringComparison.Ordinal);
            if (map.TryGetValue("ph", out var ph))
                IsPhotoOpen = string.Equals(ph, "1", StringComparison.Ordinal);
            if (map.TryGetValue("sq", out var sq))
                SupplierSearch = sq;
            if (map.TryGetValue("sp", out var sp) && int.TryParse(sp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var supplierPage) && supplierPage >= 1)
                SupplierPage = supplierPage;
            if (map.TryGetValue("rp", out var rp) && int.TryParse(rp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var restockPage) && restockPage >= 1)
                RestockPage = restockPage;
            OnPropertyChanged(string.Empty);
        }
    }
}
