using UnityEngine;

namespace Primordia.Core
{
    /// <summary>
    /// Paleta oficial de PRIMORDIA: Macro-Genesis segun /Docs/ART_BIBLE.md.
    /// Ningun tono infantil ni pastel; exclusivamente ciencia ficcion biologica y bioluminiscencia.
    /// </summary>
    public static class PrimordiaPalette
    {
        // Escala 1 - Microscopica
        public static readonly Color S1BgAbyssal = Hex("#081014");
        public static readonly Color S1GlassDirty = Hex("#12232B");
        public static readonly Color S1ToxinAmber = Hex("#9E8A2E");
        public static readonly Color S1ToxinAcid = Hex("#C45C26");
        public static readonly Color S1BioCyan = Hex("#19F5D8");
        public static readonly Color S1BioEmerald = Hex("#4DFF88");

        // Escala 2 - Charco / Estanque
        public static readonly Color S2ConcreteWet = Hex("#2C3135");
        public static readonly Color S2RustMetal = Hex("#5E3A28");
        public static readonly Color S2WaterToxic = Hex("#3A4D2D");
        public static readonly Color S2WaterPure = Hex("#1CA8B8");
        public static readonly Color S2AlgaeBio = Hex("#56FF9F");

        // Escala 3 - Bosque Muerto
        public static readonly Color S3Ash = Hex("#1D1E22");
        public static readonly Color S3Fog = Hex("#2A3634");
        public static readonly Color S3MyceliumViolet = Hex("#8B5CF6");
        public static readonly Color S3MyceliumCyan = Hex("#22D3EE");
        public static readonly Color S3Flora = Hex("#2ECC71");

        // Escala 4 - Continente
        public static readonly Color S4AridRock = Hex("#4A423B");
        public static readonly Color S4WaterBasin = Hex("#1E6091");
        public static readonly Color S4BiomeEmerald = Hex("#2D936C");

        // Escala 5 - Planetaria
        public static readonly Color S5DeepSpace = Hex("#04070D");
        public static readonly Color S5Atmosphere = Hex("#38BDF8");
        public static readonly Color S5Aurora = Hex("#34D399");

        // UI Sci-Fi Minimalista 16:9 PC
        public static readonly Color UiPanelBg = Hex("#0B1218", 0.80f);
        public static readonly Color UiPanelBgStrong = Hex("#0B1218", 0.92f);
        public static readonly Color UiBorderCyan = Hex("#19F5D8", 0.45f);
        public static readonly Color UiBorderMuted = Hex("#19F5D8", 0.18f);
        public static readonly Color UiTextPrimary = Hex("#E6F4F8");
        public static readonly Color UiTextSecondary = Hex("#7DA5B5");
        public static readonly Color UiAccentCyan = Hex("#19F5D8");
        public static readonly Color UiAccentEmerald = Hex("#4DFF88");
        public static readonly Color UiAccentAmber = Hex("#C45C26");
        public static readonly Color UiButtonNormal = Hex("#102029", 0.90f);
        public static readonly Color UiButtonHover = Hex("#16323F", 0.96f);
        public static readonly Color UiButtonDisabled = Hex("#0B141A", 0.55f);

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color color))
            {
                color.a = alpha;
                return color;
            }
            return new Color(1f, 0f, 1f, alpha);
        }
    }
}
