using System.Net;
using System.Text;

namespace Dispatch.Shared;

public static class WebStateText
{
    public static void AppendIfNonDefault(StringBuilder sb, string key, string? value, string? defaultValue)
    {
        if (!string.Equals(value ?? string.Empty, defaultValue ?? string.Empty, StringComparison.Ordinal))
        {
            AppendPair(sb, key, value ?? string.Empty);
        }
    }

    public static void AppendPair(StringBuilder sb, string key, string value)
    {
        if (sb.Length > 0)
        {
            sb.Append('&');
        }

        sb.Append(key);
        sb.Append('=');
        sb.Append(WebUtility.UrlEncode(value));
    }

    public static Dictionary<string, string> Parse(string? encoded)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(encoded))
        {
            return map;
        }

        foreach (var part in encoded.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=', StringComparison.Ordinal);
            if (eq <= 0)
            {
                continue;
            }

            map[part[..eq]] = WebUtility.UrlDecode(part[(eq + 1)..]);
        }

        return map;
    }
}
