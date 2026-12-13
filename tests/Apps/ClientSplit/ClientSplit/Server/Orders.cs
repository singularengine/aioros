using ClientSplit.Backend;
using ClientSplit.Models;
using Dapper;
using Microsoft.AspNetCore.Authorization;

namespace ClientSplit.Server;

/// <summary>The orders' server functions, which run on the server only.</summary>
[AllowAnonymous]
public sealed class Orders : IOrders
{
    /// <inheritdoc/>
    public Task<string> LatestAsync()
    {
        using var connection = Stock.Open();
        return Task.FromResult(connection.ExecuteScalar<string>("SELECT 'order-' || length('FUNCTION_SECRET_QUERY_218')") ?? string.Empty);
    }
}
