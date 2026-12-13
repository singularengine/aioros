using Aioros.Pages;
using ClientSplit.Models;
using Microsoft.AspNetCore.Authorization;

namespace ClientSplit.Pages;

/// <summary>The staff page's loader, for the staff only, which runs on the server only.</summary>
[Authorize(Roles = "PROBE_LOADER_ROLE_218")]
public sealed class StaffLoader
{
    /// <summary>Reads the staff member.</summary>
    public LoaderResult<Staff> Load() => LoaderResult.With(new Staff("staff"), "Staff");
}
