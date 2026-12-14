using System;
using System.Collections.Generic;

namespace Primordia.Core
{
    public enum BichopediaCategory
    {
        Evolutions = 0,
        Food = 1,
        Symbionts = 2,
        Predators = 3,
        Leviathans = 4,
        Guide = 5,
        MyOrganism = 6
    }

    public enum EcologicalRole
    {
        PlayerOrganism = 0,
        FoodNutrient = 1,
        HarmlessAlly = 2,
        PredatorThreat = 3,
        ColossalThreat = 4,
        GuideMechanic = 5
    }

    public sealed class CodexEntry
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string EraTag;
        public readonly int EraNumber;
        public readonly BichopediaCategory CategoryEnum;
        public readonly string Category;
        public readonly EcologicalRole Role;
        public readonly string EmblemHex;
        public readonly string ScientificFact;
        public readonly string LockedPlaceholder;
        public readonly bool IsAlwaysUnlocked;

        public string LocalizedTitle => LocalizationManager.GetOrFallback($"codex.entry.{Id}.title", Title);
        public string LocalizedFact => LocalizationManager.GetOrFallback($"codex.entry.{Id}.fact", ScientificFact);
        public string LocalizedLockedPlaceholder => LocalizationManager.GetOrFallback("codex.locked_name", LockedPlaceholder);
        public string LocalizedEraTag => BiologicalCodex.LocalizeEraTag(EraTag);

