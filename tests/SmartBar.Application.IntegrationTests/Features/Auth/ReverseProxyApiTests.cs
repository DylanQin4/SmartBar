using System.Net;
using System.Net.Http.Json;
using SmartBar.Application.IntegrationTests.Infrastructure;

namespace SmartBar.Application.IntegrationTests.Features.Auth;

[Collection(PostgresCollection.Name)]
public class ReverseProxyApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly IPAddress Tunnel = IPAddress.Parse("172.18.0.5");

    private ApiFactory Api(bool enabled, IPAddress remoteIp) => new(Database, authenticationPermitLimit: 2,
        settings: new Dictionary<string, string?>
        {
            ["ReverseProxy:Enabled"] = enabled.ToString(),
            ["ReverseProxy:TrustedNetworks:0"] = "172.18.0.0/16"
        },
        remoteIp: remoteIp);

    private static Task<HttpResponseMessage> LoginFrom(HttpClient client, string clientIp)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { userName = "nobody", password = "Mauvais1!" })
        };
        request.Headers.Add("CF-Connecting-IP", clientIp);
        return client.SendAsync(request);
    }

    private static async Task<HttpStatusCode[]> ThreeAttemptsThenAnotherClient(ApiFactory api)
    {
        var client = api.NewDevice();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            statuses.Add((await LoginFrom(client, "203.0.113.1")).StatusCode);
        statuses.Add((await LoginFrom(client, "203.0.113.2")).StatusCode);
        return statuses.ToArray();
    }

    [Fact]
    public async Task BehindTheTrustedTunnel_EachVisitorHasItsOwnRateLimit()
    {
        await using var api = Api(enabled: true, Tunnel);

        var statuses = await ThreeAttemptsThenAnotherClient(api);

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests, HttpStatusCode.Unauthorized], statuses);
    }

    [Fact]
    public async Task FromAnUntrustedAddress_TheHeaderIsIgnored()
    {
        await using var api = Api(enabled: true, IPAddress.Parse("198.51.100.7"));

        var statuses = await ThreeAttemptsThenAnotherClient(api);

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task WhenDisabled_TheHeaderIsIgnored()
    {
        await using var api = Api(enabled: false, Tunnel);

        var statuses = await ThreeAttemptsThenAnotherClient(api);

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }
}
