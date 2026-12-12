using Devity.Hosting;
using Microsoft.Extensions.Configuration;

namespace Devity.Tests.Hosting;

public class SecretsInFilesTest
{
    [Test]
    public void FindsSecretsWhoseValueComesFromAFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "appsettings.json"), """
                {
                  "ConnectionStrings": { "Default": "Server=db;User=app;Password=hunter2", "Cache": "Data Source=app.db" },
                  "Mail": { "Password": "smtp-secret", "Host": "smtp.example.com" },
                  "Nexlo": { "ApiKey": "from-file" },
                  "Stripe": { "WebhookSecret": "" }
                }
                """);
            var configuration = new ConfigurationBuilder()
                .SetBasePath(directory.FullName)
                .AddJsonFile("appsettings.json")
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Nexlo:ApiKey"] = "from-environment" })
                .Build();

            var found = SecretsInFiles.Find(configuration).ToList();

            Assert.That(found, Is.EquivalentTo(new[] { "ConnectionStrings:Default", "Mail:Password" }));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
