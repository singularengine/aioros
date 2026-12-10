namespace Aioros.Pages;

/// <summary>
/// Marks a class implementing a view contract as design data: a fake a design request can choose with
/// <c>source=fake:&lt;Type&gt;</c>, built from the app's services. It is never a page's model and is left out of Release builds.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class DesignDataAttribute : Attribute;
