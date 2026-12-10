using System.Collections.Frozen;
using System.Text.Json;

namespace Aioros.DevTools.Attaching;

/// <summary>
/// What another process attached to a target may send: any command of its page, except those that reach past it (the
/// <c>Target</c>, <c>Browser</c>, <c>SystemInfo</c>, <c>Tracing</c>, <c>Storage</c>, <c>IO</c>, <c>FileSystem</c>,
/// <c>Extensions</c> and <c>PWA</c> domains, local files handed to the page, downloads), and navigations to an address
/// other than <c>http</c>, <c>https</c> or <c>about:blank</c>.
/// </summary>
internal static class AttachRules
{
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    private static readonly FrozenSet<string> Domains = FrozenSet.Create(StringComparer.Ordinal, "Target", "Browser", "SystemInfo", "Tracing", "Storage", "IO", "FileSystem", "Extensions", "PWA");

    private static readonly FrozenSet<string> Methods = FrozenSet.Create(
        StringComparer.Ordinal, "DOM.setFileInputFiles", "Input.dispatchDragEvent", "Network.loadNetworkResource", "Page.setDownloadBehavior");

    /// <summary>The command's id, and why it is refused; none when it may be sent.</summary>
    public static (int Id, string? Refusal) Check(ReadOnlySpan<byte> message)
    {
        try
        {
            using var document = JsonDocument.Parse(message.ToArray(), Strict);
            var root = document.RootElement;
            var id = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("id", out var number) && number.TryGetInt32(out var value) ? value : 0;
            if (id <= 0 || !root.TryGetProperty("method", out var named) || named.GetString() is not { Length: > 0 } method)
            {
                return (id, "A command needs a positive id and a method.");
            }

            var domain = method.Split('.')[0];
            if (Domains.Contains(domain) || Methods.Contains(method))
            {
                return (id, $"An attached connection may not send {method}.");
            }

            if (method == "Page.navigate" && !Navigable(root.TryGetProperty("params", out var parameters) && parameters.ValueKind == JsonValueKind.Object && parameters.TryGetProperty("url", out var url) ? url.GetString() : null))
            {
                return (id, "An attached connection navigates to http, https or about:blank only.");
            }

            return (id, null);
        }
        catch (JsonException)
        {
            return (0, "A command is a JSON object, each of its members named once.");
        }
    }

    private static bool Navigable(string? url) =>
        url == "about:blank" || (Uri.TryCreate(url, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps));
}
