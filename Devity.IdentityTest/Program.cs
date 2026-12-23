using Devity.Hosting;
using Devity.Identity;
using Devity.Identity.Blocks;
using Devity.IdentityTest;
using Devity.IdentityTest.Components;
using Devity.IdentityTest.Components.Account;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddDevityDefaults(o => o.DataProtectionKeysPath = Path.Combine(Path.GetTempPath(), "Devity.IdentityTest-keys"));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContext<SampleContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? $"Data Source={Path.Combine(Path.GetTempPath(), "Devity.IdentityTest.db")}"));

builder.Services.AddDevityIdentity<SampleUser>(o =>
    {
        o.AppName = "Devity sample";
        o.TitleFormat = "{0} - Devity sample";
        o.Identity.SignIn.RequireConfirmedAccount = true;
        o.Identity.Password.RequiredLength = 8;
        o.Identity.Password.RequireUppercase = false;
        o.Identity.Password.RequireNonAlphanumeric = false;
        o.Identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
        o.Draw<AccountButton, SampleButton>();
        o.RegisterWith<SampleRegisterInput, SampleRegisterFields>();
    })
    .AddEntityFrameworkStores<SampleContext>()
    .AddDevityAccountMail<SampleUser>(builder.Configuration);
builder.Services.AddScoped<AccountEvents<SampleUser>, SampleAccountEvents>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<SampleContext>().Database.EnsureCreated();

app.UseDevityDefaults();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapDevityIdentity<SampleUser>();

app.Run();

/// <summary>Public for WebApplicationFactory.</summary>
public partial class Program;
