using System.Globalization;

namespace Aioros.Runtime.Slots;

/// <summary>
/// A command parameter the XAML gives as a constant: a text as it is, or a number or a flag written with <c>x:Int32</c>,
/// <c>x:Int64</c>, <c>x:Double</c> or <c>x:Boolean</c>, carried in the plan as its invariant text and its kind and read
/// back as the same value the desktop passes to the command (ENGINE-781).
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
        _ => null,
    };

    /// <summary>The value a constant parameter's text and kind stand for.</summary>
    public static object? Read(string text, string? kind) => kind switch
    {
        "int" => int.Parse(text, CultureInfo.InvariantCulture),
        "long" => long.Parse(text, CultureInfo.InvariantCulture),
        "double" => double.Parse(text, CultureInfo.InvariantCulture),
        "bool" => text == "true",
        _ => text,
    };
}
