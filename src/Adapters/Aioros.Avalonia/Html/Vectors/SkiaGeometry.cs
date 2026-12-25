using System.Reflection;
using Avalonia.Media;
using SkiaSharp;

namespace Aioros.Avalonia.Html.Vectors;

internal readonly record struct SvgPath(string Data, bool EvenOdd);

internal static class SkiaGeometry
{
    private static readonly PropertyInfo? PlatformImpl = typeof(Geometry).GetRuntimeProperties().FirstOrDefault(property => property.Name == "PlatformImpl");

    /// <summary>
    /// The geometry's path as Skia draws it, its <c>Transform</c> already applied: Avalonia's <c>Geometry.PlatformImpl</c>
    /// wraps the defining geometry in a transformed one whenever the geometry has a transform.
    /// </summary>
    public static SvgPath? Path(Geometry geometry, bool filled = true)
    {
        var implementation = PlatformImpl?.GetValue(geometry);
        var fill = Skia(implementation, "FillPath");
        var stroke = Skia(implementation, "StrokePath");
        var path = filled && fill is { IsEmpty: false } ? fill : stroke ?? fill;
        return path is null ? null : new SvgPath(path.ToSvgPathData(), path.FillType == SKPathFillType.EvenOdd);
    }

    private static SKPath? Skia(object? implementation, string property) =>
        implementation?.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public)?.GetValue(implementation) as SKPath;
}
