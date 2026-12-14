using System;
using System.Collections.Immutable;
using System.Linq;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// The libraries only a server uses, by the assemblies they ship: data access, identity's stores and managers, and data
/// protection. Client code that uses one is <c>AIOROS061</c>, unless the package that brings it is marked
/// <c>Aioros="Client"</c>, as a desktop client's local SQLite database is. An entry covers the assembly it names and every
/// assembly whose name continues it with a dot (<c>Npgsql</c> covers <c>Npgsql.EntityFrameworkCore.PostgreSQL</c>); an
/// entry with types covers only those types of its assembly, for an assembly that also holds what any host uses
/// (<c>Microsoft.Extensions.Identity.Core</c> holds <c>UserManager</c> and the claims helpers alike).
/// </summary>
internal static class ServerLibraries
{
    private const string Identity = "ASP.NET Core Identity";

    public static readonly ImmutableArray<(string Assembly, string Library, ImmutableArray<string> Types)> All =
    [
        ("Microsoft.EntityFrameworkCore", "Entity Framework Core", []),
        ("Microsoft.Data.SqlClient", "Microsoft.Data.SqlClient", []),
        ("Microsoft.Data.Sqlite", "Microsoft.Data.Sqlite", []),
        ("Npgsql", "Npgsql", []),
        ("MySqlConnector", "MySqlConnector", []),
        ("Dapper", "Dapper", []),
        ("Microsoft.AspNetCore.Identity", Identity, []),
        ("Microsoft.Extensions.Identity.Stores", Identity, []),
        ("Microsoft.Extensions.Identity.Core", Identity, [
            "Microsoft.AspNetCore.Identity.UserManager`1",
            "Microsoft.AspNetCore.Identity.RoleManager`1",
            "Microsoft.AspNetCore.Identity.IUserStore`1",
            "Microsoft.AspNetCore.Identity.IRoleStore`1",
            "Microsoft.AspNetCore.Identity.IPasswordHasher`1",
            "Microsoft.AspNetCore.Identity.PasswordHasher`1",
        ]),
        ("Microsoft.AspNetCore.DataProtection", "ASP.NET Core Data Protection", []),
    ];

    /// <summary>Whether an assembly holds anything of a server-only library.</summary>
    public static bool Covers(string assembly) => All.Any(entry => Matches(assembly, entry.Assembly));

    /// <summary>The server-only library a type of an assembly belongs to, by the type's metadata name, or null.</summary>
    public static string? Find(string assembly, string type)
    {
        foreach (var (name, library, types) in All)
        {
            if (Matches(assembly, name) && (types.IsEmpty || types.Contains(type)))
            {
                return library;
            }
        }

        return null;
    }

    /// <summary>
    /// The server-only library an assembly belongs to as a whole, or null: an entry with types names an assembly that also
    /// holds what any host uses, so carrying it is not carrying the library.
    /// </summary>
    public static string? Whole(string assembly) => All.FirstOrDefault(entry => entry.Types.IsEmpty && Matches(assembly, entry.Assembly)).Library;

    private static bool Matches(string assembly, string name) =>
        assembly.Equals(name, StringComparison.OrdinalIgnoreCase)
        || (assembly.Length > name.Length && assembly[name.Length] == '.' && assembly.StartsWith(name, StringComparison.OrdinalIgnoreCase));
}
