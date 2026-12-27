namespace Aioros.Generators.Pages;

/// <summary>The generated methods that carry one type: <c>C{Id}</c> writes a value's text, <c>P{Id}</c> reads it back, and for a class <c>F{Id}</c> fills an instance; a collection's <c>R{Id}</c> reads its items.</summary>
internal sealed class CarriedCodec(int id, string type)
{
    public int Id { get; } = id;

    public string Type { get; } = type;

    /// <summary>A collection or a dictionary, whose text is a list of at most <c>KeptValues.MaxItems</c> items.</summary>
    public bool Collection { get; set; }

    /// <summary>A list of view models, restored into the instances a list holds.</summary>
    public bool Objects { get; set; }

    /// <summary>A class, filled into an instance (<c>F{Id}</c>).</summary>
    public bool Fill { get; set; }

    /// <summary>A class with a public parameterless constructor.</summary>
    public bool Create { get; set; }

    /// <summary>The code of what creates an instance from an item's text for a list that does not hold it (a <c>Func&lt;string, T&gt;</c>), or <c>null</c> when nothing can (GENERATOR-691).</summary>
    public string Creator { get; set; } = "null";

    /// <summary>A value built from the one the model holds for it and its text (<c>W{Id}</c>): an abstract class's or an interface's, or a record's whose behavior the model's own record keeps.</summary>
    public bool Rebuild { get; set; }

    public CarriedCodec? Item { get; set; }

    public string? ItemType { get; set; }

    public CarriedShape Shape { get; set; }
}
