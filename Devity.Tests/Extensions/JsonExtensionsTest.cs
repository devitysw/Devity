namespace Devity.Tests.Extensions;

public class JsonExtensionsTest
{
    [Test]
    public void ToJsonTest()
    {
        object testObject = new { Text = "bla", Number = 1 };
        Assert.That(
            // Indented JSON uses the platform's line ending (\n on CI's Linux runner).
            testObject.ToJson().ReplaceLineEndings("\n"),
            Is.EqualTo("{\n  \"Text\": \"bla\",\n  \"Number\": 1\n}")
        );
    }

    [Test]
    public void ToJsonNoIndentTest()
    {
        object testObject = new { Text = "bla", Number = 1 };
        Assert.That(
            testObject.ToJson(false),
            Is.EqualTo("{" + "\"Text\":\"bla\",\"Number\":1" + "}")
        );
    }
}
