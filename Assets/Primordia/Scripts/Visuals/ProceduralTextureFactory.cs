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

        /// <summary>Textura Albedo de tierra humeda y corteza micorrizica para Era III (Trilinear + Mipmaps).</summary>
        public static Texture2D CreateMycelialSoilAlbedoTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_MycelialSoilAlbedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };

            Color loam = new Color(0.56f, 0.58f, 0.54f, 1f);
            Color crack = new Color(0.32f, 0.33f, 0.31f, 1f);
            Color pebble = new Color(0.74f, 0.75f, 0.70f, 1f);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float n1 = Mathf.PerlinNoise(u * 6f, v * 6f);
                    float n2 = Mathf.PerlinNoise(u * 18f + 4.1f, v * 18f + 2.7f);
                    float ridge = Mathf.Abs(n1 - 0.5f) * 2f;
                    float crackMask = 1f - Mathf.SmoothStep(0.04f, 0.14f, ridge);
                    Color c = Color.Lerp(loam, pebble, n2 * 0.55f);
                    c = Color.Lerp(c, crack, crackMask * 0.72f);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Normal Map en espacio tangente para tierra, musgo y roca esculpida de Era III.</summary>
        public static Texture2D CreateSoilRockNormalMap(int size = 512)
        {
            return BuildHeightNormalMap("Tex_SoilRockNormal", size, (u, v) =>
            {
                float h = Mathf.PerlinNoise(u * 7f, v * 7f) * 0.55f
                        + Mathf.PerlinNoise(u * 19f + 3.2f, v * 19f + 1.4f) * 0.30f
                        + Mathf.PerlinNoise(u * 42f + 7.5f, v * 42f + 5.1f) * 0.15f;
                float crack = Mathf.Abs(Mathf.PerlinNoise(u * 6f + 1.1f, v * 6f + 2.4f) - 0.5f);
                return h - (1f - Mathf.SmoothStep(0.02f, 0.11f, crack)) * 0.25f;
            }, strength: 4.5f, aniso: 8);
        }

        /// <summary>Albedo organico moteado para quitina, piel humeda y sombreros fungicos PBR.</summary>
        public static Texture2D CreateChitinAlbedoTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Tex_ChitinAlbedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float band = Mathf.Sin(v * Mathf.PI * 10f) * 0.08f;
                    float mottle = Mathf.PerlinNoise(u * 12f + 2f, v * 12f + 3f);
                    float grain = Mathf.PerlinNoise(u * 36f, v * 36f);
                    float lum = Mathf.Clamp01(0.76f + band + (mottle - 0.5f) * 0.24f + (grain - 0.5f) * 0.10f);
                    pixels[y * size + x] = new Color(lum, lum, lum, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Normal Map para micro-relieve de quitina articulada y piel anfibia.</summary>
        public static Texture2D CreateChitinNormalMap(int size = 256)
        {
            return BuildHeightNormalMap("Tex_ChitinNormal", size, (u, v) =>
            {
                float ridge = Mathf.Sin(v * Mathf.PI * 12f) * 0.12f;
                float pore = Mathf.PerlinNoise(u * 20f + 1.7f, v * 20f + 2.9f) * 0.45f;
                float micro = Mathf.PerlinNoise(u * 48f, v * 48f) * 0.20f;
                return ridge + pore + micro;
            }, strength: 3.4f, aniso: 4);
        }

        /// <summary>Normal Map radial de laminillas fungicas para hongos gigantes y trufas.</summary>
        public static Texture2D CreateMushroomGillNormalMap(int size = 256)
        {
            return BuildHeightNormalMap("Tex_MushroomGillNormal", size, (u, v) =>
            {
                float gills = Mathf.Sin(u * Mathf.PI * 36f) * 0.28f;
                float pores = Mathf.PerlinNoise(u * 16f, v * 16f) * 0.25f;
                return gills + pores;
            }, strength: 4.0f, aniso: 4);
        }

        private static Texture2D BuildHeightNormalMap(string assetName, int size, System.Func<float, float, float> heightFn, float strength, int aniso)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = assetName,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = aniso
            };

            float step = 1f / size;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float hL = heightFn(Mathf.Repeat(u - step, 1f), v);
                    float hR = heightFn(Mathf.Repeat(u + step, 1f), v);
                    float hD = heightFn(u, Mathf.Repeat(v - step, 1f));
                    float hU = heightFn(u, Mathf.Repeat(v + step, 1f));
                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }
    }
}
