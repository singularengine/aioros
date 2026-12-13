namespace Aioros.DevTools.Pages;

/// <summary>
/// A request a page's allowed origins refused: its URL, its origin (<c>scheme://host[:port]</c>), and its resource type as
/// the DevTools protocol names it (<c>Document</c> for a navigation, <c>Image</c>, <c>Script</c>, <c>Fetch</c>, …).
/// </summary>
public sealed record BlockedRequest(string Url, string Origin, string ResourceType);
