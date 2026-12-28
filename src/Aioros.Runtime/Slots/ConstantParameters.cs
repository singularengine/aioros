using System.Globalization;

namespace Aioros.Runtime.Slots;

/// <summary>
/// A command parameter the XAML gives as a constant: a text as it is, or a number or a flag written with <c>x:Int32</c>,
/// <c>x:Int64</c>, <c>x:Double</c> or <c>x:Boolean</c>, carried in the plan as its invariant text and its kind and read
/// back as the same value the desktop passes to the command (ENGINE-781); or an enum member given with <c>x:Static</c>,
/// carried by name with its type's, when the type is among the plan types (ENGINE-993).
/// </summary>
public static class ConstantParameters
{
    /// <summary>The invariant text and kind of a constant parameter; null for a value the plan cannot carry.</summary>
    public static (string Text, string? Kind)? Describe(object? value) => value switch
    {
        null => (string.Empty, null),
        string text => (text, null),
        int number => (number.ToString(CultureInfo.InvariantCulture), "int"),
        long number => (number.ToString(CultureInfo.InvariantCulture), "long"),
        double number => (number.ToString("R", CultureInfo.InvariantCulture), "double"),
        bool flag => (flag ? "true" : "false", "bool"),
        Enum member when PlanTypes.Find(member.GetType().FullName!) == member.GetType() => (member.ToString(), EnumKind + member.GetType().FullName),
        _ => null,
    };

    /// <summary>Whether a kind names an enum: <c>enum:</c> and its type's full name.</summary>
    public static bool IsEnum(string? kind) => kind?.StartsWith(EnumKind, StringComparison.Ordinal) == true;

    /// <summary>The value a constant parameter's text and kind stand for.</summary>
    public static object? Read(string text, string? kind) => kind switch
    {
        "int" => int.Parse(text, CultureInfo.InvariantCulture),
        "long" => long.Parse(text, CultureInfo.InvariantCulture),
        "double" => double.Parse(text, CultureInfo.InvariantCulture),
        "bool" => text == "true",
        _ when IsEnum(kind) => Enum.Parse(PlanTypes.Find(kind![EnumKind.Length..]) ?? throw new InvalidOperationException($"The plan names the enum type {kind[EnumKind.Length..]}, which the app's plan types do not list."), text),
        _ => text,
    };

    private const string EnumKind = "enum:";
}
