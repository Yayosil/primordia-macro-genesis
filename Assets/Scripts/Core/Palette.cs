using UnityEngine;

namespace MicroPlanet
{
    /// <summary>
    /// Single source of truth for MicroPlanet's art bible palette.
    /// Stylized bioluminescent micro-planet: warm coral &amp; gold accents against cool sage-teal terrain.
    /// </summary>
    public static class Palette
    {
        // Environment
        public static readonly Color Floor = Hex("#3A6B5C");
        public static readonly Color FloorRim = Hex("#2D5448");
        public static readonly Color Mineral = Hex("#5B7C8D");
        public static readonly Color Foliage = Hex("#4D9078");
        public static readonly Color SkyCool = Hex("#4C7A8C");
        public static readonly Color SkyFog = Hex("#284652");
        public static readonly Color GroundDark = Hex("#1C2F33");
        public static readonly Color SunWarm = Hex("#FFE8C8");

        // Character
        public static readonly Color CharacterPrimary = Hex("#F28C52");
        public static readonly Color CharacterSecondary = Hex("#FFF1D6");
        public static readonly Color ShadowDark = Hex("#17252B");

        // Accents & VFX
        public static readonly Color Accent = Hex("#FFD147");
        public static readonly Color AccentBright = Hex("#FFE380");
        public static readonly Color EnergyCyan = Hex("#5CE1E6");
        public static readonly Color UpgradeGreen = Hex("#6EEB83");

        // UI
        public static readonly Color PanelBg = Hex("#17252B", 0.88f);
        public static readonly Color PanelMid = Hex("#223A46", 0.94f);
        public static readonly Color PanelBorder = Hex("#4C7A8C", 0.85f);
        public static readonly Color Scrim = Hex("#17252B", 0.72f);
        public static readonly Color TextPrimary = Hex("#F6F2E8");
        public static readonly Color TextMuted = Hex("#A9C6C2");
        public static readonly Color ButtonNormal = Hex("#2B4A57");
        public static readonly Color ButtonHover = Hex("#3A6475");
        public static readonly Color ButtonPressed = Hex("#1D333D");
        public static readonly Color ButtonDisabled = Hex("#1E2E35", 0.65f);

        private static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = alpha;
            return c;
        }
    }
}
