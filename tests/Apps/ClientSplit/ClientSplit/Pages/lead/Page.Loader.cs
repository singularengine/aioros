using Aioros.Pages;
using ClientSplit.Models;
using ClientSplit.Server;

namespace ClientSplit.Pages;

/// <summary>The leads' page loader, for the leads only, which runs on the server only.</summary>
[LeadsOnly]
public sealed class LeadLoader
{
    /// <summary>Reads the lead.</summary>
    public LoaderResult<Staff> Load() => LoaderResult.With(new Staff("lead"), "Staff");
}
