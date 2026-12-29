using Devity.Extensions.Templates;
using Devity.Identity;
using Devity.IdentityTest;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Devity.Tests.Identity;

public class AccountMailTest
{
    private const string Link = "https://a.test/Account/ConfirmEmail?userId=1&code=x";
    private static readonly SampleUser User = new() { FullName = "Test" };

    [Test]
    public async Task AnAppsEmailSender_GetsEncodedLinks_LikeFromTheTemplate()
    {
        var sender = new Sender();
        var mailer = new AccountMailer<SampleUser>(
            new ServiceCollection().AddSingleton<IEmailSender<SampleUser>>(sender).BuildServiceProvider(), NullLogger<AccountMailer<SampleUser>>.Instance);

        Assert.That(mailer.Available, Is.True);
        Assert.That(await mailer.SendConfirmationAsync(User, "a@a.test", Link), Is.True);
        Assert.That(sender.Links.Single(), Is.EqualTo("https://a.test/Account/ConfirmEmail?userId=1&amp;code=x"));
    }

    [Test]
    public async Task WithoutASender_NothingIsAvailable()
    {
        var mailer = new AccountMailer<SampleUser>(new ServiceCollection().BuildServiceProvider(), NullLogger<AccountMailer<SampleUser>>.Instance);

        Assert.That(mailer.Available, Is.False);
        Assert.That(await mailer.SendPasswordResetAsync(User, "a@a.test", Link), Is.False);
    }

    [Test]
    public void ATemplateFromMemory_EncodesItsValues() =>
        Assert.That(DevityTemplate.FromHtml("<a href=\"{LINK}\">").AddKey("{LINK}", "?a=1&b=\"").PopulateTemplate(),
            Is.EqualTo("<a href=\"?a=1&amp;b=&quot;\">"));

    private sealed class Sender : IEmailSender<SampleUser>
    {
        public List<string> Links { get; } = [];
        public Task SendConfirmationLinkAsync(SampleUser user, string email, string confirmationLink) => Add(confirmationLink);
        public Task SendPasswordResetLinkAsync(SampleUser user, string email, string resetLink) => Add(resetLink);
        public Task SendPasswordResetCodeAsync(SampleUser user, string email, string resetCode) => Add(resetCode);

        private Task Add(string link)
        {
            Links.Add(link);
            return Task.CompletedTask;
        }
    }
}
