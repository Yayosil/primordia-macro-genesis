using UnityEngine;

namespace Primordia.Core
{
    /// <summary>
    /// Relieve 3D compartido de la III. Era Micorrizica.
    /// Funcion pura y determinista: la usan la malla del terreno, el jugador, criaturas,
    /// nodos, venas, telaranas, sombras y proyectiles para coincidir al 100%.
    /// - Plano (0 m) dentro del santuario central (r &lt; ~4.5 m)
    /// - Colinas y hondonadas suaves de 0.0 m a ~1.05 m en el resto del ecosistema
    /// </summary>
    public static class TerrainRelief
    {
        public const float MaxHeight = 1.05f;
        public const float SanctuaryFlatRadius = 4.5f;
        public const float SanctuaryBlendRadius = 9.0f;
        public const float PlayableArenaRadius = 39.0f;
        public const float ExtendedTerrainRadius = 175.0f;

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

        public static float SampleHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float blend = Mathf.Clamp01((r - SanctuaryFlatRadius) / (SanctuaryBlendRadius - SanctuaryFlatRadius));
            blend = blend * blend * (3f - 2f * blend);

            float baseHeight = 0f;
            if (blend > 0f)
            {
                // Suma de 3 ondas trigonometricas no periodicas (proporciones irracionales) -> 0..1
                float w1 = Mathf.Sin(x * 0.131f + 1.7f) * Mathf.Cos(z * 0.117f - 0.6f);
                float w2 = Mathf.Sin((x * 0.71f + z * 0.70f) * 0.193f + 2.3f);
                float w3 = Mathf.Cos((x * -0.43f + z * 0.90f) * 0.271f + 0.9f) * Mathf.Sin(x * 0.059f + z * 0.083f);
                float n = 0.5f + 0.5f * (w1 * 0.52f + w2 * 0.30f + w3 * 0.18f);
                n = Mathf.Clamp01(n);
                n = n * n * (3f - 2f * n);
                baseHeight = n * MaxHeight * blend;
            }

            float edgeStart = SampleOuterEdgeRadius(x, z);
            if (r <= edgeStart)
                return baseHeight;

            float t = Mathf.Clamp01((r - edgeStart) / 34.0f);
            float ramp = t * t * (3f - 2f * t);
            float hBroad = Fbm3(x * 0.026f + 11.4f, z * 0.026f - 7.3f);
            float hDetail = Fbm3(x * 0.075f - 4.1f, z * 0.075f + 9.2f);
            float outerRise = ramp * (1.95f + hBroad * 5.35f + hDetail * 1.45f);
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
