using Microsoft.AspNetCore.HttpOverrides;
using Module.Infrastructure.Configuration;
using System.Net;

namespace Module.Api.Infrastructure;

public static class TrustedProxiesExtensions
{
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var knownNetworks = configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
        var knownProxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
        if (knownNetworks.Length == 0 && knownProxies.Length == 0)
            throw RequiredConfiguration.Missing(["ForwardedHeaders:KnownNetworks:0"]);

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var network in knownNetworks)
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            foreach (var proxy in knownProxies)
                options.KnownProxies.Add(IPAddress.Parse(proxy));
        });
    }
}
