using Aioros.Pages;
using ClientSplit.Models;
using ClientSplit.Server;

namespace ClientSplit.Pages;

/// <summary>The staff page's loader, for the staff only, which runs on the server only.</summary>
public sealed class StaffLoader : StaffOnly
{
    /// <summary>Reads the staff member.</summary>
    public LoaderResult<Staff> Load() => LoaderResult.With(new Staff("staff"), "Staff");
}
