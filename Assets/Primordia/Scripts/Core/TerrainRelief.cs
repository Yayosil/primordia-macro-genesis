using UnityEngine;

namespace Primordia.Core
{
    /// <summary>
    /// Relieve 3D compartido de la III. Era Micorrizica.
    /// Funcion pura y determinista: la usan la malla del terreno, el jugador, criaturas,
    /// nodos, venas, telaranas, sombras y proyectiles para coincidir al 100%.
    /// - Plano (0 m) dentro del santuario central (r &lt; ~5.5 m)
    /// - Hondonadas suaves, senderos ligeramente deprimidos y monticulos organicos (~2.4 m rango total)
    /// - Mesetas planas bajo las 6 Ruinas Colosales (r &lt;= 16.5 m) y monticulos (+0.92 m) bajo los 7 Nodos Madre
    /// </summary>
    public static class TerrainRelief
    {
        public const float MaxHeight = 2.45f;
        public const float MinHollowHeight = -0.85f;
        public const float SanctuaryFlatRadius = 5.5f;
        public const float SanctuaryBlendRadius = 11.0f;
        public const float PlayableArenaRadius = 156.0f;
        public const float ExtendedTerrainRadius = 210.0f;

        private const float RuinPlateauRadius = 18.5f;
        private const float RuinBlendRadius = 26.5f;
        private const float MotherMoundHeight = 0.92f;
        private const float MotherMoundFlatRadius = 3.2f;
        private const float MotherMoundRadius = 16.0f;

        // 6 Ruinas Colosales = RuinChunks * 48f
        private static readonly Vector2[] RuinCenters =
        {
            new Vector2(-48f, -48f),
            new Vector2(48f, 48f),
            new Vector2(96f, -48f),
            new Vector2(-96f, 96f),
            new Vector2(-48f, -144f),
            new Vector2(144f, 0f)
        };

        // 7 Santuarios de Nodo Madre = SanctuaryChunks * 48f
        private static readonly Vector2[] MotherSanctuaryCenters =
        {
            new Vector2(0f, 48f),
            new Vector2(48f, 0f),
            new Vector2(-48f, 48f),
            new Vector2(48f, -48f),
            new Vector2(-96f, 0f),
            new Vector2(0f, -96f),
            new Vector2(96f, 96f)
        };

        private static readonly float[] RuinPlateauHeights;
        private static readonly float[] SanctuaryBaseHeights;

        static TerrainRelief()
        {
            RuinPlateauHeights = new float[RuinCenters.Length];
            for (int i = 0; i < RuinCenters.Length; i++)
                RuinPlateauHeights[i] = Mathf.Clamp(SampleRawOrganicHeight(RuinCenters[i].x, RuinCenters[i].y), -0.10f, 0.40f);

            SanctuaryBaseHeights = new float[MotherSanctuaryCenters.Length];
            for (int i = 0; i < MotherSanctuaryCenters.Length; i++)
                SanctuaryBaseHeights[i] = Mathf.Clamp(SampleRawOrganicHeight(MotherSanctuaryCenters[i].x, MotherSanctuaryCenters[i].y) * 0.35f, -0.05f, 0.25f);
        }

