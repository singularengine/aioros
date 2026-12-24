using Aioros.Runtime.Handlers;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;

namespace Aioros.Hosting;

internal static class GeneratedCode
{
    /// <summary>Hands the app's generated code to the runtime: member accessors, types, command shapes, converters, template selectors, handler sites, slot writers and icons.</summary>
    internal static void Register(AiorosApp app)
    {
        MemberAccessors.Register(app.Accessors);
        MemberAccessors.Defer(app.DeferredAccessors);
        PlanTypes.Register(app.Types);
        PlanCommands.Register(app.Commands);
        PlanConverters.Register(app.Converters);
        PlanSelectors.Register(app.Selectors);
        HandlerSites.Register(app.HandlerSites);
        SlotWriters.Register(app.SlotWriters);
        IconSet.Register(app.Icons);
    }
}
