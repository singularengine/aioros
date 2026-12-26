using System.Collections.Immutable;
using System.Reflection;
using Avalonia;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The class that declares a property's static field, as XAML names it (<c>b:Sla.Minutes</c>): its owner type when the
/// owner declares it, as Avalonia's own properties are declared, else the app's class whose public static field holds it,
/// whatever owner its registration gave Avalonia (<c>AvaloniaProperty.RegisterAttached&lt;Control, Control, int?&gt;</c>
/// in a static class <c>Sla</c>).
/// </summary>
internal static class PropertyOwners
{
    private static Found? _found;

    public static Type Declaring(AvaloniaProperty property) =>
        Declares(property.OwnerType, property) || property.Name.StartsWith("__", StringComparison.Ordinal) ? property.OwnerType : Declared().GetValueOrDefault(property) ?? property.OwnerType;

    private static bool Declares(Type type, AvaloniaProperty property) =>
        ReferenceEquals(type.GetField(property.Name + "Property", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null), property);

    private static ImmutableDictionary<AvaloniaProperty, Type> Declared()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        if (Volatile.Read(ref _found) is { } found && found.Assemblies == assemblies.Length)
        {
            return found.Properties;
        }

        var declared = ImmutableDictionary.CreateBuilder<AvaloniaProperty, Type>(ReferenceEqualityComparer.Instance);
        foreach (var type in assemblies.Where(static assembly => !assembly.IsDynamic && assembly.GetName().Name is { } name && !Framework(name)).SelectMany(Exported).Where(static type => !type.ContainsGenericParameters))
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Where(static field => typeof(AvaloniaProperty).IsAssignableFrom(field.FieldType)))
            {
                if (field.GetValue(null) is AvaloniaProperty held)
                {
                    declared.TryAdd(held, type);
                }
            }
        }

        var result = declared.ToImmutable();
        Volatile.Write(ref _found, new Found(assemblies.Length, result));
        return result;
    }

    private static Type[] Exported(Assembly assembly)
    {
        try
        {
            return assembly.GetExportedTypes();
        }
        catch (Exception error) when (error is ReflectionTypeLoadException or FileNotFoundException or FileLoadException or NotSupportedException)
        {
            return [];
        }
    }

    private sealed record Found(int Assemblies, ImmutableDictionary<AvaloniaProperty, Type> Properties);

    private static bool Framework(string name) =>
        name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("Microsoft", StringComparison.Ordinal) || name.StartsWith("Avalonia", StringComparison.Ordinal)
        || name is "netstandard" or "mscorlib";
}
