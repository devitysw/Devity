using Devity.BlazorTest.Components;
using Devity.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Nexlo (when Nexlo:ApiKey is set), /healthz, forwarded headers, Data Protection, error and status code pages,
// cookies, security headers, logging. A real app passes its DbContext: AddDevityDefaults<ApplicationDbContext>().
builder.AddDevityDefaults(o => o.DataProtectionKeysPath = Path.Combine(Path.GetTempPath(), "Devity.BlazorTest-keys"));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

app.UseDevityDefaults();
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
