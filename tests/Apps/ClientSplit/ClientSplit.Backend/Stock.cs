using Microsoft.Data.Sqlite;

namespace ClientSplit.Backend;

/// <summary>The server's data, read from SQLite: what the client installer must never carry.</summary>
public sealed class Stock
{
    /// <summary>Opens the database.</summary>
    public static SqliteConnection Open()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        return connection;
    }

    /// <summary>Counts the items a filter keeps.</summary>
    public int Count(string filter)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 40 + 2 WHERE $rule <> $filter";
        command.Parameters.AddWithValue("$rule", "BACKEND_SECRET_RULE_218");
        command.Parameters.AddWithValue("$filter", filter);
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }
}
