using Microsoft.AspNetCore.Authorization;

namespace ClientSplit.Server;

/// <summary>The base of what only the staff may use, which runs on the server only.</summary>
[Authorize(Roles = "PROBE_LOADER_ROLE_218")]
public abstract class StaffOnly;

/// <summary>An access rule for the leads, which only the server knows.</summary>
public sealed class LeadsOnlyAttribute : AuthorizeAttribute
{
    /// <summary>Requires the leads' role.</summary>
    public LeadsOnlyAttribute() => Roles = "PROBE_DERIVED_ROLE_218";
}
