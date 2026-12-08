using System.Collections.Generic;
using UnityEngine;

namespace Primordia.Visuals
{
    /// <summary>
    /// Fabrica de mallas organicas y fracturadas procedurales (cero cubos ni cilindros crudos).
    /// </summary>
    public static class ProceduralMeshFactory
    {
        public static Mesh CreateSessileDropletMesh(float radius = 4.4f, float height = 2.75f, int rings = 30, int segments = 48)
        {
            var mesh = new Mesh { name = "Proc_BioDroplet" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Polo superior
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int r = 1; r <= rings; r++)
            {
                float t = r / (float)rings; // 0 en cima, 1 en borde sobre cristal
                // Perfil de gota sesil realista con tension superficial y ligero menisco en la base
                float theta = t * (Mathf.PI * 0.56f);
                float ringRadius = Mathf.Sin(theta) * radius;
                float yNorm = Mathf.Clamp01((Mathf.Cos(theta) + 0.16f) / 1.16f);
                float y = Mathf.Pow(yNorm, 0.85f) * height;
                if (r == rings) y = 0.02f;

                for (int s = 0; s <= segments; s++)
                {
                    float phi = (s / (float)segments) * Mathf.PI * 2f;
                    // Asimetria organica sutil para evitar esfera artificial perfecta
                    float wobble = 1f + 0.035f * Mathf.Sin(phi * 3f + 0.6f) + 0.02f * Mathf.Cos(phi * 5f - 1.1f);
                    float rx = ringRadius * Mathf.Lerp(1f, wobble, t);
                    verts.Add(new Vector3(Mathf.Cos(phi) * rx, y, Mathf.Sin(phi) * rx));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(phi) * t * 0.5f, 0.5f + Mathf.Sin(phi) * t * 0.5f));
                }
            }

            int ringStride = segments + 1;
            // Tapa superior
            for (int s = 0; s < segments; s++)
            {
                tris.Add(0);
                tris.Add(1 + s + 1);
                tris.Add(1 + s);
            }

            // Anillos laterales
            for (int r = 1; r < rings; r++)
            {
                int rowA = 1 + (r - 1) * ringStride;
                int rowB = 1 + r * ringStride;
                for (int s = 0; s < segments; s++)
                {
                    int a0 = rowA + s;
                    int a1 = rowA + s + 1;
                    int b0 = rowB + s;
                    int b1 = rowB + s + 1;

                    tris.Add(a0); tris.Add(a1); tris.Add(b1);
                    tris.Add(a0); tris.Add(b1); tris.Add(b0);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateBacillusBodyMesh(float radius = 0.22f, float halfLength = 0.36f, int stacks = 18, int slices = 20)
        {
            var mesh = new Mesh { name = "Proc_BacillusBody" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // 0..-Z a 1..+Z
                float u = v * 2f - 1f;        // -1..1
                float angle = u * Mathf.PI * 0.5f;
                float ringR = Mathf.Cos(angle) * radius * (1f + 0.08f * Mathf.Cos(u * Mathf.PI));
                float z = u * halfLength + Mathf.Sin(angle) * radius * 0.72f;

                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * ringR, Mathf.Sin(phi) * ringR, z));
                    uvs.Add(new Vector2(sl / (float)slices, v));
                }
            }

            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                int r0 = st * stride;
                int r1 = (st + 1) * stride;
                for (int sl = 0; sl < slices; sl++)
                {
                    tris.Add(r0 + sl); tris.Add(r0 + sl + 1); tris.Add(r1 + sl + 1);
                    tris.Add(r0 + sl); tris.Add(r1 + sl + 1); tris.Add(r1 + sl);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateTaperedFlagellumMesh(float length = 0.75f, float baseRadius = 0.055f, int segs = 12, int radial = 8)
        {
            var mesh = new Mesh { name = "Proc_Flagellum" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float r = Mathf.Lerp(baseRadius, 0.006f, Mathf.Pow(t, 0.75f));
                float z = -t * length;
                float waveX = Mathf.Sin(t * Mathf.PI * 1.8f) * 0.06f * t;

                for (int j = 0; j <= radial; j++)
                {
                    float phi = (j / (float)radial) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * r + waveX, Mathf.Sin(phi) * r, z));
                    uvs.Add(new Vector2(j / (float)radial, t));
                }
            }

