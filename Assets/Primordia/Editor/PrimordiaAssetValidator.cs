using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Primordia.Editor
{
    /// <summary>
    /// Validador Fase 0: audita modelos externos .FBX de Era 3 (triángulos, rig, bounds, URP Lit, texturas 1K/ASTC)
    /// y genera los prefabs limpios con pivote en Y=0 en Assets/Primordia/Prefabs/Era3/.
    /// </summary>
    public static class PrimordiaAssetValidator
    {
        private const string Era3ModelsRoot = "Assets/Primordia/Models/Era3";
        private const string Era3PrefabsRoot = "Assets/Primordia/Prefabs/Era3";
        private const int PropTriBudget = 6500;
        private const int CharTriBudget = 16500;

        [MenuItem("Primordia/Fase 0/Auditar y Generar Prefabs Era3")]
        public static void RunMenuAuditAndGenerate()
        {
            AuditAndGenerateEra3Prefabs();
        }

        public static string AuditAndGenerateEra3Prefabs()
        {
            PrimordiaModelPostprocessor.EnsureAssetFolder(Era3PrefabsRoot);

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string fullModelsRoot = Path.Combine(projectRoot, Era3ModelsRoot.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(fullModelsRoot))
            {
                string missing = $"[PrimordiaAssetValidator] No existe el directorio {Era3ModelsRoot}.";
                Debug.LogError(missing);
                return missing;
            }

            string[] fbxFullPaths = Directory.GetFiles(fullModelsRoot, "*.fbx", SearchOption.AllDirectories);
            Array.Sort(fbxFullPaths, StringComparer.OrdinalIgnoreCase);

            var sb = new StringBuilder();
            sb.AppendLine("=== PRIMORDIA FASE 0 — AUDITORÍA DE ACTIVOS ERA 3 ===");

            for (int i = 0; i < fbxFullPaths.Length; i++)
            {
                string fbxAssetPath = ToAssetPath(projectRoot, fbxFullPaths[i]);
                string modelReport = AuditAndBuildSingleModel(fbxAssetPath, projectRoot);
                sb.AppendLine(modelReport);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string finalReport = sb.ToString();
            Debug.Log(finalReport);
            return finalReport;
        }

        private static string AuditAndBuildSingleModel(string fbxAssetPath, string projectRoot)
        {
            string cleanName = PrimordiaModelPostprocessor.GetCleanModelName(fbxAssetPath);
            bool isProp = cleanName.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase);
            int budget = isProp ? PropTriBudget : CharTriBudget;

            string modelDir = Path.GetDirectoryName(fbxAssetPath)?.Replace('\\', '/') ?? Era3ModelsRoot;

            // 1. Reimportar texturas bajo la carpeta del modelo para asegurar ASTC 1K + NormalMap + mipmaps/streaming
            string fullModelDir = Path.Combine(projectRoot, modelDir.Replace('/', Path.DirectorySeparatorChar));
            var texPaths = new List<string>();
            if (Directory.Exists(fullModelDir))
            {
                string[] allFiles = Directory.GetFiles(fullModelDir, "*.*", SearchOption.AllDirectories);
                Array.Sort(allFiles, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < allFiles.Length; i++)
                {
                    string ext = Path.GetExtension(allFiles[i]).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga")
                    {
                        string texAssetPath = ToAssetPath(projectRoot, allFiles[i]);
                        AssetDatabase.ImportAsset(texAssetPath, ImportAssetOptions.ForceUpdate);
                        texPaths.Add(texAssetPath);
                    }
                }
            }

            // 2. Reimportar FBX y vincular material URP Lit con mapas PBR
            AssetDatabase.ImportAsset(fbxAssetPath, ImportAssetOptions.ForceUpdate);
            PrimordiaModelPostprocessor.ConfigureAndBindUrpMaterials(fbxAssetPath);

            // Releer lista de texturas por si se generó *_MetallicSmoothness.png
            texPaths.Clear();
            if (Directory.Exists(fullModelDir))
            {
                string[] allFiles = Directory.GetFiles(fullModelDir, "*.*", SearchOption.AllDirectories);
                Array.Sort(allFiles, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < allFiles.Length; i++)
                {
                    string ext = Path.GetExtension(allFiles[i]).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga")
                        texPaths.Add(ToAssetPath(projectRoot, allFiles[i]));
                }
            }

            // Verificar configuración de texturas (1K, mipmaps, streaming, ASTC_6x6, Standalone)
            bool allTexMobileAstc1K = texPaths.Count > 0;
            bool allTexStandalone1K = texPaths.Count > 0;
            bool normalMarkedAsNormal = false;
            for (int i = 0; i < texPaths.Count; i++)
            {
                var ti = AssetImporter.GetAtPath(texPaths[i]) as TextureImporter;
                if (ti == null)
                    continue;

                var and = ti.GetPlatformTextureSettings("Android");
                var ios = ti.GetPlatformTextureSettings("iPhone");
                var std = ti.GetPlatformTextureSettings("Standalone");

                if (!ti.mipmapEnabled || !ti.streamingMipmaps || ti.maxTextureSize > 1024
                    || !and.overridden || and.maxTextureSize > 1024 || and.format != TextureImporterFormat.ASTC_6x6
                    || !ios.overridden || ios.maxTextureSize > 1024 || ios.format != TextureImporterFormat.ASTC_6x6)
                {
                    allTexMobileAstc1K = false;
                }

                if (!std.overridden || std.maxTextureSize > 1024)
                    allTexStandalone1K = false;

                if (ti.textureType == TextureImporterType.NormalMap)
                    normalMarkedAsNormal = true;
            }

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            if (fbxAsset == null)
                return $"[{cleanName}] ERROR: No se pudo cargar el GameObject del FBX en {fbxAssetPath}.";

            GameObject prefabRoot = null;
            GameObject fbxInstance = null;
            try
            {
                fbxInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                fbxInstance.transform.position = Vector3.zero;
                fbxInstance.transform.rotation = Quaternion.identity;
                fbxInstance.transform.localScale = Vector3.one;

                int totalTris = CountTriangles(fbxInstance);
                bool overBudget = totalTris > budget;
                if (overBudget)
                {
                    Debug.LogWarning($"[PrimordiaAssetValidator] {cleanName} excede presupuesto ({totalTris} > {budget} tris).");
                }

                // Auditar rig / huesos
                SkinnedMeshRenderer[] skinned = fbxInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                int boneCount = 0;
                for (int i = 0; i < skinned.Length; i++)
                {
                    if (skinned[i].bones != null)
                        boneCount += skinned[i].bones.Length;
                }

                Avatar fbxAvatar = FindAvatarAsset(fbxAssetPath);
                bool hasRig = skinned.Length > 0 && boneCount > 0;
                if (!isProp && !hasRig)
                {
                    Debug.LogWarning($"[PrimordiaAssetValidator] {cleanName}.fbx importado como malla estática sin SkinnedMeshRenderer ni huesos (requiere reexportar desde Tripo3D con rigging para animación).");
                }

                // Auditar materiales URP Lit y mapas
                Renderer[] renderers = fbxInstance.GetComponentsInChildren<Renderer>(true);
                bool allUrpLit = renderers.Length > 0;
                int matCount = 0;
                var boundInfo = new HashSet<string>();
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material[] mats = renderers[r].sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        allUrpLit = false;
                        continue;
                    }

                    for (int m = 0; m < mats.Length; m++)
                    {
                        matCount++;
                        Material mat = mats[m];
                        if (mat == null || mat.shader == null || mat.shader.name != "Universal Render Pipeline/Lit")
                        {
                            allUrpLit = false;
                            continue;
                        }

                        if (mat.GetTexture("_BaseMap") != null) boundInfo.Add("BaseMap");
                        if (mat.GetTexture("_BumpMap") != null) boundInfo.Add("NormalMap");
                        if (mat.GetTexture("_MetallicGlossMap") != null) boundInfo.Add("MetallicGlossMap");
                        if (mat.GetTexture("_EmissionMap") != null) boundInfo.Add("EmissionMap");
                    }
                }

                Bounds rawBounds = ComputeCombinedBounds(renderers);

                // Construir prefab limpio con pivote base en Y = 0 y rotación horizontal automática para Char_* verticales
                string prefabPath = $"{Era3PrefabsRoot}/{cleanName}.prefab";
                Quaternion visualLocalRot = Quaternion.identity;
                GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (existingPrefab != null)
                {
                    Transform existingVisual = existingPrefab.transform.Find("Visual");
                    if (existingVisual != null && Quaternion.Angle(existingVisual.localRotation, Quaternion.identity) > 0.1f)
                        visualLocalRot = existingVisual.localRotation;
                }
                if (Quaternion.Angle(visualLocalRot, Quaternion.identity) <= 0.1f
                    && !isProp
                    && rawBounds.size.y > Mathf.Max(rawBounds.size.x, rawBounds.size.z) * 1.4f)
                {
                    visualLocalRot = Quaternion.Euler(-90f, 0f, 0f);
                }

                prefabRoot = new GameObject(cleanName);
                prefabRoot.transform.position = Vector3.zero;
                prefabRoot.transform.rotation = Quaternion.identity;
                prefabRoot.transform.localScale = Vector3.one;

                fbxInstance.name = "Visual";
                fbxInstance.transform.SetParent(prefabRoot.transform, false);
                fbxInstance.transform.localRotation = visualLocalRot;
                fbxInstance.transform.localScale = Vector3.one;
                fbxInstance.transform.localPosition = Vector3.zero;

                Renderer[] postRenderers = prefabRoot.GetComponentsInChildren<Renderer>(true);
                Bounds rotBounds = ComputeCombinedBounds(postRenderers);
                fbxInstance.transform.localPosition = new Vector3(-rotBounds.center.x, -rotBounds.min.y, -rotBounds.center.z);
                Bounds postBounds = ComputeCombinedBounds(postRenderers);

                CapsuleCollider col = prefabRoot.AddComponent<CapsuleCollider>();
                string colliderDesc;
                if (isProp)
                {
                    float r = Mathf.Max(0.15f, Mathf.Max(postBounds.size.x, postBounds.size.z) * 0.35f);
                    float h = Mathf.Max(r * 2f, postBounds.size.y);
                    col.direction = 1;
                    col.radius = r;
                    col.height = h;
                    col.center = new Vector3(postBounds.center.x, postBounds.center.y, postBounds.center.z);
                    colliderDesc = $"CapsuleCollider(dir=Y, r={r:F2}, h={h:F2})";
                }
                else
                {
                    Vector3 s = postBounds.size;
                    int dir = 1;
                    float major = s.y;
                    float minorA = s.x;
                    float minorB = s.z;
                    if (s.x >= s.y && s.x >= s.z)
                    {
                        dir = 0; major = s.x; minorA = s.y; minorB = s.z;
                    }
                    else if (s.z >= s.y && s.z >= s.x)
                    {
                        dir = 2; major = s.z; minorA = s.x; minorB = s.y;
                    }

                    float r = Mathf.Max(0.12f, (minorA + minorB) * 0.25f);
                    float h = Mathf.Max(r * 2f, major);
                    col.direction = dir;
                    col.radius = r;
                    col.height = h;
                    col.center = postBounds.center;
                    colliderDesc = $"CapsuleCollider(dir={(dir == 0 ? "X" : (dir == 1 ? "Y" : "Z"))}, r={r:F2}, h={h:F2})";

                    if (fbxAvatar != null && fbxAvatar.isValid)
                    {
                        Animator anim = prefabRoot.AddComponent<Animator>();
                        anim.avatar = fbxAvatar;
                        anim.applyRootMotion = false;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);

                string budgetTag = overBudget ? $"OVER_BUDGET (>{budget})" : $"OK (<={budget})";
                string rigTag = isProp
                    ? "Prop_Static (None)"
                    : (hasRig ? $"Rigged (Skinned={skinned.Length}, Bones={boneCount}, Avatar={(fbxAvatar != null ? fbxAvatar.name : "none")})"
                              : "ESTATICA_SIN_HUESOS (Skinned=0, Bones=0 -> Reexportar Tripo3D)");

                return string.Format(
                    "ASSET={0} | Tris={1} [{2}] | URPLit={3} (Mats={4}, Maps={5}, NormalType={6}) | Tex1K_ASTC6x6={7} | Standalone1K={8} | Rig={9} | PrefabBounds={10:F2}x{11:F2}x{12:F2}m (rot={13} -> prefabMinY={14:F3}) | Collider={15} | Prefab={16}",
                    cleanName,
                    totalTris,
                    budgetTag,
                    allUrpLit,
                    matCount,
                    string.Join("+", boundInfo),
                    normalMarkedAsNormal,
                    allTexMobileAstc1K,
                    allTexStandalone1K,
                    rigTag,
                    postBounds.size.x,
                    postBounds.size.y,
                    postBounds.size.z,
                    visualLocalRot.eulerAngles,
                    postBounds.min.y,
                    colliderDesc,
                    prefabPath);
            }
            finally
            {
                if (prefabRoot != null)
                    UnityEngine.Object.DestroyImmediate(prefabRoot);
                else if (fbxInstance != null)
                    UnityEngine.Object.DestroyImmediate(fbxInstance);
            }
        }

        private static int CountTriangles(GameObject root)
        {
            int tris = 0;
            MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i].sharedMesh != null)
                    tris += mfs[i].sharedMesh.triangles.Length / 3;
            }

            SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i].sharedMesh != null)
                    tris += smrs[i].sharedMesh.triangles.Length / 3;
            }
            return tris;
        }

        private static Avatar FindAvatarAsset(string fbxAssetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxAssetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Avatar av)
                    return av;
            }
            return null;
        }

        private static Bounds ComputeCombinedBounds(Renderer[] renderers)
        {
            if (renderers == null || renderers.Length == 0)
                return new Bounds(Vector3.zero, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static string ToAssetPath(string projectRoot, string fullPath)
        {
            string normRoot = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string normFile = Path.GetFullPath(fullPath);
            if (normFile.StartsWith(normRoot, StringComparison.OrdinalIgnoreCase))
                return normFile.Substring(normRoot.Length).Replace('\\', '/');
            return normFile.Replace('\\', '/');
        }
    }
}
