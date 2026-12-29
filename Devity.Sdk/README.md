# Devity.Sdk and Devity.Sdk.Library

MSBuild project SDKs for Devity apps, so that project setup and package versions live in one place: a .NET or EF Core
upgrade is one Devity release instead of a pull request per app.

- **`Devity.Sdk`**: the web host project. Wraps `Microsoft.NET.Sdk.Web`.
- **`Devity.Sdk.Library`**: the app's class libraries and test projects. Wraps `Microsoft.NET.Sdk`. Not for packages
  published to nuget.org, which keep their own multi-targeting.

## Opting in

```jsonc
// global.json, at the repository root. Renovate updates the msbuild-sdks versions.
{
  "sdk": { "version": "10.0.100", "rollForward": "latestMajor" },
  "msbuild-sdks": { "Devity.Sdk": "2028.0.0", "Devity.Sdk.Library": "2028.0.0" }
}
```

```xml
<Project Sdk="Devity.Sdk">          <!-- the web host -->
<Project Sdk="Devity.Sdk.Library">  <!-- libraries and tests -->
```

`rollForward: latestMajor`: the target framework comes from the SDK package (net10.0), so a newer .NET SDK on a
machine still builds the app.

## What it sets

Each only when the project (or its `Directory.Build.props`) has not set it:

| Property | Value |
|---|---|
| `TargetFramework` | `net10.0` (not set when the project has `TargetFrameworks`) |
| `Nullable`, `ImplicitUsings` | `enable` |
| `IsPackable` | `false` |
| `BlazorDisableThrowNavigationException` (web) | `true` |
| Its runtime switch (library, with `Microsoft.AspNetCore.Mvc.Testing`) | on: a test project runs the app under its own runtimeconfig.json, so without it a redirect during static rendering throws `NavigationException` in tests but not in production. `<BlazorDisableThrowNavigationException>false</BlazorDisableThrowNavigationException>` leaves it out |
| `ManagePackageVersionsCentrally` | `true`, with the catalog below |
| `RestorePackagesWithLockFile` | `true`: a swapped or re-published package fails restore |
| `NuGetAudit` / `NuGetAuditMode` | `true` / `all` |
| Assembly metadata | `DevitySdkVersion` |

**Implicit references (web):** `Devity.Hosting` (with Nexlo.Client) and `Devity.Blazor`, at the SDK's own version.
`<DevityBlazor>false</DevityBlazor>` leaves out Devity.Blazor (an app without Razor components);
`<DevityImplicitReferences>false</DevityImplicitReferences>` leaves out both. A project that references one of
them itself, as a package or a project, keeps its own reference.

## Production checks

An app on `Devity.Sdk` does not build until it has what every Devity app needs in production. The checks read the
compiled app, including the code generated from `.razor` files, so they run on every local and deploy build and cost
no CI minutes:

