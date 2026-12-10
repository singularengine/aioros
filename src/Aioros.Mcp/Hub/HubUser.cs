using System.Collections.Immutable;

namespace Aioros.Mcp.Hub;

/// <summary>The design user a session is opened as (<c>--user</c> and <c>--roles</c>): its name and its roles.</summary>
public sealed record HubUser(string Name, ImmutableArray<string> Roles)
{
    /// <summary>The user <c>--user</c> names (or <c>designer</c>) with the roles <c>--roles</c> separates with commas; none without either.</summary>
    public static HubUser? Of(string? user, string? roles) =>
        user is null && roles is null ? null : new HubUser(user ?? "designer", [.. (roles ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)]);
}
