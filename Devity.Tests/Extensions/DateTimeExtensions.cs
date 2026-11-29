using System.Globalization;

namespace Devity.Tests.Extensions;

public class DateTimeExtensionsTest
{
    [Test]
    public void ToTimeAgoStringTest()
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            Assert.That(DateTime.Now.AddSeconds(-30).ToTimeAgoString(), Is.EqualTo("just now"));
            Assert.That(DateTime.Now.AddMinutes(-5).ToTimeAgoString(), Is.EqualTo("5 min ago"));
            Assert.That(DateTime.Now.AddHours(-3).ToTimeAgoString(), Is.EqualTo("3 hr ago"));
            Assert.That(DateTime.Now.AddDays(-1).ToTimeAgoString(), Is.EqualTo("1 day ago"));
            Assert.That(DateTime.Now.AddDays(-4).ToTimeAgoString(), Is.EqualTo("4 days ago"));

            // DateTime.Kind should decide whether "now" is DateTime.Now or DateTime.UtcNow.
            Assert.That(DateTime.UtcNow.AddMinutes(-5).ToTimeAgoString(), Is.EqualTo("5 min ago"));

            CultureInfo.CurrentUICulture = new CultureInfo("sk");
            Assert.That(DateTime.Now.AddSeconds(-30).ToTimeAgoString(), Is.EqualTo("práve teraz"));
            Assert.That(DateTime.Now.AddMinutes(-5).ToTimeAgoString(), Is.EqualTo("pred 5 min"));
            Assert.That(DateTime.Now.AddHours(-3).ToTimeAgoString(), Is.EqualTo("pred 3 hod"));
            Assert.That(DateTime.Now.AddDays(-1).ToTimeAgoString(), Is.EqualTo("pred 1 dňom"));
            Assert.That(DateTime.Now.AddDays(-4).ToTimeAgoString(), Is.EqualTo("pred 4 dňami"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [Test]
    public void ToTimeAgoStringWithNowTest()
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

            // Not the system clock: a made-up present, so the result never depends on when the test runs.
            var now = new DateTime(2026, 10, 7, 14, 0, 0);

            Assert.That(now.AddSeconds(-59).ToTimeAgoString(now), Is.EqualTo("just now"));
            Assert.That(now.AddSeconds(-60).ToTimeAgoString(now), Is.EqualTo("1 min ago"));
            Assert.That(now.AddMinutes(-59).ToTimeAgoString(now), Is.EqualTo("59 min ago"));
            Assert.That(now.AddMinutes(-60).ToTimeAgoString(now), Is.EqualTo("1 hr ago"));
            Assert.That(now.AddHours(-23).ToTimeAgoString(now), Is.EqualTo("23 hr ago"));
            Assert.That(now.AddHours(-24).ToTimeAgoString(now), Is.EqualTo("1 day ago"));
            Assert.That(now.AddHours(-47).ToTimeAgoString(now), Is.EqualTo("1 day ago"));
            Assert.That(now.AddHours(-48).ToTimeAgoString(now), Is.EqualTo("2 days ago"));
            Assert.That(now.AddDays(-400).ToTimeAgoString(now), Is.EqualTo("400 days ago"));

            // Something that has not happened yet, as far as "now" knows, is not "ago".
            Assert.That(now.AddMinutes(5).ToTimeAgoString(now), Is.EqualTo("just now"));

            // The kind of the values is left alone: it is the caller's job to give two in the same zone.
            var utcNow = new DateTime(2026, 10, 7, 14, 0, 0, DateTimeKind.Utc);
            Assert.That(utcNow.AddMinutes(-5).ToTimeAgoString(utcNow), Is.EqualTo("5 min ago"));

            CultureInfo.CurrentUICulture = new CultureInfo("sk");
            Assert.That(now.AddMinutes(-5).ToTimeAgoString(now), Is.EqualTo("pred 5 min"));
            Assert.That(now.AddDays(-4).ToTimeAgoString(now), Is.EqualTo("pred 4 dňami"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [Test]
    public void ToHtmlDateStringTest()
    {
        Assert.That(new DateTime(2001, 12, 20).ToHtmlDateString(), Is.EqualTo("2001-12-20"));
        Assert.That(
            new DateTime(2001, 12, 20, 1, 1, 1).ToHtmlDateString(),
            Is.EqualTo("2001-12-20")
        );
        Assert.That(new DateTime(2099, 1, 1, 1, 1, 1).ToHtmlDateString(), Is.EqualTo("2099-01-01"));
    }

    [Test]
    public void ToHtmlStringTest()
    {
        Assert.That(
            new DateTime(2001, 12, 20, 16, 30, 0).ToHtmlString(),
            Is.EqualTo("2001-12-20T16:30")
        );
        Assert.That(
            new DateTime(2001, 12, 20, 1, 1, 1).ToHtmlString(),
            Is.EqualTo("2001-12-20T01:01")
        );
        Assert.That(
            new DateTime(2099, 1, 1, 1, 1, 1).ToHtmlString(),
            Is.EqualTo("2099-01-01T01:01")
        );
    }

    [Test]
    public void ToReadableStringTest()
    {
        Assert.That(new DateTime(2001, 12, 20).ToReadableString(), Is.EqualTo("20.12.2001"));
        Assert.That(
            new DateTime(2001, 12, 20, 1, 1, 1).ToReadableString(),
            Is.EqualTo("20.12.2001")
        );
        Assert.That(new DateTime(2099, 1, 1, 1, 1, 1).ToReadableString(), Is.EqualTo("1.1.2099"));
    }

    [Test]
    public void ToReadableStringWithTimeTest()
    {
        Assert.That(
            new DateTime(2001, 12, 20, 16, 30, 0).ToReadableStringWithTime(),
            Is.EqualTo("20.12.2001 16:30")
        );
        Assert.That(
            new DateTime(2001, 12, 20, 8, 8, 1).ToReadableStringWithTime(),
            Is.EqualTo("20.12.2001 08:08")
        );
        Assert.That(
            new DateTime(2099, 1, 1, 1, 1, 1).ToReadableStringWithTime(),
            Is.EqualTo("1.1.2099 01:01")
        );
    }

    [Test]
    public void GetUntilEndOfDayTest()
    {
        Assert.That(
            new DateTime(2023, 1, 1, 23, 59, 59).GetUntilEndOfDay(),
            Is.EqualTo(TimeSpan.FromSeconds(1))
        );
        Assert.That(
            new DateTime(2023, 5, 25, 16, 0, 0).GetUntilEndOfDay(),
            Is.EqualTo(TimeSpan.FromHours(8))
        );
        Assert.That(
            new DateTime(2023, 7, 15, 22, 30, 0).GetUntilEndOfDay(),
            Is.EqualTo(TimeSpan.FromMinutes(90))
        );
    }

    [Test]
    public void GetUntilEndOfMonthTest()
    {
        Assert.That(
            new DateTime(2023, 1, 31, 0, 0, 0).GetUntilEndOfMonth(),
            Is.EqualTo(TimeSpan.FromHours(24))
        );
        Assert.That(
            new DateTime(2023, 1, 1, 0, 0, 0).GetUntilEndOfMonth(),
            Is.EqualTo(TimeSpan.FromDays(31))
        );
        Assert.That(
            new DateTime(2023, 2, 28, 22, 30, 0).GetUntilEndOfMonth(),
            Is.EqualTo(TimeSpan.FromMinutes(90))
        );
    }

    [Test]
    public void IsWithinRangeTest()
    {
        Assert.That(
            new DateTime(2023, 1, 15).IsWithinRange(
                new DateTime(2023, 1, 1),
                new DateTime(2023, 1, 29)
            ),
            Is.True
        );
        Assert.That(
            new DateTime(2022, 1, 15).IsWithinRange(
                new DateTime(2023, 1, 1),
                new DateTime(2023, 1, 29)
            ),
            Is.False
        );
    }

    [Test]
    public void AtTimeTest()
    {
        // The date's own time of day is replaced, seconds included.
        var date = new DateTime(2026, 12, 5, 14, 33, 7, DateTimeKind.Local);
        Assert.That(date.AtTime("10:05"), Is.EqualTo(new DateTime(2026, 12, 5, 10, 5, 0)));
        Assert.That(date.AtTime("00:00"), Is.EqualTo(new DateTime(2026, 12, 5)));
        Assert.That(date.AtTime("10:05").Kind, Is.EqualTo(DateTimeKind.Unspecified));
        Assert.Throws<FormatException>(() => date.AtTime("25:00"));
        Assert.Throws<FormatException>(() => date.AtTime("9:30"));
    }

    [Test]
    public void AtTimeIgnoresCultureTest()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            // Finnish writes times as 10.05.
            CultureInfo.CurrentCulture = new CultureInfo("fi-FI");
            Assert.That(
                new DateTime(2026, 12, 5).AtTime("10:05"),
                Is.EqualTo(new DateTime(2026, 12, 5, 10, 5, 0))
            );
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Test]
    public void TimeSpanSumTest()
    {
        List<TimeSpan> timeSpans =
        [
            TimeSpan.FromDays(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromSeconds(20),
        ];
        Assert.That(timeSpans.Sum(), Is.EqualTo(new TimeSpan(1, 0, 5, 20)));
    }
}
