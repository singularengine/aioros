namespace ClientSplit.Models;

/// <summary>What the staff page's loader reads.</summary>
public sealed record Staff(string Name);

/// <summary>The staff page's model.</summary>
public sealed class StaffModel(Staff data)
{
    /// <summary>The staff member's name.</summary>
    public string Name { get; } = data.Name;
}
