using System.Globalization;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Starts work the engine does for no visitor in particular (pages mounted ahead, a live prompt's expiry) outside the
/// flow of the request that happened to trigger it: none of that request's ambient values (its <c>HttpContext</c> and
/// user, its <c>PostScope</c>) flows into the work, which runs in the invariant culture, as
/// <c>PlanVerifications</c> suppresses the flow of its background work (ENGINE-506).
/// </summary>
internal static class NeutralFlow
{
    public static void Start(Action start)
    {
        if (ExecutionContext.IsFlowSuppressed())
        {
            Invariant(start);
            return;
        }

        using (ExecutionContext.SuppressFlow())
        {
            Invariant(start);
        }
    }

    private static void Invariant(Action start)
    {
        var caller = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);
        try
        {
            start();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = caller;
        }
    }
}
