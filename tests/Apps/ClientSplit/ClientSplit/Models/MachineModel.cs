namespace ClientSplit.Models;

/// <summary>What the machine page's client loader reads.</summary>
public sealed record Machine(string Host);

/// <summary>The machine page's model.</summary>
public sealed class MachineModel(Machine data)
{
    /// <summary>The machine's name.</summary>
    public string Host { get; } = data.Host;
}
