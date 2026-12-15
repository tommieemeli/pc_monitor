namespace PcMonitor.UI;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(14, 16, 21);
    public static readonly Color Card = Color.FromArgb(23, 26, 33);
    public static readonly Color Border = Color.FromArgb(36, 40, 51);
    public static readonly Color Track = Color.FromArgb(38, 43, 55);
    public static readonly Color Text = Color.FromArgb(230, 232, 238);
    public static readonly Color TextDim = Color.FromArgb(178, 184, 198);
    public static readonly Color Muted = Color.FromArgb(120, 128, 146);
    public static readonly Color Accent = Color.FromArgb(79, 157, 255);
    public static readonly Color Cool = Color.FromArgb(56, 200, 220);
    public static readonly Color Good = Color.FromArgb(62, 207, 142);
    public static readonly Color Warn = Color.FromArgb(245, 185, 65);
    public static readonly Color Hot = Color.FromArgb(255, 93, 93);

    public static readonly Font Body = new("Segoe UI", 9.25f);
    public static readonly Font Small = new("Segoe UI", 8.25f);
    public static readonly Font Section = new("Segoe UI Semibold", 7.5f);
    public static readonly Font Title = new("Segoe UI Semibold", 11f);
    public static readonly Font Hero = new("Segoe UI Semibold", 18f);
    public static readonly Font HeroSmall = new("Segoe UI Semibold", 13.5f);
    public static readonly Font AppTitle = new("Segoe UI Semibold", 13f);

    /// <summary>Vihreä → keltainen → punainen raja-arvojen mukaan.</summary>
    public static Color Severity(float value, float warn, float hot) =>
        value >= hot ? Hot : value >= warn ? Warn : Good;
}
