using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Users.Enums;
using System.Net.Http.Json;
using ConnectionStrings = SmartBar.Shared.Services;
using UserAccount = SmartBar.Domain.Features.Users.Entities.User;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

public sealed class ApiFactory(TestDatabase database, int authenticationPermitLimit = 1000) : WebApplicationFactory<Program>
{
    public const string Password = "Mot2passe!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{ConnectionStrings.Database}", database.ConnectionString);
        builder.UseSetting("RateLimiting:Authentication:PermitLimit", authenticationPermitLimit.ToString());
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

public static class ApiClientExtensions
{
    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string userName, string password)
        => client.PostAsJsonAsync("/api/auth/login", new { userName, password });
}
