using System.Diagnostics;
using System.Text.Json;

namespace Devity.Tests.Sdk;

/// <summary>
/// The Web SDK's implicit reference to Microsoft.AspNetCore.App.Internal.Assets follows the catalog's ASP.NET Core
/// version, not the version bundled with the installed .NET SDK, so packages.lock.json is the same on every machine.
/// Evaluates Devity.BlazorTest (which imports the SDK from source) with dotnet msbuild.
/// </summary>
public class AspNetCoreInternalAssetsPinTest
{
    private const string Package = "Microsoft.AspNetCore.App.Internal.Assets";

    [Test]
    public void ImplicitReference_UsesCatalogVersion()
    {
        var result = Evaluate();

        var catalogVersion = result.GetProperty("Properties").GetProperty("DevityAspNetCoreVersion").GetString();
        Assert.That(catalogVersion, Is.Not.Null.And.Not.Empty);
        Assert.That(ImplicitReferenceVersion(result), Is.EqualTo(catalogVersion));
    }

    [Test]
    public void ImplicitReference_FollowsCatalog_NotBundledVersion()
    {
        // No .NET SDK bundles this version, so it can only come from the pin.
        var result = Evaluate("-p:DevityAspNetCoreVersion=10.0.999");

        Assert.That(ImplicitReferenceVersion(result), Is.EqualTo("10.0.999"));
    }

    private static string? ImplicitReferenceVersion(JsonElement result) =>
        result.GetProperty("Items").GetProperty("PackageReference").EnumerateArray()
            .Where(item => item.GetProperty("Identity").GetString() == Package)
            .Select(item => item.GetProperty("Version").GetString())
            .SingleOrDefault();

    private static JsonElement Evaluate(params string[] extraArguments)
    {
        var project = Path.Combine(RepositoryRoot(), "Devity.BlazorTest", "Devity.BlazorTest.csproj");
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[]
                 {
                     "msbuild", project, "-nologo", "-t:ProcessFrameworkReferences",
                     "-getItem:PackageReference", "-getProperty:DevityAspNetCoreVersion",
                 }.Concat(extraArguments))
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.That(process.WaitForExit(TimeSpan.FromMinutes(2)), Is.True, "dotnet msbuild timed out");
        Assert.That(process.ExitCode, Is.Zero, $"{output.Result}\n{error.Result}");

        return JsonDocument.Parse(output.Result).RootElement.Clone();
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(NUnit.Framework.TestContext.CurrentContext.TestDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Devity.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Devity.sln not found above the test directory.");
    }
}
