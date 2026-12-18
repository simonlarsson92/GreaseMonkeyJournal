using System.Globalization;
using System.Text.RegularExpressions;

namespace GreaseMonkeyJournal.Tests.Theme;

/// <summary>
/// Checks the light theme colour variables in site.css against WCAG AA (4.5:1).
/// Light values come from the :root block, overlaid with any [data-bs-theme="light"] variable block.
/// </summary>
public class LightThemeContrastTests
{
    private const double MinContrast = 4.5;
    private const string White = "#FFFFFF";

    private static readonly Lazy<Dictionary<string, string>> LightVariables = new(LoadLightVariables);

    // (description, text colour, background colour); "--name" references a light theme variable
    public static TheoryData<string, string, string> ContrastPairs => new()
    {
        { "warning text on .btn-warning / .badge.bg-warning / .toast-header.bg-warning", "--dark-color", "--warning-color" },
        { "white on primary (.btn-primary, .btn-outline-primary:hover)", White, "--primary-color" },
        { "white on secondary (.btn-secondary, .card-header start)", White, "--secondary-color" },
        { "white on success (.btn-success, .btn-primary:hover, badge, toast)", White, "--success-color" },
        { "white on danger (.btn-secondary:hover, .btn-outline-danger:hover, badge, toast, .card-header end)", White, "--danger-color" },
        { "white on info (.log-card header end, .btn-outline-info:hover)", White, "--info-color" },
        { "dark text on .reminder-card header gradient end", "--dark-color", "--warning-gradient-end" },
        { "dark text on .btn-outline-warning:hover", "--dark-color", "--warning-color" },
        { "sidebar link text on sidebar", "--sidebar-text", "--sidebar-bg" },
        { "sidebar link hover/active text on sidebar", "--warning-text-color", "--sidebar-bg" },
        { "theme toggle icon on navbar", "--sidebar-text", "--navbar-bg" },
        { ".alert-info text", "--primary-color", White },
        { ".alert-success text / .btn-outline-success", "--success-color", White },
        { ".alert-warning text / .text-warning / .btn-outline-warning", "--warning-text-color", White },
        { ".alert-danger text / .btn-outline-danger", "--danger-color", White },
        { ".btn-outline-info text", "--info-color", White },
    };

    [Theory]
    [MemberData(nameof(ContrastPairs))]
    public void LightTheme_ColourPair_MeetsWcagAa(string description, string text, string background)
    {
        var ratio = ContrastRatio(Resolve(text), Resolve(background));

        Assert.True(ratio >= MinContrast,
            $"{description}: {text} on {background} has contrast {ratio:F2}:1, expected at least {MinContrast}:1");
    }

    [Fact]
    public void LightTheme_ThemeToggleHoverIcon_MeetsNonTextContrast()
    {
        var ratio = ContrastRatio(Resolve("--warning-text-color"), Resolve("--navbar-bg"));

        Assert.True(ratio >= 3.0, $"theme toggle hover icon contrast {ratio:F2}:1, expected at least 3:1");
    }

    [Fact]
    public void LightTheme_WarningColour_IsAmber()
    {
        var hue = Hue(Resolve("--warning-color"));

        Assert.InRange(hue, 20.0, 50.0);
    }

    [Fact]
    public void LightTheme_DangerColour_IsRed()
    {
        var hue = Hue(Resolve("--danger-color"));

        Assert.True(hue <= 20.0 || hue >= 340.0, $"--danger-color hue is {hue:F1}°, expected 0-20° or 340-360°");
    }

    private static (double R, double G, double B) Resolve(string colour)
    {
        var value = colour.StartsWith("--")
            ? LightVariables.Value.TryGetValue(colour, out var v) ? v : throw new InvalidOperationException($"{colour} is not defined for the light theme")
            : colour;

        var match = Regex.Match(value, "^#([0-9a-fA-F]{6})$");
        Assert.True(match.Success, $"{colour} must be a 6-digit hex colour, was '{value}'");
        var hex = match.Groups[1].Value;
        return (Channel(hex, 0), Channel(hex, 2), Channel(hex, 4));
    }

    private static double Channel(string hex, int index) =>
        int.Parse(hex.Substring(index, 2), NumberStyles.HexNumber) / 255.0;

    private static double ContrastRatio((double R, double G, double B) a, (double R, double G, double B) b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double RelativeLuminance((double R, double G, double B) c)
    {
        static double Linear(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static double Hue((double R, double G, double B) c)
    {
        var max = Math.Max(c.R, Math.Max(c.G, c.B));
        var min = Math.Min(c.R, Math.Min(c.G, c.B));
        var delta = max - min;
        if (delta == 0) return 0;

        double hue;
        if (max == c.R) hue = 60 * (((c.G - c.B) / delta) % 6);
        else if (max == c.G) hue = 60 * (((c.B - c.R) / delta) + 2);
        else hue = 60 * (((c.R - c.G) / delta) + 4);
        return hue < 0 ? hue + 360 : hue;
    }

    private static Dictionary<string, string> LoadLightVariables()
    {
        var css = File.ReadAllText(FindSiteCss());
        var variables = new Dictionary<string, string>();

        foreach (var selector in new[] { ":root", "[data-bs-theme=\"light\"]" })
        {
            var blocks = Regex.Matches(css, @"(?m)^" + Regex.Escape(selector) + @"\s*\{(?<body>[^}]*)\}");
            foreach (Match block in blocks)
            {
                foreach (Match declaration in Regex.Matches(block.Groups["body"].Value, @"(?<name>--[\w-]+)\s*:\s*(?<value>[^;]+);"))
                {
                    variables[declaration.Groups["name"].Value] = declaration.Groups["value"].Value.Trim();
                }
            }
        }

        return variables;
    }

    private static string FindSiteCss()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "GreaseMonkeyJournal.sln")))
        {
            dir = dir.Parent;
        }

        if (dir == null)
        {
            throw new InvalidOperationException("Could not find GreaseMonkeyJournal.sln above " + AppContext.BaseDirectory);
        }

        return Path.Combine(dir.FullName, "GreaseMonkeyJournal.Api", "wwwroot", "css", "site.css");
    }
}
