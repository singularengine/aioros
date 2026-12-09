using System.Security.Claims;

namespace Aioros.Runtime.Design;

/// <summary>
/// The user a design tool looks at a guarded page as, written <c>name; role, role</c>: a signed-in principal with that
/// name and those roles, or none for an empty value. The targets trust it only from the tool that started the app.
/// </summary>
public static class DesignUsers
{
    public const string AuthenticationType = "aioros-design";

    public static ClaimsPrincipal? Parse(string? value)
    {
        if (value is not { Length: > 0 })
        {
            return null;
        }

        var parts = value.Split(';', 2, StringSplitOptions.TrimEntries);
        if (parts[0].Length == 0)
        {
            return null;
        }

        var roles = parts.Length > 1 ? parts[1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : [];
        return new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, parts[0]), new Claim(ClaimTypes.NameIdentifier, parts[0]), .. roles.Select(static role => new Claim(ClaimTypes.Role, role))],
            AuthenticationType));
    }
}
