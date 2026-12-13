using ClientSplit.Backend;
using ClientSplit.Models;
using Dapper;
using Microsoft.AspNetCore.Authorization;

namespace ClientSplit.Server;

/// <summary>The policy names, which only the server knows.</summary>
internal static class PolicyNames
{
    /// <summary>The auditors' policy.</summary>
    public const string Audit = "PROBE_CONST_POLICY_VALUE_218";
}

/// <summary>The orders' server functions, which run on the server only.</summary>
public sealed class Orders : StaffOnly, IOrders
{
    /// <inheritdoc/>
    public Task<string> ShiftAsync() => Task.FromResult("shift");

    /// <inheritdoc/>
    [Authorize(Roles = "PROBE_ROLE_218", Policy = PolicyNames.Audit)]
    public Task<string> AuditAsync() => Task.FromResult("audited");

    /// <inheritdoc/>
    [AllowAnonymous]
    public Task<string> LatestAsync()
    {
        using var connection = Stock.Open();
        return Task.FromResult(connection.ExecuteScalar<string>("SELECT 'order-' || length('FUNCTION_SECRET_QUERY_218')") ?? string.Empty);
    }
}
