# Devity

`Devity` is a small collection of .NET libraries published from a single repository.

Projects in this repo:

- `Devity.Extensions`: general-purpose C# extension methods and lightweight helpers.
- `Devity.Blazor`: reusable Blazor UI components.
- `Devity.Mailing`: a thin MailKit-based abstraction for template-driven email sending.
- `Devity.Identity`: the ASP.NET Core Identity account pages for Blazor (login, registration, 2FA, passkeys, ...) without the markup: each app writes its own pages, and the build fails when one is incomplete.
- `Devity.Payout`: a wrapper around the Payout API.
- `Devity.Hosting`: for ASP.NET Core apps deployed blue/green: whether this copy is live, background jobs that never run in two copies at once, `/healthz` with a database check, and `OwnServer` for calls to the app's own server (port or Unix socket).
- `Devity.Hosting.SignalR`: connect a SignalR client to the app's own hub, also when Kestrel listens on a Unix socket.
- `Devity.Sdk` / `Devity.Sdk.Library`: MSBuild project SDKs for Devity apps: net10.0, nullable, one central package catalog, lock files, and the implicit Devity.Hosting / Devity.Blazor references. See `Devity.Sdk/README.md`.
- `Devity.BlazorTest`: sample app on `Devity.Sdk` (imported from source) with `AddDevityDefaults`, the reconnect dialog and the error boundary.
- `Devity.IdentityTest`: sample app for `Devity.Identity`; the tests run every account flow against it.
- `Devity.Tests`: NUnit and bUnit test suite.

## Packages

Install the packages you need from NuGet:

```powershell
Install-Package Devity.Extensions
Install-Package Devity.Blazor
Install-Package Devity.Mailing
Install-Package Devity.Identity
Install-Package Devity.Payout
Install-Package Devity.Hosting
Install-Package Devity.Hosting.SignalR
```

`Devity.Sdk` and `Devity.Sdk.Library` are MSBuild SDKs, not packages to install: see [`Devity.Sdk/README.md`](./Devity.Sdk/README.md).

Package-specific documentation:

- [`Devity.Extensions/README.md`](./Devity.Extensions/README.md)
- [`Devity.Blazor/README.md`](./Devity.Blazor/README.md)
- [`Devity.Mailing/README.md`](./Devity.Mailing/README.md)
- [`Devity.Identity/README.md`](./Devity.Identity/README.md)
- [`Devity.Payout/README.md`](./Devity.Payout/README.md)
- [`Devity.Hosting/README.md`](./Devity.Hosting/README.md)
- [`Devity.Hosting.SignalR/README.md`](./Devity.Hosting.SignalR/README.md)
- [`Devity.Sdk/README.md`](./Devity.Sdk/README.md)

## Requirements

- `Devity.Extensions`: `net10.0`
- `Devity.Blazor`: `net10.0`
- `Devity.Mailing`: `net10.0`
- `Devity.Identity`: `net10.0` (ASP.NET Core, Devity.Mailing)
- `Devity.Payout`: `net10.0`
- `Devity.Hosting`: `net10.0` (ASP.NET Core, EF Core, Nexlo.Client)
- `Devity.Hosting.SignalR`: `net10.0` (Devity.Hosting, SignalR client)
- `Devity.Sdk`, `Devity.Sdk.Library`: MSBuild SDKs for apps on `net10.0`

## Local Development

Restore and build the solution:

```bash
dotnet restore
dotnet build Devity.sln
```

Run the test suite:

```bash
dotnet test Devity.sln
```

Run the Blazor sample app:

```bash
dotnet run --project Devity.BlazorTest
```

If you change `Devity.Blazor` styles, rebuild the generated stylesheet:

```bash
npm install --prefix Devity.Blazor
npm run build:css --prefix Devity.Blazor
```

## Versioning

The packages follow [Semantic Versioning](https://semver.org) and share one version: every release
publishes all of them as, say, `2027.3.1`, so `Devity.Mailing 2027.3.1` always depends on
`Devity.Extensions 2027.3.1`.

The major number starts at **2027** on purpose. Until December 2026 the packages had date versions
(`yyyy.M.d.HHmm`, up to `2026.12.5.1815`), and NuGet and Renovate compare versions numerically: a fresh
`1.0.0` would sort below all of them and apps would never be offered it. `2027.0.0` sorts above every date
version. From here on the major is a plain counter, not a year: a breaking change goes to `2028.0.0`
whenever it happens.

Releases are published by hand: run **Publish all NuGet packages** ([`main.yml`](.github/workflows/main.yml))
from the Actions tab on `main`. There is nothing to type in: it works out the next version from the
[conventional commit](https://www.conventionalcommits.org) messages since the last `vX.Y.Z` tag that touch a
package folder or `Directory.Build.props`, and the run summary shows the version and which commit counted as
what:

| Commit | Release |
| --- | --- |
| `feat(Devity.Blazor)!: ...`, or a `BREAKING CHANGE:` footer | major (`2027.3.1` -> `2028.0.0`) |
| `feat(...): ...` | minor (`2027.3.1` -> `2027.4.0`) |
| `fix`, `perf`, `refactor`, `revert`, or a subject that isn't a conventional commit | patch (`2027.3.1` -> `2027.3.2`) |
| `docs`, `test`, `ci`, `chore`, `build`, `style` only | nothing is published |

It publishes the packages with that version (NuGet trusted publishing), then tags the commit `vX.Y.Z` and
creates a GitHub release listing the commits. The version logic lives in
[`dkorecko/reusable-workflows`](https://github.com/dkorecko/reusable-workflows) (`semver-version.yml` and
`semver-release.yml`), shared with Nexlo.Client.

So: mark breaking changes with `!` before you release, because apps automerge minor and patch updates of `Devity.*` (Renovate,
see `dkorecko/reusable-workflows/renovate`) but get a pull request to review for a major one.

To re-publish one package of an existing release (say its job failed), run *Publish NuGet Package* by hand
with that release's version. Local builds get version `0.0.0-local`.

## Notes

- Pull requests are built and tested by [`ci.yml`](.github/workflows/ci.yml). Merging to `main` publishes nothing
  until you run the release workflow.
