using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using Avalonia.Data.Core;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The key of a compiled binding's indexer, read from the code Avalonia 12.2's XAML compiler generates for it. The
/// property is cached in a static field of the helper type; the factory that fills the field takes the getter's address
/// (<c>ldftn</c>) first; the getter loads the key as a constant (an integer, or a string for a dictionary) right before
/// it calls <c>get_Item</c>. A release build gives these members no names that carry the path, so the code is the only
/// place the key is written.
/// </summary>
internal static class IndexerCode
{
    private static readonly ImmutableDictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(static field => (OpCode)field.GetValue(null)!)
        .ToImmutableDictionary(static code => code.Value);

    private static ImmutableDictionary<IPropertyInfo, string?> _keys = ImmutableDictionary<IPropertyInfo, string?>.Empty.WithComparers(ReferenceEqualityComparer.Instance);

    public static string? Key(Type helper, IPropertyInfo info) =>
        ImmutableInterlocked.GetOrAdd(ref _keys, info, static (property, type) => Read(type, property), helper);

    private static string? Read(Type helper, IPropertyInfo info)
    {
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        if (helper.GetFields(Statics).FirstOrDefault(field => ReferenceEquals(field.GetValue(null), info)) is not { } cache)
        {
            return null;
        }

        var getter = helper.GetMethods(Statics)
            .Select(method => Instructions(method).ToList())
            .Where(code => code.Exists(step => step.Code == OpCodes.Ldsflda && step.Token == cache.MetadataToken))
            .Select(code => code.FirstOrDefault(step => step.Code == OpCodes.Ldftn).Token)
            .FirstOrDefault(token => token != 0);
        return getter == 0 || helper.Module.ResolveMethod(getter) is not MethodInfo method ? null : Constant(method);
    }

    private static string? Constant(MethodInfo getter)
    {
        Instruction? last = null;
        foreach (var step in Instructions(getter))
        {
            if ((step.Code == OpCodes.Call || step.Code == OpCodes.Callvirt) && getter.Module.ResolveMethod(step.Token)?.Name == "get_Item")
            {
                return last is { } loaded ? Value(loaded, getter.Module) : null;
            }

            last = step;
        }

        return null;
    }

    private static string? Value(Instruction step, Module module) => step.Code.Value switch
    {
        >= 0x15 and <= 0x1E => (step.Code.Value - 0x16).ToString(CultureInfo.InvariantCulture),
        0x1F or 0x20 => step.Token.ToString(CultureInfo.InvariantCulture),
        0x72 => module.ResolveString(step.Token),
        _ => null,
    };

    private readonly record struct Instruction(OpCode Code, int Token);

    private static IEnumerable<Instruction> Instructions(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (var at = 0; at < il.Length;)
        {
            var value = il[at] == 0xFE && at + 1 < il.Length ? (short)(0xFE00 | il[++at]) : il[at];
            at++;
            var code = Codes.GetValueOrDefault(value, OpCodes.Nop);
            var size = Size(code.OperandType, il, at);
            var operand = size switch
            {
                1 => (sbyte)il[at],
                4 => BitConverter.ToInt32(il, at),
                _ => 0,
            };
            yield return new Instruction(code, operand);
            at += size;
        }
    }

    private static int Size(OperandType operand, byte[] il, int at) => operand switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, at)),
        _ => 4,
    };
}
