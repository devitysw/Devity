using System.Net;
using Devity.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Devity.Tests.Hosting;

public class DevitySetupCheckTest
{
    private static async Task<WebApplication> StartAsync(
        string environment,
        Action<WebApplication> map,
        Action<IServiceCollection>? services = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.AddDevityDefaults(o => o.DataProtection = false);
        services?.Invoke(builder.Services);
        var app = builder.Build();
        app.UseDevityDefaults();
        map(app);
        await app.StartAsync();
        return app;
    }

    private static async Task<(HttpStatusCode Status, string Body)> HealthzAsync(WebApplication app)
    {
        var response = await app.GetTestClient().GetAsync("/healthz");
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static void MapPages(WebApplication app)
    {
        app.MapGet("/Error", () => "error");
        app.MapGet("/not-found", () => "not found");
    }

    [Test]
    public async Task Healthz_IsHealthy_WhenBothPagesAreOpenToEveryone()
    {
        await using var app = await StartAsync(Environments.Production, MapPages);

        Assert.That(await HealthzAsync(app), Is.EqualTo((HttpStatusCode.OK, "Healthy")));
    }

    [Test]
    public async Task Healthz_IsUnhealthy_OutsideDevelopment_WithoutTheErrorPage()
    {
        await using var app = await StartAsync(Environments.Production, a => a.MapGet("/not-found", () => "not found"));

        Assert.That(await HealthzAsync(app), Is.EqualTo((HttpStatusCode.ServiceUnavailable, "Unhealthy")));
    }

    [Test]
    public async Task Healthz_StaysHealthy_InDevelopment()
    {
        await using var app = await StartAsync(Environments.Development, _ => { });

        Assert.That(await HealthzAsync(app), Is.EqualTo((HttpStatusCode.OK, "Healthy")));
    }

    [Test]
    public async Task APageBehindTheFallbackPolicy_IsAProblem_UnlessItAllowsAnonymous()
    {
        void RequireSignIn(IServiceCollection services) => services.AddAuthorization(o =>
            o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        await using (var app = await StartAsync(Environments.Production, MapPages, RequireSignIn))
        {
            Assert.That(app.Services.GetRequiredService<DevitySetupCheck>().Problems,
                Is.EqualTo(new[]
                {
                    "The error page /Error requires sign-in, so signed-out visitors get the login page instead: add [AllowAnonymous] to it.",
                    "The not-found page /not-found requires sign-in, so signed-out visitors get the login page instead: add [AllowAnonymous] to it.",
                }));
        }

        await using (var app = await StartAsync(Environments.Production, a =>
                     {
                         a.MapGet("/Error", () => "error").AllowAnonymous();
                         a.MapGet("/not-found", () => "not found").AllowAnonymous();
                     }, RequireSignIn))
        {
            Assert.That(app.Services.GetRequiredService<DevitySetupCheck>().Problems, Is.Empty);
        }
    }

    [Test]
    public async Task APageWithAuthorize_IsAProblem()
    {
        await using var app = await StartAsync(Environments.Production, a =>
        {
            a.MapGet("/Error", () => "error").RequireAuthorization();
            a.MapGet("/not-found", () => "not found");
        }, s => s.AddAuthorization());

        Assert.That(app.Services.GetRequiredService<DevitySetupCheck>().Problems, Has.Count.EqualTo(1)
            .And.Some.StartsWith("The error page /Error requires sign-in"));
    }

    [Test]
    public void PagesSwitchedOff_AreNotChecked()
    {
        var options = new DevityDefaultsOptions { ErrorPath = null, NotFoundPath = null };

        Assert.That(DevitySetupCheck.FindProblems([], options, fallbackPolicy: null), Is.Empty);
    }
}
