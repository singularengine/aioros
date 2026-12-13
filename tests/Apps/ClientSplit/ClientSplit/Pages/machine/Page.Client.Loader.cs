using Aioros.Pages;
using ClientSplit.Models;

namespace ClientSplit.Pages.Machine;

/// <summary>The machine page's loader, which reads the user's machine in the installed app.</summary>
public sealed class MachineLoader
{
    /// <summary>Reads the machine's name.</summary>
    public LoaderResult<Machine> Load() => LoaderResult.With(new Machine(Environment.MachineName + "CLIENT_LOADER_LOCAL_222"), "Machine");
}
