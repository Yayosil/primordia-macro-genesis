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

            importer.maxTextureSize = 1024;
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
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.compressionQuality = 50;
            importer.SetPlatformTextureSettings(android);

            var ios = importer.GetPlatformTextureSettings("iPhone");
            ios.name = "iPhone";
            ios.overridden = true;
            ios.maxTextureSize = 1024;
            ios.format = TextureImporterFormat.ASTC_6x6;
            ios.compressionQuality = 50;
            importer.SetPlatformTextureSettings(ios);

            var standalone = importer.GetPlatformTextureSettings("Standalone");
            standalone.name = "Standalone";
            standalone.overridden = true;
            standalone.maxTextureSize = 1024;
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
                ConfigureUrpLitMaterial(urpMat, urpLit, baseTex, normalTex, metSmoothTex, hasMetallic, emissionTex);
                EditorUtility.SetDirty(urpMat);

                for (int i = 0; i < existingMatPaths.Count; i++)
                {
                    string extraMatPath = existingMatPaths[i];
                    if (string.Equals(extraMatPath, urpMatPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    Material extraMat = AssetDatabase.LoadAssetAtPath<Material>(extraMatPath);
                    if (extraMat != null)
                    {
                        ConfigureUrpLitMaterial(extraMat, urpLit, baseTex, normalTex, metSmoothTex, hasMetallic, emissionTex);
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

        private static void ConfigureUrpLitMaterial(
            Material mat,
            Shader urpLit,
            Texture2D baseTex,
            Texture2D normalTex,
            Texture2D metSmoothTex,
            bool hasMetallic,
            Texture2D emissionTex)
        {
            if (mat.shader != urpLit)
                mat.shader = urpLit;

            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTexture("_MainTex", baseTex);
            mat.enableInstancing = true;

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
                mat.SetFloat("_Smoothness", 0.35f);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (emissionTex != null)
            {
                mat.SetTexture("_EmissionMap", emissionTex);
                // Tope estricto bajo Bloom.threshold = 1.25 (ART_BIBLE)
                mat.SetColor("_EmissionColor", new Color(1.05f, 1.05f, 1.05f, 1f));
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

        private static Texture2D LoadRawTextureFromDisk(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                return null;

            byte[] bytes = File.ReadAllBytes(fullPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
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
