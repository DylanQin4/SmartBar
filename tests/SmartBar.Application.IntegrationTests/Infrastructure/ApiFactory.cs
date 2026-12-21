using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Users.Enums;
using System.Net.Http.Json;
using ConnectionStrings = SmartBar.Shared.Services;
using UserAccount = SmartBar.Domain.Features.Users.Entities.User;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

public sealed class ApiFactory(
    TestDatabase database,
    int authenticationPermitLimit = 1000,
    IReadOnlyDictionary<string, string?>? settings = null,
    IPAddress? remoteIp = null) : WebApplicationFactory<Program>
{
    public const string Password = "Mot2passe!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{ConnectionStrings.Database}", database.ConnectionString);
        builder.UseSetting("RateLimiting:Authentication:PermitLimit", authenticationPermitLimit.ToString());
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            builder.UseSetting(key, value);

        if (remoteIp is not null)
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpStartupFilter(remoteIp)));
    }

    public HttpClient NewDevice() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public async Task<UserAccount> CreateUserAsync(string userName, UserRoles roles, string password = Password)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var user = UserAccount.Create(userName, userName, null, roles);
        context.Users.Add(user);
        await scope.ServiceProvider.GetRequiredService<IIdentityService>()
            .CreateCredentialsAsync(user.Id, user.UserName, password, CancellationToken.None);
        return user;
    }

    public async Task<HttpClient> LoggedInAsync(string userName, string password = Password)
    {
        var client = NewDevice();
        var response = await client.LoginAsync(userName, password);
        response.EnsureSuccessStatusCode();
        return client;
    }
}

public sealed class RemoteIpStartupFilter(IPAddress remoteIp) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress = remoteIp;
            return nextMiddleware(context);
        });
        next(app);
    };
}

public static class ApiClientExtensions
{
    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string userName, string password)
        => client.PostAsJsonAsync("/api/auth/login", new { userName, password });
}
