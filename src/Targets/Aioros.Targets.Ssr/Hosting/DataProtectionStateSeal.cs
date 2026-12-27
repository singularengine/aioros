using System.Security.Cryptography;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Hosting;

/// <summary>
/// Seals a library control's travelling state with ASP.NET Core Data Protection (purpose <c>Aioros.ControlState</c>), as
/// ASP.NET Web Forms signed its view state, so a post cannot choose a state the server did not write; the host keeps and
/// rotates the keys, as it does for antiforgery tokens (decision "Sealed control state").
/// </summary>
public sealed class DataProtectionStateSeal : IStateSeal
{
    public const string Purpose = "Aioros.ControlState";

    private readonly IDataProtector _protector;
    private readonly TimeProvider _time;

    public DataProtectionStateSeal(IDataProtectionProvider provider)
        : this(provider, TimeProvider.System)
    {
    }

    public DataProtectionStateSeal(IDataProtectionProvider provider, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(time);
        _protector = provider.CreateProtector(Purpose);
        _time = time;
    }

    /// <summary>
    /// A seal whose keys are derived for <paramref name="purpose"/> as well, which opens nothing sealed for another purpose,
    /// and whose sealed values expire <paramref name="lifetime"/> after they were sealed (Data Protection's time-limited
    /// protector, checked against the host's <see cref="TimeProvider"/> as well).
    /// </summary>
    public IStateSeal For(string purpose, TimeSpan lifetime) => new Expiring(_protector.CreateProtector(purpose).ToTimeLimitedDataProtector(), lifetime, _time);

    public string Seal(string value) => _protector.Protect(value);

    public bool TryOpen(string sealedValue, out string value)
    {
        try
        {
            value = _protector.Unprotect(sealedValue);
            return true;
        }
        catch (CryptographicException)
        {
            value = string.Empty;
            return false;
        }
    }

    /// <summary>Seals the travelling states every answer of the app writes, the seal set for each request on its thread (<see cref="StateSeals"/>).</summary>
    public static IServiceCollection AddStateSeal(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddDataProtection();
        services.AddSingleton<IStateSeal>(static provider => new DataProtectionStateSeal(provider.GetRequiredService<IDataProtectionProvider>(), provider.GetService<TimeProvider>() ?? TimeProvider.System));
        services.AddSingleton<Pages.DraftScopes>();
        services.AddTransient<IStartupFilter, SealFirst>();
        return services;
    }

    private sealed class Expiring(ITimeLimitedDataProtector protector, TimeSpan lifetime, TimeProvider time) : IStateSeal
    {
        public string Seal(string value) => protector.Protect(value, time.GetUtcNow() + lifetime);

        public string SealBytes(byte[] value) => System.Buffers.Text.Base64Url.EncodeToString(protector.Protect(value, time.GetUtcNow() + lifetime));

        public bool TryOpenBytes(string sealedValue, out byte[] value)
        {
            value = [];
            try
            {
                var bytes = new byte[System.Buffers.Text.Base64Url.GetMaxDecodedLength(sealedValue.Length)];
                if (System.Buffers.Text.Base64Url.DecodeFromChars(sealedValue, bytes, out _, out var written) != System.Buffers.OperationStatus.Done)
                {
                    return false;
                }

                value = protector.Unprotect(bytes[..written], out var expires);
                return expires > time.GetUtcNow();
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        public bool TryOpen(string sealedValue, out string value)
        {
            try
            {
                value = protector.Unprotect(sealedValue, out var expires);
                return expires > time.GetUtcNow();
            }
            catch (CryptographicException)
            {
                value = string.Empty;
                return false;
            }
        }
    }

    private sealed class SealFirst : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            var seal = app.ApplicationServices.GetService<IStateSeal>();
            app.Use(async (http, inner) =>
            {
                using (StateSeals.Use(seal))
                {
                    await inner(http);
                }
            });
            next(app);
        };
    }
}