        private static float Smooth01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash21(int ix, int iz)
        {
            uint h = (uint)(ix * 374761393 + iz * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777215.0f;
        }

        private static float ValueNoise(float x, float z)
        {
            int ix = Mathf.FloorToInt(x);
            int iz = Mathf.FloorToInt(z);
            float fx = x - ix;
            float fz = z - iz;
            float ux = fx * fx * (3f - 2f * fx);
            float uz = fz * fz * (3f - 2f * fz);

            float n00 = Hash21(ix, iz);
            float n10 = Hash21(ix + 1, iz);
            float n01 = Hash21(ix, iz + 1);
            float n11 = Hash21(ix + 1, iz + 1);

            float nx0 = Mathf.Lerp(n00, n10, ux);
            float nx1 = Mathf.Lerp(n01, n11, ux);
            return Mathf.Lerp(nx0, nx1, uz);
        }

        public static float Fbm3(float x, float z)
        {
            float sum = ValueNoise(x, z) * 0.55f;
            sum += ValueNoise(x * 2.13f + 5.1f, z * 2.13f + 2.7f) * 0.30f;
            sum += ValueNoise(x * 4.29f + 9.3f, z * 4.29f + 6.4f) * 0.15f;
            return sum;
        }

        /// <summary>
        /// Radio organico de inicio del talud exterior (deformado con FBM 360 grados, siempre &gt; PlayableArenaRadius).
        /// </summary>
        public static float SampleOuterEdgeRadius(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            if (r <= 0.0001f)
                return PlayableArenaRadius + 3.2f;

            float nx = x / r;
            float nz = z / r;
            float edgeNoise = Fbm3(nx * 2.1f + 3.7f, nz * 2.1f - 1.9f);
            return PlayableArenaRadius + 1.2f + edgeNoise * 5.2f;
        }

        private static float SampleRawOrganicHeight(float x, float z)
        {
            // Ondulacion amplia de lomas y cuencas (pendientes suaves navegables)
            float w1 = Mathf.Sin(x * 0.048f + 1.3f) * Mathf.Cos(z * 0.044f - 0.8f);
            float w2 = Mathf.Sin((x * 0.64f + z * 0.77f) * 0.068f + 2.1f);
            float broad = w1 * 0.78f + w2 * 0.44f;

            // Senderos y hondonadas serpenteantes ligeramente deprimidos
            float pathWave = Mathf.Sin((x * -0.58f + z * 0.81f) * 0.092f + 0.6f) * 0.55f
                           + Mathf.Cos(x * 0.085f - z * 0.063f + 1.1f) * 0.45f;
            float valley = Mathf.Lerp(-0.54f, 0.36f, pathWave * 0.5f + 0.5f);

            // Micro-monticulos organicos
            float micro = Mathf.Sin(x * 0.153f + 0.7f) * Mathf.Cos(z * 0.141f - 1.1f) * 0.18f
                        + (Fbm3(x * 0.062f + 4.2f, z * 0.062f - 2.9f) - 0.5f) * 0.28f;

            float raw = broad + valley + micro + 0.14f;
            // Compresion suave en extremos para mantener cotas en [-0.85, +1.55] sin mesetas artificiales
            if (raw < MinHollowHeight)
                raw = MinHollowHeight + (raw - MinHollowHeight) * 0.0f;
            else if (raw > 1.55f)
                raw = 1.55f;
            return raw;
        }

        public static float SampleHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float blend = Smooth01(SanctuaryFlatRadius, SanctuaryBlendRadius, r);

            float baseHeight = 0f;
            if (blend > 0f)
                baseHeight = SampleRawOrganicHeight(x, z) * blend;

            // Salvaguarda de las 6 Ruinas Colosales: meseta plana (r <= 18.5 m) para 0 extremos flotando
            for (int i = 0; i < RuinCenters.Length; i++)
            {
                Vector2 rc = RuinCenters[i];
                float dx = x - rc.x;
                float dz = z - rc.y;
                float dSq = dx * dx + dz * dz;
                if (dSq < RuinBlendRadius * RuinBlendRadius)
                {
                    float d = Mathf.Sqrt(dSq);
                    float plateauH = RuinPlateauHeights[i];
                    float tFlat = Smooth01(RuinPlateauRadius, RuinBlendRadius, d);
                    baseHeight = Mathf.Lerp(plateauH, baseHeight, tFlat);
                }
            }

            // Monticulo suave (+0.92 m) centrado bajo cada uno de los 7 Santuarios de Nodo Madre
            for (int i = 0; i < MotherSanctuaryCenters.Length; i++)
            {
                Vector2 sc = MotherSanctuaryCenters[i];
                float dx = x - sc.x;
                float dz = z - sc.y;
                float dSq = dx * dx + dz * dz;
                if (dSq < 22.0f * 22.0f)
                {
                    float d = Mathf.Sqrt(dSq);
                    float baseSanct = SanctuaryBaseHeights[i];
                    float calmBlend = Smooth01(11.0f, 21.0f, d);
                    baseHeight = Mathf.Lerp(baseSanct, baseHeight, calmBlend);

                    float moundT = 1f - Smooth01(MotherMoundFlatRadius, MotherMoundRadius, d);
                    baseHeight += MotherMoundHeight * moundT;
                }
            }

            float edgeStart = SampleOuterEdgeRadius(x, z) + 12.0f;
            float boxDist = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            if (boxDist <= edgeStart)
                return baseHeight;

            float t = Mathf.Clamp01((boxDist - edgeStart) / 48.0f);
            float ramp = t * t * (3f - 2f * t);
            float hBroad = Fbm3(x * 0.026f + 11.4f, z * 0.026f - 7.3f);
            float hDetail = Fbm3(x * 0.075f - 4.1f, z * 0.075f + 9.2f);
            float outerRise = ramp * (0.85f + hBroad * 2.20f + hDetail * 0.65f);
            return baseHeight + outerRise;
        }

        public static Vector3 SampleNormal(float x, float z)
        {
            const float eps = 0.25f;
            float hL = SampleHeight(x - eps, z);
            float hR = SampleHeight(x + eps, z);
            float hD = SampleHeight(x, z - eps);
            float hU = SampleHeight(x, z + eps);
            Vector3 n = new Vector3(hL - hR, 2f * eps, hD - hU);
            return n.normalized;
        }

        /// <summary>Altura de suelo en mundo para la escala activa (0 de relieve en Eras I y II).</summary>
        public static float GroundOffset(int scaleIndex, float x, float z)
        {
            return scaleIndex >= 3 ? SampleHeight(x, z) : 0f;
        }
    }
}
