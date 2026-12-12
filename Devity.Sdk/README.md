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
| `ManagePackageVersionsCentrally` | `true`, with the catalog below |
| `RestorePackagesWithLockFile` | `true`: a swapped or re-published package fails restore |
| `NuGetAudit` / `NuGetAuditMode` | `true` / `all` |
| Assembly metadata | `DevitySdkVersion` |

**Implicit references (web):** `Devity.Hosting` (with Nexlo.Client) and `Devity.Blazor`, at the SDK's own version.
`<DevityBlazor>false</DevityBlazor>` leaves out Devity.Blazor (an app without Razor components);
`<DevityImplicitReferences>false</DevityImplicitReferences>` leaves out both. A project that references one of
them itself, as a package or a project, keeps its own reference.

## Package versions

The SDK turns on Central Package Management and supplies the versions of the shared packages
(`Sdk/Packages.props`): ASP.NET Core, EF Core and its providers (Microting.EntityFrameworkCore.MySql held at exactly
10.0.14, MySqlConnector at 2.6.2), Microsoft.Extensions, Devity.*, Nexlo.Client, and the test stack. Apps write
references without a version:

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.Tools" />
```

Packages only one app uses get their version from the app repository's own `Directory.Packages.props` (without
setting `ManagePackageVersionsCentrally` there, so projects not on the SDK are unaffected). A one-off exception:
`<PackageReference Include="…" VersionOverride="…" />`. `<DevityPackageCatalog>false</DevityPackageCatalog>` turns
the catalog off.

## Versioning

Released in lockstep with the other Devity packages. A catalog update is a `fix(deps)` commit and so a patch
release; a default that changes behaviour is a major one.
