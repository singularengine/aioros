using System.Security.Claims;

namespace Aioros.Pages;

/// <summary>
/// A live page (<c>a:Web.Live</c>) was opened for a visitor: a browser's stream of it connected, an installed app's
/// stream named it, or the desktop window showed it. Published on <see cref="Events.IEventBus"/> with the page's address,
/// the view model that connection holds and the user its request carries, so the app follows who has the page open, as
/// SignalR's <c>OnConnectedAsync</c> and Phoenix Presence's <c>track</c> in <c>mount</c> do. An installed app's stream
/// has no <see cref="Model"/> on the server, since that model lives in the app's own process; the desktop window, which
/// announces in that process, has no <see cref="User"/>.
/// </summary>
public sealed record LivePageOpened(string Path, object? Model, ClaimsPrincipal? User);

/// <summary>The live page <see cref="LivePageOpened"/> announced was closed: its stream ended, or the window left it or closed. It carries the same model and user.</summary>
public sealed record LivePageClosed(string Path, object? Model, ClaimsPrincipal? User);
