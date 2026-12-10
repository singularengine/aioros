namespace Aioros.DevTools;

/// <summary>
/// A DevTools failure, with its <see cref="Code"/>: <c>browser-unavailable</c> (no Chromium was found or it did not start),
/// <c>browser-gone</c> (the browser's connection closed), <c>target-gone</c> (the page closed or its session detached) or
/// <c>protocol-error</c> (Chromium refused the command) or <c>token-refused</c> (a target's endpoint was opened without the tool's token).
/// </summary>
public sealed class DevToolsException : Exception
{
    public const string BrowserUnavailable = "browser-unavailable";

    public const string BrowserGone = "browser-gone";

    public const string TargetGone = "target-gone";

    public const string ProtocolError = "protocol-error";

    public const string TokenRefused = "token-refused";

    public DevToolsException()
        : this(ProtocolError, "The DevTools protocol failed.")
    {
    }

    public DevToolsException(string message)
        : this(ProtocolError, message)
    {
    }

    public DevToolsException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = ProtocolError;
    }

    public DevToolsException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>What failed: one of the constants of this class.</summary>
    public string Code { get; }
}
