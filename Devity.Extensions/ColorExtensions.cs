using System.Drawing;

namespace Devity.Extensions;

public static class ColorExtensions
{
    /// <summary>
    /// Will transform the Color to a CSS color, e.g. rgb(220 38 38). The alpha channel is left out.
    /// </summary>
    public static string ToCssColor(this Color color) => $"rgb({color.R} {color.G} {color.B})";
}
