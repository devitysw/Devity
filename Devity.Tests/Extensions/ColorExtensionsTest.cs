using System.Drawing;

namespace Devity.Tests.Extensions;

public class ColorExtensionsTest
{
    [Test]
    public void ToCssColorTest()
    {
        Assert.That(Color.FromArgb(220, 38, 38).ToCssColor(), Is.EqualTo("rgb(220 38 38)"));
        Assert.That(Color.FromArgb(128, 0, 0, 0).ToCssColor(), Is.EqualTo("rgb(0 0 0)"));
    }
}
