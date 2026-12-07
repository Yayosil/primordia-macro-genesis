using UnityEngine;
using Primordia.Core;

namespace Primordia.Visuals
{
    /// <summary>
    /// Genera texturas procedurales de laboratorio (cristal rayado de placa de Petri,
    /// hormigon fisurado humedo, metal oxidado y particulas radiales suaves).
    /// </summary>
    public static class ProceduralTextureFactory
    {
        public static Texture2D CreatePetriGlassTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_PetriGlass",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                mipMapBias = -0.25f
            };

            Color baseDark = PrimordiaPalette.S1BgAbyssal;
            Color glassMid = PrimordiaPalette.S1GlassDirty;
            Color scratchTint = new Color(0.24f, 0.42f, 0.48f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    float v = (y / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);

                    // Degradado suave de cristal + dither sutil anti-banding
                    float vig = Mathf.SmoothStep(1.35f, 0f, r);
                    float dither = (((x * 17 + y * 31) & 15) / 15f - 0.5f) * (1.2f / 255f);
                    Color c = Color.Lerp(baseDark, glassMid, Mathf.Clamp01(vig * 0.72f + dither));

                    float ringWave = Mathf.Abs(Mathf.Sin(r * 22f));
                    float ringAa = Mathf.SmoothStep(0.968f, 0.996f, ringWave) * Mathf.SmoothStep(0.95f, 0.80f, r);
                    c = Color.Lerp(c, scratchTint, ringAa * 0.22f);

                    float s1 = Mathf.PerlinNoise(x * 0.06f + 1.3f, y * 0.014f);
                    float s2 = Mathf.PerlinNoise(x * 0.014f, y * 0.07f + 7.2f);
                    float scratch = Mathf.Pow(Mathf.Clamp01(s1 * s2 * 1.40f), 4f);
                    c = Color.Lerp(c, scratchTint, scratch * 0.44f);

                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.94f) * 24f, 2f));
                    c = Color.Lerp(c, scratchTint, rim * 0.36f);
                    c.a = 1f;

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateCrackedConcreteTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_CrackedConcrete",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                mipMapBias = -0.25f
            };

            Color concrete = new Color(0.28f, 0.33f, 0.36f, 1f);
            Color darkCrack = new Color(0.05f, 0.065f, 0.075f, 1f);
            Color wetEdge = new Color(0.38f, 0.44f, 0.48f, 1f);
            Color dampTint = new Color(0.16f, 0.24f, 0.26f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)size;
                    float ny = y / (float)size;

                    float grain = Mathf.PerlinNoise(nx * 20f, ny * 20f) * 0.50f +
                                  Mathf.PerlinNoise(nx * 46f, ny * 46f) * 0.28f;

                    // Lineas de grietas suaves anti-alias + bisel humedo
                    float n1 = Mathf.Abs(Mathf.PerlinNoise(nx * 6.5f + 2.1f, ny * 6.5f + 4.7f) - 0.5f);
                    float n2 = Mathf.Abs(Mathf.PerlinNoise(nx * 13f + 9.2f, ny * 13f - 3.4f) - 0.5f);
                    float crackMin = Mathf.Min(n1, n2 * 1.4f);
                    float crack = 1f - Mathf.SmoothStep(0.004f, 0.042f, crackMin);
                    float crackBevel = Mathf.SmoothStep(0.025f, 0.052f, crackMin) * (1f - Mathf.SmoothStep(0.052f, 0.095f, crackMin));

                    float moisture = Mathf.SmoothStep(0.2f, 0.85f, Mathf.PerlinNoise(nx * 4.2f + 11f, ny * 4.2f + 3f));
                    Color c = Color.Lerp(concrete * (0.84f + grain * 0.34f), dampTint, moisture * 0.45f);
                    c = Color.Lerp(c, wetEdge, crackBevel * 0.52f);
                    c = Color.Lerp(c, darkCrack, crack * 0.85f);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateRustMetalTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_RustMetal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };

            Color rustBase = PrimordiaPalette.S2RustMetal;
            Color darkSteel = new Color(0.16f, 0.17f, 0.19f, 1f);
            Color oxideOrange = PrimordiaPalette.S1ToxinAcid * 0.72f;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)size;
                    float ny = y / (float)size;
                    float patch = Mathf.PerlinNoise(nx * 9f + 4f, ny * 9f + 2f);
                    float pit = Mathf.PerlinNoise(nx * 32f, ny * 32f);
                    Color c = Color.Lerp(darkSteel, rustBase, Mathf.SmoothStep(0.25f, 0.75f, patch));
                    c = Color.Lerp(c, oxideOrange, Mathf.Clamp01((pit - 0.55f) * 1.8f) * patch);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateSoftRadialParticleTexture(int size = 256)
        {
            return CreateSoftGlowCircleTexture(size);
        }

        /// <summary>
        /// Textura circular Trilinear anti-banding con caida quintica suave hacia alfa 0 antes de los bordes.
        /// </summary>
        public static Texture2D CreateSoftGlowCircleTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_SoftGlowCircle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    float v = (y / (float)(size - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float t = Mathf.Clamp01(1f - d);
                    float quintic = t * t * t * (t * (t * 6f - 15f) + 10f);
                    float gauss = Mathf.Exp(-d * d * 3.8f);
                    float dither = (((x * 13 + y * 29) & 7) / 7f - 0.5f) * (0.9f / 255f);
                    float a = Mathf.Clamp01(gauss * quintic + dither);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }
    }
}