| Rule | The app must |
|---|---|
| DEVITY001 | call `builder.AddDevityDefaults()` and `app.UseDevityDefaults()` |
| DEVITY002 | have a page at the error path (`/Error`, or `o.ErrorPath`) with `@attribute [AllowAnonymous]` and `@attribute [ExcludeFromInteractiveRouting]`, so signed-out visitors see it and it renders without a live connection |
| DEVITY003 | the same for the not-found path (`/not-found`, or `o.NotFoundPath`) |
| DEVITY004 | render `<DevityReconnectModal>` (in `App.razor`) |
| DEVITY005 | wrap `@Body` in `<DevityErrorBoundary>` in every layout used by interactive pages: a layout used only by pages with `[ExcludeFromInteractiveRouting]` needs none |
| DEVITY006 (warning) | not call `app.UseHttpsRedirection()` itself: `UseDevityDefaults` redirects when the app serves https, and behind nginx the call only logs "Failed to determine the https port". `o.HttpsRedirection = false` keeps the app's own |
| DEVITY007 (warning) | give every page that sets its own `@rendermode` its own `<DevityErrorBoundary>`: such a page is its own interactive root, so the layout's boundary, rendered statically, never sees its errors. Wrap a child component that holds the page's logic (the boundary catches its descendants, not the page's own lifecycle), or make interactivity app-wide with `<Routes @rendermode="…" />` |
| DEVITY008 (warning) | pass `mysql => mysql.EnableDevityRetryOnFailure()` (Devity.Hosting; or the app's own `ExecutionStrategy`) to every `UseMySql`: while MySQL restarts, for example in the nightly NixOS upgrade, queries then wait and retry instead of failing with "Unable to connect to any of the specified MySQL hosts". The provider's `EnableRetryOnFailure()` is not enough: it does not retry a connection lost in the middle of a request. With retries on, EF refuses a transaction the app opens itself outside the strategy: run such code through `db.Database.CreateExecutionStrategy().ExecuteAsync(…)` |
| DEVITY009 | (with Devity.Identity) have every account page, on the package's class: see [What every app must have](../Devity.Identity/README.md#what-every-app-must-have) |
| DEVITY010 | (with Devity.Identity) use every part of each account page, such as the passkey button on the login page |

The Blazor rules (002-005, 007) apply only with `DevityBlazor` on. Setting `o.ErrorPath` or `o.NotFoundPath` to `null`
switches its page off and its check with it. The pages, the dialog's markup and the error template stay the app's
own design; the checks only make sure they exist.

DEVITY001-005, 009 and 010 are errors. To switch one off, say why next to it: `<NoWarn>$(NoWarn);DEVITY005</NoWarn>` in the project, or
`@attribute [System.Diagnostics.CodeAnalysis.SuppressMessage("Devity", "DEVITY005", Justification = "…")]` on one
layout. `<DevityAppChecks>false</DevityAppChecks>` switches all of them off.

At run time, `UseDevityDefaults` checks what the build cannot see: that both pages are endpoints a signed-out
visitor can open (a fallback authorization policy set in code would send them to the login page). Outside
Development a problem makes `/healthz` unhealthy, so the deploy never goes live, and is logged at startup.

New rules arrive as warnings in a minor release (apps automerge those) and become errors only in the next major. DEVITY009
and 010 are the exception: a new page or part in Devity.Identity fails the build of the apps without it, so the update
waits instead of merging by itself.

## Package versions

The SDK turns on Central Package Management and supplies the versions of the shared packages
(`Sdk/Packages.props`): ASP.NET Core, EF Core and its providers (Microting.EntityFrameworkCore.MySql held at exactly
10.0.14, MySqlConnector at 2.6.2), Microsoft.Extensions, Devity.*, Nexlo.Client, and the test stack. Apps write
references without a version:

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.Tools" />
```

Packages only one app uses get their version from the app repository's own `Directory.Packages.props` (without
setting `ManagePackageVersionsCentrally` there, so projects not on the SDK are unaffected). An app with no packages of
its own needs no such file. A one-off exception:
`<PackageReference Include="…" VersionOverride="…" />`. `<DevityPackageCatalog>false</DevityPackageCatalog>` turns
the catalog off.

**The lock file does not depend on the installed .NET SDK.** The Web SDK adds an implicit reference to
`Microsoft.AspNetCore.App.Internal.Assets` at the ASP.NET Core patch bundled with whichever .NET SDK restores (SDK
11.0.100 bundles 10.0.15, 10.0.405 and 11.0.101 bundle 10.0.16), and that version is written to `packages.lock.json`.
Under `rollForward: latestMajor` two machines or two CI runner images would write different lock files, and
`--locked-mode` fails with NU1004. The SDK pins that reference to the catalog's ASP.NET Core version
(`DevityAspNetCoreVersion`), so the lock file changes only with a Devity.Sdk release. This needs the catalog, so it
does not apply to a project with `ManagePackageVersionsCentrally` set to `false`.

## Versioning

Released in lockstep with the other Devity packages. A catalog update is a `fix(deps)` commit and so a patch
release; a default that changes behaviour is a major one.
