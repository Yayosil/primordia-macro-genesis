// REGLA DE ARQUITECTURA PERMANENTE (FASE 0+):
// Queda prohibido el modelado procedural para props y criaturas complejas en las Eras III, IV y V.
// Todos esos activos ingresan exclusivamente como .FBX PBR externos bajo Assets/Primordia/Models/Era3/, Era4/ y Era5/.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Primordia.Editor
{
    /// <summary>
    /// Pipeline automatizado de importación para modelos .FBX PBR externos (Tripo3D) y sus texturas en Eras III, IV y V.
    /// </summary>
    public sealed class PrimordiaModelPostprocessor : AssetPostprocessor
    {
        private static readonly string[] TargetRoots =
        {
            "Assets/Primordia/Models/Era3/",
            "Assets/Primordia/Models/Era4/",
            "Assets/Primordia/Models/Era5/"
        };

        private static readonly string[] TerrainTextureRoots =
        {
            "Assets/Primordia/Textures/Era3Terrain/",
            "Assets/Primordia/Textures/Era4Terrain/",
            "Assets/Primordia/Textures/Era5Terrain/"
        };

        private static readonly HashSet<string> ActiveReimportPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static bool IsTargetEraAsset(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            string norm = assetPath.Replace('\\', '/');
            for (int i = 0; i < TargetRoots.Length; i++)
            {
                if (norm.StartsWith(TargetRoots[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static bool IsAnimationSourceAsset(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            string norm = assetPath.Replace('\\', '/');
            return norm.IndexOf("/Animations/", StringComparison.OrdinalIgnoreCase) >= 0
                   || norm.IndexOf("/Animation/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool ConfigureLoopingInPlaceClips(ModelImporter importer, string defaultClipName = "Walk")
        {
            if (importer == null) return false;
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            ModelImporterClipAnimation[] clips = (importer.clipAnimations != null && importer.clipAnimations.Length > 0)
                ? importer.clipAnimations
                : defaults;
            if (clips == null || clips.Length == 0)
                return false;

            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation c = clips[i];
                if (clips.Length == 1 && !string.IsNullOrEmpty(defaultClipName))
                    c.name = defaultClipName;
                c.loopTime = true;
                c.loopPose = true;
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalPositionXZ = true;
                clips[i] = c;
            }
            importer.clipAnimations = clips;
            return true;
        }

        public static bool IsTerrainTextureAsset(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            string norm = assetPath.Replace('\\', '/');
            for (int i = 0; i < TerrainTextureRoots.Length; i++)
            {
                if (norm.StartsWith(TerrainTextureRoots[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static string GetCleanModelName(string assetPath)
        {
            string name = Path.GetFileName(assetPath);
            while (name.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            return name;
        }

        public static bool FbxFileLikelyHasSkeleton(string fbxAssetPath)
        {
            if (string.IsNullOrEmpty(fbxAssetPath))
                return false;

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string fullPath = Path.Combine(projectRoot, fbxAssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
                return false;

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                bool hasLimbNode = ContainsAsciiToken(bytes, "LimbNode");
                bool hasDeformer = ContainsAsciiToken(bytes, "Deformer") && ContainsAsciiToken(bytes, "Cluster");
                return hasLimbNode || hasDeformer;
            }
            catch
            {
                return false;
            }
        }

        private static bool ContainsAsciiToken(byte[] data, string asciiToken)
        {
            byte[] pattern = Encoding.ASCII.GetBytes(asciiToken);
            int limit = data.Length - pattern.Length;
            for (int i = 0; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < pattern.Length; j++)
                {
                    if (data[i + j] != pattern[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                    return true;
            }
            return false;
        }

        private void OnPreprocessModel()
        {
            if (!IsTargetEraAsset(assetPath) || !assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                return;

            var importer = assetImporter as ModelImporter;
            if (importer == null)
                return;

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.isReadable = false;
            importer.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            string cleanName = GetCleanModelName(assetPath);
            if (IsAnimationSourceAsset(assetPath))
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                ConfigureLoopingInPlaceClips(importer, "Walk");
            }
            else if (cleanName.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase)
                     || cleanName.StartsWith("Pickup_", StringComparison.OrdinalIgnoreCase))
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
            }
            else if (cleanName.StartsWith("Char_", StringComparison.OrdinalIgnoreCase))
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                bool hasSkeleton = FbxFileLikelyHasSkeleton(assetPath);
                importer.avatarSetup = hasSkeleton
                    ? ModelImporterAvatarSetup.CreateFromThisModel
                    : ModelImporterAvatarSetup.NoAvatar;
                importer.importAnimation = hasSkeleton;
            }
        }

        private void OnPreprocessTexture()
        {
            bool isModelTex = IsTargetEraAsset(assetPath);
            bool isTerrainTex = IsTerrainTextureAsset(assetPath);
            if (!isModelTex && !isTerrainTex)
                return;

            var importer = assetImporter as TextureImporter;
            if (importer == null)
                return;

            string fileLower = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool isBakedEmissionMask = fileLower.Contains("emissionmask") || fileLower.Contains("_emiss");
            int targetMaxTexSize = isBakedEmissionMask ? 512 : 1024;
            if (IsNormalMapName(fileLower))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (IsLinearDataMapName(fileLower))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }

            importer.maxTextureSize = targetMaxTexSize;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            if (isTerrainTex)
            {
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                if (fileLower.Contains("backdrop") || fileLower.Contains("panorama"))
                {
                    importer.wrapModeU = TextureWrapMode.Mirror;
                    importer.wrapModeV = TextureWrapMode.Clamp;
                }
                else
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                }
            }

            var android = importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = targetMaxTexSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.compressionQuality = 50;
            importer.SetPlatformTextureSettings(android);

            var ios = importer.GetPlatformTextureSettings("iPhone");
            ios.name = "iPhone";
            ios.overridden = true;
            ios.maxTextureSize = targetMaxTexSize;
            ios.format = TextureImporterFormat.ASTC_6x6;
            ios.compressionQuality = 50;
            importer.SetPlatformTextureSettings(ios);

            var standalone = importer.GetPlatformTextureSettings("Standalone");
            standalone.name = "Standalone";
            standalone.overridden = true;
            standalone.maxTextureSize = targetMaxTexSize;
            standalone.format = TextureImporterFormat.Automatic;
            standalone.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(standalone);
        }

        private static bool IsNormalMapName(string fileLower)
        {
            return fileLower.Contains("normal")
                   || fileLower.Contains("_norm")
                   || fileLower.Contains("bump")
                   || fileLower.Contains("_nrm")
                   || fileLower.EndsWith("_0_3", StringComparison.Ordinal);
        }

        private static bool IsLinearDataMapName(string fileLower)
        {
            return fileLower.Contains("metallic")
                   || fileLower.Contains("roughness")
                   || fileLower.Contains("height")
                   || fileLower.Contains("occlusion")
                   || fileLower.EndsWith("_ao", StringComparison.Ordinal)
                   || fileLower.EndsWith("_rm", StringComparison.Ordinal);
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (importedAssets == null || importedAssets.Length == 0)
                return;

            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i];
                if (!IsTargetEraAsset(path) || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (ActiveReimportPaths.Contains(path))
                    continue;

                ConfigureAndBindUrpMaterials(path);
            }
        }

        public static Material ConfigureAndBindUrpMaterials(string fbxAssetPath)
        {
            if (string.IsNullOrEmpty(fbxAssetPath) || !IsTargetEraAsset(fbxAssetPath))
                return null;

            string normFbx = fbxAssetPath.Replace('\\', '/');
            if (ActiveReimportPaths.Contains(normFbx))
                return null;

            ActiveReimportPaths.Add(normFbx);
            try
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit == null)
                {
                    Debug.LogError("[PrimordiaModelPostprocessor] No se encontró el shader 'Universal Render Pipeline/Lit'.");
                    return null;
                }

                string modelDir = Path.GetDirectoryName(normFbx)?.Replace('\\', '/') ?? string.Empty;
                string cleanName = GetCleanModelName(normFbx);

                DiscoverTextureMaps(
                    modelDir,
                    cleanName,
                    out string baseMapPath,
                    out string normalMapPath,
                    out string metallicMapPath,
                    out string roughnessMapPath,
                    out string emissionMapPath,
                    out string existingPackedMetSmoothPath,
                    out List<string> existingMatPaths);

                string packedMetSmoothPath = existingPackedMetSmoothPath;
                if (!string.IsNullOrEmpty(metallicMapPath) || !string.IsNullOrEmpty(roughnessMapPath))
                {
                    packedMetSmoothPath = BuildOrUpdatePackedMetallicSmoothness(
                        modelDir,
                        cleanName,
                        metallicMapPath,
                        roughnessMapPath,
                        packedMetSmoothPath);
                }

                bool hasBiolum = TryGetBioluminescentSpec(cleanName, out BiolumSpec biolumSpec);
                if (hasBiolum && !string.IsNullOrEmpty(packedMetSmoothPath) && biolumSpec.minSmoothness > 0f)
                {
                    ApplySmoothnessFloorToPackedMap(packedMetSmoothPath, biolumSpec.minSmoothness);
                }
                if (hasBiolum && !string.IsNullOrEmpty(baseMapPath))
                {
                    emissionMapPath = BuildOrUpdateBioluminescentEmissionMap(
                        normFbx,
                        modelDir,
                        cleanName,
                        baseMapPath,
                        biolumSpec,
                        emissionMapPath);
                }

                Texture2D baseTex = !string.IsNullOrEmpty(baseMapPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(baseMapPath) : null;
                Texture2D normalTex = !string.IsNullOrEmpty(normalMapPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalMapPath) : null;
                Texture2D metSmoothTex = !string.IsNullOrEmpty(packedMetSmoothPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(packedMetSmoothPath) : null;
                Texture2D emissionTex = !string.IsNullOrEmpty(emissionMapPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(emissionMapPath) : null;

                string materialsDir = modelDir + "/Materials";
                EnsureAssetFolder(materialsDir);
                string urpMatPath = $"{materialsDir}/{cleanName}_URP.mat";

                Material urpMat = AssetDatabase.LoadAssetAtPath<Material>(urpMatPath);
                bool created = false;
                if (urpMat == null)
                {
                    urpMat = new Material(urpLit) { name = cleanName + "_URP" };
                    AssetDatabase.CreateAsset(urpMat, urpMatPath);
                    created = true;
                }

                bool hasMetallic = !string.IsNullOrEmpty(metallicMapPath);
                bool isDoubleSidedRuin = cleanName.IndexOf("Prop_E3_Ruin", StringComparison.OrdinalIgnoreCase) >= 0
                    || cleanName.IndexOf("RuinSolarPanel", StringComparison.OrdinalIgnoreCase) >= 0
                    || cleanName.IndexOf("RuinBatteryCell", StringComparison.OrdinalIgnoreCase) >= 0
                    || cleanName.IndexOf("RuinPipeDebris", StringComparison.OrdinalIgnoreCase) >= 0
                    || cleanName.IndexOf("SovereignWing", StringComparison.OrdinalIgnoreCase) >= 0;
                ConfigureUrpLitMaterial(urpMat, urpLit, baseTex, normalTex, metSmoothTex, hasMetallic, emissionTex, biolumSpec, isDoubleSidedRuin);
                EditorUtility.SetDirty(urpMat);

                for (int i = 0; i < existingMatPaths.Count; i++)
                {
                    string extraMatPath = existingMatPaths[i];
                    if (string.Equals(extraMatPath, urpMatPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    Material extraMat = AssetDatabase.LoadAssetAtPath<Material>(extraMatPath);
                    if (extraMat != null)
                    {
                        ConfigureUrpLitMaterial(extraMat, urpLit, baseTex, normalTex, metSmoothTex, hasMetallic, emissionTex, biolumSpec, isDoubleSidedRuin);
                        EditorUtility.SetDirty(extraMat);
                    }
                }

                if (created)
                    AssetDatabase.SaveAssets();

                var importer = AssetImporter.GetAtPath(normFbx) as ModelImporter;
                if (importer != null)
                {
                    bool remapChanged = false;
                    var externalMap = importer.GetExternalObjectMap();

                    foreach (var kvp in externalMap)
                    {
                        if (kvp.Key.type == typeof(Material) && kvp.Value != urpMat)
                        {
                            importer.AddRemap(kvp.Key, urpMat);
                            remapChanged = true;
                        }
                    }

                    UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(normFbx);
                    for (int i = 0; i < subAssets.Length; i++)
                    {
                        if (subAssets[i] is Material subMat)
                        {
                            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), subMat.name);
                            if (!externalMap.TryGetValue(id, out UnityEngine.Object mapped) || mapped != urpMat)
                            {
                                importer.AddRemap(id, urpMat);
                                remapChanged = true;
                            }
                        }
                    }

                    if (remapChanged)
                    {
                        AssetDatabase.SaveAssets();
                        importer.SaveAndReimport();
                    }
                    else
                    {
                        AssetDatabase.SaveAssets();
                    }
                }

                return urpMat;
            }
            finally
            {
                ActiveReimportPaths.Remove(normFbx);
            }
        }

        private enum BiolumMode
        {
            Chromatic,
            MushroomGillsAndSpots,
            CreviceVeins,
            ChromaticPlusVeins,
            AmberCore,
            SovereignCrest,
            PredatorEmberRed,
            PredatorCrimsonSegments
        }

        private struct BiolumSpec
        {
            public bool active;
            public BiolumMode mode;
            public bool includeWarmAmber;
            public bool allowBrightAccentFallback;
            public float minSmoothness;
            public Color baseColorTint;
            public Color emissionHdrColor;
        }

        private static bool TryGetBioluminescentSpec(string cleanName, out BiolumSpec spec)
        {
            spec = default;
            if (string.IsNullOrEmpty(cleanName))
                return false;

            if (string.Equals(cleanName, "Prop_E3_GiantMushroom_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_MushroomCluster_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.MushroomGillsAndSpots,
                    minSmoothness = 0.56f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.35f, 2.75f, 2.85f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_MossyRootArch_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_MycelialArch_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.CreviceVeins,
                    minSmoothness = 0.46f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.10f, 2.55f, 2.70f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_MotherNode_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.55f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.25f, 2.65f, 2.80f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_MutagenicRelic_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    includeWarmAmber = true,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.65f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.45f, 2.65f, 2.75f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_AmberResin_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.AmberCore,
                    includeWarmAmber = true,
                    allowBrightAccentFallback = false,
                    minSmoothness = 0.72f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.85f, 2.55f, 2.15f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_SporePod_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.58f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.35f, 2.75f, 2.90f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_SovereignWing_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    includeWarmAmber = false,
                    allowBrightAccentFallback = false,
                    minSmoothness = 0.42f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(0.55f, 1.95f, 1.85f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Prop_E3_RuinBatteryCell_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_RuinSolarPanel_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_RuinPipeDebris_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    includeWarmAmber = false,
                    allowBrightAccentFallback = false,
                    minSmoothness = 0.28f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(0.75f, 1.55f, 0.42f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Pickup_E3_SporeCluster_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.60f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.15f, 2.50f, 2.65f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Pickup_E3_AmberDrop_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.AmberCore,
                    includeWarmAmber = true,
                    allowBrightAccentFallback = false,
                    minSmoothness = 0.72f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.45f, 2.20f, 1.85f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Pickup_E3_TruffleBulb_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.CreviceVeins,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.56f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(2.05f, 2.40f, 2.55f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Char_E3_SymbioticMite_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.58f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(1.95f, 2.25f, 2.40f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Char_E3_JumpingAmphipod_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Char_E3_JumpingAmphipod_Walk", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Char_E3_ArmoredIsopod_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Char_E3_FungalSalamander_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.ChromaticPlusVeins,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.58f,
                    baseColorTint = Color.white,
                    emissionHdrColor = new Color(0.55f, 2.05f, 2.25f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Char_E3_Sovereign_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Char_E3_Sovereign_Walk", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.SovereignCrest,
                    allowBrightAccentFallback = true,
                    minSmoothness = 0.68f,
                    baseColorTint = new Color(0.72f, 0.77f, 0.84f, 1f),
                    emissionHdrColor = new Color(2.45f, 2.75f, 2.95f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Char_E3_AshArachnid_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.PredatorEmberRed,
                    minSmoothness = 0.54f,
                    baseColorTint = new Color(0.86f, 0.84f, 0.86f, 1f),
                    emissionHdrColor = new Color(3.25f, 0.52f, 0.24f, 1f)
                };
                return true;
            }
            if (string.Equals(cleanName, "Char_E3_GiantCentipede_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Char_E3_Scolopendra_01", StringComparison.OrdinalIgnoreCase))
            {
                spec = new BiolumSpec
                {
                    active = true,
                    mode = BiolumMode.PredatorCrimsonSegments,
                    minSmoothness = 0.54f,
                    baseColorTint = new Color(0.84f, 0.82f, 0.82f, 1f),
                    emissionHdrColor = new Color(3.15f, 0.36f, 0.32f, 1f)
                };
                return true;
            }

            return false;
        }

        private static void ConfigureUrpLitMaterial(
            Material mat,
            Shader urpLit,
            Texture2D baseTex,
            Texture2D normalTex,
            Texture2D metSmoothTex,
            bool hasMetallic,
            Texture2D emissionTex,
            BiolumSpec biolumSpec = default,
            bool doubleSided = false)
        {
            if (mat.shader != urpLit)
                mat.shader = urpLit;

            mat.SetColor("_BaseColor", biolumSpec.active ? biolumSpec.baseColorTint : Color.white);
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTexture("_MainTex", baseTex);
            mat.enableInstancing = true;

            if (doubleSided)
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_Cull", 0f);
                if (mat.HasProperty("_CullMode"))
                    mat.SetFloat("_CullMode", 0f);
                mat.doubleSidedGI = true;
                if (mat.name.IndexOf("RuinPipeDebris", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    mat.SetColor("_BaseColor", new Color(0.62f, 0.56f, 0.52f, 1f));
                    mat.SetFloat("_Metallic", 0.78f);
                    mat.SetFloat("_Smoothness", 0.34f);
                    if (emissionTex != null)
                        mat.SetColor("_EmissionColor", new Color(0.28f, 0.62f, 0.16f, 1f));
                }
            }

            if (normalTex != null)
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (metSmoothTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", metSmoothTex);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.SetFloat("_Metallic", hasMetallic ? 1f : 0f);
                mat.SetFloat("_Smoothness", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", biolumSpec.active ? Mathf.Max(0.35f, biolumSpec.minSmoothness) : 0.35f);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (emissionTex != null)
            {
                mat.SetTexture("_EmissionMap", emissionTex);
                mat.SetColor("_EmissionColor", biolumSpec.active ? biolumSpec.emissionHdrColor : new Color(1.05f, 1.05f, 1.05f, 1f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.EnableKeyword("_EMISSION");
            }
            else
            {
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }
        }

        private static void DiscoverTextureMaps(
            string modelDir,
            string cleanName,
            out string baseMapPath,
            out string normalMapPath,
            out string metallicMapPath,
            out string roughnessMapPath,
            out string emissionMapPath,
            out string packedMetSmoothPath,
            out List<string> matPaths)
        {
            baseMapPath = null;
            normalMapPath = null;
            metallicMapPath = null;
            roughnessMapPath = null;
            emissionMapPath = null;
            packedMetSmoothPath = null;
            matPaths = new List<string>();

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string fullDir = Path.Combine(projectRoot, modelDir.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(fullDir))
                return;

            string[] files = Directory.GetFiles(fullDir, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            var fallbackAlbedoCandidates = new List<string>();
            for (int i = 0; i < files.Length; i++)
            {
                string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                if (ext == ".meta")
                    continue;

                string relPath = ToAssetPath(projectRoot, files[i]);
                if (ext == ".mat")
                {
                    matPaths.Add(relPath);
                    continue;
                }

                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga")
                    continue;

                string fileLower = Path.GetFileNameWithoutExtension(files[i]).ToLowerInvariant();
                if (fileLower.Contains("metallicsmoothness"))
                {
                    packedMetSmoothPath = relPath;
                }
                else if (IsNormalMapName(fileLower))
                {
                    if (normalMapPath == null) normalMapPath = relPath;
                }
                else if (fileLower.Contains("metallic"))
                {
                    if (metallicMapPath == null) metallicMapPath = relPath;
                }
                else if (fileLower.Contains("roughness"))
                {
                    if (roughnessMapPath == null) roughnessMapPath = relPath;
                }
                else if (fileLower.Contains("emissionmask"))
                {
                    emissionMapPath = relPath;
                }
                else if (fileLower.Contains("emiss"))
                {
                    if (emissionMapPath == null) emissionMapPath = relPath;
                }
                else if (fileLower.Contains("albedo") || fileLower.Contains("basecolor") || fileLower.Contains("diffuse") || fileLower.EndsWith("_0_0", StringComparison.Ordinal))
                {
                    if (baseMapPath == null) baseMapPath = relPath;
                }
                else if (!fileLower.Contains("occlusion") && !fileLower.EndsWith("_ao", StringComparison.Ordinal) && !fileLower.EndsWith("_rm", StringComparison.Ordinal))
                {
                    fallbackAlbedoCandidates.Add(relPath);
                }
            }

            if (baseMapPath == null && fallbackAlbedoCandidates.Count > 0)
                baseMapPath = fallbackAlbedoCandidates[0];
        }

        private static string BuildOrUpdatePackedMetallicSmoothness(
            string modelDir,
            string cleanName,
            string metallicAssetPath,
            string roughnessAssetPath,
            string existingPackedAssetPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;

            string targetFolder = modelDir;
            if (!string.IsNullOrEmpty(metallicAssetPath))
                targetFolder = Path.GetDirectoryName(metallicAssetPath)?.Replace('\\', '/') ?? modelDir;
            else if (!string.IsNullOrEmpty(roughnessAssetPath))
                targetFolder = Path.GetDirectoryName(roughnessAssetPath)?.Replace('\\', '/') ?? modelDir;

            string packedAssetPath = !string.IsNullOrEmpty(existingPackedAssetPath)
                ? existingPackedAssetPath
                : $"{targetFolder}/{cleanName}_MetallicSmoothness.png";

            string packedFullPath = Path.Combine(projectRoot, packedAssetPath.Replace('/', Path.DirectorySeparatorChar));
            string metFullPath = !string.IsNullOrEmpty(metallicAssetPath)
                ? Path.Combine(projectRoot, metallicAssetPath.Replace('/', Path.DirectorySeparatorChar))
                : null;
            string rghFullPath = !string.IsNullOrEmpty(roughnessAssetPath)
                ? Path.Combine(projectRoot, roughnessAssetPath.Replace('/', Path.DirectorySeparatorChar))
                : null;

            bool needsBuild = !File.Exists(packedFullPath);
            if (!needsBuild)
            {
                DateTime packedTime = File.GetLastWriteTimeUtc(packedFullPath);
                if (!string.IsNullOrEmpty(metFullPath) && File.Exists(metFullPath) && File.GetLastWriteTimeUtc(metFullPath) > packedTime)
                    needsBuild = true;
                if (!string.IsNullOrEmpty(rghFullPath) && File.Exists(rghFullPath) && File.GetLastWriteTimeUtc(rghFullPath) > packedTime)
                    needsBuild = true;
            }

            if (!needsBuild)
                return packedAssetPath;

            Texture2D metTex = LoadRawTextureFromDisk(metFullPath);
            Texture2D rghTex = LoadRawTextureFromDisk(rghFullPath);
            Texture2D packedTex = null;

            try
            {
                int srcW = Math.Max(metTex != null ? metTex.width : 0, rghTex != null ? rghTex.width : 0);
                int srcH = Math.Max(metTex != null ? metTex.height : 0, rghTex != null ? rghTex.height : 0);
                if (srcW <= 0 || srcH <= 0)
                    return packedAssetPath;

                int scaleMax = Math.Max(srcW, srcH);
                int dstW = scaleMax > 1024 ? Mathf.Max(1, Mathf.RoundToInt(srcW * (1024f / scaleMax))) : srcW;
                int dstH = scaleMax > 1024 ? Mathf.Max(1, Mathf.RoundToInt(srcH * (1024f / scaleMax))) : srcH;

                Color[] metPixels = metTex != null ? metTex.GetPixels() : null;
                int metW = metTex != null ? metTex.width : 0;
                int metH = metTex != null ? metTex.height : 0;

                Color[] rghPixels = rghTex != null ? rghTex.GetPixels() : null;
                int rghW = rghTex != null ? rghTex.width : 0;
                int rghH = rghTex != null ? rghTex.height : 0;

                Color32[] outPixels = new Color32[dstW * dstH];
                for (int y = 0; y < dstH; y++)
                {
                    float v = dstH > 1 ? (y + 0.5f) / dstH : 0.5f;
                    int my = metW > 0 ? Mathf.Clamp(Mathf.FloorToInt(v * metH), 0, metH - 1) : 0;
                    int ry = rghW > 0 ? Mathf.Clamp(Mathf.FloorToInt(v * rghH), 0, rghH - 1) : 0;

                    for (int x = 0; x < dstW; x++)
                    {
                        float u = dstW > 1 ? (x + 0.5f) / dstW : 0.5f;
                        byte mByte = 0;
                        if (metPixels != null)
                        {
                            int mx = Mathf.Clamp(Mathf.FloorToInt(u * metW), 0, metW - 1);
                            mByte = (byte)Mathf.Clamp(Mathf.RoundToInt(metPixels[my * metW + mx].r * 255f), 0, 255);
                        }

                        byte sByte = 128;
                        if (rghPixels != null)
                        {
                            int rx = Mathf.Clamp(Mathf.FloorToInt(u * rghW), 0, rghW - 1);
                            float roughness = Mathf.Clamp01(rghPixels[ry * rghW + rx].r);
                            sByte = (byte)Mathf.Clamp(Mathf.RoundToInt((1f - roughness) * 255f), 0, 255);
                        }

                        outPixels[y * dstW + x] = new Color32(mByte, mByte, mByte, sByte);
                    }
                }

                packedTex = new Texture2D(dstW, dstH, TextureFormat.RGBA32, false, true);
                packedTex.SetPixels32(outPixels);
                packedTex.Apply(false, false);

                byte[] pngBytes = packedTex.EncodeToPNG();
                File.WriteAllBytes(packedFullPath, pngBytes);
            }
            finally
            {
                if (metTex != null) UnityEngine.Object.DestroyImmediate(metTex);
                if (rghTex != null) UnityEngine.Object.DestroyImmediate(rghTex);
                if (packedTex != null) UnityEngine.Object.DestroyImmediate(packedTex);
            }

            AssetDatabase.ImportAsset(packedAssetPath, ImportAssetOptions.ForceUpdate);
            return packedAssetPath;
        }

        private static void ApplySmoothnessFloorToPackedMap(string packedAssetPath, float minSmoothness)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string fullPath = Path.Combine(projectRoot, packedAssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath)) return;

            Texture2D tex = LoadRawTextureFromDisk(fullPath, linear: true);
            if (tex == null) return;
            try
            {
                Color32[] pixels = tex.GetPixels32();
                byte floorByte = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(minSmoothness) * 255f), 0, 255);
                bool changed = false;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a < floorByte)
                    {
                        pixels[i].a = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(pixels[i].a, floorByte, 0.72f)), 0, 255);
                        changed = true;
                    }
                }
                if (changed)
                {
                    Texture2D outTex = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
                    outTex.SetPixels32(pixels);
                    outTex.Apply(false, false);
                    File.WriteAllBytes(fullPath, outTex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(outTex);
                    AssetDatabase.ImportAsset(packedAssetPath, ImportAssetOptions.ForceUpdate);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static string BuildOrUpdateBioluminescentEmissionMap(
            string fbxAssetPath,
            string modelDir,
            string cleanName,
            string baseMapAssetPath,
            BiolumSpec spec,
            string existingEmissionAssetPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string targetFolder = Path.GetDirectoryName(baseMapAssetPath)?.Replace('\\', '/') ?? modelDir;
            string expectedName = $"{targetFolder}/{cleanName}_EmissionMask.png";
            string emissionAssetPath = (!string.IsNullOrEmpty(existingEmissionAssetPath)
                && existingEmissionAssetPath.EndsWith("_EmissionMask.png", StringComparison.OrdinalIgnoreCase))
                ? existingEmissionAssetPath
                : expectedName;

            string emissionFullPath = Path.Combine(projectRoot, emissionAssetPath.Replace('/', Path.DirectorySeparatorChar));
            string baseFullPath = Path.Combine(projectRoot, baseMapAssetPath.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(baseFullPath))
                return existingEmissionAssetPath;

            bool needsBuild = !File.Exists(emissionFullPath);
            if (!needsBuild && File.GetLastWriteTimeUtc(baseFullPath) > File.GetLastWriteTimeUtc(emissionFullPath))
                needsBuild = true;
            if (!needsBuild)
                return emissionAssetPath;

            Texture2D baseTex = LoadRawTextureFromDisk(baseFullPath, linear: true);
            if (baseTex == null)
                return existingEmissionAssetPath;

            Texture2D emissionTex = null;
            try
            {
                int srcW = baseTex.width;
                int srcH = baseTex.height;
                if (srcW <= 0 || srcH <= 0)
                    return existingEmissionAssetPath;

                int scaleMax = Math.Max(srcW, srcH);
                int dstW = scaleMax > 512 ? Mathf.Max(1, Mathf.RoundToInt(srcW * (512f / scaleMax))) : srcW;
                int dstH = scaleMax > 512 ? Mathf.Max(1, Mathf.RoundToInt(srcH * (512f / scaleMax))) : srcH;

                Color[] srcPixels = baseTex.GetPixels();
                int totalCount = dstW * dstH;
                Color[] work = new Color[totalCount];
                int litCount = 0;
                float coverage = 0f;

                bool isSharpPredatorMask = spec.mode == BiolumMode.PredatorEmberRed
                    || spec.mode == BiolumMode.PredatorCrimsonSegments;
                if (isSharpPredatorMask)
                {
                    litCount = EvaluatePredatorRedGlowMask(srcPixels, srcW, srcH, dstW, dstH, spec.mode, work);
                    coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                }
                else if (spec.mode == BiolumMode.AmberCore)
                {
                    litCount = EvaluateAmberCoreMask(srcPixels, srcW, srcH, dstW, dstH, work);
                    coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                }
                else
                {
                    bool usedMeshBake = false;
                    if (spec.mode == BiolumMode.MushroomGillsAndSpots
                        || spec.mode == BiolumMode.CreviceVeins
                        || spec.mode == BiolumMode.SovereignCrest
                        || spec.mode == BiolumMode.ChromaticPlusVeins)
                    {
                        litCount = EvaluateSelectiveEmissionMask(srcPixels, srcW, srcH, dstW, dstH, spec, relaxed: false, work);
                        coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                        if (coverage < 0.04f && spec.mode != BiolumMode.MushroomGillsAndSpots)
                        {
                            litCount = EvaluateSelectiveEmissionMask(srcPixels, srcW, srcH, dstW, dstH, spec, relaxed: true, work);
                            coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                        }

                        if (spec.mode == BiolumMode.MushroomGillsAndSpots
                            || spec.mode == BiolumMode.CreviceVeins
                            || spec.mode == BiolumMode.SovereignCrest
                            || coverage < 0.06f)
                        {
                            int meshLit = BlendMeshProjectedBioluminescence(fbxAssetPath, dstW, dstH, spec, srcPixels, srcW, srcH, work);
                            if (meshLit > 0)
                            {
                                usedMeshBake = true;
                                litCount = CountLitPixels(work);
                                coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                            }
                        }
                    }
                    else
                    {
                        litCount = EvaluateSelectiveEmissionMask(srcPixels, srcW, srcH, dstW, dstH, spec, relaxed: false, work);
                        coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                    }

                    if (!usedMeshBake && coverage < 0.04f)
                    {
                        Color[] veinWork = new Color[totalCount];
                        EvaluateLocalVeinAccentMask(srcPixels, srcW, srcH, dstW, dstH, cleanName, veinWork);
                        for (int i = 0; i < totalCount; i++)
                        {
                            work[i].r = Mathf.Clamp01(Mathf.Max(work[i].r, veinWork[i].r));
                            work[i].g = Mathf.Clamp01(Mathf.Max(work[i].g, veinWork[i].g));
                            work[i].b = Mathf.Clamp01(Mathf.Max(work[i].b, veinWork[i].b));
                            work[i].a = 1f;
                        }
                        litCount = CountLitPixels(work);
                        coverage = totalCount > 0 ? litCount / (float)totalCount : 0f;
                    }
                }

                // Depredadores rojos: conservar maxima nitidez sin difuminado 3x3
                Color32[] outPixels = new Color32[totalCount];
                if (isSharpPredatorMask)
                {
                    for (int i = 0; i < totalCount; i++)
                    {
                        Color c = work[i];
                        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255);
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255);
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);
                        outPixels[i] = new Color32(r, g, b, 255);
                    }
                }
                else
                {
                    // Suavizado ligero 3x3 para evitar aliasing en el mapa de 512px
                    for (int y = 0; y < dstH; y++)
                    {
                        int ym = Math.Max(0, y - 1);
                        int yp = Math.Min(dstH - 1, y + 1);
                        for (int x = 0; x < dstW; x++)
                        {
                            int xm = Math.Max(0, x - 1);
                            int xp = Math.Min(dstW - 1, x + 1);
                            Color c = work[y * dstW + x];
                            Color avg = (work[ym * dstW + x] + work[yp * dstW + x] + work[y * dstW + xm] + work[y * dstW + xp]) * 0.25f;
                            Color finalCol = c * 0.72f + avg * 0.28f;
                            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(finalCol.r * 255f), 0, 255);
                            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(finalCol.g * 255f), 0, 255);
                            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(finalCol.b * 255f), 0, 255);
                            outPixels[y * dstW + x] = new Color32(r, g, b, 255);
                        }
                    }
                }

                emissionTex = new Texture2D(dstW, dstH, TextureFormat.RGBA32, false, false);
                emissionTex.SetPixels32(outPixels);
                emissionTex.Apply(false, false);

                byte[] pngBytes = emissionTex.EncodeToPNG();
                File.WriteAllBytes(emissionFullPath, pngBytes);
                Debug.Log($"[PrimordiaModelPostprocessor] Baked _EmissionMap ({dstW}x{dstH}, mode={spec.mode}, coverage={coverage:P2}) -> {emissionAssetPath}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baseTex);
                if (emissionTex != null) UnityEngine.Object.DestroyImmediate(emissionTex);
            }

            AssetDatabase.ImportAsset(emissionAssetPath, ImportAssetOptions.ForceUpdate);
            return emissionAssetPath;
        }

        private static int CountLitPixels(Color[] buf)
        {
            int c = 0;
            for (int i = 0; i < buf.Length; i++)
                if (Mathf.Max(buf[i].r, Mathf.Max(buf[i].g, buf[i].b)) > 0.08f) c++;
            return c;
        }

        private static int EvaluatePredatorRedGlowMask(
            Color[] srcPixels,
            int srcW,
            int srcH,
            int dstW,
            int dstH,
            BiolumMode mode,
            Color[] outWork)
        {
            bool isArachnid = mode == BiolumMode.PredatorEmberRed;
            Color deepCol = isArachnid
                ? new Color(1.00f, 0.09f, 0.05f, 1f)   // #FF170D
                : new Color(1.00f, 0.08f, 0.13f, 1f);  // #FF1421
            Color hotCol = isArachnid
                ? new Color(1.00f, 0.25f, 0.09f, 1f)   // #FF4018
                : new Color(1.00f, 0.20f, 0.11f, 1f);  // #FF321C

            int litCount = 0;
            for (int y = 0; y < dstH; y++)
            {
                int sy0 = Mathf.Clamp(Mathf.FloorToInt((y / (float)dstH) * srcH), 0, srcH - 1);
                int sy1 = Mathf.Clamp(Mathf.CeilToInt(((y + 1) / (float)dstH) * srcH), sy0 + 1, srcH);
                for (int x = 0; x < dstW; x++)
                {
                    int sx0 = Mathf.Clamp(Mathf.FloorToInt((x / (float)dstW) * srcW), 0, srcW - 1);
                    int sx1 = Mathf.Clamp(Mathf.CeilToInt(((x + 1) / (float)dstW) * srcW), sx0 + 1, srcW);

                    // Max-pooling local sobre el bloque fuente para no perder ni borronear grietas finas
                    float bestW = 0f;
                    float bestHot = 0f;
                    for (int sy = sy0; sy < sy1; sy++)
                    {
                        int row = sy * srcW;
                        for (int sx = sx0; sx < sx1; sx++)
                        {
                            Color c = srcPixels[row + sx];
                            Color.RGBToHSV(c, out float h, out float s, out float v);
                            bool warmHue = h <= 0.135f || h >= 0.94f;
                            if (!warmHue) continue;

                            float w = 0f;
                            if (isArachnid)
                            {
                                if (s >= 0.36f && v >= 0.24f && (c.r - c.b) >= 0.13f && c.r >= c.b * 1.65f)
                                {
                                    float sW = SmoothEdge(0.36f, 0.72f, s);
                                    float vW = SmoothEdge(0.24f, 0.70f, v);
                                    float dW = SmoothEdge(0.13f, 0.42f, c.r - c.b);
                                    w = Mathf.Clamp01(sW * vW * dW * 1.15f);
                                }
                            }
                            else
                            {
                                // Escolopendra: excluir estrictamente musgo verde (g >= r) y quitina marron mate
                                if (c.r >= c.g * 1.16f && s >= 0.45f && v >= 0.32f && (c.r - c.b) >= 0.17f && c.r >= c.b * 2.0f)
                                {
                                    float sW = SmoothEdge(0.45f, 0.78f, s);
                                    float vW = SmoothEdge(0.32f, 0.76f, v);
                                    float dW = SmoothEdge(0.17f, 0.48f, c.r - c.b);
                                    w = Mathf.Clamp01(sW * vW * dW * 1.22f);
                                }
                            }

                            if (w > bestW)
                            {
                                bestW = w;
                                bestHot = Mathf.Clamp01((v - 0.30f) / 0.58f);
                            }
                        }
                    }

                    if (bestW > 0.04f)
                    {
                        float shaped = Mathf.Pow(bestW, 0.78f);
                        Color col = Color.Lerp(deepCol, hotCol, bestHot) * shaped;
                        col.a = 1f;
                        outWork[y * dstW + x] = col;
                        if (shaped > 0.08f) litCount++;
                    }
                    else
                    {
                        outWork[y * dstW + x] = new Color(0f, 0f, 0f, 1f);
                    }
                }
            }

            return litCount;
        }

        private static int EvaluateAmberCoreMask(Color[] srcPixels, int srcW, int srcH, int dstW, int dstH, Color[] outWork)
        {
            Color amberBright = new Color(1.00f, 0.66f, 0.14f, 1f);
            Color amberDeep = new Color(1.00f, 0.44f, 0.06f, 1f);
            int total = dstW * dstH;
            int litCount = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                litCount = 0;
                bool relaxed = pass == 1;
                for (int y = 0; y < dstH; y++)
                {
                    int sy = Mathf.Clamp(Mathf.FloorToInt(((y + 0.5f) / dstH) * srcH), 0, srcH - 1);
                    for (int x = 0; x < dstW; x++)
                    {
                        int sx = Mathf.Clamp(Mathf.FloorToInt(((x + 0.5f) / dstW) * srcW), 0, srcW - 1);
                        Color c = srcPixels[sy * srcW + sx];
                        Color.RGBToHSV(c, out float h, out float s, out float v);
                        float w = 0f;
                        if (h >= 0.03f && h <= 0.17f && s >= (relaxed ? 0.22f : 0.34f) && v >= (relaxed ? 0.24f : 0.32f) && c.r >= c.b * (relaxed ? 1.18f : 1.35f))
                        {
                            w = SmoothEdge(relaxed ? 0.22f : 0.34f, 0.72f, s) * SmoothEdge(relaxed ? 0.24f : 0.32f, 0.78f, v);
                        }
                        else if (relaxed && v >= 0.42f && c.r >= c.b * 1.10f)
                        {
                            w = SmoothEdge(0.42f, 0.85f, v) * 0.55f;
                        }
                        Color col = Color.Lerp(amberDeep, amberBright, Mathf.Clamp01(v)) * Mathf.Clamp01(w);
                        col.a = 1f;
                        outWork[y * dstW + x] = col;
                        if (w > 0.08f) litCount++;
                    }
                }
                if (litCount >= total * 0.14f) break;
            }
            return litCount;
        }

        private static int BlendMeshProjectedBioluminescence(
            string fbxAssetPath,
            int dstW,
            int dstH,
            BiolumSpec spec,
            Color[] srcPixels,
            int srcW,
            int srcH,
            Color[] work)
        {
            if (string.IsNullOrEmpty(fbxAssetPath)) return 0;

            string cleanName = GetCleanModelName(fbxAssetPath);
            string prefabLookupName = string.Equals(cleanName, "Char_E3_Sovereign_Walk", StringComparison.OrdinalIgnoreCase)
                ? "Char_E3_Sovereign_01"
                : cleanName;
            string prefabPath = $"Assets/Primordia/Prefabs/Era3/{prefabLookupName}.prefab";
            GameObject spaceRoot = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (spaceRoot == null)
                spaceRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);

            var meshEntries = new List<(Mesh mesh, Matrix4x4 toRoot)>();
            if (spaceRoot != null)
            {
                Matrix4x4 rootInv = spaceRoot.transform.worldToLocalMatrix;
                var mfs = spaceRoot.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < mfs.Length; i++)
                {
                    if (mfs[i] != null && mfs[i].sharedMesh != null && mfs[i].sharedMesh.vertexCount > 0
                        && mfs[i].sharedMesh.uv != null && mfs[i].sharedMesh.uv.Length == mfs[i].sharedMesh.vertexCount)
                        meshEntries.Add((mfs[i].sharedMesh, rootInv * mfs[i].transform.localToWorldMatrix));
                }
                var smrs = spaceRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++)
                {
                    if (smrs[i] != null && smrs[i].sharedMesh != null && smrs[i].sharedMesh.vertexCount > 0
                        && smrs[i].sharedMesh.uv != null && smrs[i].sharedMesh.uv.Length == smrs[i].sharedMesh.vertexCount)
                        meshEntries.Add((smrs[i].sharedMesh, rootInv * smrs[i].transform.localToWorldMatrix));
                }
            }
            if (meshEntries.Count == 0)
            {
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxAssetPath);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Mesh m && m.vertexCount > 0 && m.uv != null && m.uv.Length == m.vertexCount)
                        meshEntries.Add((m, Matrix4x4.identity));
                }
            }
            if (meshEntries.Count == 0) return 0;

            var xfVerts = new List<Vector3[]>(meshEntries.Count);
            var xfNorms = new List<Vector3[]>(meshEntries.Count);
            Vector3 minB = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxB = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int mi = 0; mi < meshEntries.Count; mi++)
            {
                Mesh m = meshEntries[mi].mesh;
                Matrix4x4 mat = meshEntries[mi].toRoot;
                Matrix4x4 normMat = mat.inverse.transpose;
                Vector3[] srcV = m.vertices;
                Vector3[] srcN = m.normals;
                var vArr = new Vector3[srcV.Length];
                var nArr = new Vector3[srcV.Length];
                bool hasN = srcN != null && srcN.Length == srcV.Length;
                for (int v = 0; v < srcV.Length; v++)
                {
                    Vector3 tv = mat.MultiplyPoint3x4(srcV[v]);
                    vArr[v] = tv;
                    nArr[v] = hasN ? normMat.MultiplyVector(srcN[v]).normalized : Vector3.up;
                    minB = Vector3.Min(minB, tv);
                    maxB = Vector3.Max(maxB, tv);
                }
                xfVerts.Add(vArr);
                xfNorms.Add(nArr);
            }
            Vector3 sizeB = new Vector3(
                Mathf.Max(1e-4f, maxB.x - minB.x),
                Mathf.Max(1e-4f, maxB.y - minB.y),
                Mathf.Max(1e-4f, maxB.z - minB.z));

            int total = dstW * dstH;
            bool[] hit = new bool[total];
            Color[] proj = new Color[total];
            Color gillCol = new Color(0.12f, 0.94f, 0.85f, 1f);
            Color spotCol = new Color(0.14f, 0.90f, 1.00f, 1f);
            Color spotMint = new Color(0.16f, 0.95f, 0.78f, 1f);
            Color veinCyan = new Color(0.14f, 0.88f, 1.00f, 1f);
            Color veinTeal = new Color(0.12f, 0.96f, 0.78f, 1f);

            int written = 0;
            for (int mi = 0; mi < meshEntries.Count; mi++)
            {
                Mesh m = meshEntries[mi].mesh;
                Vector3[] verts = xfVerts[mi];
                Vector3[] norms = xfNorms[mi];
                Vector2[] uvs = m.uv;
                int[] tris = m.triangles;

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector2 uv0 = new Vector2(Mathf.Repeat(uvs[i0].x, 1f), Mathf.Repeat(uvs[i0].y, 1f));
                    Vector2 uv1 = new Vector2(Mathf.Repeat(uvs[i1].x, 1f), Mathf.Repeat(uvs[i1].y, 1f));
                    Vector2 uv2 = new Vector2(Mathf.Repeat(uvs[i2].x, 1f), Mathf.Repeat(uvs[i2].y, 1f));
                    // Saltar triangulos que cruzan el seam UV
                    if (Mathf.Abs(uv0.x - uv1.x) > 0.5f || Mathf.Abs(uv1.x - uv2.x) > 0.5f || Mathf.Abs(uv0.x - uv2.x) > 0.5f) continue;
                    if (Mathf.Abs(uv0.y - uv1.y) > 0.5f || Mathf.Abs(uv1.y - uv2.y) > 0.5f || Mathf.Abs(uv0.y - uv2.y) > 0.5f) continue;

                    float p0x = uv0.x * (dstW - 1), p0y = uv0.y * (dstH - 1);
                    float p1x = uv1.x * (dstW - 1), p1y = uv1.y * (dstH - 1);
                    float p2x = uv2.x * (dstW - 1), p2y = uv2.y * (dstH - 1);

                    int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0x, Mathf.Min(p1x, p2x))), 0, dstW - 1);
                    int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0x, Mathf.Max(p1x, p2x))), 0, dstW - 1);
                    int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0y, Mathf.Min(p1y, p2y))), 0, dstH - 1);
                    int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0y, Mathf.Max(p1y, p2y))), 0, dstH - 1);

                    float denom = (p1y - p2y) * (p0x - p2x) + (p2x - p1x) * (p0y - p2y);
                    if (Mathf.Abs(denom) < 1e-4f) continue;
                    float invDenom = 1f / denom;

                    Vector3 np0 = new Vector3((verts[i0].x - minB.x) / sizeB.x, (verts[i0].y - minB.y) / sizeB.y, (verts[i0].z - minB.z) / sizeB.z);
                    Vector3 np1 = new Vector3((verts[i1].x - minB.x) / sizeB.x, (verts[i1].y - minB.y) / sizeB.y, (verts[i1].z - minB.z) / sizeB.z);
                    Vector3 np2 = new Vector3((verts[i2].x - minB.x) / sizeB.x, (verts[i2].y - minB.y) / sizeB.y, (verts[i2].z - minB.z) / sizeB.z);

                    for (int py = minY; py <= maxY; py++)
                    {
                        float fy = py + 0.5f;
                        int row = py * dstW;
                        for (int px = minX; px <= maxX; px++)
                        {
                            float fx = px + 0.5f;
                            float w0 = ((p1y - p2y) * (fx - p2x) + (p2x - p1x) * (fy - p2y)) * invDenom;
                            float w1 = ((p2y - p0y) * (fx - p2x) + (p0x - p2x) * (fy - p2y)) * invDenom;
                            float w2 = 1f - w0 - w1;
                            if (w0 < -0.02f || w1 < -0.02f || w2 < -0.02f) continue;

                            Vector3 np = np0 * w0 + np1 * w1 + np2 * w2;
                            Vector3 n = (norms[i0] * w0 + norms[i1] * w1 + norms[i2] * w2).normalized;
                            Color c = Color.black;

                            if (spec.mode == BiolumMode.MushroomGillsAndSpots)
                            {
                                // Parte inferior / laminas del sombrero en espacio Y-up real del prefab
                                float gillZone = SmoothEdge(0.38f, 0.56f, np.y) * SmoothEdge(-0.04f, -0.38f, n.y);
                                if (gillZone > 0.01f)
                                {
                                    float ang = Mathf.Atan2(np.z - 0.5f, np.x - 0.5f);
                                    float ribs = 0.62f + 0.38f * Mathf.Sin(ang * 32f + np.y * 6f);
                                    c = gillCol * (gillZone * ribs * 0.96f);
                                }

                                // Manchas organicas y borde bioluminiscente sobre toda la copa
                                float capZone = SmoothEdge(0.48f, 0.64f, np.y) * SmoothEdge(-0.12f, 0.24f, n.y);
                                if (capZone > 0.01f)
                                {
                                    float dBig = CellularDotField(np * 7.8f, 0.28f);
                                    float dSmall = CellularDotField(np * 14.2f + new Vector3(1.7f, 3.1f, 2.3f), 0.22f);
                                    float spots = Mathf.Max(dBig, dSmall * 0.88f);
                                    float rimGlow = SmoothEdge(0.48f, 0.62f, np.y) * (1f - SmoothEdge(0.62f, 0.78f, np.y)) * (1f - Mathf.Abs(n.y)) * 0.72f;
                                    Color sCol = Color.Lerp(spotMint, spotCol, Mathf.Clamp01(dBig + 0.25f));
                                    float wCap = Mathf.Clamp01((spots * 0.96f + rimGlow) * capZone);
                                    Color capEmit = sCol * wCap;
                                    c.r = Mathf.Max(c.r, capEmit.r);
                                    c.g = Mathf.Max(c.g, capEmit.g);
                                    c.b = Mathf.Max(c.b, capEmit.b);
                                }
                            }
                            else if (spec.mode == BiolumMode.CreviceVeins)
                            {
                                float ridgeA = Mathf.Abs(Mathf.Sin(np.x * 16f + Mathf.Sin(np.y * 12f + np.z * 11f) * 2.1f)
                                    * Mathf.Cos(np.z * 15f + Mathf.Sin(np.x * 11f + np.y * 9f) * 1.8f));
                                float ridgeB = Mathf.Abs(Mathf.Sin(np.y * 19f + np.x * 13f - np.z * 10f));
                                float vein = Mathf.Max(SmoothEdge(0.84f, 0.97f, ridgeA), SmoothEdge(0.90f, 0.99f, ridgeB) * 0.55f);
                                float topBoost = 0.52f + 0.48f * SmoothEdge(0.20f, 0.78f, np.y);
                                float wV = Mathf.Clamp01(vein * topBoost * 0.86f);
                                c = Color.Lerp(veinTeal, veinCyan, ridgeA) * wV;
                            }
                            else if (spec.mode == BiolumMode.SovereignCrest)
                            {
                                float dorsal = SmoothEdge(0.55f, 0.74f, np.y) * SmoothEdge(0.08f, 0.55f, n.y);
                                float spine = 1f - SmoothEdge(0.03f, 0.16f, Mathf.Abs(np.x - 0.5f));
                                float crestRibs = SmoothEdge(0.45f, 0.88f, Mathf.Sin(np.z * 26f + np.y * 8f) * 0.5f + 0.5f);
                                float edgeSeams = SmoothEdge(0.76f, 0.95f, Mathf.Abs(Mathf.Sin(np.z * 18f + np.x * 14f))) * SmoothEdge(0.48f, 0.70f, np.y);
                                float wC = Mathf.Clamp01(dorsal * (spine * 0.95f + crestRibs * 0.45f) + edgeSeams * 0.62f);
                                c = spotCol * wC;
                            }
                            else
                            {
                                // ChromaticPlusVeins fallback veins/spots
                                float ridge = Mathf.Abs(Mathf.Sin(np.x * 14f + Mathf.Cos(np.z * 11f) * 1.6f)
                                    * Mathf.Sin(np.y * 13f + np.z * 10f));
                                float dots = CellularDotField(np * 9.0f, 0.24f);
                                float wP = Mathf.Clamp01(Mathf.Max(SmoothEdge(0.74f, 0.95f, ridge) * 0.85f, dots * 0.82f));
                                c = Color.Lerp(veinTeal, veinCyan, dots) * wP;
                            }

                            int idx = row + px;
                            hit[idx] = true;
                            proj[idx].r = Mathf.Max(proj[idx].r, c.r);
                            proj[idx].g = Mathf.Max(proj[idx].g, c.g);
                            proj[idx].b = Mathf.Max(proj[idx].b, c.b);
                            proj[idx].a = 1f;
                            written++;
                        }
                    }
                }
            }

            if (written == 0) return 0;

            // 2 pases de dilatacion de bordes UV para evitar costuras oscuras
            for (int iter = 0; iter < 2; iter++)
            {
                Color[] nextProj = (Color[])proj.Clone();
                bool[] nextHit = (bool[])hit.Clone();
                for (int y = 0; y < dstH; y++)
                {
                    int row = y * dstW;
                    for (int x = 0; x < dstW; x++)
                    {
                        int idx = row + x;
                        if (hit[idx]) continue;
                        Color sum = Color.black;
                        int cnt = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = y + dy;
                            if (ny < 0 || ny >= dstH) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx;
                                if (nx < 0 || nx >= dstW) continue;
                                int ni = ny * dstW + nx;
                                if (hit[ni]) { sum += proj[ni]; cnt++; }
                            }
                        }
                        if (cnt > 0)
                        {
                            nextProj[idx] = sum / cnt;
                            nextHit[idx] = true;
                        }
                    }
                }
                proj = nextProj;
                hit = nextHit;
            }

            for (int i = 0; i < total; i++)
            {
                work[i].r = Mathf.Clamp01(Mathf.Max(work[i].r, proj[i].r));
                work[i].g = Mathf.Clamp01(Mathf.Max(work[i].g, proj[i].g));
                work[i].b = Mathf.Clamp01(Mathf.Max(work[i].b, proj[i].b));
                work[i].a = 1f;
            }
            return written;
        }

        private static float CellularDotField(Vector3 p, float radius)
        {
            Vector3 cell = new Vector3(Mathf.Floor(p.x), Mathf.Floor(p.y), Mathf.Floor(p.z));
            float best = 99f;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        Vector3 nc = cell + new Vector3(dx, dy, dz);
                        float hx = Mathf.Sin(Vector3.Dot(nc, new Vector3(127.1f, 311.7f, 74.7f))) * 43758.5453f;
                        float hy = Mathf.Sin(Vector3.Dot(nc, new Vector3(269.5f, 183.3f, 246.1f))) * 43758.5453f;
                        float hz = Mathf.Sin(Vector3.Dot(nc, new Vector3(113.5f, 271.9f, 124.6f))) * 43758.5453f;
                        Vector3 pt = nc + new Vector3(hx - Mathf.Floor(hx), hy - Mathf.Floor(hy), hz - Mathf.Floor(hz));
                        float d = Vector3.Distance(p, pt);
                        if (d < best) best = d;
                    }
                }
            }
            return 1f - SmoothEdge(radius * 0.35f, radius, best);
        }

        private static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static int EvaluateSelectiveEmissionMask(
            Color[] srcPixels,
            int srcW,
            int srcH,
            int dstW,
            int dstH,
            BiolumSpec spec,
            bool relaxed,
            Color[] outWork)
        {
            int litCount = 0;
            Color cyanNeon = new Color(0.16f, 0.86f, 1.00f, 1f);
            Color amberSoft = new Color(1.00f, 0.62f, 0.14f, 1f);

            for (int y = 0; y < dstH; y++)
            {
                float vCoord = dstH > 1 ? (y + 0.5f) / dstH : 0.5f;
                int sy = Mathf.Clamp(Mathf.FloorToInt(vCoord * srcH), 0, srcH - 1);
                for (int x = 0; x < dstW; x++)
                {
                    float uCoord = dstW > 1 ? (x + 0.5f) / dstW : 0.5f;
                    int sx = Mathf.Clamp(Mathf.FloorToInt(uCoord * srcW), 0, srcW - 1);
                    Color c = srcPixels[sy * srcW + sx];

                    Color.RGBToHSV(c, out float h, out float s, out float v);

                    float wCyan = 0f;
                    float hueMin = relaxed ? 0.41f : 0.44f;
                    float hueMax = relaxed ? 0.69f : 0.67f;
                    float satMin = relaxed ? 0.09f : 0.16f;
                    float valMin = relaxed ? 0.34f : 0.22f;
                    float coolRatio = relaxed ? 1.03f : 1.12f;

                    if (h >= hueMin && h <= hueMax && s >= satMin && v >= valMin && c.b >= c.r * coolRatio)
                    {
                        float gbAvg = (c.g + c.b) * 0.5f;
                        if (relaxed || gbAvg > c.r * 1.15f)
                        {
                            float hBell = 1f - Mathf.Clamp01(Mathf.Abs(h - 0.545f) / 0.14f);
                            float sW = SmoothEdge(satMin, Mathf.Min(0.55f, satMin + 0.28f), s);
                            float vW = SmoothEdge(valMin, Mathf.Min(0.85f, valMin + 0.38f), v);
                            wCyan = Mathf.Clamp01(sW * vW * (0.45f + 0.55f * hBell));
                        }
                    }

                    if (relaxed && wCyan < 0.08f && spec.allowBrightAccentFallback)
                    {
                        if (v >= 0.64f && c.b >= c.r * 0.90f && c.g >= c.r * 0.88f)
                        {
                            wCyan = SmoothEdge(0.64f, 0.90f, v) * 0.65f;
                        }
                    }

                    float wAmber = 0f;
                    if (spec.includeWarmAmber && h >= 0.055f && h <= 0.15f && s >= (relaxed ? 0.36f : 0.48f) && v >= (relaxed ? 0.38f : 0.45f))
                    {
                        if (c.r > c.b * 1.45f && c.g > c.b * 1.10f)
                        {
                            float sA = SmoothEdge(0.36f, 0.72f, s);
                            float vA = SmoothEdge(0.38f, 0.80f, v);
                            wAmber = Mathf.Clamp01(sA * vA) * 0.78f;
                        }
                    }

                    Color res = cyanNeon * wCyan + amberSoft * wAmber;
                    res.r = Mathf.Clamp01(res.r);
                    res.g = Mathf.Clamp01(res.g);
                    res.b = Mathf.Clamp01(res.b);
                    res.a = 1f;
                    outWork[y * dstW + x] = res;

                    if (Mathf.Max(wCyan, wAmber) > 0.08f)
                        litCount++;
                }
            }
            return litCount;
        }

        private static int EvaluateLocalVeinAccentMask(
            Color[] srcPixels,
            int srcW,
            int srcH,
            int dstW,
            int dstH,
            string cleanName,
            Color[] outWork)
        {
            int total = dstW * dstH;
            Color[] dsCols = new Color[total];
            float[] lum = new float[total];
            for (int y = 0; y < dstH; y++)
            {
                float vCoord = dstH > 1 ? (y + 0.5f) / dstH : 0.5f;
                int sy = Mathf.Clamp(Mathf.FloorToInt(vCoord * srcH), 0, srcH - 1);
                for (int x = 0; x < dstW; x++)
                {
                    float uCoord = dstW > 1 ? (x + 0.5f) / dstW : 0.5f;
                    int sx = Mathf.Clamp(Mathf.FloorToInt(uCoord * srcW), 0, srcW - 1);
                    Color c = srcPixels[sy * srcW + sx];
                    dsCols[y * dstW + x] = c;
                    lum[y * dstW + x] = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                }
            }

            // Separable 13x13 box blur (radius 6) in O(N) for local vein contrast
            const int radius = 6;
            float[] tmpH = new float[total];
            float[] localAvg = new float[total];
            for (int y = 0; y < dstH; y++)
            {
                int row = y * dstW;
                float sum = 0f;
                for (int k = -radius; k <= radius; k++)
                    sum += lum[row + Mathf.Clamp(k, 0, dstW - 1)];
                for (int x = 0; x < dstW; x++)
                {
                    tmpH[row + x] = sum / (radius * 2 + 1);
                    int subX = Mathf.Clamp(x - radius, 0, dstW - 1);
                    int addX = Mathf.Clamp(x + radius + 1, 0, dstW - 1);
                    sum += lum[row + addX] - lum[row + subX];
                }
            }
            for (int x = 0; x < dstW; x++)
            {
                float sum = 0f;
                for (int k = -radius; k <= radius; k++)
                    sum += tmpH[Mathf.Clamp(k, 0, dstH - 1) * dstW + x];
                for (int y = 0; y < dstH; y++)
                {
                    localAvg[y * dstW + x] = sum / (radius * 2 + 1);
                    int subY = Mathf.Clamp(y - radius, 0, dstH - 1);
                    int addY = Mathf.Clamp(y + radius + 1, 0, dstH - 1);
                    sum += tmpH[addY * dstW + x] - tmpH[subY * dstW + x];
                }
            }

            bool isMite = string.Equals(cleanName, "Char_E3_SymbioticMite_01", StringComparison.OrdinalIgnoreCase);
            Color cyanNeon = new Color(0.16f, 0.86f, 1.00f, 1f);
            int litCount = 0;

            for (int i = 0; i < total; i++)
            {
                Color c = dsCols[i];
                float l = lum[i];
                float diff = l - localAvg[i];
                float wCyan = 0f;

                if (isMite)
                {
                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    if (h >= 0.34f && h <= 0.70f && s >= 0.10f && v >= 0.24f && (c.g > c.r * 1.08f || c.b > c.r * 1.04f))
                    {
                        float hBell = 1f - Mathf.Clamp01(Mathf.Abs(h - 0.52f) / 0.19f);
                        wCyan = Mathf.Clamp01(SmoothEdge(0.10f, 0.42f, s) * SmoothEdge(0.24f, 0.58f, v) * (0.45f + 0.55f * hBell));
                    }
                    if (wCyan < 0.15f && diff >= 0.055f && l >= 0.32f && c.b >= c.r * 0.75f)
                    {
                        wCyan = Mathf.Max(wCyan, SmoothEdge(0.055f, 0.16f, diff) * SmoothEdge(0.30f, 0.62f, l));
                    }
                }
                else
                {
                    if (diff >= 0.042f && l >= 0.24f && (c.b >= c.r * 0.60f || c.g >= c.r * 0.85f))
                    {
                        wCyan = SmoothEdge(0.042f, 0.12f, diff) * SmoothEdge(0.22f, 0.40f, l);
                    }
                }

                Color res = cyanNeon * Mathf.Clamp01(wCyan);
                res.a = 1f;
                outWork[i] = res;
                if (wCyan > 0.08f)
                    litCount++;
            }

            return litCount;
        }

        [MenuItem("Primordia/Fase 0/Rehornear EmissionMask Truffle y Mite")]
        public static void RebakeTruffleAndMiteEmissionMaps()
        {
            string[] masksToDelete =
            {
                "Assets/Primordia/Models/Era3/Pickup_E3_TruffleBulb_01/Pickup_E3_TruffleBulb_01/Pickup_E3_TruffleBulb_01_EmissionMask.png",
                "Assets/Primordia/Models/Era3/Char_E3_SymbioticMite_01/Char_E3_SymbioticMite_01/Char_E3_SymbioticMite_01_EmissionMask.png"
            };
            for (int i = 0; i < masksToDelete.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(masksToDelete[i]) != null)
                    AssetDatabase.DeleteAsset(masksToDelete[i]);
            }

            string[] fbxPaths =
            {
                "Assets/Primordia/Models/Era3/Pickup_E3_TruffleBulb_01/Pickup_E3_TruffleBulb_01.fbx",
                "Assets/Primordia/Models/Era3/Char_E3_SymbioticMite_01/Char_E3_SymbioticMite_01.fbx"
            };
            for (int i = 0; i < fbxPaths.Length; i++)
            {
                ConfigureAndBindUrpMaterials(fbxPaths[i]);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PrimordiaModelPostprocessor] RebakeTruffleAndMiteEmissionMaps DONE.");
        }

        private static Texture2D LoadRawTextureFromDisk(string fullPath, bool linear = true)
        {
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                return null;

            byte[] bytes = File.ReadAllBytes(fullPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
            if (!ImageConversion.LoadImage(tex, bytes, false))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                return null;
            }
            return tex;
        }

        private static string ToAssetPath(string projectRoot, string fullPath)
        {
            string normRoot = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string normFile = Path.GetFullPath(fullPath);
            if (normFile.StartsWith(normRoot, StringComparison.OrdinalIgnoreCase))
                return normFile.Substring(normRoot.Length).Replace('\\', '/');
            return normFile.Replace('\\', '/');
        }

        [MenuItem("Primordia/Fase 0/Vincular Texturas Terreno y Horizonte Era3")]
        public static void BindEra3EnvironmentAssets()
        {
            const string terrainFolder = "Assets/Primordia/Textures/Era3Terrain";
            if (AssetDatabase.IsValidFolder(terrainFolder))
            {
                string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { terrainFolder });
                for (int i = 0; i < texGuids.Length; i++)
                {
                    string texPath = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                    AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
                }
            }

            EnsureAllPrimordiaShadersAlwaysIncluded();

            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Primordia/Materials/Mat_MycelialTerrain.mat");
            if (terrainMat != null)
            {
                Shader terrainShader = Shader.Find("Primordia/MycelialTerrain");
                if (terrainShader != null && terrainMat.shader != terrainShader)
                    terrainMat.shader = terrainShader;

                Texture2D soilA = FindEra3TerrainTexture("Tex_E3_Soil_Albedo");
                Texture2D soilN = FindEra3TerrainTexture("Tex_E3_Soil_Normal");
                Texture2D soilR = FindEra3TerrainTexture("Tex_E3_Soil_Roughness");
                Texture2D mossA = FindEra3TerrainTexture("Tex_E3_Moss_Albedo");
                Texture2D mossN = FindEra3TerrainTexture("Tex_E3_Moss_Normal");
                Texture2D mossR = FindEra3TerrainTexture("Tex_E3_Moss_Roughness");
                Texture2D acidA = FindEra3TerrainTexture("Tex_E3_AcidMud_Albedo");
                Texture2D acidN = FindEra3TerrainTexture("Tex_E3_AcidMud_Normal");
                Texture2D acidR = FindEra3TerrainTexture("Tex_E3_AcidMud_Roughness");
                Texture2D ashA = FindEra3TerrainTexture("Tex_E3_AshRock_Albedo");
                Texture2D ashN = FindEra3TerrainTexture("Tex_E3_AshRock_Normal");
                Texture2D ashR = FindEra3TerrainTexture("Tex_E3_AshRock_Roughness");

                if (soilA != null) { terrainMat.SetTexture("_SoilAlbedo", soilA); terrainMat.SetTexture("_BaseMap", soilA); }
                if (soilN != null) { terrainMat.SetTexture("_SoilNormal", soilN); terrainMat.SetTexture("_BumpMap", soilN); }
                if (soilR != null) terrainMat.SetTexture("_SoilRoughness", soilR);
                if (mossA != null) terrainMat.SetTexture("_MossAlbedo", mossA);
                if (mossN != null) terrainMat.SetTexture("_MossNormal", mossN);
                if (mossR != null) terrainMat.SetTexture("_MossRoughness", mossR);
                if (acidA != null) terrainMat.SetTexture("_AcidAlbedo", acidA);
                if (acidN != null) terrainMat.SetTexture("_AcidNormal", acidN);
                if (acidR != null) terrainMat.SetTexture("_AcidRoughness", acidR);
                if (ashA != null) terrainMat.SetTexture("_AshAlbedo", ashA);
                if (ashN != null) terrainMat.SetTexture("_AshNormal", ashN);
                if (ashR != null) terrainMat.SetTexture("_AshRoughness", ashR);
                EditorUtility.SetDirty(terrainMat);
            }

            var registry = AssetDatabase.LoadAssetAtPath<Primordia.Core.Era3AssetRegistry>(Primordia.Core.Era3AssetRegistry.AssetFilePath);
            if (registry != null)
            {
                Texture2D backdropTex = FindEra3TerrainTexture("Tex_E3_BackdropPanorama");
                Shader backdropSh = Shader.Find("Primordia/EraBackdropSilhouette");
                if (backdropTex != null) registry.backdropPanorama = backdropTex;
                if (backdropSh != null) registry.backdropSilhouetteShader = backdropSh;
                EditorUtility.SetDirty(registry);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Texture2D FindEra3TerrainTexture(string baseName)
        {
            string png = $"Assets/Primordia/Textures/Era3Terrain/{baseName}.png";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            if (tex != null) return tex;

            string jpg = $"Assets/Primordia/Textures/Era3Terrain/{baseName}.jpg";
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(jpg);
            if (tex != null) return tex;

            string jpeg = $"Assets/Primordia/Textures/Era3Terrain/{baseName}.jpeg";
            return AssetDatabase.LoadAssetAtPath<Texture2D>(jpeg);
        }

        private static void EnsureAllPrimordiaShadersAlwaysIncluded()
        {
            UnityEngine.Object gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            if (gs == null) return;

            var so = new SerializedObject(gs);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null || !arr.isArray) return;

            var existing = new HashSet<Shader>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                Shader s = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s != null) existing.Add(s);
            }

            string[] shaderGuids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Primordia/Shaders" });
            bool changed = false;
            for (int i = 0; i < shaderGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(shaderGuids[i]);
                Shader sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh != null && !existing.Contains(sh))
                {
                    int idx = arr.arraySize;
                    arr.InsertArrayElementAtIndex(idx);
                    arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    existing.Add(sh);
                    changed = true;
                }
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        public static void EnsureAssetFolder(string assetFolderPath)
        {
            string norm = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(norm))
                return;

            string[] parts = norm.Split('/');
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
