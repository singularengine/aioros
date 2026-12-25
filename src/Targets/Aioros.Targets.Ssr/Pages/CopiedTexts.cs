using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Hands the visitor's browser the text a post's code put on the clipboard (<see cref="Runtime.Rendering.PostOutcome.Copied"/>):
/// the answer names it, escaped, in <see cref="Header"/>, and the script writes it to the visitor's clipboard while the
/// click that posted still lets the page do so, as the desktop copies it (SSR-881). A text too long for a header, which a
/// proxy would refuse, is not sent, and the post logs why.
/// </summary>
internal static partial class CopiedTexts
{
    public const string Header = "X-Aioros-Copy";

    public const int Longest = 16 * 1024;

    public static void Hand(HttpContext http, string? copied)
    {
        if (copied is null)
        {
            return;
        }

        var escaped = Uri.EscapeDataString(copied);
        if (escaped.Length <= Longest)
        {
            http.Response.Headers[Header] = escaped;
            return;
        }

        if (http.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger("Aioros.Pages") is { } logger)
        {
            TooLong(logger, http.Request.Path, escaped.Length, Longest);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The text the page's code copied on {Path} is {Length} characters escaped, more than the {Longest} an answer's header carries, so the visitor's clipboard is left as it was; copy it with a:Web.Copies, which the browser copies itself.")]
    private static partial void TooLong(ILogger logger, PathString path, int length, int longest);
}
