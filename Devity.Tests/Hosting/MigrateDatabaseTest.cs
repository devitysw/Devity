using Devity.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Devity.Tests.Hosting;

public class MigrateDatabaseTest
{
    private sealed class AppContext(DbContextOptions<AppContext> options) : DbContext(options);

    private string folder = null!;

    [SetUp]
    public void SetUp() => folder = Path.Combine(Path.GetTempPath(), "devity-migrate-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static WebApplication Build(Action<IServiceCollection> register)
    {
        // Development validates scopes, as it does for the apps: a scoped service from the root provider throws.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        register(builder.Services);
        return builder.Build();
    }

    [TestCase(ServiceLifetime.Singleton)]
    [TestCase(ServiceLifetime.Scoped)]
    public async Task AFactoryOfEitherLifetime_IsUsed_AndTheSqliteFolderIsCreated(ServiceLifetime lifetime)
    {
        var file = Path.Combine(folder, "nested", "app.db");
        await using var app = Build(services =>
            services.AddDbContextFactory<AppContext>(o => o.UseSqlite($"Data Source={file}"), lifetime));

        await app.MigrateDatabaseAsync<AppContext>();

        Assert.That(File.Exists(file), Is.True);
    }

    [Test]
    public async Task WithoutAFactory_TheScopedContextIsUsed()
    {
        var file = Path.Combine(folder, "app.db");
        await using var app = Build(services => services.AddDbContext<AppContext>(o => o.UseSqlite($"Data Source={file}")));

        await app.MigrateDatabaseAsync<AppContext>();

        Assert.That(File.Exists(file), Is.True);
    }

    [TestCase("Data Source=:memory:")]
    [TestCase("Data Source=app;Mode=Memory;Cache=Shared")]
    [TestCase("Data Source=file:app.db?mode=ro")]
    [TestCase("")]
    public void SqliteFolder_IsNone_ForMemoryAndUris(string connectionString)
    {
        Assert.That(DevityDefaultsExtensions.SqliteFolder("Microsoft.EntityFrameworkCore.Sqlite", connectionString), Is.Null);
    }

    [Test]
    public void SqliteFolder_IsTheFilesFolder_AndNoneForOtherProviders()
    {
        var file = Path.Combine(Path.GetTempPath(), "x", "app.db");

        Assert.That(DevityDefaultsExtensions.SqliteFolder("Microsoft.EntityFrameworkCore.Sqlite", $"Filename={file}"),
            Is.EqualTo(Path.GetDirectoryName(file)));
        Assert.That(DevityDefaultsExtensions.SqliteFolder("Pomelo.EntityFrameworkCore.MySql", "Server=x;Database=y"), Is.Null);
    }
}
