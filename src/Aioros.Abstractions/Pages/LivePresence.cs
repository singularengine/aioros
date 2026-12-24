namespace Aioros.Pages;

/// <summary>
/// A live page (<c>a:Web.Live</c>) was opened for a visitor: a browser's stream of it connected, or the desktop window
/// showed it. Published on <see cref="Events.IEventBus"/> with the page's address and the view model that connection
/// holds, so the app follows who has the page open, as SignalR's <c>OnConnectedAsync</c> and Phoenix Presence's
/// <c>track</c> in <c>mount</c> do.
/// </summary>
public sealed record LivePageOpened(string Path, object? Model);

/// <summary>The live page <see cref="LivePageOpened"/> announced was closed: its stream ended, or the window left it. It carries the same model.</summary>
public sealed record LivePageClosed(string Path, object? Model);
