namespace Aioros.Mcp.Preview;

/// <summary>The running app the tools show their edits in: started on demand, as <c>aioros dev</c> starts it.</summary>
public interface IPreview
{
    /// <summary>Whether the app runs, and where.</summary>
    PreviewStatus Status { get; }

    /// <summary>Starts the app unless it runs, and answers once it listens, or with its last output when it could not start.</summary>
    ValueTask<PreviewStatus> StartAsync(CancellationToken cancellationToken);

    /// <summary>Stops the app; whether it was running.</summary>
    ValueTask<bool> StopAsync();
}

/// <summary>The app's address while it runs; none, with its last output, when it is stopped or could not start.</summary>
public sealed record PreviewStatus(Uri? Address, string? Output = null)
{
    public static PreviewStatus Stopped { get; } = new((Uri?)null);

    public bool Running => Address is not null;
}
