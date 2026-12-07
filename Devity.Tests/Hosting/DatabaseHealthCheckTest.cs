using Devity.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Devity.Tests.Hosting;

public class DatabaseHealthCheckTest
{
    private sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options);

    [Test]
    public async Task Healthy_WithAContextFactory()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContextFactory<TestContext>(o => o.UseInMemoryDatabase(nameof(Healthy_WithAContextFactory)));
        services.AddDevityHosting<TestContext>();

        var report = await Check(services);

        Assert.That(report.Status, Is.EqualTo(HealthStatus.Healthy));
    }

    [Test]
    public async Task Healthy_WithAScopedContext()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<TestContext>(o => o.UseInMemoryDatabase(nameof(Healthy_WithAScopedContext)));
        services.AddDevityHosting<TestContext>();

        var report = await Check(services);

        Assert.That(report.Status, Is.EqualTo(HealthStatus.Healthy));
        Assert.That(report.Entries.Keys, Is.EquivalentTo(new[] { "database" }));
    }

    [Test]
    public void RegistersLiveInstance()
    {
        var services = new ServiceCollection();
        services.AddDbContext<TestContext>(o => o.UseInMemoryDatabase(nameof(RegistersLiveInstance)));
        services.AddDevityHosting<TestContext>();

        using var provider = services.BuildServiceProvider();
        Assert.That(provider.GetRequiredService<LiveInstance>(), Is.SameAs(provider.GetRequiredService<LiveInstance>()));
    }

    private static async Task<HealthReport> Check(ServiceCollection services)
    {
        await using var provider = services.BuildServiceProvider();
        return await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();
    }
}
