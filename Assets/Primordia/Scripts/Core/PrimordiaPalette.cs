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

        // Paletas de alto contraste para las 8 formas evolutivas del protagonista
        public static readonly Color CoacervatePearl = Hex("#E8FFFF");
        public static readonly Color ArchaeaTurquoise = Hex("#1FFFD5");
        public static readonly Color ArchaeaLime = Hex("#A3FF3C");
        public static readonly Color EukaryoteIndigo = Hex("#6B6BFF");
        public static readonly Color EukaryoteGold = Hex("#FFD24C");
        public static readonly Color DiatomAqua = Hex("#52FFFF");
        public static readonly Color DiatomMagenta = Hex("#FF78E6");
        public static readonly Color DiatomGold = Hex("#FFE073");

        public static readonly Color VolvoxEmeraldGold = Hex("#2CFF9E");
        public static readonly Color VolvoxGold = Hex("#FFD84F");
        public static readonly Color VolvoxAqua = Hex("#4DFFF0");
        public static readonly Color MedusaMagenta = Hex("#FF4AD8");
        public static readonly Color MedusaPink = Hex("#FFA8F2");
        public static readonly Color NudibranchBlue = Hex("#36D1FF");
        public static readonly Color NudibranchCoral = Hex("#FF6E4A");
        public static readonly Color NudibranchFuchsia = Hex("#FF59B4");
        public static readonly Color AnomalocarisPurple = Hex("#9E4DFF");
        public static readonly Color AnomalocarisGold = Hex("#FFCA3A");
        public static readonly Color AnomalocarisEye = Hex("#3CFFFF");

        // Depredadores biologicos y Leviatanes por Era
        public static readonly Color PredatorCrimson = Hex("#FF2B4D");
        public static readonly Color PredatorVolcanic = Hex("#FF6A1A");
        public static readonly Color PredatorVulnerable = Hex("#4CFFFC");
        public static readonly Color AmoebaAmber = Hex("#FF5E2B");
        public static readonly Color AmoebaCore = Hex("#FFAE33");
        public static readonly Color HydraCrimson = Hex("#FF2E63");
        public static readonly Color HydraTentacle = Hex("#FF823A");

        public static readonly Color Leviathan1Bell = Hex("#38F5E8");
        public static readonly Color Leviathan1Rib = Hex("#FF4AD8");
        public static readonly Color Leviathan1Tentacle = Hex("#9D6BFF");
        public static readonly Color Leviathan2Shell = Hex("#8C3BFF");
        public static readonly Color Leviathan2Trim = Hex("#FFAE33");
        public static readonly Color Leviathan2Glow = Hex("#2CFF9E");

        // III. Era Micorrizica (PBR Solido)
        public static readonly Color AmphipodAmber = Hex("#D97706");
        public static readonly Color AmphipodChitin = Hex("#F59E0B");
        public static readonly Color IsopodSlate = Hex("#475569");
        public static readonly Color IsopodFungi = Hex("#34F5B2");
        public static readonly Color SalamanderTeal = Hex("#0D9488");
        public static readonly Color SalamanderGills = Hex("#F472B6");
        public static readonly Color SovereignMoss = Hex("#16A34A");
        public static readonly Color SovereignCrest = Hex("#FACC15");
        public static readonly Color Leviathan3Moss = Hex("#3F6212");
        public static readonly Color Leviathan3Glow = Hex("#4ADE80");
        public static readonly Color MycelialVein = Hex("#2DD4BF");

        // Etiquetas ecologicas de Bichopedia
        public static readonly Color RoleFood = Hex("#38F59C");
        public static readonly Color RoleAlly = Hex("#24E5D8");
        public static readonly Color RolePlayer = Hex("#7C9BFF");
        public static readonly Color RoleThreat = Hex("#FF5A36");
        public static readonly Color RoleEdiblePrey = Hex("#4CFFFC");
        public static readonly Color RoleColossal = Hex("#FF2B4D");

        /// <summary>Color protagonista dominante de cada forma (Era 1-3, etapa 0-3).</summary>
        public static Color GetSpeciesPrimary(int scaleIndex, int stage)
        {
            int s = Mathf.Clamp(stage, 0, 3);
            if (scaleIndex >= 3)
            {
                switch (s)
                {
                    case 0: return AmphipodAmber;
                    case 1: return IsopodSlate;
                    case 2: return SalamanderTeal;
                    default: return SovereignMoss;
                }
            }
            if (scaleIndex == 2)
            {
                switch (s)
                {
                    case 0: return VolvoxEmeraldGold;
                    case 1: return MedusaMagenta;
                    case 2: return NudibranchBlue;
                    default: return AnomalocarisPurple;
                }
            }
            switch (s)
            {
                case 0: return CoacervatePearl;
                case 1: return ArchaeaTurquoise;
                case 2: return EukaryoteIndigo;
                default: return DiatomAqua;
            }
        }

        /// <summary>Color de acento complementario (alto contraste) de cada forma.</summary>
        public static Color GetSpeciesAccent(int scaleIndex, int stage)
        {
            int s = Mathf.Clamp(stage, 0, 3);
            if (scaleIndex >= 3)
            {
                switch (s)
                {
                    case 0: return AmphipodChitin;
                    case 1: return IsopodFungi;
                    case 2: return SalamanderGills;
                    default: return SovereignCrest;
                }
            }
            if (scaleIndex == 2)
            {
                switch (s)
                {
                    case 0: return VolvoxGold;
                    case 1: return MedusaPink;
                    case 2: return NudibranchCoral;
                    default: return AnomalocarisGold;
                }
            }
            switch (s)
            {
                case 0: return ArchaeaTurquoise;
                case 1: return ArchaeaLime;
                case 2: return EukaryoteGold;
                default: return DiatomMagenta;
            }
        }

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
