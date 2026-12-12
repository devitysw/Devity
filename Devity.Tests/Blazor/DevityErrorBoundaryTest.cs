using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Devity.Tests.Blazor;

public class DevityErrorBoundaryTest
{
    private sealed class Thrower : ComponentBase
    {
        [Parameter] public Exception? Exception { get; set; }

        protected override void OnParametersSet()
        {
            if (Exception is not null)
            {
                throw Exception;
            }
        }
    }

    private sealed class ListLoggerProvider : ILoggerProvider, ILogger
    {
        public readonly List<(LogLevel Level, string Message)> Entries = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));

        public void Dispose()
        {
        }
    }

    private static (Bunit.TestContext Context, ListLoggerProvider Logs) NewContext()
    {
        var ctx = new Bunit.TestContext();
        var logs = new ListLoggerProvider();
        ctx.Services.AddLogging(b => b.AddProvider(logs));
        return (ctx, logs);
    }

    [Test]
    public void ShowsTheAppsTemplate_WithTheLoggedErrorId()
    {
        var (ctx, logs) = NewContext();
        using var _ = ctx;

        var cut = ctx.RenderComponent<DevityErrorBoundary>(p => p
            .AddChildContent<Thrower>(t => t.Add(x => x.Exception, new InvalidOperationException("bug")))
            .Add(x => x.ErrorTemplate, error => $"<p class='app-error'>{error.Message} [{error.ErrorId}] {error.Exception is null}</p>"));

        var text = cut.Find(".app-error").TextContent;
        Assert.That(text, Does.StartWith("Something went wrong here."));
        Assert.That(text, Does.EndWith("True"), "no exception details outside Development");
        var errorId = text.Split('[', ']')[1];
        Assert.That(logs.Entries.Single(e => e.Level == LogLevel.Error).Message, Does.Contain(errorId));
    }

    [Test]
    public void ClosedCircuitExceptions_AreNotLogged()
    {
        var (ctx, logs) = NewContext();
        using var _ = ctx;

        ctx.RenderComponent<DevityErrorBoundary>(p => p
            .AddChildContent<Thrower>(t => t.Add(x => x.Exception, new JSDisconnectedException("gone"))));

        Assert.That(logs.Entries.Where(e => e.Level >= LogLevel.Error), Is.Empty);
    }

    [Test]
    public void DefaultMarkup_HasATryAgainButton_AndRecoversOnNavigation()
    {
        var (ctx, _) = NewContext();
        using var __ = ctx;
        var exception = (Exception?)new InvalidOperationException("bug");

        var cut = ctx.RenderComponent<DevityErrorBoundary>(p => p
            .AddChildContent<Thrower>(t => t.Add(x => x.Exception, exception)));

        Assert.That(cut.Find(".devity-error-boundary button").TextContent, Is.EqualTo("Try again"));

        cut.SetParametersAndRender(p => p.AddChildContent("<p class='ok'>fine</p>"));
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/elsewhere");

        cut.WaitForAssertion(() => Assert.That(cut.Find(".ok").TextContent, Is.EqualTo("fine")));
    }
}
