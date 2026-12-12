using System.Globalization;

namespace Dispatch.Shared;

public static class Paging
{
    public static int Pages(int count, int size) => Math.Max(1, (count + size - 1) / size);

    public static int Clamp(int page, int count, int size) => Math.Clamp(page, 1, Pages(count, size));

    public static IReadOnlyList<T> Slice<T>(IReadOnlyList<T> items, int page, int size) => [.. items.Skip((Clamp(page, items.Count, size) - 1) * size).Take(size)];

    public static string Label(int page, int count, int size) => string.Create(CultureInfo.InvariantCulture, $"Page {Clamp(page, count, size)} of {Pages(count, size)}");
}
