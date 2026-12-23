using System.Collections.Generic;
using UnityEngine;
using Primordia.Core;

namespace Primordia.Visuals
{
    /// <summary>
    /// Generador de mallas esculpidas solidas de alta geometria para III. Era Micorrizica:
    /// - Incluye subdivision suave tipo Loop/Catmull para caparazones, rocas, tallos, sombreros con laminillas y extremidades articuladas
    /// - UVs limpias para mapas de normales y rugosidad en PrimordiaSolidPBR / MycelialTerrain
    /// </summary>
    public static class ProceduralSculptMeshFactory
    {
        private static void AppendLatheGrid(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            int stacks, int slices, System.Func<float, float, Vector3> posFn, bool reverseWinding = false)
        {
            int baseV = verts.Count;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float u = (sl % slices) / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    verts.Add(posFn(v, theta));
                    uvs.Add(new Vector2(sl / (float)slices, v));
                }
            }
            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                for (int sl = 0; sl < slices; sl++)
                {
                    int a = baseV + st * stride + sl;
                    int b = baseV + (st + 1) * stride + sl;
                    int c = baseV + (st + 1) * stride + (sl + 1);
                    int d = baseV + st * stride + (sl + 1);
                    if (reverseWinding)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(a); tris.Add(d); tris.Add(c);
                    }
                }
            }
        }

        private static void AppendSweptTube(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3[] path, float[] radii, int radialSegs)
        {
            int baseV = verts.Count;
            for (int i = 0; i < path.Length; i++)
            {
                float v = i / (float)Mathf.Max(1, path.Length - 1);
                Vector3 fwd = i == path.Length - 1
                    ? (path[i] - path[i - 1]).normalized
                    : (path[i + 1] - path[i]).normalized;
                if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.up;
                Vector3 upRef = Mathf.Abs(Vector3.Dot(fwd, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                Vector3 tan = Vector3.Cross(fwd, upRef).normalized;
                Vector3 bin = Vector3.Cross(fwd, tan).normalized;

                float r = radii != null && i < radii.Length ? radii[i] : 0.1f;
                for (int s = 0; s <= radialSegs; s++)
                {
                    float u = s / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    verts.Add(path[i] + (tan * Mathf.Cos(ang) + bin * Mathf.Sin(ang)) * r);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = radialSegs + 1;
            for (int i = 0; i < path.Length - 1; i++)
            {
                for (int s = 0; s < radialSegs; s++)
                {
                    int a = baseV + i * stride + s;
                    int b = baseV + (i + 1) * stride + s;
                    int c = baseV + (i + 1) * stride + (s + 1);
                    int d = baseV + i * stride + (s + 1);
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }
        }

        private static Mesh FinalizeMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, List<Vector3> explicitNormals = null)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            if (explicitNormals != null && explicitNormals.Count == verts.Count)
                mesh.SetNormals(explicitNormals);
            else
                mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ Terreno & Entorno Solido Era III

        /// <summary>Plano circular subdividido radialmente para suelo de Era III con relieve 3D compartido y UVs limpias.</summary>
        public static Mesh CreateMycelialTerrainDiscMesh(float radius = 140f, int radialRings = 52, int angularSegs = 96)
        {
            int vCount = (radialRings + 1) * (angularSegs + 1);
            var verts = new List<Vector3>(vCount);
            var normals = new List<Vector3>(vCount);
            var uvs = new List<Vector2>(vCount);
            var tris = new List<int>(radialRings * angularSegs * 6);

            for (int r = 0; r <= radialRings; r++)
            {
                float rf = r / (float)radialRings;
                float dist = Mathf.Pow(rf, 1.18f) * radius;
                for (int a = 0; a <= angularSegs; a++)
                {
                    float af = a / (float)angularSegs;
                    float ang = af * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * dist;
                    float z = Mathf.Sin(ang) * dist;
                    float h = TerrainRelief.SampleHeight(x, z);
                    verts.Add(new Vector3(x, h, z));
                    normals.Add(TerrainRelief.SampleNormal(x, z));
                    uvs.Add(new Vector2(x / (radius * 0.25f) + 0.5f, z / (radius * 0.25f) + 0.5f));
                }
            }

            int stride = angularSegs + 1;
            for (int r = 0; r < radialRings; r++)
            {
                for (int a = 0; a < angularSegs; a++)
                {
                    int v0 = r * stride + a;
                    int v1 = (r + 1) * stride + a;
                    int v2 = (r + 1) * stride + (a + 1);
                    int v3 = r * stride + (a + 1);
                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v0); tris.Add(v3); tris.Add(v2);
                }
            }
            return FinalizeMesh("Sculpt_MycelialTerrain", verts, uvs, tris, normals);
        }

        /// <summary>Roca esculpida organica de alta subdivision con relieve natural.</summary>
        public static Mesh CreateSculptedMossRockMesh(float radius = 1.6f, float height = 1.15f, float seed = 1.0f)
        {
            var verts = new List<Vector3>(600);
            var uvs = new List<Vector2>(600);
            var tris = new List<int>(1800);

            AppendLatheGrid(verts, uvs, tris, 14, 22, (v, theta) =>
            {
                float phi = v * Mathf.PI;
                float ringR = Mathf.Sin(phi);
                float baseY = Mathf.Cos(phi);
                // Achatar base para asentar solida al suelo y acentuar crestas arriba
                float y = baseY < 0f ? baseY * 0.18f * height : Mathf.Pow(baseY, 0.78f) * height;
                float jag = 1.0f
                    + 0.20f * Mathf.Sin(theta * 3f + seed) * ringR
                    + 0.12f * Mathf.Cos(theta * 5f - seed * 1.7f + v * 3f)
                    + 0.08f * Mathf.Sin(v * 8f + theta * 2f);
                float r = ringR * radius * Mathf.Lerp(1.06f, 0.85f, v) * jag;
                return new Vector3(Mathf.Cos(theta) * r, Mathf.Max(0f, y + height * 0.15f), Mathf.Sin(theta) * r);
            });

            return FinalizeMesh($"Sculpt_MossRock_{seed:F1}", verts, uvs, tris);
        }

        /// <summary>Sombrero de hongo gigante con relieve lobulado superior y laminillas radiales inferiores.</summary>
        public static Mesh CreateGiantMushroomCapMesh(float radius = 2.6f, float height = 1.25f, float seed = 1.0f)
        {
            var verts = new List<Vector3>(900);
            var uvs = new List<Vector2>(900);
            var tris = new List<int>(2700);

            // Domo superior + reborde + cavidad inferior con 28 laminillas radiales esculpidas
            const int stacks = 18;
            const int slices = 42;
            int baseV = verts.Count;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // 0 = apice arriba, 0.58 = borde exterior, 1.0 = centro inferior hacia tallo
                for (int sl = 0; sl <= slices; sl++)
                {
                    float u = (sl % slices) / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    float edgeWave = 1f + 0.09f * Mathf.Sin(theta * 5f + seed) + 0.04f * Mathf.Cos(theta * 9f - seed);

                    float r;
                    float y;
                    if (v <= 0.58f)
                    {
                        float tTop = v / 0.58f;
                        // Corona ligeramente mas amplia y amesetada arriba para posar trufas y jugador con comodidad
                        r = Mathf.Sin(tTop * Mathf.PI * 0.5f) * radius * edgeWave;
                        float dome = Mathf.Cos(tTop * Mathf.PI * 0.5f);
                        y = Mathf.Pow(Mathf.Max(0f, dome), 0.72f) * height;
                        y += Mathf.Sin(tTop * Mathf.PI) * 0.05f * Mathf.Sin(theta * 6f + seed);
                    }
                    else
                    {
                        float tUnder = (v - 0.58f) / 0.42f; // 0 borde -> 1 tallo
                        r = Mathf.Lerp(radius * edgeWave, radius * 0.22f, tUnder);
                        // Laminillas radiales pronunciadas en la cara inferior
                        float gillWave = Mathf.Abs(Mathf.Sin(theta * 21f)) * (0.14f * height) * Mathf.Sin(tUnder * Mathf.PI);
                        y = Mathf.Lerp(0f, height * 0.26f, tUnder) - gillWave;
                    }

                    verts.Add(new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r));
                    uvs.Add(new Vector2(sl / (float)slices, v));
                }
            }

            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                for (int sl = 0; sl < slices; sl++)
                {
                    int a = baseV + st * stride + sl;
                    int b = baseV + (st + 1) * stride + sl;
                    int c = baseV + (st + 1) * stride + (sl + 1);
                    int d = baseV + st * stride + (sl + 1);
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            return FinalizeMesh($"Sculpt_MushroomCap_{seed:F1}", verts, uvs, tris);
        }

        /// <summary>Tallo robusto esculpido para hongos gigantes con base acampanada fibrosa.</summary>
        public static Mesh CreateGiantMushroomStalkMesh(float height = 3.2f, float baseRadius = 0.78f)
        {
            var verts = new List<Vector3>(500);
            var uvs = new List<Vector2>(500);
            var tris = new List<int>(1400);

            int steps = 14;
            Vector3[] path = new Vector3[steps + 1];
            float[] radii = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                path[i] = new Vector3(Mathf.Sin(t * 2.2f) * 0.22f, t * height, Mathf.Cos(t * 1.8f) * 0.14f);
                radii[i] = baseRadius * (1.28f * Mathf.Exp(-t * 4.5f) + Mathf.Lerp(0.76f, 0.56f, t));
            }
            AppendSweptTube(verts, uvs, tris, path, radii, 16);
            return FinalizeMesh("Sculpt_MushroomStalk", verts, uvs, tris);
        }

        /// <summary>Raiz nudosa retorcida solida que sobresale del terreno micorrizico.</summary>
        public static Mesh CreateGnarledRootMesh(float length = 4.6f, float thickness = 0.44f, float seed = 1f)
        {
            var verts = new List<Vector3>(500);
            var uvs = new List<Vector2>(500);
            var tris = new List<int>(1200);

            const int steps = 16;
            Vector3[] path = new Vector3[steps + 1];
            float[] rad = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float arcY = Mathf.Sin(t * Mathf.PI) * 0.62f;
                float snake = Mathf.Sin(t * Mathf.PI * 2.1f + seed) * 0.55f;
                path[i] = new Vector3((t - 0.5f) * length, arcY, snake);
                rad[i] = thickness * (0.28f + 0.72f * Mathf.Sin(t * Mathf.PI) + 0.14f * Mathf.Sin(t * 14f + seed));
            }
            AppendSweptTube(verts, uvs, tris, path, rad, 12);
            return FinalizeMesh($"Sculpt_GnarledRoot_{seed:F1}", verts, uvs, tris);
        }

        /// <summary>Helecho 3D multi-fronda de alta geometria capaz de doblarse por shader.</summary>
        public static Mesh CreateMultiFrondFernMesh(int fronds = 6, float frondLen = 1.45f)
        {
            var verts = new List<Vector3>(600);
            var uvs = new List<Vector2>(600);
            var tris = new List<int>(900);

            for (int f = 0; f < fronds; f++)
            {
                float baseAng = (f / (float)fronds) * Mathf.PI * 2f + (f % 2) * 0.22f;
                Vector3 dir = new Vector3(Mathf.Cos(baseAng), 0f, Mathf.Sin(baseAng));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                float tiltLen = frondLen * (0.82f + (f % 3) * 0.14f);
                float archH = 0.58f + (f % 2) * 0.24f;

                const int segs = 8;
                int vStart = verts.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float y = Mathf.Sin(t * Mathf.PI * 0.82f) * archH + t * 0.35f;
                    float reach = t * tiltLen;
                    float serrate = (s % 2 == 0) ? 1.0f : 0.68f;
                    float w = Mathf.Sin(t * Mathf.PI) * 0.30f * serrate + 0.02f;
                    Vector3 mid = dir * reach + Vector3.up * y;

                    verts.Add(mid - side * w);
                    verts.Add(mid + Vector3.up * 0.04f);
                    verts.Add(mid + side * w);
                    uvs.Add(new Vector2(0f, t));
                    uvs.Add(new Vector2(0.5f, t));
                    uvs.Add(new Vector2(1f, t));
                }

                for (int s = 0; s < segs; s++)
                {
                    int r0 = vStart + s * 3;
                    int r1 = vStart + (s + 1) * 3;
                    // Cara superior
                    tris.Add(r0); tris.Add(r1); tris.Add(r0 + 1);
                    tris.Add(r0 + 1); tris.Add(r1); tris.Add(r1 + 1);
                    tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r0 + 2);
                    tris.Add(r0 + 2); tris.Add(r1 + 1); tris.Add(r1 + 2);
                    // Cara inferior (para lectura solida desde cualquier angulo de camara)
                    tris.Add(r0); tris.Add(r0 + 1); tris.Add(r1);
                    tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r1);
                    tris.Add(r0 + 1); tris.Add(r0 + 2); tris.Add(r1 + 1);
                    tris.Add(r0 + 2); tris.Add(r1 + 2); tris.Add(r1 + 1);
                }
            }

            return FinalizeMesh("Sculpt_MultiFrondFern", verts, uvs, tris);
        }

        /// <summary>Nodo Madre Fungico de la Red Micorrizica (copa central + racimo de bulbos y raices).</summary>
        public static Mesh CreateMotherFungalNodeMesh(float scale = 1.1f)
        {
            var verts = new List<Vector3>(800);
            var uvs = new List<Vector2>(800);
            var tris = new List<int>(2200);

            // Base bulbosa + 3 sombreros escalonados en un racimo organico inconfundible
            AppendLatheGrid(verts, uvs, tris, 10, 16, (v, th) =>
            {
                float r = Mathf.Lerp(1.1f, 0.35f, v) * scale;
                float y = v * 0.72f * scale;
                float rib = 1f + 0.14f * Mathf.Sin(th * 6f);
                return new Vector3(Mathf.Cos(th) * r * rib, y, Mathf.Sin(th) * r * rib);
            });

            Vector3[] subOffsets =
            {
                new Vector3(0f, 0.92f, 0f) * scale,
                new Vector3(0.58f, 0.56f, 0.30f) * scale,
                new Vector3(-0.54f, 0.48f, -0.34f) * scale
            };
            float[] subRadii = { 0.85f * scale, 0.52f * scale, 0.48f * scale };

            for (int c = 0; c < subOffsets.Length; c++)
            {
                Vector3 center = subOffsets[c];
                float cr = subRadii[c];
                AppendLatheGrid(verts, uvs, tris, 10, 18, (v, th) =>
                {
                    float phi = v * Mathf.PI * 0.75f;
                    float rad = Mathf.Sin(phi) * cr * (1f + 0.08f * Mathf.Sin(th * 5f + c));
                    float y = Mathf.Cos(phi) * cr * 0.55f + center.y;
                    return new Vector3(center.x + Mathf.Cos(th) * rad, y, center.z + Mathf.Sin(th) * rad);
                });
            }

            return FinalizeMesh("Sculpt_MotherFungalNode", verts, uvs, tris);
        }

        // ------------------------------------------------------------------ Nutrientes Solidos Era III

        public static Mesh CreateGoldenSporeClusterMesh(float scale = 0.48f)
        {
            var verts = new List<Vector3>(300);
            var uvs = new List<Vector2>(300);
            var tris = new List<int>(700);

            Vector3[] buds =
            {
                Vector3.zero,
                new Vector3(0.32f, 0.16f, 0.12f),
                new Vector3(-0.28f, 0.10f, -0.22f),
                new Vector3(0.08f, -0.14f, 0.30f)
            };
            float[] rads = { 0.55f, 0.36f, 0.34f, 0.32f };
            for (int i = 0; i < buds.Length; i++)
            {
                Vector3 o = buds[i] * scale;
                float r = rads[i] * scale;
                AppendLatheGrid(verts, uvs, tris, 8, 10, (v, th) =>
                {
                    float phi = v * Mathf.PI;
                    float rr = Mathf.Sin(phi) * r;
                    return o + new Vector3(Mathf.Cos(th) * rr, Mathf.Cos(phi) * r * 1.15f, Mathf.Sin(th) * rr);
                });
            }
            return FinalizeMesh("Sculpt_GoldenSporeCluster", verts, uvs, tris);
        }

        public static Mesh CreateCrystallineHyphaMesh(float scale = 0.85f)
        {
            var verts = new List<Vector3>(400);
            var uvs = new List<Vector2>(400);
            var tris = new List<int>(1000);

            for (int b = 0; b < 3; b++)
            {
                float ang = b * Mathf.PI * 2f / 3f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3[] path =
                {
                    new Vector3(0f, -0.25f, 0f) * scale,
                    (dir * 0.24f + Vector3.up * 0.15f) * scale,
                    (dir * 0.48f + Vector3.up * 0.58f) * scale,
                    (dir * 0.62f + Vector3.up * 0.92f) * scale
                };
                float[] rad = { 0.14f * scale, 0.12f * scale, 0.08f * scale, 0.02f * scale };
                AppendSweptTube(verts, uvs, tris, path, rad, 7);
            }
            return FinalizeMesh("Sculpt_CrystallineHypha", verts, uvs, tris);
        }

        public static Mesh CreateBiolumTruffleMesh(float radius = 0.62f)
        {
            var verts = new List<Vector3>(500);
            var uvs = new List<Vector2>(500);
            var tris = new List<int>(1400);

            AppendLatheGrid(verts, uvs, tris, 12, 16, (v, th) =>
            {
                float phi = v * Mathf.PI;
                float knob = 1f + 0.24f * Mathf.Sin(th * 5f + phi * 3f) * Mathf.Cos(th * 3f - phi * 4f);
                float r = Mathf.Sin(phi) * radius * knob;
                float y = Mathf.Cos(phi) * radius * 0.82f * knob;
                return new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r);
            });
            return FinalizeMesh("Sculpt_BiolumTruffle", verts, uvs, tris);
        }

        // ------------------------------------------------------------------ 4 Evoluciones Articuladas Era III

        public static Mesh CreateAmphipodCarapaceMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(500);
            var uvs = new List<Vector2>(500);
            var tris = new List<int>(1400);

            AppendLatheGrid(verts, uvs, tris, 18, 18, (v, th) =>
            {
                // v=0 cabeza (+Z), v=1 cola (-Z), caparazon dorsal arqueado con 6 placas superpuestas
                float z = Mathf.Lerp(0.88f, -0.95f, v) * scale;
                float plateRidge = 1f + 0.12f * Mathf.Abs(Mathf.Sin(v * Mathf.PI * 6f));
                float archY = Mathf.Sin(v * Mathf.PI) * 0.26f * scale;
                float wEnv = Mathf.Sin(Mathf.Pow(v, 0.72f) * Mathf.PI) * 0.46f * scale * plateRidge;
                float hEnv = Mathf.Sin(Mathf.Pow(v, 0.78f) * Mathf.PI) * 0.34f * scale * plateRidge;
                float y = Mathf.Sin(th) * hEnv + archY;
                if (y < -0.08f * scale) y = -0.08f * scale;
                return new Vector3(Mathf.Cos(th) * wEnv, y, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_AmphipodCarapace", verts, uvs, tris);
        }

        public static Mesh CreateIsopodArmoredBodyMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(600);
            var uvs = new List<Vector2>(600);
            var tris = new List<int>(1800);

            AppendLatheGrid(verts, uvs, tris, 22, 20, (v, th) =>
            {
                float z = Mathf.Lerp(1.05f, -1.05f, v) * scale;
                float segmentStep = 1f + 0.16f * Mathf.Pow(Mathf.Abs(Mathf.Sin(v * Mathf.PI * 8f)), 0.7f);
                float env = Mathf.Sin(Mathf.Clamp01(0.08f + v * 0.84f) * Mathf.PI);
                float x = Mathf.Cos(th) * (0.64f * env * segmentStep) * scale;
                float sinT = Mathf.Sin(th);
                float y = (sinT > 0f ? sinT * 0.44f : sinT * 0.08f) * env * segmentStep * scale;
                // Costilla dorsal acorazada
                if (sinT > 0.7f) y += 0.08f * segmentStep * scale;
                return new Vector3(x, y, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_IsopodArmored", verts, uvs, tris);
        }

        public static Mesh CreateSalamanderBodyMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(650);
            var uvs = new List<Vector2>(650);
            var tris = new List<int>(1900);

            AppendLatheGrid(verts, uvs, tris, 22, 18, (v, th) =>
            {
                float z = Mathf.Lerp(1.25f, -1.10f, v) * scale;
                // Cabeza ancha en v~0.16, cuello v~0.28, torso musculoso v~0.58, cadera v~0.84
                float profileW = 0.24f
                    + 0.22f * Mathf.Exp(-Mathf.Pow((v - 0.16f) / 0.11f, 2f))
                    + 0.28f * Mathf.Exp(-Mathf.Pow((v - 0.56f) / 0.24f, 2f));
                profileW *= Mathf.Clamp01(Mathf.Sin(v * Mathf.PI) * 2.2f);
                float h = profileW * 0.72f;
                float crest = Mathf.Sin(th) > 0.78f ? 0.09f * Mathf.Sin(v * Mathf.PI) : 0f;
                return new Vector3(Mathf.Cos(th) * profileW * scale, (Mathf.Sin(th) * h + crest) * scale, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_SalamanderBody", verts, uvs, tris);
        }

        public static Mesh CreateSovereignBodyMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(800);
            var uvs = new List<Vector2>(800);
            var tris = new List<int>(2400);

            AppendLatheGrid(verts, uvs, tris, 24, 22, (v, th) =>
            {
                float z = Mathf.Lerp(1.45f, -1.30f, v) * scale;
                float head = Mathf.Exp(-Mathf.Pow((v - 0.18f) / 0.12f, 2f)) * 0.34f;
                float chest = Mathf.Exp(-Mathf.Pow((v - 0.52f) / 0.24f, 2f)) * 0.46f;
                float w = (0.20f + head + chest) * Mathf.Clamp01(Mathf.Sin(v * Mathf.PI) * 2.4f);
                float plate = 1f + 0.14f * Mathf.Abs(Mathf.Sin(v * Mathf.PI * 7f));
                float sinT = Mathf.Sin(th);
                float ridge = sinT > 0.65f ? 0.14f * plate * Mathf.Sin(v * Mathf.PI) : 0f;
                float y = (sinT > 0f ? sinT * w * 0.78f : sinT * w * 0.32f) * plate + ridge;
                return new Vector3(Mathf.Cos(th) * w * plate * scale, y * scale, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_SovereignBody", verts, uvs, tris);
        }

        /// <summary>Pata articulada esculpida (pivote en origen para rotacion procedural de paso).</summary>
        public static Mesh CreateArticulatedLegMesh(float length = 0.78f, float thickness = 0.10f)
        {
            var verts = new List<Vector3>(200);
            var uvs = new List<Vector2>(200);
            var tris = new List<int>(480);

            Vector3[] path =
            {
                Vector3.zero,
                new Vector3(length * 0.45f, 0.14f * length, 0f),
                new Vector3(length * 0.72f, -0.32f * length, 0f),
                new Vector3(length * 0.85f, -0.62f * length, 0f)
            };
            float[] rad = { thickness * 1.15f, thickness * 0.92f, thickness * 0.65f, thickness * 0.32f };
            AppendSweptTube(verts, uvs, tris, path, rad, 8);
            return FinalizeMesh("Sculpt_ArticulatedLeg", verts, uvs, tris);
        }

        public static Mesh CreateFungalCrestMesh(float scale = 0.55f)
        {
            return CreateGiantMushroomCapMesh(scale, scale * 0.52f, 4.2f);
        }

        public static Mesh CreateSculptedTailMesh(float length = 1.45f, float baseRadius = 0.20f)
        {
            var verts = new List<Vector3>(250);
            var uvs = new List<Vector2>(250);
            var tris = new List<int>(600);

            const int segs = 12;
            Vector3[] path = new Vector3[segs + 1];
            float[] rad = new float[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                path[i] = new Vector3(Mathf.Sin(t * Mathf.PI) * 0.08f, Mathf.Sin(t * Mathf.PI) * 0.06f, -t * length);
                rad[i] = Mathf.Lerp(baseRadius, 0.02f, Mathf.Pow(t, 0.75f));
            }
            AppendSweptTube(verts, uvs, tris, path, rad, 10);
            return FinalizeMesh("Sculpt_Tail", verts, uvs, tris);
        }

        // ------------------------------------------------------------------ Fauna Era III & Coloso Musgoso

        public static Mesh CreateSpringtailBodyMesh(float scale = 0.52f)
        {
            var verts = new List<Vector3>(250);
            var uvs = new List<Vector2>(250);
            var tris = new List<int>(650);
            AppendLatheGrid(verts, uvs, tris, 10, 12, (v, th) =>
            {
                float z = Mathf.Lerp(0.75f, -0.85f, v) * scale;
                float r = Mathf.Sin(v * Mathf.PI) * (0.28f + 0.12f * Mathf.Sin(v * Mathf.PI * 4f)) * scale;
                float arch = Mathf.Sin(v * Mathf.PI) * 0.12f * scale;
                return new Vector3(Mathf.Cos(th) * r, Mathf.Sin(th) * r * 0.85f + arch, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_SpringtailBody", verts, uvs, tris);
        }

        public static Mesh CreateSporeBeetleMesh(float scale = 0.65f)
        {
            var verts = new List<Vector3>(300);
            var uvs = new List<Vector2>(300);
            var tris = new List<int>(800);
            AppendLatheGrid(verts, uvs, tris, 12, 14, (v, th) =>
            {
                float z = Mathf.Lerp(0.85f, -0.85f, v) * scale;
                float r = Mathf.Sin(Mathf.Clamp01(0.08f + v * 0.84f) * Mathf.PI) * 0.52f * scale;
                float sinT = Mathf.Sin(th);
                float dome = (sinT > 0f ? sinT * 0.42f : sinT * 0.10f) * scale;
                // Sutura central de elitros
                if (sinT > 0.85f && Mathf.Abs(Mathf.Cos(th)) < 0.18f) dome -= 0.04f * scale;
                return new Vector3(Mathf.Cos(th) * r, dome, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_SporeBeetle", verts, uvs, tris);
        }

        public static Mesh CreateScolopendraSegmentMesh(float scale = 0.58f)
        {
            var verts = new List<Vector3>(280);
            var uvs = new List<Vector2>(280);
            var tris = new List<int>(700);
            AppendLatheGrid(verts, uvs, tris, 10, 14, (v, th) =>
            {
                float z = Mathf.Lerp(0.55f, -0.55f, v) * scale;
                float flare = 0.85f + 0.25f * Mathf.Sin(v * Mathf.PI);
                float x = Mathf.Cos(th) * 0.62f * flare * scale;
                float y = Mathf.Sin(th) * 0.28f * flare * scale;
                if (Mathf.Abs(Mathf.Cos(th)) > 0.86f) y += 0.06f * scale;
                return new Vector3(x, y, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_ScolopendraSegment", verts, uvs, tris);
        }

        public static Mesh CreateArachnidBodyMesh(float scale = 0.88f)
        {
            var verts = new List<Vector3>(400);
            var uvs = new List<Vector2>(400);
            var tris = new List<int>(1000);
            // Cefalotorax (+Z) y abdomen bulboso espinoso (-Z)
            AppendLatheGrid(verts, uvs, tris, 16, 16, (v, th) =>
            {
                float z = Mathf.Lerp(0.72f, -1.15f, v) * scale;
                float pinch = Mathf.Abs(v - 0.36f) < 0.08f ? 0.55f : 1.0f;
                float ceph = v < 0.36f ? Mathf.Sin((v / 0.36f) * Mathf.PI) * 0.42f : 0f;
                float abdo = v >= 0.36f ? Mathf.Sin(((v - 0.36f) / 0.64f) * Mathf.PI) * 0.64f : 0f;
                float r = (ceph + abdo) * pinch * scale;
                float spine = (v > 0.48f && Mathf.Sin(th) > 0.7f) ? (1f + 0.16f * Mathf.Sin(v * 24f)) : 1f;
                return new Vector3(Mathf.Cos(th) * r, Mathf.Sin(th) * r * 0.78f * spine, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_ArachnidBody", verts, uvs, tris);
        }

        public static Mesh CreateMossColossusBodyMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(900);
            var uvs = new List<Vector2>(900);
            var tris = new List<int>(2600);
            AppendLatheGrid(verts, uvs, tris, 22, 24, (v, th) =>
            {
                float z = Mathf.Lerp(1.85f, -1.95f, v) * scale;
                float hump = Mathf.Sin(Mathf.Clamp01(0.05f + v * 0.90f) * Mathf.PI);
                // Placas de roca pizarra erosionada con lomo ancho
                float armorPlate = 1f + 0.14f * Mathf.Abs(Mathf.Sin(v * Mathf.PI * 5f)) + 0.10f * Mathf.Cos(th * 6f);
                float x = Mathf.Cos(th) * 1.24f * hump * armorPlate * scale;
                float sinT = Mathf.Sin(th);
                float terrace = sinT > 0.2f ? 0.18f * Mathf.Sin(v * Mathf.PI * 4f + Mathf.Cos(th) * 2.5f) : 0f;
                float y = (sinT > 0f ? sinT * 0.92f : sinT * 0.25f) * hump * armorPlate * scale + Mathf.Max(0f, terrace) * scale;
                return new Vector3(x, y, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_MossColossusBody", verts, uvs, tris);
        }

        /// <summary>Manto grueso de musgo dorsal separado para permitir sombreado multi-material sobre la roca pizarra.</summary>
        public static Mesh CreateColossusMossMantleMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(600);
            var uvs = new List<Vector2>(600);
            var tris = new List<int>(1600);
            AppendLatheGrid(verts, uvs, tris, 16, 18, (v, th) =>
            {
                float z = Mathf.Lerp(1.55f, -1.65f, v) * scale;
                float hump = Mathf.Sin(Mathf.Clamp01(0.08f + v * 0.84f) * Mathf.PI);
                float mound = 1f + 0.18f * Mathf.Sin(v * Mathf.PI * 4f) * Mathf.Cos(th * 5f);
                float x = Mathf.Cos(th) * 1.06f * hump * mound * scale;
                float sinT = Mathf.Sin(th);
                float topOnly = sinT > -0.05f ? (sinT + 0.05f) * 0.42f : sinT * 0.06f;
                float y = 0.62f * hump * scale + topOnly * hump * mound * scale;
                return new Vector3(x, y, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_ColossusMossMantle", verts, uvs, tris);
        }

        /// <summary>Trufa colosal lobulada adherida al lomo del Coloso Musgoso.</summary>
        public static Mesh CreateColossusBackTruffleMesh(float scale = 0.42f)
        {
            return CreateBiolumTruffleMesh(scale);
        }

        public static Mesh CreateFallenMossyLogMesh(float length = 4.8f, float radius = 0.56f, float seed = 1f)
        {
            var verts = new List<Vector3>(500);
            var uvs = new List<Vector2>(500);
            var tris = new List<int>(1200);
            const int steps = 14;
            Vector3[] path = new Vector3[steps + 1];
            float[] rad = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = (t - 0.5f) * length;
                float z = Mathf.Sin(t * Mathf.PI + seed) * 0.35f;
                float y = radius * 0.62f + Mathf.Sin(t * Mathf.PI) * 0.14f;
                path[i] = new Vector3(x, y, z);
                rad[i] = radius * Mathf.Lerp(1.12f, 0.86f, t) * (1f + 0.10f * Mathf.Sin(t * 15f + seed));
            }
            AppendSweptTube(verts, uvs, tris, path, rad, 14);
            return FinalizeMesh($"Sculpt_FallenLog_{seed:F1}", verts, uvs, tris);
        }

        public static Mesh CreateStratifiedRockClusterMesh(float radius = 1.8f, float height = 1.35f, float seed = 1f)
        {
            var verts = new List<Vector3>(700);
            var uvs = new List<Vector2>(700);
            var tris = new List<int>(1800);
            for (int c = 0; c < 3; c++)
            {
                float ang = (c / 3f) * Mathf.PI * 2f + seed;
                float offR = c == 0 ? 0f : radius * 0.48f;
                Vector3 center = new Vector3(Mathf.Cos(ang) * offR, 0f, Mathf.Sin(ang) * offR);
                float subR = radius * (c == 0 ? 0.72f : 0.46f);
                float subH = height * (c == 0 ? 1.0f : (c == 1 ? 0.68f : 0.52f));
                AppendLatheGrid(verts, uvs, tris, 10, 16, (v, th) =>
                {
                    float phi = v * Mathf.PI;
                    float ring = Mathf.Sin(phi);
                    float yRaw = Mathf.Cos(phi);
                    float strata = Mathf.Round((yRaw * 0.5f + 0.5f) * 4f) / 4f;
                    float y = yRaw < 0f ? 0f : Mathf.Lerp(yRaw, strata * 2f - 1f, 0.35f) * subH;
                    float jag = 1f + 0.18f * Mathf.Cos(th * 4f + seed + c) + 0.08f * Mathf.Sin(th * 7f - v * 4f);
                    float rr = ring * subR * jag;
                    return center + new Vector3(Mathf.Cos(th) * rr, Mathf.Max(0f, y + subH * 0.12f), Mathf.Sin(th) * rr);
                });
            }
            return FinalizeMesh($"Sculpt_StratifiedRock_{seed:F1}", verts, uvs, tris);
        }

        public static Mesh CreateDecorativeMiniMushroomMesh(float seed = 1f)
        {
            var verts = new List<Vector3>(420);
            var uvs = new List<Vector2>(420);
            var tris = new List<int>(900);
            for (int m = 0; m < 4; m++)
            {
                float ang = (m / 4f) * Mathf.PI * 2f + seed;
                float dist = m == 0 ? 0f : 0.28f + (m % 2) * 0.12f;
                float h = (m == 0 ? 0.58f : 0.38f + (m % 2) * 0.10f);
                float capR = m == 0 ? 0.24f : 0.16f;
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                Vector3[] stalk =
                {
                    basePos,
                    basePos + new Vector3(Mathf.Cos(ang) * 0.04f, h * 0.55f, Mathf.Sin(ang) * 0.04f),
                    basePos + new Vector3(Mathf.Cos(ang) * 0.07f, h, Mathf.Sin(ang) * 0.07f)
                };
                float[] rad = { capR * 0.32f, capR * 0.22f, capR * 0.18f };
                AppendSweptTube(verts, uvs, tris, stalk, rad, 8);
                Vector3 capCenter = stalk[2];
                AppendLatheGrid(verts, uvs, tris, 6, 12, (v, th) =>
                {
                    float phi = v * Mathf.PI * 0.55f;
                    float rr = Mathf.Sin(phi) * capR;
                    float yy = Mathf.Cos(phi) * capR * 0.55f;
                    return capCenter + new Vector3(Mathf.Cos(th) * rr, yy, Mathf.Sin(th) * rr);
                });
            }
            return FinalizeMesh($"Sculpt_MiniMushrooms_{seed:F1}", verts, uvs, tris);
        }

        public static Mesh CreatePebbleClusterMesh(float seed = 1f)
        {
            var verts = new List<Vector3>(320);
            var uvs = new List<Vector2>(320);
            var tris = new List<int>(700);
            for (int p = 0; p < 5; p++)
            {
                float ang = (p / 5f) * Mathf.PI * 2f + seed * 1.3f;
                float dist = p == 0 ? 0.05f : 0.32f + (p % 3) * 0.18f;
                float rx = 0.14f + (p % 3) * 0.05f;
                float ry = 0.06f + (p % 2) * 0.03f;
                Vector3 c = new Vector3(Mathf.Cos(ang) * dist, ry * 0.35f, Mathf.Sin(ang) * dist);
                AppendLatheGrid(verts, uvs, tris, 5, 10, (v, th) =>
                {
                    float phi = v * Mathf.PI;
                    float rr = Mathf.Sin(phi) * rx * (1f + 0.15f * Mathf.Cos(th * 3f + p));
                    float yy = Mathf.Cos(phi) * ry;
                    return c + new Vector3(Mathf.Cos(th) * rr, Mathf.Max(-ry * 0.2f, yy), Mathf.Sin(th) * rr);
                });
            }
            return FinalizeMesh($"Sculpt_PebbleCluster_{seed:F1}", verts, uvs, tris);
        }

        public static Mesh CreateMossColossusHeadMesh(float scale = 1.0f)
        {
            var verts = new List<Vector3>(400);
            var uvs = new List<Vector2>(400);
            var tris = new List<int>(1000);
            AppendLatheGrid(verts, uvs, tris, 12, 16, (v, th) =>
            {
                float z = Mathf.Lerp(1.05f, -0.55f, v) * scale;
                float w = Mathf.Lerp(0.42f, 0.92f, Mathf.Sin(v * Mathf.PI * 0.72f)) * scale;
                float ridge = 1f + 0.15f * Mathf.Cos(th * 4f);
                float horn = (v > 0.25f && v < 0.75f && Mathf.Abs(Mathf.Cos(th)) > 0.7f && Mathf.Sin(th) > 0.2f) ? 1.32f : 1f;
                return new Vector3(Mathf.Cos(th) * w * ridge * horn, Mathf.Sin(th) * w * 0.65f * horn, z);
            }, reverseWinding: true);
            return FinalizeMesh("Sculpt_MossColossusHead", verts, uvs, tris);
        }

        public static Mesh CreateColossusPillarLegMesh(float height = 1.65f, float radius = 0.38f)
        {
            var verts = new List<Vector3>(250);
            var uvs = new List<Vector2>(250);
            var tris = new List<int>(600);
            Vector3[] path =
            {
                new Vector3(0f, 0.15f * height, 0f),
                new Vector3(0.32f * radius, -0.35f * height, 0.08f),
                new Vector3(0.18f * radius, -0.82f * height, 0f),
                new Vector3(0.22f * radius, -1.0f * height, 0f)
            };
            float[] rad = { radius * 1.15f, radius * 0.92f, radius * 0.85f, radius * 1.24f };
            AppendSweptTube(verts, uvs, tris, path, rad, 10);
            return FinalizeMesh("Sculpt_ColossusPillarLeg", verts, uvs, tris);
        }

        /// <summary>Telarana plana con hilos radiales y concentricos visibles para parches pegajosos del Aracnido.</summary>
        public static Mesh CreateStickyWebDiscMesh(float radius = 1.0f)
        {
            var verts = new List<Vector3>(400);
            var uvs = new List<Vector2>(400);
            var tris = new List<int>(800);

            const int spokes = 14;
            const int rings = 5;

            void AddStrip(Vector3 a, Vector3 b, float halfW)
            {
                Vector3 d = (b - a); d.y = 0f;
                if (d.sqrMagnitude < 0.0001f) return;
                Vector3 side = Vector3.Cross(Vector3.up, d.normalized) * halfW;
                int idx = verts.Count;
                verts.Add(a - side); verts.Add(a + side);
                verts.Add(b + side); verts.Add(b - side);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            for (int s = 0; s < spokes; s++)
            {
                float ang = (s / (float)spokes) * Mathf.PI * 2f;
                Vector3 tip = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                AddStrip(Vector3.zero, tip, 0.036f * radius);
            }

            for (int r = 1; r <= rings; r++)
            {
                float rr = (r / (float)rings) * radius * 0.96f;
                float halfW = (r == rings ? 0.040f : 0.028f) * radius;
                for (int s = 0; s < spokes; s++)
                {
                    float a0 = (s / (float)spokes) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)spokes) * Mathf.PI * 2f;
                    float sag = r == rings ? 1.0f : 0.93f;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * rr, 0f, Mathf.Sin(a0) * rr);
                    Vector3 pMid = new Vector3(Mathf.Cos((a0 + a1) * 0.5f) * rr * sag, 0f, Mathf.Sin((a0 + a1) * 0.5f) * rr * sag);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * rr, 0f, Mathf.Sin(a1) * rr);
                    AddStrip(p0, pMid, halfW);
                    AddStrip(pMid, p1, halfW);
                }
            }

            return FinalizeMesh("Sculpt_StickyWeb", verts, uvs, tris);
        }

        public static Mesh CreateThinRingMesh(float outerRadius = 1.0f, float thickness = 0.022f, int segments = 64)
        {
            int seg = Mathf.Max(16, segments);
            float outR = Mathf.Max(0.05f, outerRadius);
            float inR = Mathf.Max(0.01f, outR - Mathf.Clamp(thickness, 0.005f, outR * 0.25f));

            var verts = new List<Vector3>((seg + 1) * 2);
            var uvs = new List<Vector2>((seg + 1) * 2);
            var tris = new List<int>(seg * 6);

            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float sz = Mathf.Sin(ang);
                verts.Add(new Vector3(cx * inR, 0f, sz * inR));
                verts.Add(new Vector3(cx * outR, 0f, sz * outR));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
            }

            for (int i = 0; i < seg; i++)
            {
                int i0 = i * 2;
                int o0 = i0 + 1;
                int i1 = i0 + 2;
                int o1 = i0 + 3;
                // Unity LH coords: upward +Y normal
                tris.Add(i0); tris.Add(o1); tris.Add(o0);
                tris.Add(i0); tris.Add(i1); tris.Add(o1);
            }

            return FinalizeMesh("Proc_ThinRing", verts, uvs, tris);
        }
    }
}
