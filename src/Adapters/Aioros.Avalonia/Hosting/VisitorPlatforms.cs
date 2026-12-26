using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Aioros.Runtime.Rendering;
using Avalonia.Platform;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The runtime platform Avalonia's <c>OnFormFactor</c> reads as a page's XAML loads, answered for the visitor the page is
/// rendered for, as Avalonia.Browser answers it for the browser it runs in: the locator hands the flow that mounts a page
/// for a phone or a TV (its key's form factor, <see cref="FormFactorKeys"/>) a platform of that form factor, and any other
/// flow the server's own, a desktop (ENGINE-840). Avalonia lets no type of an app implement its platform interface (its
/// reference assembly adds a member no code can write), so the one implementation, which hands the call to a delegate, is
/// emitted once as Avalonia sets up, and throws then if Avalonia changes the interface.
/// </summary>
internal static class VisitorPlatforms
{
    private static readonly AsyncLocal<IRuntimePlatform?> Current = new();

    private static IRuntimePlatform? _mobile;

    private static IRuntimePlatform? _tv;

    /// <summary>Registers the platform, on Avalonia's thread once it is set up.</summary>
    public static void Register()
    {
        var create = Emit();
        var mobile = default(RuntimePlatformInfo);
        SetMobile(ref mobile, true);
        var tv = default(RuntimePlatformInfo);
        SetTV(ref tv, true);
        Volatile.Write(ref _mobile, create(() => mobile));
        Volatile.Write(ref _tv, create(() => tv));
        var registry = Events.WebDrags.Registry(Events.WebDrags.Locator(null));
        var platform = registry.GetValueOrDefault(typeof(IRuntimePlatform));
        registry[typeof(IRuntimePlatform)] = () => Current.Value ?? platform?.Invoke();
    }

    /// <summary>Answers the current flow for the form factor of the key it renders under.</summary>
    public static void Use(string key) => Current.Value = FormFactorKeys.Factor(key) switch
    {
        FormFactorKeys.Mobile => Volatile.Read(ref _mobile),
        FormFactorKeys.TV => Volatile.Read(ref _tv),
        _ => null,
    };

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_IsMobile")]
    private static extern void SetMobile(ref RuntimePlatformInfo info, bool value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_IsTV")]
    private static extern void SetTV(ref RuntimePlatformInfo info, bool value);

    private static Func<Func<RuntimePlatformInfo>, IRuntimePlatform> Emit()
    {
        var module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Aioros.VisitorPlatforms"), AssemblyBuilderAccess.Run).DefineDynamicModule("Aioros.VisitorPlatforms");
        var type = module.DefineType("VisitorPlatform", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), [typeof(IRuntimePlatform)]);
        var answer = type.DefineField("_answer", typeof(Func<RuntimePlatformInfo>), FieldAttributes.Private | FieldAttributes.InitOnly);
        var constructor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, [typeof(Func<RuntimePlatformInfo>)]);
        var body = constructor.GetILGenerator();
        body.Emit(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        body.Emit(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Ldarg_1);
        body.Emit(OpCodes.Stfld, answer);
        body.Emit(OpCodes.Ret);
        var target = typeof(IRuntimePlatform).GetMethod("GetRuntimeInfo")!;
        var method = type.DefineMethod(target.Name, MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot, typeof(RuntimePlatformInfo), Type.EmptyTypes);
        var code = method.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldfld, answer);
        code.Emit(OpCodes.Callvirt, typeof(Func<RuntimePlatformInfo>).GetMethod(nameof(Func<RuntimePlatformInfo>.Invoke))!);
        code.Emit(OpCodes.Ret);
        type.DefineMethodOverride(method, target);
        var created = type.CreateType().GetConstructor([typeof(Func<RuntimePlatformInfo>)])!;
        return info => (IRuntimePlatform)created.Invoke([info]);
    }
}
