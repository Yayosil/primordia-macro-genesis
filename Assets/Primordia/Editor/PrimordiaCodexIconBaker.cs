using System.Collections.Generic;
using System.IO;
using Primordia.Core;
using Primordia.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Primordia.Editor
{
    public struct CodexBakeAssets
    {
        public Mesh sphereMesh;
        public Mesh bacillusMesh;
        public Mesh flagellumMesh;
        public Mesh crystalMesh;
        public Mesh rnaHelixMesh;
        public Mesh cystMesh;
        public Mesh tardigradeMesh;
        public Mesh jellyBellMesh;
        public Mesh mantaMesh;
        public Mesh phageCapsidMesh;
        public Mesh phageSheathMesh;
        public Mesh phageLegMesh;
        public Mesh amoebaCoreMesh;
        public Mesh amoebaPodMesh;
        public Mesh chaetSegMesh;
        public Mesh chaetFinSegMesh;
        public Mesh chaetJawMesh;
        public Mesh hydraBodyMesh;
        public Mesh levBellMesh;
        public Mesh anomFinMesh;
        public Mesh euryHeadMesh;
        public Mesh eurySegMesh;
        public Mesh euryPadMesh;
        public Mesh mutagenicOctaMesh;
        public Mesh energyRingMesh;
        public Mesh verticalHelixMesh;
        public Mesh multiLobedCystMesh;
        public Mesh cometSporeMesh;
        public Mesh detritusChunkMesh;

        // Era III (PBR Solido)
        public Mesh sporeClusterMesh;
        public Mesh hyphaMesh;
        public Mesh truffleMesh;
        public Mesh springtailMesh;
        public Mesh sporeBeetleMesh;
        public Mesh scolopendraSegMesh;
        public Mesh arachnidBodyMesh;
        public Mesh articulatedLegMesh;
        public Mesh colossusBodyMesh;
        public Mesh colossusHeadMesh;
        public Mesh colossusLegMesh;
        public Mesh colossusMantleMesh;
        public Mesh colossusTruffleMesh;
        public Mesh multiFrondFernMesh;

        public Material matOrganism;
        public Material matCuticle;
        public Material matDiatomCrystal;
        public Material matAbyssalManta;
        public Material matPredatorCrimson;
        public Material matPredatorAmoeba;
        public Material matLeviathanColossus;
        public Material matSolidPBR;
        public Material matSolidColossus;
    }

    public static class PrimordiaCodexIconBaker
    {
        public const string OutputDir = "Assets/Primordia/Generated/CodexIcons";
        private const int StudioLayer = 31;
        private const int IconSize = 160;

        [MenuItem("Primordia/Fase 0/Hornear Retratos Era3 PBR")]
        public static void BakeEra3PbrCodexIconsOnly()
        {
            Era3AssetRegistry reg = Era3AssetRegistry.Load();
            if (reg == null || !reg.HasAllAssets())
            {
                Debug.LogWarning("[PrimordiaCodexIconBaker] Era3AssetRegistry incompleto o ausente; ejecuta primero Fase 0.");
                return;
            }

            EnsureFolder(OutputDir);
            string[] targetIds = { "s3_amphipod", "s3_isopod", "s3_salamander", "s3_sovereign", "p3_scolopendra", "p3_arachnid", "l3_moss_colossus" };
            CodexBakeAssets bakeAssets = CollectSceneCodexBakeAssets();

            var studioRoot = new GameObject("__CodexBakeStudioEra3");
            studioRoot.transform.position = new Vector3(0f, -400f, 0f);

            var camGo = new GameObject("StudioCam");
            camGo.transform.SetParent(studioRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.cullingMask = 1 << StudioLayer;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false;
            urpCam.antialiasing = AntialiasingMode.None;

            var keyGo = new GameObject("StudioKeyLight");
            keyGo.transform.SetParent(studioRoot.transform, false);
            keyGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.95f, 0.98f, 1.0f, 1f);
            keyLight.intensity = 1.65f;
            keyLight.cullingMask = 1 << StudioLayer;

            var rimGo = new GameObject("StudioRimLight");
            rimGo.transform.SetParent(studioRoot.transform, false);
            rimGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.32f, 0.85f, 1.0f, 1f);
            rimLight.intensity = 0.82f;
            rimLight.cullingMask = 1 << StudioLayer;

            var fillGo = new GameObject("StudioFillLight");
            fillGo.transform.SetParent(studioRoot.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(18f, 38f, 0f);
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(1.0f, 0.86f, 0.68f, 1f);
            fillLight.intensity = 0.78f;
            fillLight.cullingMask = 1 << StudioLayer;

            var rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear
            };
            rt.Create();
            cam.targetTexture = rt;

            RenderTexture prevActive = RenderTexture.active;
            var bakedIds = new List<string>(targetIds.Length);
            try
            {
                for (int i = 0; i < targetIds.Length; i++)
                {
                    string id = targetIds[i];
                    GameObject subject = BuildSubject(id, null, bakeAssets);
                    if (subject == null) continue;

                    subject.transform.SetParent(studioRoot.transform, false);
                    subject.transform.localPosition = Vector3.zero;
                    SetLayerRecursive(subject, StudioLayer);

                    if (!FrameSubject(cam, studioRoot.transform.position, subject))
                    {
                        Object.DestroyImmediate(subject);
                        continue;
                    }

                    RenderTexture.active = rt;
                    cam.Render();

                    var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0f, 0f, IconSize, IconSize), 0, 0);
                    NormalizePortraitAlpha(tex);
                    tex.Apply(false, false);

                    string assetPath = $"{OutputDir}/{id}.png";
                    File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    Object.DestroyImmediate(subject);
                    bakedIds.Add(id);
                }
            }
            finally
            {
                if (bakeAssets.matSolidPBR != null)
                    Object.DestroyImmediate(bakeAssets.matSolidPBR);
                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(studioRoot);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            for (int i = 0; i < bakedIds.Count; i++)
            {
                string assetPath = $"{OutputDir}/{bakedIds[i]}.png";
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }

            Debug.Log($"[PRIMORDIA] Retratos PBR Era III horneados en {OutputDir}: {bakedIds.Count}/{targetIds.Length}");
        }

        public static Dictionary<string, Sprite> BakeAllCodexIcons(PlayerOrganismController playerCtrl, CodexBakeAssets assets)
        {
            EnsureFolder(OutputDir);

            var studioRoot = new GameObject("__CodexBakeStudio");
            studioRoot.transform.position = new Vector3(0f, -400f, 0f);

            var camGo = new GameObject("StudioCam");
            camGo.transform.SetParent(studioRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.cullingMask = 1 << StudioLayer;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false;
            urpCam.antialiasing = AntialiasingMode.None;

            var keyGo = new GameObject("StudioKeyLight");
            keyGo.transform.SetParent(studioRoot.transform, false);
            keyGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.95f, 0.98f, 1.0f, 1f);
            keyLight.intensity = 1.60f;
            keyLight.cullingMask = 1 << StudioLayer;

            var rimGo = new GameObject("StudioRimLight");
            rimGo.transform.SetParent(studioRoot.transform, false);
            rimGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.32f, 0.85f, 1.0f, 1f);
            rimLight.intensity = 0.78f;
            rimLight.cullingMask = 1 << StudioLayer;

            var rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear
            };
            rt.Create();
            cam.targetTexture = rt;

            Transform visualRoot = playerCtrl != null ? playerCtrl.transform.Find("VisualRoot") : null;
            var bakedIds = new List<string>();
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                IReadOnlyList<CodexEntry> entries = BiologicalCodex.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    CodexEntry entry = entries[i];
                    if (entry.IsAlwaysUnlocked) continue;

                    GameObject subject = BuildSubject(entry.Id, visualRoot, assets);
                    if (subject == null) continue;

                    subject.transform.SetParent(studioRoot.transform, false);
                    subject.transform.localPosition = Vector3.zero;
                    SetLayerRecursive(subject, StudioLayer);

                    if (!FrameSubject(cam, studioRoot.transform.position, subject))
                    {
                        Object.DestroyImmediate(subject);
                        continue;
                    }

                    RenderTexture.active = rt;
                    cam.Render();

                    var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0f, 0f, IconSize, IconSize), 0, 0);
                    NormalizePortraitAlpha(tex);
                    tex.Apply(false, false);

                    string assetPath = $"{OutputDir}/{entry.Id}.png";
                    File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    Object.DestroyImmediate(subject);
                    bakedIds.Add(entry.Id);
                }
            }
            finally
            {
                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(studioRoot);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var result = new Dictionary<string, Sprite>();
            for (int i = 0; i < bakedIds.Count; i++)
            {
                string id = bakedIds[i];
                string assetPath = $"{OutputDir}/{id}.png";
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp != null)
                    result[id] = sp;
            }

            Debug.Log($"[PRIMORDIA] Portraits 3D horneados en {OutputDir}: {result.Count}/{bakedIds.Count} sprites.");
            return result;
        }

        private static GameObject BuildSubject(string id, Transform visualRoot, CodexBakeAssets a)
        {
            switch (id)
            {
                // 1. Evoluciones (clones fieles del avatar)
                case "s1_coacervate":
                    return ClonePlayerForm(visualRoot, "Era1_0_Coacervate", new Vector3(26f, 24f, 0f));
                case "s1_archaea":
                    return ClonePlayerForm(visualRoot, "Era1_1_Archaea", new Vector3(34f, -42f, 0f));
                case "s1_eukaryote":
                {
                    var go = ClonePlayerForm(visualRoot, "Era1_2_Eukaryote", new Vector3(30f, 22f, 0f));
                    ArrangeOrbitChildren(go, "Mitochondrion_", 5, 0.44f, 0.08f);
                    return go;
                }
                case "s1_diatom":
                    return ClonePlayerForm(visualRoot, "Era1_3_Diatom", new Vector3(38f, 18f, 0f));
                case "s2_volvox":
                {
                    var go = ClonePlayerForm(visualRoot, "Era2_0_Volvox", new Vector3(28f, 20f, 0f));
                    ArrangeOrbitChildren(go, "DaughterColony_", 8, 0.34f, 0.16f);
                    return go;
                }
                case "s2_cnidarian":
                    return ClonePlayerForm(visualRoot, "Era2_1_Medusa", new Vector3(28f, -34f, 0f));
                case "s2_nudibranch":
                    return ClonePlayerForm(visualRoot, "Era2_2_Nudibranch", new Vector3(36f, -38f, 0f));
                case "s2_anomalocaris":
                    return ClonePlayerForm(visualRoot, "Era2_3_Anomalocaris", new Vector3(36f, -36f, 0f));
                case "s3_amphipod":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charJumpingAmphipod, new Vector3(18f, -38f, 0f));
                    return pbr != null ? pbr : ClonePlayerForm(visualRoot, "Era3_0_Amphipod", new Vector3(34f, -36f, 0f));
                }
                case "s3_isopod":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charArmoredIsopod, new Vector3(18f, -38f, 0f));
                    return pbr != null ? pbr : ClonePlayerForm(visualRoot, "Era3_1_Isopod", new Vector3(34f, -34f, 0f));
                }
                case "s3_salamander":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charFungalSalamander, new Vector3(18f, -42f, 0f));
                    return pbr != null ? pbr : ClonePlayerForm(visualRoot, "Era3_2_Salamander", new Vector3(32f, -38f, 0f));
                }
                case "s3_sovereign":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charSovereign, new Vector3(16f, -36f, 0f));
                    return pbr != null ? pbr : ClonePlayerForm(visualRoot, "Era3_3_Sovereign", new Vector3(32f, -34f, 0f));
                }

                // 2. Comida y Nutrientes
                case "f_atp":
                {
                    var root = new GameObject(id);
                    AddPiece(root.transform, "Core", a.sphereMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 0.62f, PrimordiaPalette.S1BioCyan, 1.15f);
                    AddPiece(root.transform, "InnerSpark", a.sphereMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 0.30f, PrimordiaPalette.CoacervatePearl, 1.35f);
                    return root;
                }
                case "f_rna":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(32f, -24f, 18f);
                    AddPiece(root.transform, "Helix", a.rnaHelixMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, PrimordiaPalette.S1BioEmerald, 1.10f);
                    return root;
                }
                case "f_plasmid":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(26f, 22f, -12f);
                    AddPiece(root.transform, "Crystal", a.crystalMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, PrimordiaPalette.AnomalocarisGold, 1.15f);
                    AddPiece(root.transform, "MoteA", a.sphereMesh, a.matOrganism, new Vector3(0.46f, 0.14f, 0f), Quaternion.identity, Vector3.one * 0.16f, PrimordiaPalette.AnomalocarisPurple, 1.25f);
                    AddPiece(root.transform, "MoteB", a.sphereMesh, a.matOrganism, new Vector3(-0.46f, -0.14f, 0.10f), Quaternion.identity, Vector3.one * 0.16f, PrimordiaPalette.MedusaMagenta, 1.25f);
                    return root;
                }
                case "f_cyst":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(24f, -20f, 0f);
                    Mesh lobMesh = a.multiLobedCystMesh != null ? a.multiLobedCystMesh : a.cystMesh;
                    AddPiece(root.transform, "CystCluster", lobMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 0.72f, PrimordiaPalette.Hex("#F59E0B"), 1.05f);
                    AddPiece(root.transform, "PoreA", a.bacillusMesh, a.matOrganism, new Vector3(0.40f, 0.24f, 0.16f), Quaternion.Euler(20f, 55f, 10f), new Vector3(0.18f, 0.18f, 0.30f), PrimordiaPalette.S1BioCyan, 1.15f);
                    AddPiece(root.transform, "PoreB", a.bacillusMesh, a.matOrganism, new Vector3(-0.38f, 0.18f, -0.22f), Quaternion.Euler(-15f, -40f, 20f), new Vector3(0.18f, 0.18f, 0.28f), PrimordiaPalette.AnomalocarisGold, 1.15f);
                    return root;
                }
                case "f_spore_current":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(22f, -26f, 16f);
                    Mesh dartMesh = a.cometSporeMesh != null ? a.cometSporeMesh : a.bacillusMesh;
                    Vector3[] pts =
                    {
                        new Vector3(-0.55f, -0.22f, -0.15f),
                        new Vector3(-0.22f, 0.08f, 0.12f),
                        new Vector3(0.08f, -0.10f, -0.05f),
                        new Vector3(0.36f, 0.18f, 0.10f),
                        new Vector3(0.62f, 0.02f, -0.14f)
                    };
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Color col = (i % 2 == 0) ? PrimordiaPalette.S5Atmosphere : PrimordiaPalette.S1BioEmerald;
                        AddPiece(root.transform, $"Spore_{i}", dartMesh, a.matOrganism, pts[i], Quaternion.Euler(0f, 52f, 14f), Vector3.one * 0.56f, col, 1.12f);
                    }
                    return root;
                }
                case "f_mutagenic_nucleus":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(24f, 28f, 10f);
                    Mesh coreMesh = a.mutagenicOctaMesh != null ? a.mutagenicOctaMesh : a.crystalMesh;
                    AddPiece(root.transform, "OctaCore", coreMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 0.85f, PrimordiaPalette.AnomalocarisGold, 1.35f);
                    if (a.energyRingMesh != null)
                    {
                        AddPiece(root.transform, "RingA", a.energyRingMesh, a.matOrganism, Vector3.zero, Quaternion.Euler(34f, 0f, 18f), Vector3.one * 0.88f, PrimordiaPalette.Hex("#FF4AD8"), 1.25f);
                        AddPiece(root.transform, "RingB", a.energyRingMesh, a.matOrganism, Vector3.zero, Quaternion.Euler(-38f, 48f, -24f), Vector3.one * 0.88f, PrimordiaPalette.Hex("#FF4AD8"), 1.25f);
                    }
                    return root;
                }
                case "f_detritus_fall":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(24f, -28f, 14f);
                    Mesh chunkMesh = a.detritusChunkMesh != null ? a.detritusChunkMesh : a.cystMesh;
                    AddPiece(root.transform, "DetritusChunk", chunkMesh, a.matOrganism, Vector3.zero, Quaternion.Euler(12f, 22f, -8f), Vector3.one * 0.78f, PrimordiaPalette.Hex("#B45309"), 1.05f);
                    AddPiece(root.transform, "FiberA", a.bacillusMesh, a.matOrganism, new Vector3(0.42f, -0.06f, 0.16f), Quaternion.Euler(24f, 45f, 16f), Vector3.one * 0.90f, PrimordiaPalette.Hex("#D97706"), 1.05f);
                    AddPiece(root.transform, "FiberB", a.bacillusMesh, a.matOrganism, new Vector3(-0.40f, -0.10f, -0.18f), Quaternion.Euler(-20f, 125f, 28f), Vector3.one * 0.85f, PrimordiaPalette.Hex("#8B4513"), 1.0f);
                    AddPiece(root.transform, "BioMote", a.crystalMesh, a.matOrganism, new Vector3(-0.14f, 0.26f, 0.24f), Quaternion.Euler(14f, 32f, -18f), Vector3.one * 0.45f, PrimordiaPalette.Hex("#34D399"), 1.15f);
                    return root;
                }
                case "f_catalytic_enzyme":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(22f, 24f, -12f);
                    Mesh helixMesh = a.verticalHelixMesh != null ? a.verticalHelixMesh : a.rnaHelixMesh;
                    AddPiece(root.transform, "CatalyticDoubleHelix", helixMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 0.92f, PrimordiaPalette.Hex("#34F5B2"), 1.32f);
                    return root;
                }
                case "f3_spore":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(28f, -24f, 12f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh m = a.sporeClusterMesh != null ? a.sporeClusterMesh : a.sphereMesh;
                    AddPiece(root.transform, "SporeCluster", m, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, PrimordiaPalette.Hex("#FBBF24"), 0.45f, 0.65f);
                    return root;
                }
                case "f3_hypha":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(26f, 22f, -10f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh m = a.hyphaMesh != null ? a.hyphaMesh : a.rnaHelixMesh;
                    AddPiece(root.transform, "Hypha", m, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.10f, PrimordiaPalette.Hex("#2DD4BF"), 0.50f, 0.72f);
                    return root;
                }
                case "f3_truffle":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(24f, -20f, 8f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh m = a.truffleMesh != null ? a.truffleMesh : a.crystalMesh;
                    AddPiece(root.transform, "Truffle", m, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.18f, PrimordiaPalette.Hex("#34D399"), 0.55f, 0.85f);
                    return root;
                }

                // 3. Simbiontes
                case "a_flagellate":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(30f, -44f, 0f);
                    AddPiece(root.transform, "Body", a.bacillusMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 1.20f, PrimordiaPalette.S1BioCyan, 0.95f);
                    AddPiece(root.transform, "Tail", a.flagellumMesh, a.matOrganism, new Vector3(0f, 0f, -0.34f), Quaternion.identity, Vector3.one * 0.95f, PrimordiaPalette.ArchaeaLime, 1.0f);
                    return root;
                }
                case "a_tardigrade":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(34f, -38f, 0f);
                    AddPiece(root.transform, "Tardigrade", a.tardigradeMesh, a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 1.20f, PrimordiaPalette.ArchaeaLime, 0.95f);
                    return root;
                }
                case "a_micro_medusa":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(28f, -24f, 0f);
                    AddPiece(root.transform, "Bell", a.jellyBellMesh, a.matOrganism, new Vector3(0f, 0.14f, 0f), Quaternion.Euler(18f, 0f, 0f), Vector3.one * 1.0f, PrimordiaPalette.NudibranchBlue, 0.95f);
                    for (int t = 0; t < 4; t++)
                    {
                        float ang = (t / 4f) * Mathf.PI * 2f + 0.4f;
                        AddPiece(root.transform, $"Tent_{t}", a.flagellumMesh, a.matOrganism,
                            new Vector3(Mathf.Cos(ang) * 0.24f, -0.06f, Mathf.Sin(ang) * 0.24f),
                            Quaternion.Euler(82f, t * 90f, 0f), Vector3.one * 0.65f, PrimordiaPalette.S1BioCyan, 0.95f);
                    }
                    return root;
                }
                case "a_manta":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(36f, -32f, 0f);
                    AddPiece(root.transform, "Manta", a.mantaMesh, a.matAbyssalManta != null ? a.matAbyssalManta : a.matOrganism, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, null, 0f);
                    return root;
                }
                case "a_plankton":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(26f, -32f, 0f);
                    Vector3[] pts =
                    {
                        new Vector3(-0.42f, 0.14f, -0.10f),
                        new Vector3(-0.10f, -0.12f, 0.18f),
                        new Vector3(0.22f, 0.10f, -0.14f),
                        new Vector3(0.44f, -0.06f, 0.12f),
                        new Vector3(0.02f, 0.24f, 0.02f)
                    };
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Color col = (i % 2 == 0) ? PrimordiaPalette.S1BioEmerald : PrimordiaPalette.S1BioCyan;
                        AddPiece(root.transform, $"Plankton_{i}", a.bacillusMesh, a.matOrganism, pts[i], Quaternion.Euler(0f, 38f, 12f), Vector3.one * 0.44f, col, 1.05f);
                    }
                    return root;
                }
                case "a3_springtail":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(28f, -38f, 0f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh m = a.springtailMesh != null ? a.springtailMesh : a.tardigradeMesh;
                    AddPiece(root.transform, "Springtail", m, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.25f, PrimordiaPalette.Hex("#38D9A9"), 0.45f, 0.62f);
                    return root;
                }
                case "a3_beetle":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(34f, -34f, 0f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh m = a.sporeBeetleMesh != null ? a.sporeBeetleMesh : a.tardigradeMesh;
                    AddPiece(root.transform, "SporeBeetle", m, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, PrimordiaPalette.Hex("#1E9E6F"), 0.45f, 0.55f);
                    return root;
                }

                // 4. Depredadores
                case "p1_phage":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(22f, -26f, 0f);
                    Material mat = a.matPredatorCrimson != null ? a.matPredatorCrimson : a.matOrganism;
                    AddPiece(root.transform, "Capsid", a.phageCapsidMesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, PrimordiaPalette.PredatorCrimson, 1.10f);
                    AddPiece(root.transform, "Sheath", a.phageSheathMesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, PrimordiaPalette.PredatorVolcanic, 0.95f);
                    for (int leg = 0; leg < 6; leg++)
                    {
                        AddPiece(root.transform, $"Leg_{leg}", a.phageLegMesh, mat, Vector3.zero, Quaternion.Euler(0f, leg * 60f, 0f), Vector3.one, PrimordiaPalette.PredatorCrimson, 0.90f);
                    }
                    return root;
                }
                case "p1_amoeba":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(42f, -22f, 0f);
                    Material mat = a.matPredatorAmoeba != null ? a.matPredatorAmoeba : a.matOrganism;
                    AddPiece(root.transform, "Core", a.amoebaCoreMesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, PrimordiaPalette.AmoebaCore, 1.05f);
                    for (int p = 0; p < 6; p++)
                    {
                        AddPiece(root.transform, $"Pod_{p}", a.amoebaPodMesh, mat, Vector3.zero, Quaternion.Euler(0f, p * 60f + 12f, 0f), new Vector3(1f, 0.95f, 1.0f + (p % 2) * 0.18f), PrimordiaPalette.AmoebaAmber, 0.95f);
                    }
                    return root;
                }
                case "p2_chaetognath":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(34f, -38f, 0f);
                    Material mat = a.matPredatorCrimson != null ? a.matPredatorCrimson : a.matOrganism;
                    for (int s = 0; s < 5; s++)
                    {
                        Mesh segMesh = (s == 2 || s == 4) ? a.chaetFinSegMesh : a.chaetSegMesh;
                        float sScale = s == 0 ? 1.05f : (s == 4 ? 0.85f : 0.95f);
                        float xCurve = Mathf.Sin(s * 0.65f) * 0.14f;
                        AddPiece(root.transform, $"Seg_{s}", segMesh, mat, new Vector3(xCurve, 0f, -s * 0.34f + 0.68f), Quaternion.identity, Vector3.one * sScale, PrimordiaPalette.PredatorVolcanic, 1.05f);
                    }
                    AddPiece(root.transform, "JawL", a.chaetJawMesh, mat, new Vector3(-0.08f, 0f, 0.84f), Quaternion.Euler(0f, 22f, 0f), Vector3.one, PrimordiaPalette.PredatorCrimson, 1.25f);
                    AddPiece(root.transform, "JawR", a.chaetJawMesh, mat, new Vector3(0.08f, 0f, 0.84f), Quaternion.Euler(0f, -22f, 0f), new Vector3(-1f, 1f, 1f), PrimordiaPalette.PredatorCrimson, 1.25f);
                    return root;
                }
                case "p2_hydra":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(24f, -28f, 0f);
                    Material mat = a.matPredatorCrimson != null ? a.matPredatorCrimson : a.matOrganism;
                    AddPiece(root.transform, "Body", a.hydraBodyMesh, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.10f, PrimordiaPalette.HydraCrimson, 1.10f);
                    for (int t = 0; t < 7; t++)
                    {
                        float yaw = (t / 7f) * 360f;
                        AddPiece(root.transform, $"Tent_{t}", a.flagellumMesh, mat, new Vector3(0f, 0.32f, 0f), Quaternion.Euler(-48f, yaw, 0f), Vector3.one * 0.82f, PrimordiaPalette.HydraTentacle, 1.05f);
                    }
                    return root;
                }
                case "p3_scolopendra":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charGiantCentipede, new Vector3(20f, -42f, 0f));
                    if (pbr != null) return pbr;

                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(32f, -38f, 0f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh segM = a.scolopendraSegMesh != null ? a.scolopendraSegMesh : a.eurySegMesh;
                    for (int s = 0; s < 5; s++)
                    {
                        float curve = Mathf.Sin(s * 0.72f) * 0.16f;
                        float taper = s == 0 ? 1.12f : Mathf.Lerp(1.0f, 0.62f, s / 4f);
                        AddPiece(root.transform, $"ScolSeg_{s}", segM, mat, new Vector3(curve, 0f, 0.72f - s * 0.36f), Quaternion.identity, Vector3.one * taper, PrimordiaPalette.Hex("#991B1B"), 0.45f, 0.35f);
                    }
                    return root;
                }
                case "p3_arachnid":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charAshArachnid, new Vector3(22f, 142f, 0f));
                    if (pbr != null) return pbr;

                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(28f, -38f, 0f);
                    Material mat = a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism;
                    Mesh bodyM = a.arachnidBodyMesh != null ? a.arachnidBodyMesh : a.amoebaCoreMesh;
                    Color bodyCol = PrimordiaPalette.Hex("#383340");
                    Color legCol = PrimordiaPalette.Hex("#2C2833");
                    AddPiece(root.transform, "Body", bodyM, mat, Vector3.zero, Quaternion.identity, Vector3.one, bodyCol, 0.36f, 0.14f);
                    if (a.articulatedLegMesh != null)
                    {
                        for (int l = 0; l < 8; l++)
                        {
                            float side = l % 2 == 0 ? -1f : 1f;
                            int pair = l / 2;
                            float zOff = Mathf.Lerp(0.32f, -0.34f, pair / 3f);
                            float yaw = side * Mathf.Lerp(58f, 128f, pair / 3f);
                            AddPiece(root.transform, $"Leg_{l}", a.articulatedLegMesh, mat,
                                new Vector3(side * 0.28f, 0f, zOff), Quaternion.Euler(0f, yaw, side * -14f), Vector3.one, legCol, 0.30f, 0.10f);
                        }
                    }
                    return root;
                }

                // 5. Leviatanes
                case "l1_metazoan_colossus":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(28f, -32f, 0f);
                    Material mat = a.matLeviathanColossus != null ? a.matLeviathanColossus : a.matOrganism;
                    AddPiece(root.transform, "Bell", a.levBellMesh, mat, Vector3.zero, Quaternion.Euler(24f, 0f, 0f), Vector3.one * 1.15f, PrimordiaPalette.Leviathan1Rib, 1.10f);
                    for (int f = 0; f < 4; f++)
                    {
                        float side = f % 2 == 0 ? -1f : 1f;
                        AddPiece(root.transform, $"Fin_{f}", a.anomFinMesh, mat, new Vector3(side * 0.68f, 0.06f, (f / 2) * -0.45f), Quaternion.Euler(0f, side * 18f, 0f), new Vector3(side * 1.05f, 1.05f, 1.05f), PrimordiaPalette.Leviathan1Bell, 0.95f);
                    }
                    for (int t = 0; t < 6; t++)
                    {
                        float ang = (t / 6f) * Mathf.PI * 2f;
                        AddPiece(root.transform, $"Trail_{t}", a.flagellumMesh, mat,
                            new Vector3(Mathf.Cos(ang) * 0.42f, -0.18f, Mathf.Sin(ang) * 0.42f - 0.35f),
                            Quaternion.Euler(65f, t * 60f, 0f), Vector3.one * 1.15f, PrimordiaPalette.Leviathan1Tentacle, 1.0f);
                    }
                    return root;
                }
                case "l2_eurypterid_colossus":
                {
                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(34f, -36f, 0f);
                    Material mat = a.matLeviathanColossus != null ? a.matLeviathanColossus : a.matOrganism;
                    AddPiece(root.transform, "Head", a.euryHeadMesh, mat, new Vector3(0f, 0f, 0.72f), Quaternion.identity, Vector3.one * 1.10f, PrimordiaPalette.Leviathan2Shell, 1.10f);
                    for (int s = 0; s < 4; s++)
                    {
                        float zOff = 0.24f - s * 0.36f;
                        float taper = 1.05f - s * 0.14f;
                        AddPiece(root.transform, $"Seg_{s}", a.eurySegMesh, mat, new Vector3(0f, 0f, zOff), Quaternion.identity, Vector3.one * taper, PrimordiaPalette.Leviathan2Shell, 0.95f);
                    }
                    for (int p = 0; p < 4; p++)
                    {
                        int pair = p / 2;
                        float side = p % 2 == 0 ? -1f : 1f;
                        AddPiece(root.transform, $"Paddle_{p}", a.euryPadMesh, mat,
                            new Vector3(side * 0.46f, -0.02f, 0.50f - pair * 0.38f),
                            Quaternion.Euler(0f, side * -18f, 0f),
                            new Vector3(side * 1.15f, 1.15f, 1.15f),
                            pair == 0 ? PrimordiaPalette.Leviathan2Trim : PrimordiaPalette.Leviathan2Glow, 1.05f);
                    }
                    return root;
                }
                case "l3_moss_colossus":
                {
                    GameObject pbr = InstantiatePbrSubject(Era3AssetRegistry.Load()?.charMossColossus, new Vector3(16f, -36f, 0f));
                    if (pbr != null) return pbr;

                    var root = new GameObject(id);
                    root.transform.localRotation = Quaternion.Euler(24f, -36f, 0f);
                    Material mat = a.matSolidColossus != null ? a.matSolidColossus : (a.matSolidPBR != null ? a.matSolidPBR : a.matOrganism);
                    Mesh bodyM = a.colossusBodyMesh != null ? a.colossusBodyMesh : a.euryHeadMesh;
                    Color slateRock = PrimordiaPalette.Hex("#636E75");
                    Color barkBrown = PrimordiaPalette.Hex("#4D3521");
                    Color deepMoss = PrimordiaPalette.Hex("#276430");
                    Color goldTruffle = PrimordiaPalette.Hex("#FBBF24");

                    AddPiece(root.transform, "Body", bodyM, mat, Vector3.zero, Quaternion.identity, Vector3.one, slateRock, 0.24f, 0.08f);
                    if (a.colossusMantleMesh != null)
                        AddPiece(root.transform, "Mantle", a.colossusMantleMesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, deepMoss, 0.36f, 0.16f);
                    if (a.colossusHeadMesh != null)
                        AddPiece(root.transform, "Head", a.colossusHeadMesh, mat, new Vector3(0f, -0.08f, 1.75f), Quaternion.identity, Vector3.one, Color.Lerp(slateRock, barkBrown, 0.28f), 0.26f, 0.10f);
                    if (a.colossusLegMesh != null)
                    {
                        Vector3[] legs =
                        {
                            new Vector3(-0.90f, 0.05f,  0.88f),
                            new Vector3( 0.90f, 0.05f,  0.88f),
                            new Vector3(-0.86f, 0.05f, -0.96f),
                            new Vector3( 0.86f, 0.05f, -0.96f)
                        };
                        for (int l = 0; l < legs.Length; l++)
                            AddPiece(root.transform, $"Leg_{l}", a.colossusLegMesh, mat, legs[l], Quaternion.Euler(0f, l % 2 == 0 ? 180f : 0f, 0f), Vector3.one, barkBrown, 0.22f, 0.06f);
                    }
                    if (a.multiFrondFernMesh != null)
                    {
                        AddPiece(root.transform, "FrondL", a.multiFrondFernMesh, mat, new Vector3(-0.46f, 0.82f, 0.28f), Quaternion.Euler(14f, -32f, -16f), Vector3.one * 0.72f, deepMoss, 0.42f, 0.22f);
                        AddPiece(root.transform, "FrondR", a.multiFrondFernMesh, mat, new Vector3( 0.46f, 0.82f, -0.38f), Quaternion.Euler(14f,  32f,  16f), Vector3.one * 0.72f, PrimordiaPalette.Hex("#4D8F3B"), 0.42f, 0.22f);
                    }
                    Mesh trM = a.colossusTruffleMesh != null ? a.colossusTruffleMesh : a.truffleMesh;
                    if (trM != null)
                    {
                        AddPiece(root.transform, "TruffleTop", trM, mat, new Vector3(0f, 0.96f, 0.45f), Quaternion.identity, Vector3.one * 0.85f, goldTruffle, 0.95f, 0.70f);
                        AddPiece(root.transform, "TruffleBack", trM, mat, new Vector3(-0.28f, 0.92f, -0.42f), Quaternion.identity, Vector3.one * 0.78f, goldTruffle, 0.95f, 0.70f);
                    }
                    return root;
                }
            }
            return null;
        }

        private static CodexBakeAssets CollectSceneCodexBakeAssets()
        {
            var a = new CodexBakeAssets();
            var pm = Object.FindAnyObjectByType<Primordia.Gameplay.PredatorManager>();
            if (pm != null)
            {
                var so = new SerializedObject(pm);
                a.arachnidBodyMesh = so.FindProperty("arachnidBodyMesh")?.objectReferenceValue as Mesh;
                a.articulatedLegMesh = so.FindProperty("arachnidLegMesh")?.objectReferenceValue as Mesh;
                a.amoebaCoreMesh = so.FindProperty("amoebaCoreMesh")?.objectReferenceValue as Mesh;
                a.matSolidPBR = so.FindProperty("solidPredatorMaterial")?.objectReferenceValue as Material;
                a.matSolidColossus = so.FindProperty("solidColossusMaterial")?.objectReferenceValue as Material;
                a.matOrganism = so.FindProperty("regularMaterial")?.objectReferenceValue as Material;
            }
            if (a.matSolidPBR != null)
            {
                var arachMat = new Material(a.matSolidPBR);
                arachMat.SetColor("_BaseColor", PrimordiaPalette.Hex("#2E2A35"));
                arachMat.SetFloat("_Smoothness", 0.64f);
                arachMat.SetFloat("_WetSpecStrength", 0.95f);
                arachMat.SetFloat("_GroundAOStrength", 0.08f);
                arachMat.SetFloat("_OrganicMicroBump", 0.72f);
                arachMat.SetFloat("_VeinPatternStrength", 1.15f);
                arachMat.SetColor("_VeinColor", PrimordiaPalette.Hex("#F97316"));
                arachMat.SetColor("_EmissionColor", PrimordiaPalette.Hex("#EA580C"));
                arachMat.SetFloat("_EmissionGain", 0.22f);
                a.matSolidPBR = arachMat;
            }
            return a;
        }

        private static GameObject ClonePlayerForm(Transform visualRoot, string childName, Vector3 rotationEuler)
        {
            if (visualRoot == null) return null;
            Transform src = visualRoot.Find(childName);
            if (src == null) return null;

            var clone = Object.Instantiate(src.gameObject);
            clone.name = childName + "_Bake";
            clone.SetActive(true);
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.Euler(rotationEuler);
            clone.transform.localScale = Vector3.one;

            // Copiar MaterialPropertyBlock (_InstanceTint / _InstanceBoost) de la jerarquia original
            MeshRenderer[] srcMrs = src.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer[] dstMrs = clone.GetComponentsInChildren<MeshRenderer>(true);
            var mpb = new MaterialPropertyBlock();
            int count = Mathf.Min(srcMrs.Length, dstMrs.Length);
            for (int i = 0; i < count; i++)
            {
                if (srcMrs[i].HasPropertyBlock())
                {
                    srcMrs[i].GetPropertyBlock(mpb);
                    dstMrs[i].SetPropertyBlock(mpb);
                }
            }

            return clone;
        }

        private static void ArrangeOrbitChildren(GameObject root, string prefix, int count, float radius, float yStep)
        {
            if (root == null) return;
            for (int i = 0; i < count; i++)
            {
                Transform child = root.transform.Find($"{prefix}{i}");
                if (child == null) continue;
                float ang = (i / (float)count) * Mathf.PI * 2f;
                float y = Mathf.Sin(ang * 2f) * yStep;
                child.localPosition = new Vector3(Mathf.Cos(ang) * radius, y, Mathf.Sin(ang) * radius);
                child.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
            }
        }

        private static void AddPiece(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, Color? tint, float boost, float emission = 0f)
        {
            if (mesh == null || mat == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (tint.HasValue)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_InstanceTint", tint.Value);
                mpb.SetFloat("_InstanceBoost", boost);
                if (emission > 0f)
                    mpb.SetFloat("_InstanceEmission", emission);
                mr.SetPropertyBlock(mpb);
            }
        }

        private static GameObject InstantiatePbrSubject(GameObject prefab, Vector3 rotationEuler)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab);
            go.name = prefab.name + "_Bake";
            go.SetActive(true);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(rotationEuler);
            go.transform.localScale = Vector3.one;

            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) Object.DestroyImmediate(cols[i]);

            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rends[i].receiveShadows = false;
                if (rends[i] is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;
            }
            return go;
        }

        private static bool FrameSubject(Camera cam, Vector3 studioOrigin, GameObject subject)
        {
            Renderer[] renderers = subject.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0) return false;

            Bounds bounds = default;
            bool has = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    smr.updateWhenOffscreen = true;
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, false);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 wp = trs.MultiplyPoint3x4(verts[v]);
                        if (!has) { bounds = new Bounds(wp, Vector3.zero); has = true; }
                        else bounds.Encapsulate(wp);
                    }
                    Object.DestroyImmediate(baked);
                }
                else
                {
                    if (!has) { bounds = r.bounds; has = true; }
                    else bounds.Encapsulate(r.bounds);
                }
            }

            if (!has || bounds.size.sqrMagnitude < 0.0001f)
                bounds = new Bounds(studioOrigin, Vector3.one);

            Vector3 camDir = new Vector3(0.32f, 0.72f, -0.62f).normalized;
            cam.transform.position = bounds.center + camDir * 12f;
            cam.transform.LookAt(bounds.center, Vector3.up);

            float radius = bounds.extents.magnitude;
            cam.orthographicSize = Mathf.Max(0.38f, radius * 0.90f);
            return true;
        }

        private static void NormalizePortraitAlpha(Texture2D tex)
        {
            Color[] pixels = tex.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                float lum = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (c.a <= 0.008f && lum <= 0.012f)
                {
                    pixels[i] = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                // Reforzar alpha en membranas fresnel para nitidez tanto en color como en silueta [???]
                float a = Mathf.Clamp01(Mathf.Max(c.a * 1.45f, lum * 0.95f));
                if (c.a > 0.01f && c.a < 0.98f)
                {
                    float inv = 1f / Mathf.Max(0.25f, c.a);
                    c.r = Mathf.Clamp01(c.r * Mathf.Lerp(1f, inv, 0.35f));
                    c.g = Mathf.Clamp01(c.g * Mathf.Lerp(1f, inv, 0.35f));
                    c.b = Mathf.Clamp01(c.b * Mathf.Lerp(1f, inv, 0.35f));
                }
                c.a = a;
                pixels[i] = c;
            }
            tex.SetPixels(pixels);
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
