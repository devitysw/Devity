namespace Devity.Tests.Extensions;

public class SetExtensionsTest
{
    [Test]
    public void ToggleTest()
    {
        HashSet<int> set = [1, 2];

        set.Toggle(3);
        Assert.That(set, Is.EquivalentTo(new[] { 1, 2, 3 }));

        set.Toggle(1);
        Assert.That(set, Is.EquivalentTo(new[] { 2, 3 }));

        set.Toggle(1);
        Assert.That(set, Is.EquivalentTo(new[] { 1, 2, 3 }));
    }
}