        public CodexEntry(
            string id,
            string title,
            string eraTag,
            int eraNumber,
            BichopediaCategory catEnum,
            string category,
            EcologicalRole role,
            string emblemHex,
            string fact,
            string locked = "[??? — Organismo aún no avistado]",
            bool isAlwaysUnlocked = false)
        {
            Id = id;
            Title = title;
            EraTag = eraTag;
            EraNumber = eraNumber;
            CategoryEnum = catEnum;
            Category = category;
            Role = role;
            EmblemHex = emblemHex;
            ScientificFact = fact;
            LockedPlaceholder = locked;
            IsAlwaysUnlocked = isAlwaysUnlocked;
        }
    }

    /// <summary>
    /// BICHOPEDIA de PRIMORDIA: Macro-Genesis (extensible a futuras Eras).
    /// Registro interactivo categorizado (39 especies y nutrientes + 11 fichas de guia + visor Mi Organismo) con indicador ecologico de comida/aliado/amenaza y estado de novedades sin leer.
    /// </summary>
    public static class BiologicalCodex
    {
        private static readonly List<CodexEntry> EntriesList = new List<CodexEntry>
        {
            // 1. TUS EVOLUCIONES (12 formas: Eras I, II y III)
            new CodexEntry(
                "s1_coacervate", "Coacervado", "ERA I", 1, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#E8FFFF",
                "Tu forma inicial: microesfera lipídica prebiótica que aísla el primer metabolismo primitivo en el caldo primordial."),
            new CodexEntry(
                "s1_archaea", "Arquea Flagelada", "ERA I", 1, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#1FFFD5",
                "Evolución ágil con 6 motores flagelares que giran como nanohélices para recorrer la placa y evadir fagos."),
            new CodexEntry(
                "s1_eukaryote", "Eucariota Endosimbiótico", "ERA I", 1, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#6B6BFF",
                "Célula compleja con núcleo cristalino y mitocondrias simbióticas que disparan tu rendimiento energético."),
            new CodexEntry(
                "s1_diatom", "Diatomea Cristalina", "ERA I", 1, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#52FFFF",
                "Forma ápice de Era I: coraza geométrica de sílice nacarada capaz de cazar y devorar Bacteriófagos y Amebas."),
            new CodexEntry(
                "s2_volvox", "Colonia Volvox", "ERA II", 2, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#2CFF9E",
                "Salto multicelular en el charco tras la Ascensión desde Era I: coordina sus flagelos y habilita el Vórtice [Espacio]."),
            new CodexEntry(
                "s2_cnidarian", "Medusa Cnidaria", "ERA II", 2, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#FF4AD8",
                "Pionera del tejido nervioso en red; su campana pulsante y 8 tentáculos sincronizan potentes implosiones de Vórtice."),
            new CodexEntry(
                "s2_nudibranch", "Nudibranquio Abisal", "ERA II", 2, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#36D1FF",
                "Molusco bioeléctrico con 10 cerata sensoriales que amplifican la atracción de nutrientes entre restos del charco."),
            new CodexEntry(
                "s2_anomalocaris", "Anomalocaris Primordial", "ERA II", 2, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#9E4DFF",
                "Superdepredador ápice de Era II con ojos compuestos y 10 lóbulos nadadores; devora directamente Quetognatos e Hidras."),
            new CodexEntry(
                "s3_amphipod", "Anfípodo Saltador", "ERA III", 3, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#D97706",
                "Primer artrópodo anfibio colonizador de la tierra húmeda; sus 6 patas articuladas desbloquean el Salto Anfibio [E] para sortear rocas y telarañas."),
            new CodexEntry(
                "s3_isopod", "Isópodo Acorazado", "ERA III", 3, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#34D399",
                "Conquistador terrestre blindado con quitina PBR sólida y antenas sensoriales; resiste golpes y despierta Nodos Fúngicos con sus aterrizajes sísmicos."),
            new CodexEntry(
                "s3_salamander", "Salamandra Primordial", "ERA III", 3, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#14B8A6",
                "Tetrápodo anfibio ágil con branquias en penacho y cola balanceada; propaga rápido la Red Micorrízica y daña al Coloso Musgoso."),
            new CodexEntry(
                "s3_sovereign", "Soberano Micorrízico", "ERA III", 3, BichopediaCategory.Evolutions, "TUS EVOLUCIONES",
                EcologicalRole.PlayerOrganism, "#84CC16",
                "Forma ápice simbiótica de Era III coronada por un penacho fúngico bioluminiscente; devora Escolopendras y Arácnidos y deja huellas luminosas en tierra viva."),

            // 2. COMIDA Y NUTRIENTES (11 recursos/eventos)
            new CodexEntry(
                "f_atp", "Moléculas de ATP", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#19F5D8",
                "Moneda energética celular abundante en el santuario central; suma XP de Era sin riesgo y mantiene el Flujo."),
            new CodexEntry(
                "f_rna", "Cadenas de ARN / Fosfolípidos", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#4DFF88",
                "Hélices móviles ricas en energía genética que derivan por la zona media; triplican el aporte del ATP básico."),
            new CodexEntry(
                "f_plasmid", "Plásmidos Mutagénicos", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#FFD166",
                "Cristales de alta densidad ocultos en la periferia tóxica; requieren canalización breve y otorgan gran biomasa."),
            new CodexEntry(
                "f_cyst", "Quiste Nutritivo / Nódulo Algal", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#FFA8F2",
                "Evento periódico rico en XP concentrada: mantente cerca unos instantes para drenarlo y provocar una lluvia de nutrientes."),
            new CodexEntry(
                "f_spore_current", "Corriente de Esporas", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#38BDF8",
                "Flujo laminar efímero que arrastra esporas de ARN y Plásmidos por toda la arena para multiplicar tu racha."),
            new CodexEntry(
                "f_mutagenic_nucleus", "Núcleo Mutagénico", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#FF6BF2",
                "Cristal bioenergético dorado-magenta que emerge periódicamente en la arena. Recógelo antes que los Leviatanes para potenciar tus habilidades activas o desatar un Frenesí Mutagénico si ya están al máximo."),
            new CodexEntry(
                "f_detritus_fall", "Caída de Detrito / Sedimento", "ERA I–II", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#F59E0B",
                "Masa fibrosa rica en nutrientes que desciende desde la superficie y libera sucesivas oleadas de biomasa de alto valor. Su olor atrae también a depredadores cercanos dispuestos a disputarse el festín."),
            new CodexEntry(
                "f_catalytic_enzyme", "Enzima Catalítica", "ERA I–III", 0, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#34F5B2",
                "Catalizador bioquímico prismático poco común que brota aleatoriamente en la arena. Absorberlo multiplica temporalmente toda la biomasa y XP obtenidas, volviéndose más potente conforme madura la Era."),
            new CodexEntry(
                "f3_spore", "Esporas Doradas", "ERA III", 3, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#FBBF24",
                "Cúmulos fúngicos terrestres ricos en energía primaria; brotan entre musgos húmedos de la periferia interior."),
            new CodexEntry(
                "f3_hypha", "Hifas Cristalinas", "ERA III", 3, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#2DD4BF",
                "Filamentos minerales micorrízicos que transmiten azúcares por la tierra fértil; duplican el rendimiento frente a las esporas."),
            new CodexEntry(
                "f3_truffle", "Trufas Bioluminiscentes", "ERA III", 3, BichopediaCategory.Food, "COMIDA Y NUTRIENTES",
                EcologicalRole.FoodNutrient, "#34D399",
                "Cuerpos fructíferos densos enterrados bajo setas gigantes y raíces; otorgan altísima biomasa y alimentan la terraformación."),

            // 3. SIMBIONTES (7 aliados y fauna inofensiva)
            new CodexEntry(
                "a_flagellate", "Micro-Flagelados Simbiontes", "ERA I", 1, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#19F5D8",
                "Aliados unicelulares inofensivos que nadan a tu alrededor recolectando moléculas dispersas para tu colonia."),
            new CodexEntry(
                "a_tardigrade", "Tardígrados Bioluminiscentes", "ERA I", 1, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#A3FF3C",
                "Simbiontes extremófilos evolucionados de la colonia; toleran la zona corrosiva y aceleran tu recolección pasiva."),
            new CodexEntry(
                "a_micro_medusa", "Micro-Medusas Coloniales", "ERA II", 2, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#36D1FF",
                "Pequeños cnidarios cooperativos de Era II que patrullan el charco absorbiendo nutrientes hacia tu reserva."),
            new CodexEntry(
                "a_manta", "Mantarrayas Abisales", "ERA II", 2, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#4CFFFC",
                "Simbiontes filtradores veloces propios de la madurez en Era II; barren amplios arcos recogiendo nutrientes y erosionando amenazas cercanas."),
            new CodexEntry(
                "a_plankton", "Micro-Plancton Ambiental", "ERA I–II", 0, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#4DFF88",
                "Cardúmenes microscópicos inofensivos que se dispersan grácilmente a tu paso dando vida al ecosistema subacuático."),
            new CodexEntry(
                "a3_springtail", "Colémbolos Luminosos", "ERA III", 3, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#38D9A9",
                "Pequeños artrópodos saltarines que brinkan sobre el mantillo recolectando esporas e hifas para tu organismo."),
            new CodexEntry(
                "a3_beetle", "Escarabajos Esporíferos", "ERA III", 3, BichopediaCategory.Symbionts, "SIMBIONTES",
                EcologicalRole.HarmlessAlly, "#1E9E6F",
                "Simbiontes acorazados de caparazón iridiscente que cosechan Trufas Bioluminiscentes y ayudan a erosionar al Coloso Musgoso."),

            // 4. DEPREDADORES (6 especies hostiles caza-presa)
            new CodexEntry(
                "p1_phage", "Bacteriófago T-Primordial", "ERA I", 1, BichopediaCategory.Predators, "DEPREDADORES",
                EcologicalRole.PredatorThreat, "#FF2B4D",
                "Virus lítico de vaina contráctil y 6 patas articuladas: telegrafía con haz carmesí antes de embestir; comestible en fase Diatomea."),
            new CodexEntry(
                "p1_amoeba", "Ameba Fagocítica", "ERA I", 1, BichopediaCategory.Predators, "DEPREDADORES",
                EcologicalRole.PredatorThreat, "#FF5E2B",
                "Célula depredadora ameboide que extiende pseudópodos para engullir biomasa al contacto; devorable al alcanzar la Diatomea."),
            new CodexEntry(
                "p2_chaetognath", "Quetognato Depredador", "ERA II", 2, BichopediaCategory.Predators, "DEPREDADORES",
                EcologicalRole.PredatorThreat, "#FF6A1A",
                "Gusano flecha segmentado con mandíbulas retráctiles; vulnerable al Vórtice [Espacio] y presa directa de tu Anomalocaris."),
            new CodexEntry(
                "p2_hydra", "Hidra Cazadora", "ERA II", 2, BichopediaCategory.Predators, "DEPREDADORES",
                EcologicalRole.PredatorThreat, "#FF2E63",
                "Cnidario agresivo de 7 tentáculos carmesí que se propulsa por chorro; el Vórtice la inmoviliza para ser devorada."),
            new CodexEntry(
                "p3_scolopendra", "Escolopendra de Musgo", "ERA III", 3, BichopediaCategory.Predators, "DEPREDADORES",
                EcologicalRole.PredatorThreat, "#B91C1C",
                "Miriápodo sólido de 6 segmentos articulados que serpentea bordeando rocas y raíces; queda aturdida por el impacto de Salto Anfibio [E]."),
            new CodexEntry(
                "p3_arachnid", "Arácnido de Ceniza", "ERA III", 3, BichopediaCategory.Predators, "DEPREDADORES",
                EcologicalRole.PredatorThreat, "#9333EA",
                "Cazador terrestre de 8 patas que despliega parches de telaraña pegajosa ralentizante; salta sobre ellas con [E] para destruirlas."),

            // 5. LEVIATANES (3 colosos anticipo de siguiente Era)
            new CodexEntry(
                "l1_metazoan_colossus", "Coloso Metazoo", "ERA I", 1, BichopediaCategory.Leviathans, "LEVIATANES",
                EcologicalRole.ColossalThreat, "#FF4AD8",
                "Anticipo vivo de la Era II: medusa monumental con costillas luminosas y descarga orgánica bioeléctrica de área. Patrulla sin perseguir, resta biomasa actual y acelera hacia Núcleos Mutagénicos; en Era I es invulnerable."),
            new CodexEntry(
                "l2_eurypterid_colossus", "Coloso Eurípterido", "ERA II", 2, BichopediaCategory.Leviathans, "LEVIATANES",
                EcologicalRole.ColossalThreat, "#8C3BFF",
                "Anticipo pre-terrestre de la Era III: artrópodo acorazado capaz de detonar campos orgánicos territoriales. Acelera hacia Núcleos Mutagénicos y puede ser herido desde tus formas avanzadas de Era II con Impulso Flagelar, Vórtice o simbiontes."),
            new CodexEntry(
                "l3_moss_colossus", "Coloso Musgoso", "ERA III", 3, BichopediaCategory.Leviathans, "LEVIATANES",
                EcologicalRole.ColossalThreat, "#65A30D",
                "Titán cuadrúpedo de pizarra, corteza y musgo vivo anticipo de la Era IV Silvestre. Su lomo alberga Trufas Colosales alcanzables con Salto Anfibio [E], y al golpear el suelo desata un Terremoto Sísmico con lluvia radial de rocas."),

            // 6. GUÍA Y HABILIDADES (11 fichas desbloqueadas desde el inicio)
            new CodexEntry(
                "g_movement", "Movimiento y Absorción", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#1FFFD5",
                "Desplázate con WASD, Flechas o Clic izquierdo sostenido. Tu aura bioeléctrica atrae con filamentos las moléculas de ATP, ARN y Plásmidos cercanas.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_flow", "Flujo Metabólico", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#38BDF8",
                "Encadena recolecciones seguidas sin dejar caer el temporizador para cargar el Flujo y multiplicar de forma creciente toda la XP y biomasa obtenida.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_dash", "Impulso Flagelar [SHIFT]", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#4DFF88",
                "El arco esmeralda alrededor de tu organismo indica su carga. Al lanzarte ganas velocidad frontal y, al evolucionar su potencia, generas proa capaz de aturdir, empujar depredadores y golpear Leviatanes en Era II.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_vortex", "Vórtice de Absorción [ESPACIO]", "GUÍA · ERA II", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#FF4AD8",
                "Desbloqueado al ascender a Era II. Desata una espiral bioluminiscente que absorbe nutrientes en masa, vuelve vulnerables a los depredadores atrapados y daña a los Leviatanes.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_mutagenic", "Núcleos Mutagénicos vs. Leviatanes", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#FFD166",
                "De vez en cuando brota un Núcleo Mutagénico en la arena y los Leviatanes acuden hacia él para devorarlo. ¡Alcánzalo primero para potenciar tus habilidades o desatar un Frenesí Mutagénico masivo!",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_events", "Eventos, Detrito y Enzimas", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#34F5B2",
                "El ecosistema alterna Quistes Nutritivos, Corrientes de Esporas y Caídas de Detrito (capaces de ocurrir en eventos dobles simultáneos). Además, las Enzimas Catalíticas multiplican temporalmente tu cosecha energética.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_leviathan_duel", "Duelos Territoriales de Leviatanes", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#FF4AD8",
                "Cuando dos colosos comparten territorio pueden enfrentarse en un duelo salvaje. Durante el choque desprenden fragmentos jugosos de biomasa y, al caer uno, su cadáver ofrece un rico saqueo antes de disolverse.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_predators", "Depredadores y Fase Ápice", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#FF5E2B",
                "Esquiva las embestidas telegrafiadas o recupera rápido tus orbes dorados tras recibir un golpe. Al alcanzar tu 4ta evolución en la Era te vuelves Ápice y puedes devorarlos.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_lethal", "Zonas Letales Exteriores", "GUÍA", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#F43F5E",
                "Salir más allá de la periferia expone tu membrana a Desecación UV (Era I), Corrosión Anóxica (Era II) o Desierto de Ceniza Seca (Era III). Si tu integridad colapsa, reaparecerás a salvo en el centro.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_mycorrhizal_network", "Red Micorrízica Viva", "GUÍA · ERA III", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#84CC16",
                "En Era III hay 7 Nodos Madre Fúngicos dormidos. Pasa cerca o aterriza con Salto Anfibio [E] para despertarlos: iluminan vetas de suelo que otorgan +22% velocidad, hacen brotar nutrientes extra y terraforman el desierto en vergel vivo.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_amphibious_leap", "Salto Anfibio [E] e Impacto Sísmico", "GUÍA · ERA III", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#FBBF24",
                "Habilidad exclusiva terrestre de Era III indicada por el 3er arco esmeralda-ámbar. Lanza una parábola aérea ajustable para posarte sobre sombreros de hongos gigantes, franquear telarañas y aturdir depredadores bajos al caer.",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_vertical_truffles", "Trufas de Dosel y Trufas Colosales", "GUÍA · ERA III", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#FDE047",
                "Las Trufas de Dosel brillan en lo alto de los hongos gigantes y las Trufas Colosales crecen sobre la espalda del Coloso Musgoso. ¡No podrás alcanzarlas caminando: usa Salto Anfibio [E] para saltar hasta ellas o rebotar sobre el coloso!",
                isAlwaysUnlocked: true),
            new CodexEntry(
                "g_seismic_quake", "Terremoto Sísmico del Coloso", "GUÍA · ERA III", 0, BichopediaCategory.Guide, "GUÍA Y HABILIDADES",
                EcologicalRole.GuideMechanic, "#F97316",
                "El Coloso Musgoso se yergue sobre sus patas traseras entre grietas telúricas antes de golpear el suelo, expulsando rocas en 360 grados. ¡Usa Salto Anfibio [E] para esquivar la onda cercana y apártate de las marcas de impacto!",
                isAlwaysUnlocked: true)
        };

        private static readonly HashSet<string> DiscoveredIds = new HashSet<string> { "s1_coacervate" };
        private static readonly HashSet<string> SeenIds = new HashSet<string> { "s1_coacervate" };

        public static IReadOnlyList<CodexEntry> Entries => EntriesList;
        public static int TotalCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < EntriesList.Count; i++)
                    if (!EntriesList[i].IsAlwaysUnlocked) count++;
                return count;
            }
        }
        public static int DiscoveredCount
        {
            get
            {
                int count = 0;
                foreach (string id in DiscoveredIds)
                {
                    CodexEntry entry = GetEntry(id);
                    if (entry != null && !entry.IsAlwaysUnlocked)
                        count++;
                }
                return count;
            }
        }

        public static int UnseenCount
        {
            get
            {
                int unseen = 0;
                foreach (string id in DiscoveredIds)
                {
                    if (!SeenIds.Contains(id))
                        unseen++;
                }
                return unseen;
            }
        }

        public static event Action CodexUpdated;
        public static event Action<CodexEntry> EntryDiscovered;

        public static bool IsDiscovered(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            CodexEntry entry = GetEntry(id);
            if (entry != null && entry.IsAlwaysUnlocked) return true;
            return DiscoveredIds.Contains(id);
        }
        public static bool IsUnseen(string id) => DiscoveredIds.Contains(id) && !SeenIds.Contains(id);

        public static CodexEntry GetEntry(string id)
        {
            for (int i = 0; i < EntriesList.Count; i++)
            {
                if (EntriesList[i].Id == id)
                    return EntriesList[i];
            }
            return null;
        }

        public static bool Discover(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            CodexEntry entry = GetEntry(id);
            if (entry == null || entry.IsAlwaysUnlocked) return false;
            if (!DiscoveredIds.Add(id)) return false;

            EntryDiscovered?.Invoke(entry);
            CodexUpdated?.Invoke();
            return true;
        }

        public static void MarkAllSeen()
        {
            bool changed = false;
            foreach (string id in DiscoveredIds)
            {
                if (SeenIds.Add(id))
                    changed = true;
            }
            if (changed)
                CodexUpdated?.Invoke();
        }

        public static string GetCategoryTitle(BichopediaCategory cat)
        {
            return cat switch
            {
                BichopediaCategory.Evolutions => LocalizationManager.Get("codex.cat.evolutions"),
                BichopediaCategory.Food => LocalizationManager.Get("codex.cat.food"),
                BichopediaCategory.Symbionts => LocalizationManager.Get("codex.cat.symbionts"),
                BichopediaCategory.Predators => LocalizationManager.Get("codex.cat.predators"),
                BichopediaCategory.Leviathans => LocalizationManager.Get("codex.cat.leviathans"),
                BichopediaCategory.Guide => LocalizationManager.Get("codex.cat.guide"),
                BichopediaCategory.MyOrganism => LocalizationManager.Get("codex.cat.my_organism"),
                _ => LocalizationManager.Get("codex.cat.default")
            };
        }

        public static string LocalizeEraTag(string rawTag)
        {
            return rawTag switch
            {
                "ERA I" => LocalizationManager.Get("codex.era.e1"),
                "ERA II" => LocalizationManager.Get("codex.era.e2"),
                "ERA III" => LocalizationManager.Get("codex.era.e3"),
                "ERA I–II" => LocalizationManager.Get("codex.era.e12"),
                "ERA I–III" => LocalizationManager.Get("codex.era.e123"),
                "GUÍA" => LocalizationManager.Get("codex.era.guide"),
                "GUÍA · ERA II" => LocalizationManager.Get("codex.era.guide2"),
                "GUÍA · ERA III" => LocalizationManager.Get("codex.era.guide3"),
                _ => rawTag
            };
        }

        public static List<string> ExportIds() => new List<string>(DiscoveredIds);
        public static List<string> ExportSeenIds() => new List<string>(SeenIds);

        public static void LoadIds(List<string> ids, List<string> seenIds = null)
        {
            DiscoveredIds.Clear();
            SeenIds.Clear();
            DiscoveredIds.Add("s1_coacervate");
            SeenIds.Add("s1_coacervate");

            bool hasExplicitSeen = seenIds != null && seenIds.Count > 0;
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    CodexEntry e = !string.IsNullOrEmpty(ids[i]) ? GetEntry(ids[i]) : null;
                    if (e != null && !e.IsAlwaysUnlocked)
                    {
                        DiscoveredIds.Add(ids[i]);
                        if (!hasExplicitSeen)
                            SeenIds.Add(ids[i]);
                    }
                }
            }

            if (hasExplicitSeen)
            {
                for (int i = 0; i < seenIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(seenIds[i]) && DiscoveredIds.Contains(seenIds[i]))
                        SeenIds.Add(seenIds[i]);
                }
            }

            CodexUpdated?.Invoke();
        }

        public static void RegisterEntries(IEnumerable<CodexEntry> extraEntries)
        {
            if (extraEntries == null) return;
            foreach (CodexEntry entry in extraEntries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;
                if (GetEntry(entry.Id) == null)
                    EntriesList.Add(entry);
            }
            CodexUpdated?.Invoke();
        }

        public static List<CodexEntry> GetEntriesForEra(int eraNumber)
        {
            var list = new List<CodexEntry>();
            for (int i = 0; i < EntriesList.Count; i++)
            {
                if (EntriesList[i].EraNumber == eraNumber || EntriesList[i].EraNumber == 0)
                    list.Add(EntriesList[i]);
            }
            return list;
        }

        public static void Reset()
        {
            DiscoveredIds.Clear();
            SeenIds.Clear();
            DiscoveredIds.Add("s1_coacervate");
            SeenIds.Add("s1_coacervate");
            CodexUpdated?.Invoke();
        }
    }
}
