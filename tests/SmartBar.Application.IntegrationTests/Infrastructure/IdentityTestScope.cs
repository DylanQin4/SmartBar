using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

public sealed class IdentityTestScope : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public IdentityTestScope(TestDatabase database, params IInterceptor[] interceptors)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => database.CreateContext(interceptors));
        services.AddIdentityCredentials();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    public ApplicationDbContext Context => _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    public IIdentityService Identity => _scope.ServiceProvider.GetRequiredService<IIdentityService>();

    public T Get<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }
}
