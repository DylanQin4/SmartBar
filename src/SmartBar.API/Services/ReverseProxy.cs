using Microsoft.AspNetCore.HttpOverrides;

namespace SmartBar.API.Services;

public static class ReverseProxy
{
    public const string Section = "ReverseProxy";
    public const string CloudflareClientIpHeader = "CF-Connecting-IP";

    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        var trustedNetworks = section.GetSection("TrustedNetworks").Get<string[]>() ?? [];

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            if (!section.GetValue<bool>("Enabled"))
                return;

            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardedForHeaderName = section.GetValue<string>("ClientIpHeader") ?? CloudflareClientIpHeader;
            foreach (var network in trustedNetworks)
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });

        return services;
    }
}
