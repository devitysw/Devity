namespace Devity.Extensions;

public static class SetExtensions
{
    /// <summary>
    /// Will remove the item if the set has it, and add it otherwise.
    /// </summary>
    public static void Toggle<T>(this ISet<T> set, T item)
    {
        if (!set.Remove(item))
            set.Add(item);
    }
}
