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

        public static float SampleHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float blend = Mathf.Clamp01((r - SanctuaryFlatRadius) / (SanctuaryBlendRadius - SanctuaryFlatRadius));
            blend = blend * blend * (3f - 2f * blend);
            if (blend <= 0f) return 0f;

            // Suma de 3 ondas trigonometricas no periodicas (proporciones irracionales) -> 0..1
            float w1 = Mathf.Sin(x * 0.131f + 1.7f) * Mathf.Cos(z * 0.117f - 0.6f);
            float w2 = Mathf.Sin((x * 0.71f + z * 0.70f) * 0.193f + 2.3f);
            float w3 = Mathf.Cos((x * -0.43f + z * 0.90f) * 0.271f + 0.9f) * Mathf.Sin(x * 0.059f + z * 0.083f);
            float n = 0.5f + 0.5f * (w1 * 0.52f + w2 * 0.30f + w3 * 0.18f);
            n = Mathf.Clamp01(n);
            n = n * n * (3f - 2f * n);
            return n * MaxHeight * blend;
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
