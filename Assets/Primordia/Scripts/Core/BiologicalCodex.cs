using System;
using System.Collections.Generic;

namespace Primordia.Core
{
    public sealed class CodexEntry
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string EraTag;
        public readonly string Category;
        public readonly string ScientificFact;
        public readonly string LockedPlaceholder;

        public CodexEntry(string id, string title, string eraTag, string category, string fact, string locked)
        {
            Id = id;
            Title = title;
            EraTag = eraTag;
            Category = category;
            ScientificFact = fact;
            LockedPlaceholder = locked;
        }
    }

    /// <summary>
    /// Registro biologico educativo de PRIMORDIA: Macro-Genesis (Eras I y II).
    /// Almacena 14 especies, depredadores y conceptos reales desbloqueados al evolucionar y alcanzar hitos.
    /// </summary>
    public static class BiologicalCodex
    {
        private static readonly List<CodexEntry> EntriesList = new List<CodexEntry>
        {
            // I. Era Procariota (4 especies)
            new CodexEntry(
                "s1_coacervate", "Coacervado", "ERA I", "ESPECIE",
                "Microesferas lipídicas prebióticas que aislaron el primer metabolismo primitivo del entorno.",
                "[??? — Especie aún no evolucionada]"),
            new CodexEntry(
                "s1_archaea", "Arquea Flagelada", "ERA I", "ESPECIE",
                "Los motores flagelares procariotas giran como hélices nanométricas impulsadas por gradientes de protones.",
                "[??? — Especie aún no evolucionada]"),
            new CodexEntry(
                "s1_eukaryote", "Eucariota Endosimbiótico", "ERA I", "ESPECIE",
                "Endosimbiosis: una célula primitiva absorbió bacterias sin digerirlas; así nacieron las mitocondrias.",
                "[??? — Especie aún no evolucionada]"),
            new CodexEntry(
                "s1_diatom", "Diatomea Cristalina", "ERA I", "ESPECIE",
                "Diatomeas: algas microscópicas que construyen corazas geométricas de sílice puro como cristal.",
                "[??? — Especie aún no evolucionada]"),

            // II. Era Metazoa (4 especies)
            new CodexEntry(
                "s2_volvox", "Colonia Volvox", "ERA II", "ESPECIE",
                "Volvox marca el salto a la multicelularidad: cientos de células coordinan sus flagelos en una sola esfera.",
                "[??? — Especie aún no evolucionada]"),
            new CodexEntry(
                "s2_cnidarian", "Medusa Cnidaria", "ERA II", "ESPECIE",
                "Cnidarios: pioneros de los tejidos nerviosos en red y la propulsión rítmica por contracción muscular.",
                "[??? — Especie aún no evolucionada]"),
            new CodexEntry(
                "s2_nudibranch", "Nudibranquio Abisal", "ERA II", "ESPECIE",
                "Moluscos sin concha cuyas cerata externas respiran oxígeno y exhiben advertencias bioluminiscentes.",
                "[??? — Especie aún no evolucionada]"),
            new CodexEntry(
                "s2_anomalocaris", "Anomalocaris Primordial", "ERA II", "ESPECIE",
                "Anomalocaris: el primer gran superdepredador móvil con ojos compuestos de los océanos del Cámbrico.",
                "[??? — Especie aún no evolucionada]"),

            // Hitos y biologia molecular (4 conceptos)
            new CodexEntry(
                "m_osmosis", "Ósmosis y ATP", "EVOLUCIÓN", "CONCEPTO",
                "El ATP es la moneda energética universal: cada contracción celular hidroliza millones de moléculas.",
                "[??? — Concepto aún no descubierto]"),
            new CodexEntry(
                "m_catalysis", "Plásmidos y Catálisis", "EVOLUCIÓN", "CONCEPTO",
                "Los plásmidos transfieren genes de resistencia extrema horizontalmente entre organismos vecinos.",
                "[??? — Concepto aún no descubierto]"),
            new CodexEntry(
                "m_vortex", "Quimiotaxis y ARN", "EVOLUCIÓN", "CONCEPTO",
                "Antes del ADN estable, el ARN catalizaba reacciones químicas y almacenaba información genética.",
                "[??? — Concepto aún no descubierto]"),
            new CodexEntry(
                "m_resonance", "Simbiogénesis", "EVOLUCIÓN", "CONCEPTO",
                "La cooperación simbiótica multiplica la eficiencia metabólica mucho más allá de organismos solitarios.",
                "[??? — Concepto aún no descubierto]"),

            // Depredadores biologicos (2 entradas)
            new CodexEntry(
                "p1_phage", "Bacteriófago T-Primordial", "ERA I", "DEPREDADOR",
                "Virus líticos nanométricos con cápside icosaédrica que inyectan material genético para secuestrar células.",
                "[??? — Depredador aún no encontrado]"),
            new CodexEntry(
                "p2_chaetognath", "Quetognato Depredador", "ERA II", "DEPREDADOR",
                "Gusanos flecha pelágicos con espinas quitinosas retráctiles capaces de emboscar metazoos en fracciones de segundo.",
                "[??? — Depredador aún no encontrado]")
        };

        private static readonly HashSet<string> DiscoveredIds = new HashSet<string> { "s1_coacervate" };

        public static IReadOnlyList<CodexEntry> Entries => EntriesList;
        public static int TotalCount => EntriesList.Count;
        public static int DiscoveredCount => DiscoveredIds.Count;

        public static event Action CodexUpdated;

        public static bool IsDiscovered(string id) => !string.IsNullOrEmpty(id) && DiscoveredIds.Contains(id);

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
            if (GetEntry(id) == null) return false;
            if (!DiscoveredIds.Add(id)) return false;
            CodexUpdated?.Invoke();
            return true;
        }

        public static List<string> ExportIds() => new List<string>(DiscoveredIds);

        public static void LoadIds(List<string> ids)
        {
            DiscoveredIds.Clear();
            DiscoveredIds.Add("s1_coacervate");
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    if (!string.IsNullOrEmpty(ids[i]) && GetEntry(ids[i]) != null)
                        DiscoveredIds.Add(ids[i]);
                }
            }
            CodexUpdated?.Invoke();
        }

        public static void Reset()
        {
            DiscoveredIds.Clear();
            DiscoveredIds.Add("s1_coacervate");
            CodexUpdated?.Invoke();
        }
    }
}