            int stride = radial + 1;
            for (int i = 0; i < segs; i++)
            {
                int r0 = i * stride;
                int r1 = (i + 1) * stride;
                for (int j = 0; j < radial; j++)
                {
                    tris.Add(r0 + j); tris.Add(r1 + j + 1); tris.Add(r0 + j + 1);
                    tris.Add(r0 + j); tris.Add(r1 + j); tris.Add(r1 + j + 1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateBrokenPetriShardMesh(float innerR, float outerR, float baseHeight, float startDeg, float sweepDeg, float seed, int steps = 18)
        {
            var mesh = new Mesh { name = $"Proc_PetriShard_{seed:F1}" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Arcos exteriores e interiores con borde superior fracturado irregular y UVs limpios
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float ang = (startDeg + sweepDeg * t) * Mathf.Deg2Rad;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);

                // Fractura con picos suaves y caida en los extremos
                float endTaper = Mathf.Sin(t * Mathf.PI);
                float jag = 0.55f + 0.45f * Mathf.Sin(t * 9.5f + seed * 3.1f) * Mathf.Cos(t * 4.2f - seed);
                float h = Mathf.Max(0.22f, baseHeight * (0.38f + 0.62f * endTaper * jag));

                verts.Add(new Vector3(ca * innerR, 0f, sa * innerR)); uvs.Add(new Vector2(t, 0f));
                verts.Add(new Vector3(ca * outerR, 0f, sa * outerR)); uvs.Add(new Vector2(t, 0.35f));
                verts.Add(new Vector3(ca * outerR, h, sa * outerR));  uvs.Add(new Vector2(t, 0.70f));
                verts.Add(new Vector3(ca * innerR, h, sa * innerR));  uvs.Add(new Vector2(t, 1.0f));
            }

            for (int i = 0; i < steps; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;
                // Cara exterior (1-2)
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(b + 2);
                tris.Add(a + 1); tris.Add(b + 2); tris.Add(b + 1);
                // Cara superior (2-3)
                tris.Add(a + 2); tris.Add(a + 3); tris.Add(b + 3);
                tris.Add(a + 2); tris.Add(b + 3); tris.Add(b + 2);
                // Cara interior (3-0)
                tris.Add(a + 3); tris.Add(a + 0); tris.Add(b + 0);
                tris.Add(a + 3); tris.Add(b + 0); tris.Add(b + 3);
            }

            // Tapas de fractura en ambos extremos
            tris.Add(0); tris.Add(1); tris.Add(2);
            tris.Add(0); tris.Add(2); tris.Add(3);
            int last = steps * 4;
            tris.Add(last + 0); tris.Add(last + 2); tris.Add(last + 1);
            tris.Add(last + 0); tris.Add(last + 3); tris.Add(last + 2);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateFracturedConcreteSlab(float radius, float height, float seed, int segs = 9)
        {
            var mesh = new Mesh { name = $"Proc_ConcreteSlab_{seed:F1}" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] topRing = new Vector3[segs];
            Vector3[] botRing = new Vector3[segs];
            Vector2[] ringUv = new Vector2[segs];

            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)segs;
                float ang = t * Mathf.PI * 2f + 0.15f * Mathf.Sin(seed + i * 2.3f);
                float jagged = 0.72f + 0.34f * Mathf.Sin(i * 2.1f + seed) * Mathf.Cos(i * 1.4f - seed);
                float r = radius * Mathf.Clamp(jagged, 0.58f, 1.08f);
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                float tiltY = height + (x * 0.015f * Mathf.Sin(seed)) + (z * 0.015f * Mathf.Cos(seed));
                topRing[i] = new Vector3(x, tiltY, z);
                botRing[i] = new Vector3(x * 1.06f, 0f, z * 1.06f);
                ringUv[i] = new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f);
            }

            // Cara superior plana con vertices propios (bordes nitidos al recalcular normales)
            int topCenterIdx = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topRingStart = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                verts.Add(topRing[i]);
                uvs.Add(ringUv[i]);
            }
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                tris.Add(topCenterIdx);
                tris.Add(topRingStart + next);
                tris.Add(topRingStart + i);
            }

            // Caras laterales fracturadas con vertices separados por faceta
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                int sIdx = verts.Count;
                verts.Add(topRing[i]);
                verts.Add(topRing[next]);
                verts.Add(botRing[next]);
                verts.Add(botRing[i]);
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 0f));
                tris.Add(sIdx + 0); tris.Add(sIdx + 1); tris.Add(sIdx + 2);
                tris.Add(sIdx + 0); tris.Add(sIdx + 2); tris.Add(sIdx + 3);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateCorrodedPipeMesh(float length = 4.6f, float radius = 0.34f, float bendRad = 0.35f, int segs = 16, int radial = 12)
        {
            var mesh = new Mesh { name = "Proc_CorrodedPipe" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (t - 0.5f) * length;
                float xOff = Mathf.Sin(t * Mathf.PI) * bendRad;
                float rScale = 1f + 0.06f * Mathf.Sin(t * 21f);
                for (int j = 0; j <= radial; j++)
                {
                    float phi = (j / (float)radial) * Mathf.PI * 2f;
                    float dent = 1f - 0.08f * Mathf.Max(0f, Mathf.Sin(phi * 3f + t * 9f));
                    float rr = radius * rScale * dent;
                    verts.Add(new Vector3(xOff + Mathf.Cos(phi) * rr, Mathf.Sin(phi) * rr, z));
                    uvs.Add(new Vector2(j / (float)radial, t * 2f));
                }
            }

            int stride = radial + 1;
            for (int i = 0; i < segs; i++)
            {
                int r0 = i * stride;
                int r1 = (i + 1) * stride;
                for (int j = 0; j < radial; j++)
                {
                    tris.Add(r0 + j); tris.Add(r0 + j + 1); tris.Add(r1 + j + 1);
                    tris.Add(r0 + j); tris.Add(r1 + j + 1); tris.Add(r1 + j);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateAlgaeClusterMesh(int frondCount = 5)
        {
            var mesh = new Mesh { name = "Proc_AlgaeCluster" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int f = 0; f < frondCount; f++)
            {
                float ang = (f / (float)frondCount) * Mathf.PI * 2f + 0.3f * f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                float frondH = 0.8f + (f % 3) * 0.35f;
                float reach = 0.55f + (f % 2) * 0.25f;

                int baseIdx = verts.Count;
                int steps = 5;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float width = Mathf.Sin(Mathf.Clamp01(t * 0.9f + 0.1f) * Mathf.PI) * 0.22f;
                    Vector3 center = dir * (t * reach) + Vector3.up * (Mathf.Sin(t * Mathf.PI * 0.65f) * frondH);
                    verts.Add(center - perp * width);
                    verts.Add(center + perp * width);
                }

                for (int s = 0; s < steps; s++)
                {
                    int i0 = baseIdx + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris.Add(i0); tris.Add(i2); tris.Add(i3);
                    tris.Add(i0); tris.Add(i3); tris.Add(i1);
                    tris.Add(i0); tris.Add(i3); tris.Add(i2);
                    tris.Add(i0); tris.Add(i1); tris.Add(i3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateDiscMesh(float radius, int segments = 64)
        {
            var mesh = new Mesh { name = $"Proc_Disc_{radius:F0}" };
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tris = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float phi = (i / (float)segments) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(phi) * radius, 0f, Mathf.Sin(phi) * radius));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(phi) * 0.5f, 0.5f + Mathf.Sin(phi) * 0.5f));
            }

            for (int i = 0; i < segments; i++)
            {
                tris.Add(0);
                tris.Add(1 + i + 1);
                tris.Add(1 + i);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateShockwaveRingMesh(float innerRadius = 0.80f, float outerRadius = 1.0f, int segments = 48)
        {
            var mesh = new Mesh { name = "Proc_ShockwaveRing" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float phi = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(phi);
                float s = Mathf.Sin(phi);
                verts.Add(new Vector3(c * innerRadius, 0f, s * innerRadius));
                uvs.Add(new Vector2(i / (float)segments, 0f));
                verts.Add(new Vector3(c * outerRadius, 0f, s * outerRadius));
                uvs.Add(new Vector2(i / (float)segments, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = (i + 1) * 2;
                // Orden horario mirando desde +Y para que la normal apunte hacia arriba (+Y)
                tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                tris.Add(a); tris.Add(b); tris.Add(b + 1);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateThinRingMesh(float innerRadius = 0.962f, float outerRadius = 1.0f, int segments = 64)
        {
            Mesh m = CreateShockwaveRingMesh(innerRadius, outerRadius, segments);
            m.name = "Proc_ThinRing";
            return m;
        }

        public static Mesh CreateResourceCrystalMesh(float radius = 0.34f, float height = 0.56f)
        {
            var mesh = new Mesh { name = "Proc_ResourceCrystal" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            int sides = 6;
            Vector3 top = new Vector3(0f, height * 0.58f, 0f);
            Vector3 bottom = new Vector3(0f, -height * 0.42f, 0f);
            Vector3[] ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float ang = (i / (float)sides) * Mathf.PI * 2f;
                float r = radius * (0.85f + 0.15f * Mathf.Sin(i * 2.1f));
                ring[i] = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                int s0 = verts.Count;
                verts.Add(top); verts.Add(ring[next]); verts.Add(ring[i]);
                tris.Add(s0); tris.Add(s0 + 1); tris.Add(s0 + 2);

                int s1 = verts.Count;
                verts.Add(bottom); verts.Add(ring[i]); verts.Add(ring[next]);
                tris.Add(s1); tris.Add(s1 + 1); tris.Add(s1 + 2);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateBeveledConcreteSlabMesh(float radius, float height, float seed, int segs = 10)
        {
            var mesh = new Mesh { name = $"Proc_BeveledSlab_{seed:F1}" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] innerTop = new Vector3[segs];
            Vector3[] bevelMid = new Vector3[segs];
            Vector3[] botRing = new Vector3[segs];

            float bevelDrop = height * 0.18f;
            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)segs;
                float ang = t * Mathf.PI * 2f + 0.18f * Mathf.Sin(seed + i * 2.1f);
                float jag = 0.72f + 0.32f * Mathf.Sin(i * 2.3f + seed) * Mathf.Cos(i * 1.5f - seed);
                float r = radius * Mathf.Clamp(jag, 0.56f, 1.08f);
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);

                innerTop[i] = new Vector3(c * r * 0.86f, height, s * r * 0.86f);
                bevelMid[i] = new Vector3(c * r * 1.00f, height - bevelDrop, s * r * 1.00f);
                botRing[i] = new Vector3(c * r * 1.08f, 0f, s * r * 1.08f);
            }

            // Tapa superior plana
            int tc = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int ts = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                verts.Add(innerTop[i]);
                uvs.Add(new Vector2(0.5f + innerTop[i].x / (radius * 2f), 0.5f + innerTop[i].z / (radius * 2f)));
            }
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                tris.Add(tc); tris.Add(ts + next); tris.Add(ts + i);
            }

            // Chaflan biselado superior + muro lateral fracturado
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                int bIdx = verts.Count;
                verts.Add(innerTop[i]); verts.Add(innerTop[next]);
                verts.Add(bevelMid[next]); verts.Add(bevelMid[i]);
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0.75f)); uvs.Add(new Vector2(0f, 0.75f));
                tris.Add(bIdx); tris.Add(bIdx + 1); tris.Add(bIdx + 2);
                tris.Add(bIdx); tris.Add(bIdx + 2); tris.Add(bIdx + 3);

                int sIdx = verts.Count;
                verts.Add(bevelMid[i]); verts.Add(bevelMid[next]);
                verts.Add(botRing[next]); verts.Add(botRing[i]);
                uvs.Add(new Vector2(0f, 0.75f)); uvs.Add(new Vector2(1f, 0.75f));
                uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 0f));
                tris.Add(sIdx); tris.Add(sIdx + 1); tris.Add(sIdx + 2);
                tris.Add(sIdx); tris.Add(sIdx + 2); tris.Add(sIdx + 3);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateMossPatchMesh(float radius, float seed, int segs = 14)
        {
            var mesh = new Mesh { name = $"Proc_MossPatch_{seed:F1}" };
            var verts = new List<Vector3> { new Vector3(0f, 0.14f, 0f) };
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float r = radius * (0.72f + 0.28f * Mathf.Sin(ang * 3f + seed));
                float y = 0.02f + 0.05f * Mathf.Cos(ang * 4f - seed);
                verts.Add(new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r));
            }
            for (int i = 0; i < segs; i++)
            {
                tris.Add(0); tris.Add(1 + i + 1); tris.Add(1 + i);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateFlangedCorrodedPipeMesh(float length = 7.2f, float radius = 0.45f, float bendRad = 0.48f, int segs = 20, int radial = 14)
        {
            var mesh = new Mesh { name = "Proc_FlangedPipe" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (t - 0.5f) * length;
                float xOff = Mathf.Sin(t * Mathf.PI) * bendRad;

                // 3 bridas / collarines metalicos salientes a lo largo del tubo
                bool isFlange = (Mathf.Abs(t - 0.18f) < 0.035f) || (Mathf.Abs(t - 0.50f) < 0.035f) || (Mathf.Abs(t - 0.82f) < 0.035f);
                float rBase = isFlange ? radius * 1.32f : radius * (1f + 0.05f * Mathf.Sin(t * 19f));

                for (int j = 0; j <= radial; j++)
                {
                    float phi = (j / (float)radial) * Mathf.PI * 2f;
                    float dent = isFlange ? 1f : (1f - 0.07f * Mathf.Max(0f, Mathf.Sin(phi * 3f + t * 8f)));
                    float rr = rBase * dent;
                    verts.Add(new Vector3(xOff + Mathf.Cos(phi) * rr, Mathf.Sin(phi) * rr, z));
                    uvs.Add(new Vector2(j / (float)radial, t * 2.5f));
                }
            }

            int stride = radial + 1;
            for (int i = 0; i < segs; i++)
            {
                int r0 = i * stride;
                int r1 = (i + 1) * stride;
                for (int j = 0; j < radial; j++)
                {
                    tris.Add(r0 + j); tris.Add(r0 + j + 1); tris.Add(r1 + j + 1);
                    tris.Add(r0 + j); tris.Add(r1 + j + 1); tris.Add(r1 + j);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateOrganicFiberMesh(float length = 7.5f, float width = 0.24f, float seed = 1f, int segs = 12)
        {
            var mesh = new Mesh { name = $"Proc_OrganicFiber_{seed:F1}" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (t - 0.5f) * length;
                float x = Mathf.Sin(t * Mathf.PI * 2f + seed) * 0.9f;
                float w = Mathf.Sin(t * Mathf.PI) * width;
                verts.Add(new Vector3(x - w, 0f, z));
                verts.Add(new Vector3(x + w, 0f, z));
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2;
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
                tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 1);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateCystSphereMesh(float radius = 1.4f, int stacks = 16, int slices = 22)
        {
            var mesh = new Mesh { name = "Proc_NutrientCyst" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float theta = v * Mathf.PI;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float u = sl / (float)slices;
                    float phi = u * Mathf.PI * 2f;
                    float bump = 1f + 0.16f * Mathf.Sin(theta * 5f + phi * 3f) + 0.08f * Mathf.Cos(phi * 6f);
                    float r = radius * bump;
                    float x = Mathf.Sin(theta) * Mathf.Cos(phi) * r;
                    float y = Mathf.Cos(theta) * r * 0.78f;
                    float z = Mathf.Sin(theta) * Mathf.Sin(phi) * r;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                int r0 = st * stride;
                int r1 = (st + 1) * stride;
                for (int sl = 0; sl < slices; sl++)
                {
                    tris.Add(r0 + sl); tris.Add(r0 + sl + 1); tris.Add(r1 + sl + 1);
                    tris.Add(r0 + sl); tris.Add(r1 + sl + 1); tris.Add(r1 + sl);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Orilla perimetral continua en 360° de hormigon agrietado y humedo alrededor del charco,
        /// rompiendo la silueta de plato circular con entrantes y salientes organicos.
        /// </summary>
        public static Mesh CreateIrregularShorelineRingMesh(float innerBaseRadius = 35.8f, float outerRadius = 60.0f, float curbHeight = 1.45f, int segments = 96)
        {
            var mesh = new Mesh { name = "Proc_IrregularShoreline" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float ang = t * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);

                float coves = Mathf.Sin(ang * 3f + 0.4f) * 2.4f
                            + Mathf.Cos(ang * 5f - 1.1f) * 1.5f
                            + Mathf.Sin(ang * 8f + 2.3f) * 0.8f;
                float rIn = Mathf.Max(33.2f, innerBaseRadius + coves);
                float rSub = rIn - 2.6f;
                float rCurb = rIn + 2.3f;
                float curbUndul = Mathf.Sin(ang * 6f + 1.2f) * 0.25f + Mathf.Cos(ang * 11f) * 0.14f;
                float outerUndul = Mathf.Sin(ang * 4f - 0.5f) * 0.35f;

                Vector3 p0 = new Vector3(ca * rSub, -0.65f, sa * rSub);
                Vector3 p1 = new Vector3(ca * rIn, 0.16f, sa * rIn);
                Vector3 p2 = new Vector3(ca * rCurb, curbHeight + curbUndul, sa * rCurb);
                Vector3 p3 = new Vector3(ca * outerRadius, curbHeight + 0.55f + outerUndul, sa * outerRadius);

                verts.Add(p0); uvs.Add(new Vector2(p0.x * 0.08f, p0.z * 0.08f));
                verts.Add(p1); uvs.Add(new Vector2(p1.x * 0.08f, p1.z * 0.08f));
                verts.Add(p2); uvs.Add(new Vector2(p2.x * 0.08f, p2.z * 0.08f));
                verts.Add(p3); uvs.Add(new Vector2(p3.x * 0.08f, p3.z * 0.08f));
            }

            // Orden horario mirando desde +Y para normales hacia arriba/interior del charco
            for (int i = 0; i < segments; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;
                for (int ring = 0; ring < 3; ring++)
                {
                    int rA = a + ring;
                    int rB = b + ring;
                    tris.Add(rA); tris.Add(rB + 1); tris.Add(rA + 1);
                    tris.Add(rA); tris.Add(rB);     tris.Add(rB + 1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Losa arquitectonica alargada (aprox 3:1) con extremos fracturados, chaflan superior
        /// y varillas metalicas expuestas en un extremo para escombros reconocibles de laboratorio.
        /// </summary>
        public static Mesh CreateElongatedBrokenSlabMesh(float length, float width, float height, float seed)
        {
            var mesh = new Mesh { name = $"Proc_ElongatedSlab_{seed:F1}" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hx = length * 0.5f;
            float hz = width * 0.5f;
            const int segs = 12;
            Vector3[] innerTop = new Vector3[segs];
            Vector3[] bevelMid = new Vector3[segs];
            Vector3[] botRing = new Vector3[segs];

            float bevelDrop = height * 0.20f;
            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)segs;
                float ang = t * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);
                float jag = 0.84f + 0.18f * Mathf.Sin(i * 3.1f + seed) * Mathf.Cos(i * 1.9f - seed);

                float x = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.55f) * hx * jag;
                float z = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.70f) * hz * (0.86f + 0.16f * Mathf.Sin(i * 2.4f - seed));
                float tiltY = height + (x / Mathf.Max(0.5f, hx)) * 0.14f * Mathf.Sin(seed);

                innerTop[i] = new Vector3(x * 0.88f, tiltY, z * 0.88f);
                bevelMid[i] = new Vector3(x * 1.00f, tiltY - bevelDrop, z * 1.00f);
                botRing[i] = new Vector3(x * 1.06f, 0f, z * 1.06f);
            }

            int tc = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int ts = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                verts.Add(innerTop[i]);
                uvs.Add(new Vector2(0.5f + innerTop[i].x / Mathf.Max(1f, length), 0.5f + innerTop[i].z / Mathf.Max(1f, width)));
            }
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                tris.Add(tc); tris.Add(ts + next); tris.Add(ts + i);
            }

            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                int bIdx = verts.Count;
                verts.Add(innerTop[i]); verts.Add(innerTop[next]);
                verts.Add(bevelMid[next]); verts.Add(bevelMid[i]);
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0.75f)); uvs.Add(new Vector2(0f, 0.75f));
                tris.Add(bIdx); tris.Add(bIdx + 1); tris.Add(bIdx + 2);
                tris.Add(bIdx); tris.Add(bIdx + 2); tris.Add(bIdx + 3);

                int sIdx = verts.Count;
                verts.Add(bevelMid[i]); verts.Add(bevelMid[next]);
                verts.Add(botRing[next]); verts.Add(botRing[i]);
                uvs.Add(new Vector2(0f, 0.75f)); uvs.Add(new Vector2(1f, 0.75f));
                uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 0f));
                tris.Add(sIdx); tris.Add(sIdx + 1); tris.Add(sIdx + 2);
                tris.Add(sIdx); tris.Add(sIdx + 2); tris.Add(sIdx + 3);
            }

            // 3 varillas corrugadas expuestas saliendo por el extremo fracturado (+X)
            for (int r = 0; r < 3; r++)
            {
                float zOff = (r - 1) * width * 0.24f;
                float yOff = height * (0.48f + (r % 2) * 0.14f);
                float rLen = 0.75f + (r % 2) * 0.35f;
                float rr = 0.055f;
                Vector3 barStart = new Vector3(hx * 0.72f, yOff, zOff);
                Vector3 barEnd = new Vector3(hx * 0.72f + rLen, yOff - 0.10f * r, zOff + 0.08f * (r - 1));

                const int rad = 6;
                int v0 = verts.Count;
                for (int ring = 0; ring < 2; ring++)
                {
                    Vector3 c = ring == 0 ? barStart : barEnd;
                    for (int k = 0; k <= rad; k++)
                    {
                        float phi = (k / (float)rad) * Mathf.PI * 2f;
                        verts.Add(c + new Vector3(0f, Mathf.Cos(phi) * rr, Mathf.Sin(phi) * rr));
                        uvs.Add(new Vector2(k / (float)rad, ring));
                    }
                }
                int stride = rad + 1;
                for (int k = 0; k < rad; k++)
                {
                    tris.Add(v0 + k); tris.Add(v0 + stride + k + 1); tris.Add(v0 + k + 1);
                    tris.Add(v0 + k); tris.Add(v0 + stride + k);     tris.Add(v0 + stride + k + 1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // === FORMAS TAXONOMICAS ERA I & ERA II + JOYAS BIOLOGICAS + FLORA BENTONICA ===

        public static Mesh CreateDiatomStarFrustuleMesh(float radius = 1.05f, float thickness = 0.28f)
        {
            var mesh = new Mesh { name = "Proc_DiatomFrustule" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int points = 16; // 8 puntas largas + 8 valles
            float hh = thickness * 0.5f;

            verts.Add(new Vector3(0f, hh * 1.45f, 0f)); uvs.Add(new Vector2(0.5f, 0.5f)); // 0 top apex
            verts.Add(new Vector3(0f, -hh * 1.45f, 0f)); uvs.Add(new Vector2(0.5f, 0.5f)); // 1 bot apex

            for (int i = 0; i <= points; i++)
            {
                float ang = (i / (float)points) * Mathf.PI * 2f;
                bool isTip = (i % 2) == 0;
                float r = isTip ? radius : radius * 0.52f;
                float yRim = isTip ? 0.04f : hh * 0.55f;
                verts.Add(new Vector3(Mathf.Cos(ang) * r, yRim, Mathf.Sin(ang) * r));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f));
                verts.Add(new Vector3(Mathf.Cos(ang) * r, -yRim, Mathf.Sin(ang) * r));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f));
            }

            for (int i = 0; i < points; i++)
            {
                int aTop = 2 + i * 2;
                int aBot = aTop + 1;
                int bTop = aTop + 2;
                int bBot = aTop + 3;

                // Faceta superior
                tris.Add(0); tris.Add(bTop); tris.Add(aTop);
                // Faceta inferior
                tris.Add(1); tris.Add(aBot); tris.Add(bBot);
                // Borde biselado
                tris.Add(aTop); tris.Add(bTop); tris.Add(bBot);
                tris.Add(aTop); tris.Add(bBot); tris.Add(aBot);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateJellyfishBellMesh(float radius = 0.92f, float height = 0.78f)
        {
            var mesh = new Mesh { name = "Proc_JellyfishBell" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int rings = 12;
            const int segs = 32;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 1f));

            for (int r = 1; r <= rings; r++)
            {
                float t = r / (float)rings;
                float theta = t * (Mathf.PI * 0.54f);
                float ringR = Mathf.Sin(theta) * radius;
                float yBase = Mathf.Cos(theta) * height;
                for (int s = 0; s <= segs; s++)
                {
                    float phi = (s / (float)segs) * Mathf.PI * 2f;
                    float lobe = 1f + 0.09f * Mathf.Sin(phi * 8f) * t;
                    float yWave = Mathf.Cos(phi * 8f) * 0.06f * (t * t);
                    verts.Add(new Vector3(Mathf.Cos(phi) * ringR * lobe, yBase - yWave, Mathf.Sin(phi) * ringR * lobe));
                    uvs.Add(new Vector2(s / (float)segs, 1f - t));
                }
            }

            int stride = segs + 1;
            for (int s = 0; s < segs; s++)
            {
                tris.Add(0); tris.Add(1 + s + 1); tris.Add(1 + s);
                tris.Add(0); tris.Add(1 + s); tris.Add(1 + s + 1);
            }
            for (int r = 1; r < rings; r++)
            {
                int rowA = 1 + (r - 1) * stride;
                int rowB = 1 + r * stride;
                for (int s = 0; s < segs; s++)
                {
                    int a0 = rowA + s; int a1 = a0 + 1;
                    int b0 = rowB + s; int b1 = b0 + 1;
                    tris.Add(a0); tris.Add(a1); tris.Add(b1);
                    tris.Add(a0); tris.Add(b1); tris.Add(b0);
                    tris.Add(a0); tris.Add(b1); tris.Add(a1);
                    tris.Add(a0); tris.Add(b0); tris.Add(b1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateNudibranchBodyMesh(float length = 1.65f, float width = 0.58f)
        {
            var mesh = new Mesh { name = "Proc_NudibranchBody" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int stacks = 18;
            const int slices = 16;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float u = v * 2f - 1f;
                float envelope = Mathf.Pow(Mathf.Max(0.05f, Mathf.Cos(u * Mathf.PI * 0.48f)), 0.72f);
                float rx = width * 0.5f * envelope;
                float ry = width * 0.30f * envelope;
                float z = u * (length * 0.5f);
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * rx, Mathf.Sin(phi) * ry, z));
                    uvs.Add(new Vector2(sl / (float)slices, v));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateNudibranchCerataMesh(float length = 0.62f, float radius = 0.085f)
        {
            var mesh = new Mesh { name = "Proc_NudibranchCerata" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int segs = 10;
            const int rad = 8;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float r = Mathf.Lerp(radius * 0.55f, 0.008f, Mathf.Pow(t, 1.3f)) + Mathf.Sin(t * Mathf.PI) * radius * 0.65f;
                float y = t * length;
                float xSweep = Mathf.Sin(t * Mathf.PI * 0.85f) * 0.14f;
                for (int j = 0; j <= rad; j++)
                {
                    float phi = (j / (float)rad) * Mathf.PI * 2f;
                    verts.Add(new Vector3(xSweep + Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r));
                    uvs.Add(new Vector2(j / (float)rad, t));
                }
            }
            AddLatheTriangles(tris, segs, rad);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateAnomalocarisBodyMesh(float length = 1.95f, float width = 0.54f)
        {
            var mesh = new Mesh { name = "Proc_AnomalocarisBody" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int stacks = 22;
            const int slices = 16;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float u = v * 2f - 1f;
                // Cabeza ancha hacia +Z, segmentos ritmicos y abanico caudal en -Z
                float segmentRidge = 1f + 0.09f * Mathf.Sin(v * Mathf.PI * 12f);
                float profile = Mathf.Clamp01(1f - u * u * 0.85f) * segmentRidge;
                if (u > 0.35f) profile *= 1.15f; // Cabeza depredadora ancha
                float rx = width * 0.5f * Mathf.Max(0.12f, profile);
                float ry = width * 0.24f * Mathf.Max(0.10f, profile);
                float z = u * (length * 0.5f);

                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * rx, Mathf.Sin(phi) * ry, z));
                    uvs.Add(new Vector2(sl / (float)slices, v));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateAnomalocarisFinMesh(float span = 0.62f, float chord = 0.30f)
        {
            var mesh = new Mesh { name = "Proc_AnomalocarisFin" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            const int segs = 6;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float x = t * span;
                float w = Mathf.Sin(Mathf.Clamp01(t * 0.85f + 0.15f) * Mathf.PI) * chord * 0.55f;
                float arch = Mathf.Sin(t * Mathf.PI) * 0.04f;
                verts.Add(new Vector3(x, arch, -w));
                verts.Add(new Vector3(x, arch, w));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 3);
                tris.Add(a); tris.Add(a + 3); tris.Add(a + 1);
                tris.Add(a); tris.Add(a + 3); tris.Add(a + 2);
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 3);
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateAnomalocarisAppendageMesh(float length = 0.72f, float radius = 0.065f)
        {
            var mesh = new Mesh { name = "Proc_AnomalocarisAppendage" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int segs = 12;
            const int rad = 7;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float r = Mathf.Lerp(radius, 0.012f, t);
                float angle = t * 1.15f;
                float z = Mathf.Sin(angle) * length * 0.78f;
                float x = -t * t * length * 0.34f;
                float y = -t * 0.12f;
                for (int j = 0; j <= rad; j++)
                {
                    float phi = (j / (float)rad) * Mathf.PI * 2f;
                    verts.Add(new Vector3(x + Mathf.Cos(phi) * r, y + Mathf.Sin(phi) * r, z));
                    uvs.Add(new Vector2(j / (float)rad, t));
                }
            }
            AddLatheTriangles(tris, segs, rad);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateTardigradeAllyMesh(float length = 0.68f, float radius = 0.24f)
        {
            var mesh = new Mesh { name = "Proc_TardigradeAlly" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int stacks = 16;
            const int slices = 14;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float u = v * 2f - 1f;
                float seg = 1f + 0.14f * Mathf.Cos(v * Mathf.PI * 8f);
                float rx = radius * Mathf.Sqrt(Mathf.Max(0.05f, 1f - u * u)) * seg;
                float z = u * (length * 0.5f);
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * rx, Mathf.Sin(phi) * rx * 0.85f, z));
                    uvs.Add(new Vector2(sl / (float)slices, v));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateMantaRayAllyMesh(float span = 1.05f, float length = 0.85f)
        {
            var mesh = new Mesh { name = "Proc_MantaRayAlly" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            Vector3 nose = new Vector3(0f, 0.05f, length * 0.55f);
            Vector3 tail = new Vector3(0f, -0.02f, -length * 0.72f);
            Vector3 centerTop = new Vector3(0f, 0.13f, 0.04f);
            Vector3 centerBot = new Vector3(0f, -0.09f, 0.04f);
            Vector3 wingL = new Vector3(-span * 0.55f, 0.04f, -0.05f);
            Vector3 wingR = new Vector3(span * 0.55f, 0.04f, -0.05f);

            verts.Add(nose);      // 0
            verts.Add(tail);      // 1
            verts.Add(centerTop); // 2
            verts.Add(centerBot); // 3
            verts.Add(wingL);     // 4
            verts.Add(wingR);     // 5

            tris.Add(0); tris.Add(5); tris.Add(2);
            tris.Add(2); tris.Add(5); tris.Add(1);
            tris.Add(0); tris.Add(2); tris.Add(4);
            tris.Add(2); tris.Add(1); tris.Add(4);

            tris.Add(0); tris.Add(3); tris.Add(5);
            tris.Add(3); tris.Add(1); tris.Add(5);
            tris.Add(0); tris.Add(4); tris.Add(3);
            tris.Add(3); tris.Add(4); tris.Add(1);

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateRnaHelixRibbonMesh(float height = 0.66f, float radius = 0.18f)
        {
            var mesh = new Mesh { name = "Proc_RnaHelix" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            const int segs = 16;
            const float hw = 0.055f;
            for (int s = 0; s < 2; s++)
            {
                float phase = s * Mathf.PI;
                int baseIdx = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float y = (t - 0.5f) * height;
                    float ang = t * Mathf.PI * 3.0f + phase;
                    float r = radius * Mathf.Sin(Mathf.Clamp01(t * 0.85f + 0.15f) * Mathf.PI);
                    Vector3 p = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                    Vector3 perp = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * hw;
                    verts.Add(p - perp);
                    verts.Add(p + perp);
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = baseIdx + i * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 3);
                    tris.Add(a); tris.Add(a + 3); tris.Add(a + 1);
                    tris.Add(a); tris.Add(a + 3); tris.Add(a + 2);
                    tris.Add(a); tris.Add(a + 1); tris.Add(a + 3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateBenthicFilamentMesh(float height = 1.15f, float width = 0.14f, float seed = 1f)
        {
            var mesh = new Mesh { name = "Proc_BenthicFilament" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            const int strands = 3;
            const int segs = 6;
            for (int s = 0; s < strands; s++)
            {
                float ang = (s / (float)strands) * Mathf.PI * 2f + seed;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                float hScale = height * (0.75f + 0.25f * (s % 2));
                int baseIdx = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float w = width * (1f - t * 0.78f);
                    Vector3 center = dir * (t * 0.34f) + Vector3.up * (t * hScale);
                    verts.Add(center - perp * w);
                    verts.Add(center + perp * w);
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = baseIdx + i * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 3);
                    tris.Add(a); tris.Add(a + 3); tris.Add(a + 1);
                    tris.Add(a); tris.Add(a + 3); tris.Add(a + 2);
                    tris.Add(a); tris.Add(a + 1); tris.Add(a + 3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateSeaAnemoneMesh(float radius = 0.45f, float height = 0.68f)
        {
            var mesh = new Mesh { name = "Proc_SeaAnemone" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            const int arms = 7;
            const int segs = 5;
            for (int aIdx = 0; aIdx < arms; aIdx++)
            {
                float ang = (aIdx / (float)arms) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                int baseIdx = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float rOut = Mathf.Pow(t, 1.15f) * radius;
                    float y = Mathf.Sin(t * Mathf.PI * 0.65f) * height;
                    float w = (1f - t * 0.72f) * 0.085f;
                    Vector3 c = dir * rOut + Vector3.up * y;
                    verts.Add(c - perp * w);
                    verts.Add(c + perp * w);
                }
                for (int i = 0; i < segs; i++)
                {
                    int k = baseIdx + i * 2;
                    tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
                    tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                    tris.Add(k); tris.Add(k + 3); tris.Add(k + 2);
                    tris.Add(k); tris.Add(k + 1); tris.Add(k + 3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Depredador Era I: Bacteriofago icosaedrico con vaina helicoidal y 6 fibras caudales articuladas.
        /// </summary>
        public static Mesh CreateBacteriophageMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_Bacteriophage" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            void AddLimbSegment(Vector3 a, Vector3 b, float r0, float r1, int sides)
            {
                Vector3 axis = b - a;
                float len = axis.magnitude;
                if (len < 0.0001f) return;
                axis /= len;
                Vector3 up = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
                Vector3 t1 = Vector3.Cross(axis, up).normalized;
                Vector3 t2 = Vector3.Cross(axis, t1).normalized;

                int baseIdx = verts.Count;
                for (int s = 0; s <= sides; s++)
                {
                    float phi = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 radial = t1 * Mathf.Cos(phi) + t2 * Mathf.Sin(phi);
                    verts.Add(a + radial * r0);
                    verts.Add(b + radial * r1);
                }
                for (int s = 0; s < sides; s++)
                {
                    int k = baseIdx + s * 2;
                    tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
                    tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                }
            }

            // 1. Cabeza capside poliedrica elevada (eje Z adelante ligeramente inclinado)
            int stacks = 6;
            int slices = 6;
            int capStart = verts.Count;
            Vector3 headCenter = new Vector3(0f, 0.42f * scale, 0.14f * scale);
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float theta = v * Mathf.PI;
                float y = Mathf.Cos(theta) * 0.36f * scale;
                float r = Mathf.Sin(theta) * 0.28f * scale;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    float facet = 1f + 0.08f * Mathf.Cos(phi * 6f);
                    verts.Add(headCenter + new Vector3(Mathf.Cos(phi) * r * facet, y, Mathf.Sin(phi) * r * facet));
                }
            }
            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                int r0 = capStart + st * stride;
                int r1 = capStart + (st + 1) * stride;
                for (int sl = 0; sl < slices; sl++)
                {
                    tris.Add(r0 + sl); tris.Add(r0 + sl + 1); tris.Add(r1 + sl + 1);
                    tris.Add(r0 + sl); tris.Add(r1 + sl + 1); tris.Add(r1 + sl);
                }
            }

            // 2. Collar + vaina cilindrica
            AddLimbSegment(new Vector3(0f, 0.12f * scale, 0.06f * scale), new Vector3(0f, -0.22f * scale, -0.08f * scale), 0.10f * scale, 0.12f * scale, 8);
            AddLimbSegment(new Vector3(0f, -0.20f * scale, -0.07f * scale), new Vector3(0f, -0.32f * scale, -0.10f * scale), 0.16f * scale, 0.08f * scale, 6);

            // 3. 6 patas/fibras caudales en abanico agresivo hacia adelante y lados
            for (int l = 0; l < 6; l++)
            {
                float ang = (l / 6f) * Mathf.PI * 2f + 0.52f;
                Vector3 root = new Vector3(0f, -0.24f * scale, -0.08f * scale);
                Vector3 knee = root + new Vector3(Mathf.Cos(ang) * 0.34f * scale, 0.16f * scale, Mathf.Sin(ang) * 0.34f * scale + 0.10f * scale);
                Vector3 tip = root + new Vector3(Mathf.Cos(ang) * 0.52f * scale, -0.22f * scale, Mathf.Sin(ang) * 0.52f * scale + 0.18f * scale);
                AddLimbSegment(root, knee, 0.042f * scale, 0.032f * scale, 5);
                AddLimbSegment(knee, tip, 0.032f * scale, 0.015f * scale, 5);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Depredador Era II: Quetognato (gusano flecha) con mandibulas cefalicas en garfio y aletas estabilizadoras.
        /// </summary>
        public static Mesh CreateChaetognathMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_Chaetognath" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            // Cuerpo torpedo elongado a lo largo de Z
            const int stacks = 18;
            const int slices = 12;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // 0 = cola (-Z), 1 = cabeza (+Z)
                float z = (v - 0.5f) * 1.95f * scale;
                float profile = Mathf.Sin(Mathf.Pow(v, 0.85f) * Mathf.PI);
                if (v > 0.78f)
                {
                    float headBulge = Mathf.Sin(((v - 0.78f) / 0.22f) * Mathf.PI) * 0.35f;
                    profile = Mathf.Max(profile, headBulge + 0.16f * (1f - v) * 4f);
                }
                float rx = (0.04f + 0.22f * profile) * scale;
                float ry = (0.03f + 0.15f * profile) * scale;

                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * rx, Mathf.Sin(phi) * ry, z));
                }
            }
            AddLatheTriangles(tris, stacks, slices);

            // Aletas laterales par + aleta caudal en flecha
            void AddFinBlade(float zStart, float zEnd, float xInner, float xOuter, float yOffset)
            {
                int b = verts.Count;
                float zMid = (zStart + zEnd) * 0.5f;
                verts.Add(new Vector3(xInner, yOffset, zStart));
                verts.Add(new Vector3(xOuter, yOffset, zMid - 0.08f * scale));
                verts.Add(new Vector3(xInner, yOffset, zEnd));
                verts.Add(new Vector3(-xInner, yOffset, zStart));
                verts.Add(new Vector3(-xOuter, yOffset, zMid - 0.08f * scale));
                verts.Add(new Vector3(-xInner, yOffset, zEnd));

                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 3); tris.Add(b + 5); tris.Add(b + 4);
                tris.Add(b + 3); tris.Add(b + 4); tris.Add(b + 5);
            }

            AddFinBlade(-0.88f * scale, -0.35f * scale, 0.06f * scale, 0.42f * scale, 0f);
            AddFinBlade(-0.18f * scale, 0.32f * scale, 0.12f * scale, 0.36f * scale, 0f);

            // Pinzas cefalicas / colmillos anteriores
            for (int side = -1; side <= 1; side += 2)
            {
                int b = verts.Count;
                verts.Add(new Vector3(side * 0.11f * scale, 0.02f * scale, 0.82f * scale));
                verts.Add(new Vector3(side * 0.24f * scale, 0.05f * scale, 1.05f * scale));
                verts.Add(new Vector3(side * 0.06f * scale, -0.02f * scale, 1.14f * scale));
                verts.Add(new Vector3(side * 0.14f * scale, -0.03f * scale, 0.85f * scale));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Anillo vertical (plano XY) perpendicular al eje Z para ondas de cavitacion del Impulso.</summary>
        public static Mesh CreateCavitationRingMesh(float innerR = 0.68f, float outerR = 1.0f, int segments = 40)
        {
            var mesh = new Mesh { name = "Proc_CavitationRing" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float phi = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(phi);
                float s = Mathf.Sin(phi);
                verts.Add(new Vector3(c * innerR, s * innerR, 0f));
                uvs.Add(new Vector2(0.5f + c * 0.35f, 0.5f + s * 0.35f));
                verts.Add(new Vector3(c * outerR, s * outerR, 0f));
                uvs.Add(new Vector2(0.5f + c * 0.50f, 0.5f + s * 0.50f));
            }
            for (int i = 0; i < segments; i++)
            {
                int k = i * 2;
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
                tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                tris.Add(k); tris.Add(k + 3); tris.Add(k + 2);
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 3);
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreatePhageCapsidMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_PhageCapsid" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 6;
            const int slices = 6;
            for (int st = 0; st <= stacks; st++)
            {
                float theta = (st / (float)stacks) * Mathf.PI;
                float y = Mathf.Cos(theta) * 0.38f * scale;
                float r = Mathf.Sin(theta) * 0.29f * scale;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    float facet = 1f + 0.08f * Mathf.Cos(phi * 6f);
                    verts.Add(new Vector3(Mathf.Cos(phi) * r * facet, y, Mathf.Sin(phi) * r * facet));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreatePhageSheathMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_PhageSheath" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 8;
            const int slices = 8;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // 0 = base, 1 = collar superior
                float y = (v - 0.5f) * 0.44f * scale;
                float ring = 0.095f + 0.025f * Mathf.Sin(v * Mathf.PI * 6f);
                if (v < 0.16f) ring = 0.16f;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * ring * scale, y, Mathf.Sin(phi) * ring * scale));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreatePhageLegMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_PhageLeg" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 p0 = Vector3.zero;
            Vector3 p1 = new Vector3(0f, 0.16f * scale, 0.28f * scale);
            Vector3 p2 = new Vector3(0f, -0.22f * scale, 0.46f * scale);

            void Seg(Vector3 a, Vector3 b, float r0, float r1)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 side = Vector3.right;
                Vector3 up = Vector3.Cross(axis, side).normalized;
                int baseIdx = verts.Count;
                const int sides = 5;
                for (int s = 0; s <= sides; s++)
                {
                    float phi = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 radial = side * Mathf.Cos(phi) + up * Mathf.Sin(phi);
                    verts.Add(a + radial * r0);
                    verts.Add(b + radial * r1);
                }
                for (int s = 0; s < sides; s++)
                {
                    int k = baseIdx + s * 2;
                    tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
                    tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                }
            }

            Seg(p0, p1, 0.042f * scale, 0.032f * scale);
            Seg(p1, p2, 0.032f * scale, 0.014f * scale);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateAmoebaCoreMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_AmoebaCore" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 12;
            const int slices = 16;
            for (int st = 0; st <= stacks; st++)
            {
                float theta = (st / (float)stacks) * Mathf.PI;
                float sy = Mathf.Cos(theta);
                float sr = Mathf.Sin(theta);
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    float lobe = 1f + 0.18f * Mathf.Sin(phi * 3f + theta * 2f) + 0.10f * Mathf.Cos(phi * 5f);
                    verts.Add(new Vector3(Mathf.Cos(phi) * sr * 0.44f * lobe * scale, sy * 0.24f * scale, Mathf.Sin(phi) * sr * 0.44f * lobe * scale));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateAmoebaPseudopodMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_AmoebaPseudopod" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 9;
            const int slices = 10;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // pivota en origen hacia +Z
                float z = v * 0.65f * scale;
                float radius = (0.14f * Mathf.Sin(Mathf.Clamp01(v * 0.9f + 0.1f) * Mathf.PI) + 0.04f) * (1f - v * 0.35f) * scale;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * radius, Mathf.Sin(phi) * radius * 0.68f, z));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateChaetognathSegmentMesh(float radius = 0.20f, float length = 0.46f, bool hasFins = false)
        {
            var mesh = new Mesh { name = hasFins ? "Proc_ChaetognathFinSeg" : "Proc_ChaetognathSeg" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 8;
            const int slices = 10;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float z = (v - 0.5f) * length;
                float prof = Mathf.Sin(v * Mathf.PI) * 0.55f + 0.45f;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * radius * prof, Mathf.Sin(phi) * radius * prof * 0.72f, z));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            if (hasFins)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int b = verts.Count;
                    verts.Add(new Vector3(side * radius * 0.5f, 0f, -length * 0.45f));
                    verts.Add(new Vector3(side * radius * 2.15f, 0f, -length * 0.05f));
                    verts.Add(new Vector3(side * radius * 0.5f, 0f, length * 0.42f));
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                }
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateChaetognathJawMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_ChaetognathJaw" };
            var verts = new List<Vector3>
            {
                new Vector3(0f, 0.02f * scale, 0f),
                new Vector3(0.14f * scale, 0.04f * scale, 0.24f * scale),
                new Vector3(-0.04f * scale, 0f, 0.34f * scale),
                new Vector3(0.06f * scale, -0.03f * scale, 0.04f * scale)
            };
            var tris = new List<int> { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateHydraBodyMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_HydraBody" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 12;
            const int slices = 12;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // 0 = base peduncular, 1 = boca anterior (+Z)
                float z = (v - 0.45f) * 1.15f * scale;
                float r = Mathf.Lerp(0.14f, 0.24f, Mathf.Sin(v * Mathf.PI * 0.85f)) * scale;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    float rib = 1f + 0.08f * Mathf.Cos(phi * 6f);
                    verts.Add(new Vector3(Mathf.Cos(phi) * r * rib, Mathf.Sin(phi) * r * rib * 0.88f, z));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateLeviathanMedusaBellMesh(float radius = 1.0f, float height = 0.85f)
        {
            var mesh = new Mesh { name = "Proc_LeviathanMedusaBell" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 14;
            const int slices = 28;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float ang = v * Mathf.PI * 0.62f;
                float r = Mathf.Sin(ang) * radius;
                float y = Mathf.Cos(ang) * height;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    float rib = 1f + 0.08f * Mathf.Cos(phi * 8f) * Mathf.Sin(v * Mathf.PI);
                    float margin = 1f + 0.05f * Mathf.Sin(phi * 16f) * Mathf.Pow(v, 2f);
                    verts.Add(new Vector3(Mathf.Cos(phi) * r * rib * margin, y, Mathf.Sin(phi) * r * rib * margin));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateEurypteridHeadMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_EurypteridHead" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 10;
            const int slices = 16;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks; // 0 = nuca, 1 = proa semilunar
                float z = (v - 0.3f) * 0.95f * scale;
                float w = Mathf.Sqrt(Mathf.Clamp01(1f - v * 0.85f)) * 0.72f * scale;
                float h = Mathf.Sin(Mathf.Clamp01(v * 0.85f + 0.1f) * Mathf.PI) * 0.24f * scale;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(phi) * w, Mathf.Sin(phi) * h, z));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateEurypteridSegmentMesh(float width = 0.56f, float length = 0.42f)
        {
            var mesh = new Mesh { name = "Proc_EurypteridSegment" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int stacks = 6;
            const int slices = 12;
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float z = (v - 0.5f) * length;
                float taper = Mathf.Lerp(1.06f, 0.92f, v);
                for (int sl = 0; sl <= slices; sl++)
                {
                    float phi = (sl / (float)slices) * Mathf.PI * 2f;
                    float keel = 1f + 0.12f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phi)), 2f);
                    verts.Add(new Vector3(Mathf.Cos(phi) * width * taper, Mathf.Sin(phi) * width * 0.36f * keel, z));
                }
            }
            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateEurypteridPaddleMesh(float scale = 1.0f)
        {
            var mesh = new Mesh { name = "Proc_EurypteridPaddle" };
            var verts = new List<Vector3>
            {
                new Vector3(0f, 0.02f * scale, 0.06f * scale),
                new Vector3(0.45f * scale, 0.03f * scale, -0.05f * scale),
                new Vector3(0.95f * scale, 0f, -0.22f * scale),
                new Vector3(0.75f * scale, -0.02f * scale, -0.44f * scale),
                new Vector3(0.25f * scale, -0.02f * scale, -0.18f * scale),
                new Vector3(0f, -0.02f * scale, -0.08f * scale)
            };
            var tris = new List<int>
            {
                0, 1, 4, 0, 4, 5, 1, 2, 3, 1, 3, 4,
                0, 4, 1, 0, 5, 4, 1, 3, 2, 1, 4, 3
            };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateDashProwArcMesh(float radius = 1.05f, float arcDeg = 128f, float length = 1.25f)
        {
            var mesh = new Mesh { name = "Proc_DashProwArc" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int across = 20;
            const int along = 6;
            float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;

            for (int r = 0; r <= along; r++)
            {
                float v = r / (float)along; // 0 = flanco trasero, 1 = proa delantera
                float sweepAngle = Mathf.Lerp(halfRad, 0f, Mathf.Pow(v, 0.85f));
                for (int c = 0; c <= across; c++)
                {
                    float u = c / (float)across;
                    float theta = Mathf.Lerp(-sweepAngle, sweepAngle, u);
                    float arch = Mathf.Cos(theta / Mathf.Max(0.25f, halfRad) * Mathf.PI * 0.5f);
                    float x = Mathf.Sin(theta) * radius * (1.0f - v * 0.42f);
                    float z = Mathf.Cos(theta) * length * 0.48f + v * length * 0.58f;
                    float y = arch * Mathf.Lerp(0.10f, 0.24f, v) - (1f - arch) * 0.08f;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = across + 1;
            for (int r = 0; r < along; r++)
            {
                int r0 = r * stride;
                int r1 = (r + 1) * stride;
                for (int c = 0; c < across; c++)
                {
                    tris.Add(r0 + c); tris.Add(r1 + c); tris.Add(r1 + c + 1);
                    tris.Add(r0 + c); tris.Add(r1 + c + 1); tris.Add(r0 + c + 1);
                    tris.Add(r0 + c); tris.Add(r1 + c + 1); tris.Add(r1 + c);
                    tris.Add(r0 + c); tris.Add(r0 + c + 1); tris.Add(r1 + c + 1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Octaedro / bipiramide facetada de 8 caras planas para el Nucleo Mutagenico.</summary>
        public static Mesh CreateMutagenicOctahedronMesh(float radius = 0.78f, float heightMult = 1.38f)
        {
            var mesh = new Mesh { name = "Primordia_MutagenicOctahedron" };
            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(24);

            Vector3 top = new Vector3(0f, radius * heightMult, 0f);
            Vector3 bot = new Vector3(0f, -radius * heightMult, 0f);
            Vector3[] eq =
            {
                new Vector3(radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, -radius)
            };

            void AddFlatTri(Vector3 a, Vector3 b, Vector3 c, float vRow)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0.5f, vRow));
                uvs.Add(new Vector2(0f, 0.5f));
                uvs.Add(new Vector2(1f, 0.5f));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            for (int k = 0; k < 4; k++)
            {
                int next = (k + 1) % 4;
                AddFlatTri(top, eq[next], eq[k], 1f);
                AddFlatTri(bot, eq[k], eq[next], 0f);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Anillo toroidal energético para rodear el Nucleo Mutagenico.</summary>
        public static Mesh CreateEnergyTorusRingMesh(float majorRadius = 1.05f, float minorRadius = 0.055f, int majorSegs = 40, int minorSegs = 10)
        {
            var mesh = new Mesh { name = "Primordia_EnergyTorusRing" };
            var verts = new List<Vector3>((majorSegs + 1) * (minorSegs + 1));
            var uvs = new List<Vector2>((majorSegs + 1) * (minorSegs + 1));
            var tris = new List<int>(majorSegs * minorSegs * 6);

            for (int i = 0; i <= majorSegs; i++)
            {
                float u = i / (float)majorSegs;
                float phi = u * Mathf.PI * 2f;
                Vector3 radDir = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
                Vector3 ringCenter = radDir * majorRadius;

                for (int j = 0; j <= minorSegs; j++)
                {
                    float v = j / (float)minorSegs;
                    float theta = v * Mathf.PI * 2f;
                    Vector3 n = radDir * Mathf.Cos(theta) + Vector3.up * Mathf.Sin(theta);
                    verts.Add(ringCenter + n * minorRadius);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = minorSegs + 1;
            for (int i = 0; i < majorSegs; i++)
            {
                for (int j = 0; j < minorSegs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Doble helice vertical con peldanos transversales para la Enzima Catalitica.</summary>
        public static Mesh CreateVerticalDoubleHelixMesh(float height = 1.85f, float radius = 0.36f, float tubeRadius = 0.056f, float turns = 2.0f, int steps = 36, int rungs = 7)
        {
            var mesh = new Mesh { name = "Primordia_VerticalDoubleHelix" };
            var verts = new List<Vector3>(1200);
            var uvs = new List<Vector2>(1200);
            var tris = new List<int>(3600);

            void AppendTube(Vector3[] path, float rad, int sides)
            {
                int baseV = verts.Count;
                for (int i = 0; i < path.Length; i++)
                {
                    float u = i / (float)Mathf.Max(1, path.Length - 1);
                    Vector3 fwd = i == path.Length - 1
                        ? (path[i] - path[i - 1]).normalized
                        : (path[i + 1] - path[i]).normalized;
                    if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.up;
                    Vector3 refUp = Mathf.Abs(Vector3.Dot(fwd, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                    Vector3 tangent = Vector3.Cross(fwd, refUp).normalized;
                    Vector3 binorm = Vector3.Cross(fwd, tangent).normalized;

                    float taper = Mathf.Lerp(0.72f, 1.0f, Mathf.Sin(u * Mathf.PI) * 0.65f + 0.35f);
                    for (int s = 0; s <= sides; s++)
                    {
                        float v = s / (float)sides;
                        float ang = v * Mathf.PI * 2f;
                        Vector3 p = path[i] + (tangent * Mathf.Cos(ang) + binorm * Mathf.Sin(ang)) * (rad * taper);
                        verts.Add(p);
                        uvs.Add(new Vector2(u, v));
                    }
                }

                int stride = sides + 1;
                for (int i = 0; i < path.Length - 1; i++)
                {
                    for (int s = 0; s < sides; s++)
                    {
                        int a = baseV + i * stride + s;
                        int b = baseV + (i + 1) * stride + s;
                        int c = baseV + (i + 1) * stride + (s + 1);
                        int d = baseV + i * stride + (s + 1);
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                }
            }

            Vector3[] strandA = new Vector3[steps + 1];
            Vector3[] strandB = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float y = (u - 0.5f) * height;
                float ang = u * turns * Mathf.PI * 2f;
                float env = 0.72f + 0.28f * Mathf.Sin(u * Mathf.PI);
                float r = radius * env;
                strandA[i] = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                strandB[i] = new Vector3(Mathf.Cos(ang + Mathf.PI) * r, y, Mathf.Sin(ang + Mathf.PI) * r);
            }

            AppendTube(strandA, tubeRadius, 6);
            AppendTube(strandB, tubeRadius, 6);

            for (int r = 0; r < rungs; r++)
            {
                float u = (r + 0.5f) / rungs;
                float y = (u - 0.5f) * height;
                float ang = u * turns * Mathf.PI * 2f;
                float radEnv = radius * (0.72f + 0.28f * Mathf.Sin(u * Mathf.PI));
                Vector3 p0 = new Vector3(Mathf.Cos(ang) * radEnv, y, Mathf.Sin(ang) * radEnv);
                Vector3 p1 = new Vector3(Mathf.Cos(ang + Mathf.PI) * radEnv, y, Mathf.Sin(ang + Mathf.PI) * radEnv);
                Vector3 mid = (p0 + p1) * 0.5f;
                AppendTube(new[] { p0, mid, p1 }, tubeRadius * 0.68f, 5);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Cumulo organico multi-lobulado de 6 lobulos celulares fusionados para el Quiste / Nodulo Algal.</summary>
        public static Mesh CreateMultiLobedCystMesh(float radius = 1.05f)
        {
            var mesh = new Mesh { name = "Primordia_MultiLobedCyst" };
            var verts = new List<Vector3>(1500);
            var uvs = new List<Vector2>(1500);
            var tris = new List<int>(4500);

            Vector4[] lobes =
            {
                new Vector4(0.00f, 0.04f, 0.00f, 0.64f),
                new Vector4(0.46f, 0.06f, 0.22f, 0.46f),
                new Vector4(-0.44f, 0.14f, 0.24f, 0.44f),
                new Vector4(0.14f, -0.10f, -0.48f, 0.48f),
                new Vector4(-0.30f, -0.06f, -0.36f, 0.42f),
                new Vector4(0.06f, 0.42f, -0.04f, 0.38f)
            };

            const int rings = 10;
            const int segs = 14;
            for (int l = 0; l < lobes.Length; l++)
            {
                Vector3 center = new Vector3(lobes[l].x, lobes[l].y, lobes[l].z) * radius;
                float lr = lobes[l].w * radius;
                int baseV = verts.Count;

                for (int r = 0; r <= rings; r++)
                {
                    float v = r / (float)rings;
                    float phi = v * Mathf.PI;
                    float y = Mathf.Cos(phi);
                    float ringR = Mathf.Sin(phi);

                    for (int s = 0; s <= segs; s++)
                    {
                        float u = s / (float)segs;
                        float theta = u * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(ringR * Mathf.Cos(theta), y, ringR * Mathf.Sin(theta));
                        float disp = 1f + 0.11f * Mathf.Sin(theta * 3f + l * 1.4f) * Mathf.Sin(phi * 2f);
                        verts.Add(center + dir * (lr * disp));
                        uvs.Add(new Vector2(u, v));
                    }
                }

                int stride = segs + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int a = baseV + r * stride + s;
                        int b = baseV + (r + 1) * stride + s;
                        int c = baseV + (r + 1) * stride + (s + 1);
                        int d = baseV + r * stride + (s + 1);
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Espora fusiforme con cabeza hidrodinamica en +Z y cola afilada en -Z para Corriente de Esporas.</summary>
        public static Mesh CreateCometSporeMesh(float length = 1.05f, float headRadius = 0.18f)
        {
            var mesh = new Mesh { name = "Primordia_CometSpore" };
            var verts = new List<Vector3>(180);
            var uvs = new List<Vector2>(180);
            var tris = new List<int>(540);

            const int stacks = 12;
            const int slices = 10;
            for (int st = 0; st <= stacks; st++)
            {
                float u = st / (float)stacks; // 0 = cola (-Z), 1 = punta (+Z)
                float z = Mathf.Lerp(-length * 0.62f, length * 0.38f, u);
                float env = u < 0.72f
                    ? Mathf.Pow(u / 0.72f, 1.35f) * headRadius
                    : Mathf.Sin(((u - 0.72f) / 0.28f) * Mathf.PI * 0.5f + Mathf.PI * 0.5f) * headRadius;
                if (u == 0f || u == 1f) env = 0f;

                for (int sl = 0; sl <= slices; sl++)
                {
                    float v = sl / (float)slices;
                    float ang = v * Mathf.PI * 2f;
                    float finFlare = (u > 0.18f && u < 0.65f) ? (1f + 0.26f * Mathf.Cos(ang * 2f)) : 1f;
                    float x = Mathf.Cos(ang) * env * finFlare;
                    float y = Mathf.Sin(ang) * env * 0.78f;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(v, u));
                }
            }

            AddLatheTriangles(tris, stacks, slices);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Fragmento irregular angular y fibroso asimetrico para Caida de Detrito y escombros de duelo.</summary>
        public static Mesh CreateJaggedDetritusChunkMesh(float radius = 0.85f)
        {
            var mesh = new Mesh { name = "Primordia_JaggedDetritusChunk" };
            const int stacks = 7;
            const int slices = 10;
            Vector3[,] grid = new Vector3[stacks + 1, slices + 1];

            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float phi = v * Mathf.PI;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float u = (sl % slices) / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi) * 0.80f, Mathf.Sin(phi) * Mathf.Sin(theta));
                    float ridge = 1f
                        + 0.28f * Mathf.Sin(theta * 3f + phi * 2.1f)
                        + 0.18f * Mathf.Cos(theta * 5f - phi * 3.4f)
                        + 0.14f * Mathf.Sin(phi * 4f + 0.9f);
                    Vector3 p = new Vector3(dir.x * 1.18f, dir.y * 0.86f, dir.z * 0.94f) * (radius * Mathf.Clamp(ridge, 0.48f, 1.48f));
                    grid[st, sl] = p;
                }
            }

            var verts = new List<Vector3>(stacks * slices * 6);
            var uvs = new List<Vector2>(stacks * slices * 6);
            var tris = new List<int>(stacks * slices * 6);

            void AddFlatTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int idx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0.5f, 1f)); uvs.Add(new Vector2(1f, 0f));
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }

            for (int st = 0; st < stacks; st++)
            {
                for (int sl = 0; sl < slices; sl++)
                {
                    Vector3 a = grid[st, sl];
                    Vector3 b = grid[st + 1, sl];
                    Vector3 c = grid[st + 1, sl + 1];
                    Vector3 d = grid[st, sl + 1];
                    if (st > 0) AddFlatTri(a, b, c);
                    if (st < stacks - 1) AddFlatTri(a, c, d);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddLatheTriangles(List<int> tris, int stacks, int slices)
        {
            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                int r0 = st * stride;
                int r1 = (st + 1) * stride;
                for (int sl = 0; sl < slices; sl++)
                {
                    tris.Add(r0 + sl); tris.Add(r0 + sl + 1); tris.Add(r1 + sl + 1);
                    tris.Add(r0 + sl); tris.Add(r1 + sl + 1); tris.Add(r1 + sl);
                }
            }
        }
    }
}
