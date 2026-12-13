using Aioros.Hosting;
using Microsoft.Extensions.Configuration;

namespace Microsoft.AspNetCore.Builder;

public static class AiorosDesktopWindow
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// Names the desktop app's window to the window manager: its <c>WM_CLASS</c> on X11 and its <c>app_id</c> on
        /// Wayland, which tiling window managers' rules match on (<see cref="AiorosHost.WindowClassSetting"/>). The app's
        /// assembly name when neither this nor the setting names one.
        /// </summary>
        /// <param name="windowClass">The class, <c>my-app</c>: neither empty nor blank.</param>
        public WebApplicationBuilder DesktopWindowClass(string windowClass)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentException.ThrowIfNullOrWhiteSpace(windowClass);
            builder.Configuration.AddInMemoryCollection([new(AiorosHost.WindowClassSetting, windowClass)]);
            return builder;
        }
    }
}
