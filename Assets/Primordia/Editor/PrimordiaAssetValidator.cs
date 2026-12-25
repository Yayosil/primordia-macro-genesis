using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Primordia.Core;
using Primordia.Visuals;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Primordia.Editor
{
    /// <summary>
    /// Validador Fase 0: audita modelos externos .FBX de Era 3 (triángulos, rig, bounds, URP Lit, texturas 1K/ASTC)
    /// y genera los prefabs limpios con pivote en Y=0 en Assets/Primordia/Prefabs/Era3/ y su registro en Resources.
    /// </summary>
    public static class PrimordiaAssetValidator
    {
        private const string Era3ModelsRoot = "Assets/Primordia/Models/Era3";
        private const string Era3PrefabsRoot = "Assets/Primordia/Prefabs/Era3";
        private const string Era3AnimationsRoot = "Assets/Primordia/Animations/Era3";
        private const int PropTriBudget = 6500;
        private const int PickupTriBudget = 3500;
        private const int CharTriBudget = 16500;

        private sealed class HybridAnimEntry
        {
            public string subjectKey;
            public string fbxAssetPath;
            public Avatar avatar;
            public AnimationClip walkClip;
            public AnimatorController controller;
        }

        // Correcciones explícitas verificadas si algún activo de Tripo3D requiere rotación fija adicional.
        private static readonly Dictionary<string, Vector3> ExplicitVisualEulerOverrides =
            new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase)
            {
                // Head_0 en Isopod queda en -Z con +90Y; -90Y alinea Head_0 hacia +Z
                ["Char_E3_ArmoredIsopod_01"] = new Vector3(0f, -90f, 0f),
                // Artrópodo marrón JumpingAmphipod con heurística +90Y queda mirando a -Z; -90Y alinea cabeza y antenas hacia +Z
                ["Char_E3_JumpingAmphipod_01"] = new Vector3(0f, -90f, 0f),
                // MotherNode Z-up Blender -> -90X coloca las raíces abajo (Y=0) y las láminas/cúpulas fúngicas hacia +Y
                ["Prop_E3_MotherNode_01"] = new Vector3(-90f, 0f, 0f),
                // AshArachnid ya trae cabeza/ojos/colmillos hacia +Z y abdomen hacia -Z; (0,0,0) evita giro heuristico
                ["Char_E3_AshArachnid_01"] = Vector3.zero
            };

        [MenuItem("Primordia/Fase 0/Auditar y Generar Prefabs Era3")]
        public static void RunMenuAuditAndGenerate()
        {
            AuditAndGenerateEra3Prefabs();
        }

        public static string AuditAndGenerateEra3Prefabs()
        {
            PrimordiaModelPostprocessor.EnsureAssetFolder(Era3PrefabsRoot);
            PrimordiaModelPostprocessor.EnsureAssetFolder(Era3AnimationsRoot);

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

            var regularFbxPaths = new List<string>(fbxFullPaths.Length);
            var animFbxPaths = new List<string>(4);
            for (int i = 0; i < fbxFullPaths.Length; i++)
            {
                string assetPath = ToAssetPath(projectRoot, fbxFullPaths[i]);
                if (PrimordiaModelPostprocessor.IsAnimationSourceAsset(assetPath))
                    animFbxPaths.Add(assetPath);
                else
                    regularFbxPaths.Add(assetPath);
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== PRIMORDIA FASE 0 — AUDITORÍA DE ACTIVOS ERA 3 ===");

            var hybridMap = new Dictionary<string, HybridAnimEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < animFbxPaths.Count; i++)
            {
                string animReport = ProcessAnimationSourceFbx(animFbxPaths[i], projectRoot, hybridMap);
                sb.AppendLine(animReport);
            }

            for (int i = 0; i < regularFbxPaths.Count; i++)
            {
                string modelReport = AuditAndBuildSingleModel(regularFbxPaths[i], projectRoot, hybridMap);
                sb.AppendLine(modelReport);
            }

            string registryStatus = PopulateEra3AssetRegistry();
            sb.AppendLine(registryStatus);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string finalReport = sb.ToString();
            Debug.Log(finalReport);
            return finalReport;
        }

        private static string ExtractHybridSubjectKey(string cleanName)
        {
            if (cleanName.IndexOf("Sovereign", StringComparison.OrdinalIgnoreCase) >= 0) return "Sovereign";
            return null;
        }

        private static string ProcessAnimationSourceFbx(
            string fbxAssetPath,
            string projectRoot,
            Dictionary<string, HybridAnimEntry> hybridMap)
        {
            string cleanName = PrimordiaModelPostprocessor.GetCleanModelName(fbxAssetPath);
            string modelDir = Path.GetDirectoryName(fbxAssetPath)?.Replace('\\', '/') ?? Era3ModelsRoot;
            ReimportFolderTextures(projectRoot, modelDir);

            var importer = AssetImporter.GetAtPath(fbxAssetPath) as ModelImporter;
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.SaveAndReimport();

                if (PrimordiaModelPostprocessor.ConfigureLoopingInPlaceClips(importer, "Walk"))
                    importer.SaveAndReimport();
            }

            PrimordiaModelPostprocessor.ConfigureAndBindUrpMaterials(fbxAssetPath);

            Avatar av = FindAvatarAsset(fbxAssetPath);
            AnimationClip walkClip = FindPrimaryAnimationClip(fbxAssetPath);
            string subjectKey = ExtractHybridSubjectKey(cleanName);

            AnimatorController controller = null;
            if (!string.IsNullOrEmpty(subjectKey) && walkClip != null)
            {
                string ctrlPath = $"{Era3AnimationsRoot}/AC_E3_{subjectKey}.controller";
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
                if (controller == null)
                    controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                for (int s = sm.states.Length - 1; s >= 0; s--)
                    sm.RemoveState(sm.states[s].state);

                AnimatorState walkState = sm.AddState("Walk");
                walkState.motion = walkClip;
                walkState.writeDefaultValues = true;
                sm.defaultState = walkState;
                EditorUtility.SetDirty(controller);

                hybridMap[subjectKey] = new HybridAnimEntry
                {
                    subjectKey = subjectKey,
                    fbxAssetPath = fbxAssetPath,
                    avatar = av,
                    walkClip = walkClip,
                    controller = controller
                };
            }

            int curveCount = walkClip != null ? AnimationUtility.GetCurveBindings(walkClip).Length : 0;
            return $"ANIM_SRC={cleanName} | Avatar={(av != null && av.isValid ? av.name : "NONE")} | Clip={(walkClip != null ? walkClip.name : "NONE")} (len={(walkClip != null ? walkClip.length : 0f):F2}s, loop={(walkClip != null && walkClip.isLooping)}, curves={curveCount}) | Controller={(controller != null ? controller.name : "NONE")}";
        }

        private static AnimationClip FindPrimaryAnimationClip(string fbxAssetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxAssetPath);
            AnimationClip fallback = null;
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(clip.name, "Walk", StringComparison.OrdinalIgnoreCase))
                        return clip;
                    if (fallback == null) fallback = clip;
                }
            }
            return fallback;
        }

        private static float MeasureClipCompatibilityRatio(AnimationClip clip, GameObject rootInstance)
        {
            if (clip == null || rootInstance == null) return 0f;
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            var uniquePaths = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < bindings.Length; i++)
            {
                if (!string.IsNullOrEmpty(bindings[i].path))
                    uniquePaths.Add(bindings[i].path);
            }
            if (uniquePaths.Count == 0) return 0f;

            int matched = 0;
            foreach (string p in uniquePaths)
            {
                if (rootInstance.transform.Find(p) != null)
                    matched++;
            }
            return matched / (float)uniquePaths.Count;
        }

        private static List<string> ReimportFolderTextures(string projectRoot, string modelDir)
        {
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
            return texPaths;
        }

        private static string AuditAndBuildSingleModel(
            string fbxAssetPath,
            string projectRoot,
            Dictionary<string, HybridAnimEntry> hybridMap)
        {
            string cleanName = PrimordiaModelPostprocessor.GetCleanModelName(fbxAssetPath);
            bool isProp = cleanName.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase);
            bool isPickup = cleanName.StartsWith("Pickup_", StringComparison.OrdinalIgnoreCase);
            bool isStaticModel = isProp || isPickup;
            bool isSymbioticMite = string.Equals(cleanName, "Char_E3_SymbioticMite_01", StringComparison.OrdinalIgnoreCase);
            bool isEventProp = string.Equals(cleanName, "Prop_E3_MutagenicRelic_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_SporePod_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_AmberResin_01", StringComparison.OrdinalIgnoreCase);
            int budget = isPickup ? PickupTriBudget : (isProp ? PropTriBudget : CharTriBudget);

            string modelDir = Path.GetDirectoryName(fbxAssetPath)?.Replace('\\', '/') ?? Era3ModelsRoot;

            // 1. Reimportar texturas bajo la carpeta del modelo para asegurar ASTC 1K + NormalMap + mipmaps/streaming
            ReimportFolderTextures(projectRoot, modelDir);

            // 2. Reimportar FBX y vincular material URP Lit con mapas PBR
            AssetDatabase.ImportAsset(fbxAssetPath, ImportAssetOptions.ForceUpdate);
            PrimordiaModelPostprocessor.ConfigureAndBindUrpMaterials(fbxAssetPath);

            string subjectKey = ExtractHybridSubjectKey(cleanName);
            HybridAnimEntry hybridEntry = null;
            bool hasHybrid = !string.IsNullOrEmpty(subjectKey) && hybridMap.TryGetValue(subjectKey, out hybridEntry);
            bool builtFromWalkSource = false;
            float compatRatio = 0f;

            string activeSourceFbx = fbxAssetPath;
            if (hasHybrid && hybridEntry.walkClip != null && !string.IsNullOrEmpty(hybridEntry.fbxAssetPath))
            {
                GameObject baseProbe = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
                if (baseProbe != null)
                {
                    GameObject probeInst = (GameObject)PrefabUtility.InstantiatePrefab(baseProbe);
                    compatRatio = MeasureClipCompatibilityRatio(hybridEntry.walkClip, probeInst);
                    UnityEngine.Object.DestroyImmediate(probeInst);
                }

                // Usar el *_Walk.fbx como fuente para garantizar 100% de coincidencia entre malla, esqueleto, Avatar y clip Walk (mismas texturas 1K URP/Lit)
                activeSourceFbx = hybridEntry.fbxAssetPath;
                builtFromWalkSource = true;
            }

            string activeModelDir = Path.GetDirectoryName(activeSourceFbx)?.Replace('\\', '/') ?? modelDir;
            string fullActiveDir = Path.Combine(projectRoot, activeModelDir.Replace('/', Path.DirectorySeparatorChar));
            var texPaths = new List<string>();
            if (Directory.Exists(fullActiveDir))
            {
                string[] allFiles = Directory.GetFiles(fullActiveDir, "*.*", SearchOption.AllDirectories);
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

                if (!std.overridden || std.maxTextureSize > 1024 || std.textureCompression != TextureImporterCompression.CompressedHQ)
                    allTexStandalone1K = false;

                if (ti.textureType == TextureImporterType.NormalMap)
                    normalMarkedAsNormal = true;
            }

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(activeSourceFbx);
            if (fbxAsset == null)
                return $"[{cleanName}] ERROR: No se pudo cargar el GameObject del FBX en {activeSourceFbx}.";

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

                Avatar fbxAvatar = builtFromWalkSource ? hybridEntry.avatar : FindAvatarAsset(activeSourceFbx);
                bool hasRig = skinned.Length > 0 && boneCount > 0;
                if (!isStaticModel && !isSymbioticMite && !hasRig)
                {
                    Debug.LogWarning($"[PrimordiaAssetValidator] {cleanName}.fbx importado como malla estática sin SkinnedMeshRenderer ni huesos (requiere reexportar desde Tripo3D con rigging para animación).");
                }

                // Auditar materiales URP Lit, instancing, sombras y mapas
                Renderer[] renderers = fbxInstance.GetComponentsInChildren<Renderer>(true);
                bool allUrpLit = renderers.Length > 0;
                bool allInstanced = renderers.Length > 0;
                bool noShadowCaster = isPickup || isEventProp || isSymbioticMite;
                UnityEngine.Rendering.ShadowCastingMode firstShadowMode = UnityEngine.Rendering.ShadowCastingMode.On;
                int matCount = 0;
                var boundInfo = new HashSet<string>();
                string emissionDiag = "None";
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer ren = renderers[r];
                    if (noShadowCaster)
                        ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (isPickup)
                        ren.receiveShadows = false;
                    if (r == 0)
                        firstShadowMode = ren.shadowCastingMode;

                    if (ren is SkinnedMeshRenderer smr)
                    {
                        smr.updateWhenOffscreen = false;
                        if (isSymbioticMite)
                        {
                            Bounds lb = smr.localBounds;
                            lb.Expand(0.35f);
                            smr.localBounds = lb;
                        }
                        else if (cleanName.IndexOf("Arachnid", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Bounds lb = smr.localBounds;
                            lb.Expand(0.75f);
                            smr.localBounds = lb;
                        }
                    }

                    Material[] mats = ren.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        allUrpLit = false;
                        allInstanced = false;
                        continue;
                    }

                    for (int m = 0; m < mats.Length; m++)
                    {
                        matCount++;
                        Material mat = mats[m];
                        if (mat == null || mat.shader == null || mat.shader.name != "Universal Render Pipeline/Lit")
                        {
                            allUrpLit = false;
                            allInstanced = false;
                            continue;
                        }

                        if (!mat.enableInstancing)
                        {
                            mat.enableInstancing = true;
                            EditorUtility.SetDirty(mat);
                        }
                        if (!mat.enableInstancing)
                            allInstanced = false;

                        if (mat.GetTexture("_BaseMap") != null) boundInfo.Add("BaseMap");
                        if (mat.GetTexture("_BumpMap") != null) boundInfo.Add("NormalMap");
                        if (mat.GetTexture("_MetallicGlossMap") != null) boundInfo.Add("MetallicGlossMap");
                        Texture emMap = mat.GetTexture("_EmissionMap");
                        if (emMap != null)
                        {
                            boundInfo.Add("EmissionMap");
                            Color ec = mat.GetColor("_EmissionColor");
                            emissionDiag = $"{emMap.name}({emMap.width}x{emMap.height},HDR={ec.r:F2}/{ec.g:F2}/{ec.b:F2})";
                        }
                    }
                }

                Bounds rawBounds = ComputeAccurateWorldBounds(fbxInstance);

                // Construir prefab limpio con pivote base en Y = 0 y orientacion determinista (+Z frontal en Char_* y MossyLog; arco en X para MossyRootArch)
                string prefabPath = $"{Era3PrefabsRoot}/{cleanName}.prefab";
                Quaternion visualLocalRot = ResolveDeterministicVisualRotation(cleanName, fbxInstance, rawBounds, skinned, out string orientationDiag);

                prefabRoot = new GameObject(cleanName);
                prefabRoot.transform.position = Vector3.zero;
                prefabRoot.transform.rotation = Quaternion.identity;
                prefabRoot.transform.localScale = Vector3.one;

                fbxInstance.name = "Visual";
                fbxInstance.transform.SetParent(prefabRoot.transform, false);
                fbxInstance.transform.localRotation = visualLocalRot;
                fbxInstance.transform.localScale = Vector3.one;
                fbxInstance.transform.localPosition = Vector3.zero;

                Bounds rotBounds = ComputeAccurateWorldBounds(prefabRoot);
                fbxInstance.transform.localPosition = new Vector3(-rotBounds.center.x, -rotBounds.min.y, -rotBounds.center.z);
                Bounds postBounds = ComputeAccurateWorldBounds(prefabRoot);

                string colliderDesc;
                if (string.Equals(cleanName, "Prop_E3_MossyRootArch_01", StringComparison.OrdinalIgnoreCase))
                {
                    ComputeArchPillarMetrics(
                        prefabRoot,
                        postBounds,
                        out Vector3 leftCenter,
                        out float leftRadius,
                        out Vector3 rightCenter,
                        out float rightRadius,
                        out float pillarHeight);

                    CreateArchPillarCollider(prefabRoot.transform, "PillarCollider_L", leftCenter, leftRadius, pillarHeight);
                    CreateArchPillarCollider(prefabRoot.transform, "PillarCollider_R", rightCenter, rightRadius, pillarHeight);
                    colliderDesc = $"2xCapsuleCollider(PillarL={leftCenter.x:F2},r={leftRadius:F2}; PillarR={rightCenter.x:F2},r={rightRadius:F2}; h={pillarHeight:F2})";
                }
                else if (string.Equals(cleanName, "Prop_E3_MossyLog_01", StringComparison.OrdinalIgnoreCase))
                {
                    CapsuleCollider col = prefabRoot.AddComponent<CapsuleCollider>();
                    float r = Mathf.Max(0.15f, (postBounds.size.x + postBounds.size.y) * 0.25f);
                    float h = Mathf.Max(r * 2f, postBounds.size.z);
                    col.direction = 2;
                    col.radius = r;
                    col.height = h;
                    col.center = postBounds.center;
                    colliderDesc = $"CapsuleCollider(dir=Z, r={r:F2}, h={h:F2})";
                }
                else if (isPickup || isEventProp || isSymbioticMite || string.Equals(cleanName, "Prop_E3_MushroomCluster_01", StringComparison.OrdinalIgnoreCase))
                {
                    // Guardrail 1: eventos, pickups, flora aplastable y ácaros animados solo mueven VisualRoot y NO llevan Collider sólido en el prefab
                    colliderDesc = "None (ColliderFree VisualRoot Guardrail)";
                    if (isSymbioticMite && hasRig && fbxAvatar != null && fbxAvatar.isValid)
                    {
                        Animator anim = prefabRoot.AddComponent<Animator>();
                        anim.avatar = fbxAvatar;
                        anim.applyRootMotion = false;
                        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    }
                }
                else if (string.Equals(cleanName, "Prop_E3_GiantMushroom_01", StringComparison.OrdinalIgnoreCase))
                {
                    // Collider ceñido estrictamente al tallo inferior (<=32% altura) para dejar libre el espacio bajo el sombrero
                    List<Vector3> pts = CollectMeshVerticesWorld(prefabRoot);
                    float yCut = postBounds.min.y + postBounds.size.y * 0.32f;
                    float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                    int cnt = 0;
                    for (int vi = 0; vi < pts.Count; vi++)
                    {
                        if (pts[vi].y <= yCut)
                        {
                            cnt++;
                            if (pts[vi].x < minX) minX = pts[vi].x; if (pts[vi].x > maxX) maxX = pts[vi].x;
                            if (pts[vi].z < minZ) minZ = pts[vi].z; if (pts[vi].z > maxZ) maxZ = pts[vi].z;
                        }
                    }
                    float r = cnt > 8
                        ? Mathf.Clamp(Mathf.Max(maxX - minX, maxZ - minZ) * 0.40f, 0.08f, 0.16f)
                        : Mathf.Clamp(Mathf.Max(postBounds.size.x, postBounds.size.z) * 0.18f, 0.08f, 0.16f);
                    float h = Mathf.Max(r * 2f, postBounds.size.y * 0.65f);
                    Vector3 center = cnt > 8
                        ? new Vector3((minX + maxX) * 0.5f, postBounds.min.y + h * 0.5f, (minZ + maxZ) * 0.5f)
                        : new Vector3(postBounds.center.x, postBounds.min.y + h * 0.5f, postBounds.center.z);
                    CapsuleCollider col = prefabRoot.AddComponent<CapsuleCollider>();
                    col.direction = 1;
                    col.radius = r;
                    col.height = h;
                    col.center = center;
                    colliderDesc = $"CapsuleCollider(stem dir=Y, r={r:F2}, h={h:F2})";
                }
                else if (isProp)
                {
                    CapsuleCollider col = prefabRoot.AddComponent<CapsuleCollider>();
                    float r = Mathf.Max(0.15f, Mathf.Max(postBounds.size.x, postBounds.size.z) * 0.35f);
                    float h = Mathf.Max(r * 2f, postBounds.size.y);
                    col.direction = 1;
                    col.radius = r;
                    col.height = h;
                    col.center = postBounds.center;
                    colliderDesc = $"CapsuleCollider(dir=Y, r={r:F2}, h={h:F2})";
                }
                else
                {
                    CapsuleCollider col = prefabRoot.AddComponent<CapsuleCollider>();
                    float r = Mathf.Max(0.12f, (postBounds.size.x + postBounds.size.y) * 0.25f);
                    float h = Mathf.Max(r * 2f, postBounds.size.z);
                    col.direction = 2;
                    col.radius = r;
                    col.height = h;
                    col.center = postBounds.center;
                    colliderDesc = $"CapsuleCollider(dir=Z, r={r:F2}, h={h:F2})";

                    if (hasHybrid && hybridEntry.controller != null)
                    {
                        // Animator va directamente sobre Visual (fbxInstance) para resolver al 100% los paths relativos del clip Walk
                        Animator visualAnim = fbxInstance.GetComponent<Animator>();
                        if (visualAnim == null)
                            visualAnim = fbxInstance.AddComponent<Animator>();
                        visualAnim.avatar = hybridEntry.avatar != null ? hybridEntry.avatar : fbxAvatar;
                        visualAnim.runtimeAnimatorController = hybridEntry.controller;
                        visualAnim.applyRootMotion = false;
                        visualAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        visualAnim.enabled = true;
                    }
                    else if (fbxAvatar != null && fbxAvatar.isValid)
                    {
                        Animator anim = prefabRoot.AddComponent<Animator>();
                        anim.avatar = fbxAvatar;
                        anim.applyRootMotion = false;
                    }
                    else
                    {
                        Debug.LogWarning($"[PrimordiaAssetValidator] {cleanName} sin Avatar Generic válido.");
                    }

                    var loco = prefabRoot.AddComponent<ProceduralRigLocomotion>();
                    loco.ConfigureStyle(ResolveLocomotionStyle(cleanName));
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);

                string budgetTag = overBudget ? $"OVER_BUDGET (>{budget})" : $"OK (<={budget})";
                string hybridTag = hasHybrid
                    ? $", HybridAC={(hybridEntry.controller != null ? hybridEntry.controller.name : "NONE")}, Src={(builtFromWalkSource ? "WalkFBX" : $"BaseFBX({compatRatio:P0})")}"
                    : string.Empty;
                string rigTag = isStaticModel
                    ? "Static_Mesh (None)"
                    : (hasRig ? $"Rigged (Skinned={skinned.Length}, Bones={boneCount}, Avatar={(fbxAvatar != null && fbxAvatar.isValid ? fbxAvatar.name : "NONE")}{hybridTag})"
                              : (isSymbioticMite ? "Static_Ally (VisualRoot Animated)" : "ESTATICA_SIN_HUESOS (Skinned=0, Bones=0 -> Reexportar Tripo3D)"));

                return string.Format(
                    "ASSET={0} | Tris={1} [{2}] | URPLit={3} (Mats={4}, Maps={5}, Em={6}, NormalType={7}, Instancing={8}, Shadows={9}) | Tex1K_ASTC6x6={10} | Standalone1K_HQ={11} | Rig={12} | PrefabBounds={13:F2}x{14:F2}x{15:F2}m (rot={16} -> prefabMinY={17:F3}) | {18} | Collider={19} | Prefab={20}",
                    cleanName,
                    totalTris,
                    budgetTag,
                    allUrpLit,
                    matCount,
                    string.Join("+", boundInfo),
                    emissionDiag,
                    normalMarkedAsNormal,
                    allInstanced,
                    firstShadowMode,
                    allTexMobileAstc1K,
                    allTexStandalone1K,
                    rigTag,
                    postBounds.size.x,
                    postBounds.size.y,
                    postBounds.size.z,
                    visualLocalRot.eulerAngles,
                    postBounds.min.y,
                    orientationDiag,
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

        private static readonly Vector3[] CardinalUpEulers =
        {
            Vector3.zero,
            new Vector3(-90f, 0f, 0f),
            new Vector3(90f, 0f, 0f),
            new Vector3(180f, 0f, 0f),
            new Vector3(0f, 0f, 90f),
            new Vector3(0f, 0f, -90f)
        };

        private static Quaternion ResolveDeterministicVisualRotation(
            string cleanName,
            GameObject fbxInstance,
            Bounds rawBounds,
            SkinnedMeshRenderer[] skinned,
            out string diag)
        {
            if (ExplicitVisualEulerOverrides.TryGetValue(cleanName, out Vector3 forcedEuler))
            {
                diag = $"Orient=Override({forcedEuler})";
                return Quaternion.Euler(forcedEuler);
            }

            if (string.Equals(cleanName, "Prop_E3_GiantMushroom_01", StringComparison.OrdinalIgnoreCase))
                return SolveGiantMushroomOrientation(fbxInstance, out diag);

            if (string.Equals(cleanName, "Prop_E3_MossyRootArch_01", StringComparison.OrdinalIgnoreCase))
                return SolveMossyRootArchOrientation(fbxInstance, out diag);

            if (string.Equals(cleanName, "Prop_E3_MushroomCluster_01", StringComparison.OrdinalIgnoreCase))
                return SolveMushroomClusterOrientation(fbxInstance, out diag);

            if (string.Equals(cleanName, "Prop_E3_MossyLog_01", StringComparison.OrdinalIgnoreCase))
                return SolveMossyLogOrientation(fbxInstance, out diag);

            if (string.Equals(cleanName, "Prop_E3_StratifiedRock_01", StringComparison.OrdinalIgnoreCase))
                return SolveStratifiedRockOrientation(fbxInstance, out diag);

            if (string.Equals(cleanName, "Prop_E3_MotherNode_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_MutagenicRelic_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_SporePod_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_AmberResin_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_RuinBatteryCell_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cleanName, "Prop_E3_RuinSolarPanel_01", StringComparison.OrdinalIgnoreCase)
                || cleanName.StartsWith("Pickup_E3_", StringComparison.OrdinalIgnoreCase))
                return SolveUprightPropOrientation(fbxInstance, cleanName, out diag);

            if (string.Equals(cleanName, "Prop_E3_RuinPipeDebris_01", StringComparison.OrdinalIgnoreCase))
                return SolveMossyLogOrientation(fbxInstance, out diag);

            if (!cleanName.StartsWith("Char_", StringComparison.OrdinalIgnoreCase))
            {
                diag = "Orient=Identity";
                return Quaternion.identity;
            }

            Vector3 euler = Vector3.zero;
            if (rawBounds.size.y > Mathf.Max(rawBounds.size.x, rawBounds.size.z) * 1.4f)
                euler.x = -90f;

            Quaternion prevRot = fbxInstance.transform.localRotation;
            fbxInstance.transform.localRotation = Quaternion.Euler(euler);
            Bounds horizBounds = ComputeAccurateWorldBounds(fbxInstance);

            bool hasHead = TryAverageBonePos(skinned, new[] { "head", "neck", "jaw", "snout", "antenna" }, out Vector3 headPos, out int headCount);
            bool hasTail = TryAverageBonePos(skinned, new[] { "tail", "pelvis", "hip", "abdomen" }, out Vector3 tailPos, out int tailCount);

            if (horizBounds.size.x > horizBounds.size.z * 1.15f)
            {
                if (hasHead && hasTail && headPos.x < tailPos.x)
                    euler.y = -90f;
                else
                    euler.y = 90f;
            }
            else if (hasHead && hasTail && headPos.z < tailPos.z)
            {
                euler.y = 180f;
            }

            fbxInstance.transform.localRotation = Quaternion.Euler(euler);
            TryAverageBonePos(skinned, new[] { "head", "neck", "jaw", "snout", "antenna" }, out Vector3 postHead, out _);
            TryAverageBonePos(skinned, new[] { "tail", "pelvis", "hip", "abdomen" }, out Vector3 postTail, out _);
            string boneSample = CollectBoneSample(skinned, 6);
            fbxInstance.transform.localRotation = prevRot;

            diag = $"Orient=Char(head={hasHead}({headCount}) z={postHead.z:F3}, tail={hasTail}({tailCount}) z={postTail.z:F3}, bones=[{boneSample}])";
            return Quaternion.Euler(euler);
        }

        private static List<Vector3> CollectMeshVerticesWorld(GameObject root)
        {
            var pts = new List<Vector3>(8192);
            MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int k = 0; k < v.Length; k++)
                    pts.Add(l2w.MultiplyPoint3x4(v[k]));
            }
            return pts;
        }

        private static void ComputeVertexBounds(List<Vector3> verts, Quaternion q, out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = q * verts[i];
                if (p.x < min.x) min.x = p.x; if (p.y < min.y) min.y = p.y; if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x; if (p.y > max.y) max.y = p.y; if (p.z > max.z) max.z = p.z;
            }
        }

        private static float SliceSpanXZ(List<Vector3> verts, Quaternion q, float minY, float height, float hLo, float hHi, out int count, out float meanY)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            count = 0;
            double sumY = 0;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = q * verts[i];
                float h = (p.y - minY) / Mathf.Max(0.0001f, height);
                if (h >= hLo && h <= hHi)
                {
                    count++;
                    sumY += h;
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                }
            }
            meanY = count > 0 ? (float)(sumY / count) : 0.5f;
            if (count == 0) return 0f;
            return Mathf.Max(maxX - minX, maxZ - minZ);
        }

        private static Quaternion SolveGiantMushroomOrientation(GameObject fbxInstance, out string diag)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(fbxInstance);
            if (verts.Count == 0) { diag = "Orient=MushroomFallback"; return Quaternion.identity; }

            Vector3 bestEuler = Vector3.zero;
            float bestRatio = -1f;
            float bestTop = 0f, bestBot = 0f;
            var candSummary = new StringBuilder();

            for (int c = 0; c < CardinalUpEulers.Length; c++)
            {
                Quaternion q = Quaternion.Euler(CardinalUpEulers[c]);
                ComputeVertexBounds(verts, q, out Vector3 min, out Vector3 max);
                float h = max.y - min.y;
                float topSpan = SliceSpanXZ(verts, q, min.y, h, 0.60f, 1.00f, out int topCnt, out _);
                float botSpan = SliceSpanXZ(verts, q, min.y, h, 0.00f, 0.35f, out int botCnt, out _);
                float ratio = (topCnt > 10 && botCnt > 10) ? (topSpan / Mathf.Max(0.01f, botSpan)) : 0f;
                candSummary.Append($"[{CardinalUpEulers[c].x:F0},{CardinalUpEulers[c].z:F0}:R={ratio:F2}]");
                if (ratio > bestRatio)
                {
                    bestRatio = ratio;
                    bestEuler = CardinalUpEulers[c];
                    bestTop = topSpan;
                    bestBot = botSpan;
                }
            }

            diag = $"Orient=GiantMushroom(rot={bestEuler}, topSpan={bestTop:F3}, botSpan={bestBot:F3}, ratio={bestRatio:F2}x, cands={candSummary})";
            return Quaternion.Euler(bestEuler);
        }

        private static Quaternion SolveMossyRootArchOrientation(GameObject fbxInstance, out string diag)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(fbxInstance);
            if (verts.Count == 0) { diag = "Orient=ArchFallback"; return Quaternion.identity; }

            Vector3 bestEuler = Vector3.zero;
            float bestScore = float.MinValue;
            string bestStats = string.Empty;
            float[] yaws = { 0f, 90f };

            for (int c = 0; c < CardinalUpEulers.Length; c++)
            {
                for (int y = 0; y < yaws.Length; y++)
                {
                    Vector3 e = new Vector3(CardinalUpEulers[c].x, yaws[y], CardinalUpEulers[c].z);
                    Quaternion q = Quaternion.Euler(e);
                    ComputeVertexBounds(verts, q, out Vector3 min, out Vector3 max);
                    Vector3 size = max - min;
                    if (size.y < size.x * 0.45f || size.x < size.z * 1.05f)
                        continue;

                    int vault = 0, leftFoot = 0, rightFoot = 0, centerLow = 0;
                    for (int i = 0; i < verts.Count; i++)
                    {
                        Vector3 p = q * verts[i];
                        float xn = ((p.x - min.x) / Mathf.Max(0.001f, size.x)) - 0.5f;
                        float yn = (p.y - min.y) / Mathf.Max(0.001f, size.y);
                        if (Mathf.Abs(xn) < 0.38f && yn > 0.58f) vault++;
                        if (xn < -0.22f && yn < 0.25f) leftFoot++;
                        if (xn > 0.22f && yn < 0.25f) rightFoot++;
                        if (Mathf.Abs(xn) < 0.20f && yn < 0.30f) centerLow++;
                    }

                    if (leftFoot < 20 || rightFoot < 20) continue;
                    float symmetry = Mathf.Min(leftFoot, rightFoot) / (float)Mathf.Max(1, Mathf.Max(leftFoot, rightFoot));
                    float score = vault + Mathf.Min(leftFoot, rightFoot) * 3.0f * symmetry - centerLow * 6.0f + (size.y / Mathf.Max(0.01f, size.x)) * 200f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestEuler = e;
                        bestStats = $"size={size.x:F2}x{size.y:F2}x{size.z:F2}, vault={vault}, feet={leftFoot}/{rightFoot}, centerLow={centerLow}";
                    }
                }
            }

            diag = $"Orient=MossyRootArch(rot={bestEuler}, {bestStats})";
            return Quaternion.Euler(bestEuler);
        }

        private static Quaternion SolveMushroomClusterOrientation(GameObject fbxInstance, out string diag)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(fbxInstance);
            if (verts.Count == 0) { diag = "Orient=ClusterFallback"; return Quaternion.identity; }

            Vector3 bestEuler = Vector3.zero;
            float bestScore = float.MinValue;
            var candSummary = new StringBuilder();

            for (int c = 0; c < CardinalUpEulers.Length; c++)
            {
                Quaternion q = Quaternion.Euler(CardinalUpEulers[c]);
                ComputeVertexBounds(verts, q, out Vector3 min, out Vector3 max);
                float h = max.y - min.y;

                float botSpan = SliceSpanXZ(verts, q, min.y, h, 0.00f, 0.22f, out int botCnt, out _);
                float topSpan = SliceSpanXZ(verts, q, min.y, h, 0.70f, 1.00f, out int topCnt, out _);

                // Base de musgo ancha y densa en y=0, copas separadas arriba (+Y)
                float score = (botSpan * 1200f) + (botCnt * 1.4f) - (topCnt * 0.6f) + ((botSpan - topSpan) * 800f);
                candSummary.Append($"[{CardinalUpEulers[c].x:F0},{CardinalUpEulers[c].z:F0}:bS={botSpan:F2}/bC={botCnt}/tS={topSpan:F2}/tC={topCnt}/h={h:F2}]");
                if (score > bestScore)
                {
                    bestScore = score;
                    bestEuler = CardinalUpEulers[c];
                }
            }

            diag = $"Orient=MushroomCluster(rot={bestEuler}, cands={candSummary})";
            return Quaternion.Euler(bestEuler);
        }

        private static Quaternion SolveMossyLogOrientation(GameObject fbxInstance, out string diag)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(fbxInstance);
            if (verts.Count == 0) { diag = "Orient=LogFallback"; return Quaternion.identity; }

            // Primero alinear eje largo a Z
            ComputeVertexBounds(verts, Quaternion.identity, out Vector3 rMin, out Vector3 rMax);
            Vector3 rSize = rMax - rMin;
            float alignY = 0f;
            float alignX = 0f;
            if (rSize.x >= rSize.y && rSize.x >= rSize.z) alignY = 90f;
            else if (rSize.y >= rSize.x && rSize.y >= rSize.z) alignX = -90f;

            Vector3 bestEuler = new Vector3(alignX, alignY, 0f);
            float bestScore = float.MinValue;
            float[] rollsZ = { 0f, 90f, 180f, 270f };
            for (int r = 0; r < rollsZ.Length; r++)
            {
                Vector3 e = new Vector3(alignX, alignY, rollsZ[r]);
                Quaternion q = Quaternion.Euler(e);
                ComputeVertexBounds(verts, q, out Vector3 min, out Vector3 max);
                Vector3 sz = max - min;
                if (sz.z < Mathf.Max(sz.x, sz.y) * 1.2f) continue;

                float botSpan = SliceSpanXZ(verts, q, min.y, sz.y, 0.00f, 0.25f, out int botCnt, out _);
                float topSpan = SliceSpanXZ(verts, q, min.y, sz.y, 0.72f, 1.00f, out int topCnt, out _);
                float score = botSpan * 500f + botCnt * 0.5f - topSpan * 150f + topCnt * 0.2f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestEuler = e;
                }
            }

            diag = $"Orient=MossyLog(rot={bestEuler})";
            return Quaternion.Euler(bestEuler);
        }

        private static void ComputeArchPillarMetrics(
            GameObject prefabRoot,
            Bounds postBounds,
            out Vector3 leftCenter,
            out float leftRadius,
            out Vector3 rightCenter,
            out float rightRadius,
            out float pillarHeight)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(prefabRoot);
            float minY = postBounds.min.y;
            float h = Mathf.Max(0.1f, postBounds.size.y);
            float w = Mathf.Max(0.1f, postBounds.size.x);

            float lMinX = float.MaxValue, lMaxX = float.MinValue, lMinZ = float.MaxValue, lMaxZ = float.MinValue;
            float rMinX = float.MaxValue, rMaxX = float.MinValue, rMinZ = float.MaxValue, rMaxZ = float.MinValue;
            int lCnt = 0, rCnt = 0;

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i];
                float yn = (p.y - minY) / h;
                if (yn > 0.35f) continue;
                if (p.x < -w * 0.18f)
                {
                    lCnt++;
                    if (p.x < lMinX) lMinX = p.x; if (p.x > lMaxX) lMaxX = p.x;
                    if (p.z < lMinZ) lMinZ = p.z; if (p.z > lMaxZ) lMaxZ = p.z;
                }
                else if (p.x > w * 0.18f)
                {
                    rCnt++;
                    if (p.x < rMinX) rMinX = p.x; if (p.x > rMaxX) rMaxX = p.x;
                    if (p.z < rMinZ) rMinZ = p.z; if (p.z > rMaxZ) rMaxZ = p.z;
                }
            }

            pillarHeight = Mathf.Max(0.20f, h * 0.85f);
            float cy = minY + pillarHeight * 0.5f;

            if (lCnt > 5)
            {
                leftCenter = new Vector3((lMinX + lMaxX) * 0.5f, cy, (lMinZ + lMaxZ) * 0.5f);
                leftRadius = Mathf.Clamp(Mathf.Max(lMaxX - lMinX, lMaxZ - lMinZ) * 0.45f, 0.06f, w * 0.20f);
            }
            else
            {
                leftCenter = new Vector3(-w * 0.38f, cy, 0f);
                leftRadius = Mathf.Max(0.08f, w * 0.13f);
            }

            if (rCnt > 5)
            {
                rightCenter = new Vector3((rMinX + rMaxX) * 0.5f, cy, (rMinZ + rMaxZ) * 0.5f);
                rightRadius = Mathf.Clamp(Mathf.Max(rMaxX - rMinX, rMaxZ - rMinZ) * 0.45f, 0.06f, w * 0.20f);
            }
            else
            {
                rightCenter = new Vector3(w * 0.38f, cy, 0f);
                rightRadius = Mathf.Max(0.08f, w * 0.13f);
            }
        }

        private static bool TryAverageBonePos(SkinnedMeshRenderer[] skinned, string[] tokens, out Vector3 avg, out int count)
        {
            avg = Vector3.zero;
            count = 0;
            if (skinned == null) return false;

            var seen = new HashSet<Transform>();
            for (int r = 0; r < skinned.Length; r++)
            {
                Transform[] bones = skinned[r].bones;
                if (bones == null) continue;
                for (int b = 0; b < bones.Length; b++)
                {
                    Transform bt = bones[b];
                    if (bt == null || !seen.Add(bt)) continue;
                    string n = bt.name.ToLowerInvariant();
                    for (int t = 0; t < tokens.Length; t++)
                    {
                        if (n.Contains(tokens[t]))
                        {
                            avg += bt.position;
                            count++;
                            break;
                        }
                    }
                }
            }
            if (count > 0) avg /= count;
            return count > 0;
        }

        private static string CollectBoneSample(SkinnedMeshRenderer[] skinned, int maxCount)
        {
            if (skinned == null || skinned.Length == 0) return string.Empty;
            var names = new List<string>(maxCount);
            var seen = new HashSet<Transform>();
            for (int r = 0; r < skinned.Length && names.Count < maxCount; r++)
            {
                Transform[] bones = skinned[r].bones;
                if (bones == null) continue;
                for (int b = 0; b < bones.Length && names.Count < maxCount; b++)
                {
                    if (bones[b] != null && seen.Add(bones[b]))
                        names.Add(bones[b].name);
                }
            }
            return string.Join(",", names);
        }

        private static void CreateArchPillarCollider(Transform parent, string name, Vector3 localPos, float radius, float height)
        {
            var pillar = new GameObject(name);
            pillar.transform.SetParent(parent, false);
            pillar.transform.localPosition = localPos;
            var col = pillar.AddComponent<CapsuleCollider>();
            col.direction = 1;
            col.radius = radius;
            col.height = height;
            col.center = Vector3.zero;
        }

        private static Quaternion SolveStratifiedRockOrientation(GameObject fbxInstance, out string diag)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(fbxInstance);
            if (verts.Count == 0) { diag = "Orient=RockFallback"; return Quaternion.identity; }

            Vector3 bestEuler = Vector3.zero;
            float bestScore = float.MinValue;
            for (int c = 0; c < CardinalUpEulers.Length; c++)
            {
                Quaternion q = Quaternion.Euler(CardinalUpEulers[c]);
                ComputeVertexBounds(verts, q, out Vector3 min, out Vector3 max);
                Vector3 sz = max - min;
                float botSpan = SliceSpanXZ(verts, q, min.y, sz.y, 0.00f, 0.25f, out int botCnt, out _);
                float topSpan = SliceSpanXZ(verts, q, min.y, sz.y, 0.72f, 1.00f, out int topCnt, out _);
                float flatBonus = sz.y <= Mathf.Max(sz.x, sz.z) * 1.15f ? 300f : 0f;
                float score = flatBonus + (botSpan - topSpan) * 600f + (botCnt - topCnt) * 0.8f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestEuler = CardinalUpEulers[c];
                }
            }
            diag = $"Orient=StratifiedRock(rot={bestEuler})";
            return Quaternion.Euler(bestEuler);
        }

        private static Quaternion SolveUprightPropOrientation(GameObject fbxInstance, string cleanName, out string diag)
        {
            List<Vector3> verts = CollectMeshVerticesWorld(fbxInstance);
            if (verts.Count == 0) { diag = $"Orient={cleanName}Fallback"; return Quaternion.identity; }

            ComputeVertexBounds(verts, Quaternion.identity, out Vector3 rMin, out Vector3 rMax);
            Vector3 rSize = rMax - rMin;
            // Si ya viene vertical (+Y) o con proporciones equilibradas, priorizar Identity para no volcar props esféricos/bulbosos
            bool isMother = string.Equals(cleanName, "Prop_E3_MotherNode_01", StringComparison.OrdinalIgnoreCase);
            if (isMother && rSize.y >= Mathf.Min(rSize.x, rSize.z) * 0.85f)
            {
                diag = $"Orient=MotherNodeIdentity(size={rSize.x:F2}x{rSize.y:F2}x{rSize.z:F2})";
                return Quaternion.identity;
            }

            Vector3 bestEuler = Vector3.zero;
            float bestScore = float.MinValue;
            for (int c = 0; c < CardinalUpEulers.Length; c++)
            {
                Quaternion q = Quaternion.Euler(CardinalUpEulers[c]);
                ComputeVertexBounds(verts, q, out Vector3 min, out Vector3 max);
                Vector3 sz = max - min;
                float botSpan = SliceSpanXZ(verts, q, min.y, sz.y, 0.00f, 0.25f, out int botCnt, out _);
                float topSpan = SliceSpanXZ(verts, q, min.y, sz.y, 0.72f, 1.00f, out int topCnt, out _);
                float uprightBonus = sz.y >= Mathf.Min(sz.x, sz.z) * 0.85f ? 220f : 0f;
                float identityBias = c == 0 ? 45f : 0f;
                float score = uprightBonus + identityBias + (botSpan - topSpan) * 450f + (botCnt - topCnt) * 0.45f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestEuler = CardinalUpEulers[c];
                }
            }
            diag = $"Orient=UprightProp(rot={bestEuler})";
            return Quaternion.Euler(bestEuler);
        }

        private static ProceduralRigLocomotion.LocomotionStyle ResolveLocomotionStyle(string cleanName)
        {
            if (cleanName.IndexOf("Isopod", StringComparison.OrdinalIgnoreCase) >= 0
                || cleanName.IndexOf("Amphipod", StringComparison.OrdinalIgnoreCase) >= 0)
                return ProceduralRigLocomotion.LocomotionStyle.Isopod;
            if (cleanName.IndexOf("Centipede", StringComparison.OrdinalIgnoreCase) >= 0)
                return ProceduralRigLocomotion.LocomotionStyle.Centipede;
            if (cleanName.IndexOf("Arachnid", StringComparison.OrdinalIgnoreCase) >= 0)
                return ProceduralRigLocomotion.LocomotionStyle.Arachnid;
            if (cleanName.IndexOf("Colossus", StringComparison.OrdinalIgnoreCase) >= 0)
                return ProceduralRigLocomotion.LocomotionStyle.Colossus;
            return ProceduralRigLocomotion.LocomotionStyle.Quadruped;
        }

        private static string PopulateEra3AssetRegistry()
        {
            PrimordiaModelPostprocessor.EnsureAssetFolder("Assets/Primordia/Resources");
            Era3AssetRegistry reg = AssetDatabase.LoadAssetAtPath<Era3AssetRegistry>(Era3AssetRegistry.AssetFilePath);
            if (reg == null)
            {
                reg = ScriptableObject.CreateInstance<Era3AssetRegistry>();
                AssetDatabase.CreateAsset(reg, Era3AssetRegistry.AssetFilePath);
            }

            reg.propGiantMushroom = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_GiantMushroom_01.prefab");
            reg.propMossyRootArch = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_MossyRootArch_01.prefab");
            reg.propMushroomCluster = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_MushroomCluster_01.prefab");
            reg.propMossyLog = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_MossyLog_01.prefab");
            reg.propMotherNode = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_MotherNode_01.prefab");
            reg.propStratifiedRock = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_StratifiedRock_01.prefab");
            reg.propMutagenicRelic = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_MutagenicRelic_01.prefab");
            reg.propSporePod = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_SporePod_01.prefab");
            reg.propAmberResin = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_AmberResin_01.prefab");

            reg.charArmoredIsopod = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_ArmoredIsopod_01.prefab");
            reg.charFungalSalamander = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_FungalSalamander_01.prefab");
            reg.charGiantCentipede = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_GiantCentipede_01.prefab");
            reg.charMossColossus = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_MossColossus_01.prefab");
            reg.charJumpingAmphipod = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_JumpingAmphipod_01.prefab");
            reg.charSovereign = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_Sovereign_01.prefab");
            reg.charSymbioticMite = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_SymbioticMite_01.prefab");
            reg.charAshArachnid = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Char_E3_AshArachnid_01.prefab");

            reg.pickupSporeCluster = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Pickup_E3_SporeCluster_01.prefab");
            reg.pickupAmberDrop = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Pickup_E3_AmberDrop_01.prefab");
            reg.pickupTruffleBulb = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Pickup_E3_TruffleBulb_01.prefab");

            reg.acMossColossus = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{Era3AnimationsRoot}/AC_E3_MossColossus.controller");
            reg.acSovereign = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{Era3AnimationsRoot}/AC_E3_Sovereign.controller");

            reg.ruinBatteryCellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_RuinBatteryCell_01.prefab");
            reg.ruinSolarPanelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_RuinSolarPanel_01.prefab");
            reg.ruinPipeDebrisPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_RuinPipeDebris_01.prefab");
            reg.propSovereignWing = AssetDatabase.LoadAssetAtPath<GameObject>($"{Era3PrefabsRoot}/Prop_E3_SovereignWing_01.prefab");

            EditorUtility.SetDirty(reg);
            Era3AssetRegistry.ClearCache();

            int count = 0;
            if (reg.propGiantMushroom != null) count++;
            if (reg.propMossyRootArch != null) count++;
            if (reg.propMushroomCluster != null) count++;
            if (reg.propMossyLog != null) count++;
            if (reg.propMotherNode != null) count++;
            if (reg.propStratifiedRock != null) count++;
            if (reg.propMutagenicRelic != null) count++;
            if (reg.propSporePod != null) count++;
            if (reg.propAmberResin != null) count++;
            if (reg.charArmoredIsopod != null) count++;
            if (reg.charFungalSalamander != null) count++;
            if (reg.charGiantCentipede != null) count++;
            if (reg.charMossColossus != null) count++;
            if (reg.charJumpingAmphipod != null) count++;
            if (reg.charSovereign != null) count++;
            if (reg.charSymbioticMite != null) count++;
            if (reg.charAshArachnid != null) count++;
            if (reg.pickupSporeCluster != null) count++;
            if (reg.pickupAmberDrop != null) count++;
            if (reg.pickupTruffleBulb != null) count++;

            int acCount = (reg.acMossColossus != null ? 1 : 0) + (reg.acSovereign != null ? 1 : 0);
            int ruinCount = (reg.ruinBatteryCellPrefab != null ? 1 : 0) + (reg.ruinSolarPanelPrefab != null ? 1 : 0) + (reg.ruinPipeDebrisPrefab != null ? 1 : 0);
            return $"REGISTRY={count}/20 {(reg.HasAllAssets() ? "PASS" : "INCOMPLETE")} | HybridAC={acCount}/2 | Ruins={ruinCount}/3 ({Era3AssetRegistry.AssetFilePath})";
        }

        private static Bounds ComputeAccurateWorldBounds(GameObject root)
        {
            if (root == null) return new Bounds(Vector3.zero, Vector3.one);

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;
            Bounds combined = default;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;

                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    smr.updateWhenOffscreen = true;
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                    // BakeMesh con useScale=true ya incluye scale en vertices locales respecto al root del SMR;
                    // para mayor precision sin doble escala usamos TRS rot+pos del SMR:
                    Matrix4x4 trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    if (verts != null && verts.Length > 0)
                    {
                        for (int v = 0; v < verts.Length; v++)
                        {
                            Vector3 wp = trs.MultiplyPoint3x4(verts[v]);
                            if (!hasAny) { combined = new Bounds(wp, Vector3.zero); hasAny = true; }
                            else combined.Encapsulate(wp);
                        }
                    }
                    else
                    {
                        if (!hasAny) { combined = smr.bounds; hasAny = true; }
                        else combined.Encapsulate(smr.bounds);
                    }
                    UnityEngine.Object.DestroyImmediate(baked);
                }
                else
                {
                    if (!hasAny) { combined = r.bounds; hasAny = true; }
                    else combined.Encapsulate(r.bounds);
                }
            }

            return hasAny ? combined : new Bounds(Vector3.zero, Vector3.one);
        }

        [MenuItem("Primordia/QA/Rebake Era3 Glow & MossColossus")]
        public static void RebakeEra3GlowAndColossus()
        {
            string[] targetFbxPaths =
            {
                "Assets/Primordia/Models/Era3/Prop_E3_GiantMushroom_01/Prop_E3_GiantMushroom_01.fbx",
                "Assets/Primordia/Models/Era3/Prop_E3_MushroomCluster_01/Prop_E3_MushroomCluster_01.fbx",
                "Assets/Primordia/Models/Era3/Prop_E3_MossyRootArch_01/Prop_E3_MossyRootArch_01.fbx",
                "Assets/Primordia/Models/Era3/Prop_E3_MotherNode_01/Prop_E3_MotherNode_01.fbx",
                "Assets/Primordia/Models/Era3/Prop_E3_MutagenicRelic_01/Prop_E3_MutagenicRelic_01.fbx",
                "Assets/Primordia/Models/Era3/Prop_E3_AmberResin_01/Prop_E3_AmberResin_01.fbx",
                "Assets/Primordia/Models/Era3/Prop_E3_SporePod_01/Prop_E3_SporePod_01.fbx",
                "Assets/Primordia/Models/Era3/Pickup_E3_SporeCluster_01/Pickup_E3_SporeCluster_01.fbx",
                "Assets/Primordia/Models/Era3/Pickup_E3_AmberDrop_01/Pickup_E3_AmberDrop_01.fbx",
                "Assets/Primordia/Models/Era3/Pickup_E3_TruffleBulb_01/Pickup_E3_TruffleBulb_01.fbx",
                "Assets/Primordia/Models/Era3/Char_E3_SymbioticMite_01/Char_E3_SymbioticMite_01.fbx",
                "Assets/Primordia/Models/Era3/Char_E3_Sovereign_01/Char_E3_Sovereign_01.fbx",
                "Assets/Primordia/Models/Era3/Animations/Char_E3_Sovereign_Walk/Char_E3_Sovereign_Walk.fbx"
            };

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            int bakedCount = 0;
            for (int i = 0; i < targetFbxPaths.Length; i++)
            {
                string fbx = targetFbxPaths[i];
                if (!File.Exists(Path.Combine(projectRoot, fbx.Replace('/', Path.DirectorySeparatorChar))))
                {
                    Debug.LogWarning($"[RebakeEra3] Skipping missing FBX: {fbx}");
                    continue;
                }
                string modelDir = Path.GetDirectoryName(fbx)?.Replace('\\', '/') ?? Era3ModelsRoot;
                string fullDir = Path.Combine(projectRoot, modelDir.Replace('/', Path.DirectorySeparatorChar));
                if (Directory.Exists(fullDir))
                {
                    string[] oldMasks = Directory.GetFiles(fullDir, "*_EmissionMask.png", SearchOption.AllDirectories);
                    for (int m = 0; m < oldMasks.Length; m++)
                        AssetDatabase.DeleteAsset(ToAssetPath(projectRoot, oldMasks[m]));
                }
                Material mat = PrimordiaModelPostprocessor.ConfigureAndBindUrpMaterials(fbx);
                if (mat != null)
                {
                    Texture em = mat.GetTexture("_EmissionMap");
                    Color ec = mat.GetColor("_EmissionColor");
                    Debug.Log($"[RebakeEra3] Material OK: {fbx} -> mat={mat.name}, emMap={(em != null ? em.name : "NULL")}, emCol={ec}, instancing={mat.enableInstancing}");
                    bakedCount++;
                }
            }

            // Reconstruir Char_E3_MossColossus_01.prefab sin AC_E3_MossColossus
            string baseColFbx = "Assets/Primordia/Models/Era3/Char_E3_MossColossus_01/Char_E3_MossColossus_01.fbx";
            string colPrefabPath = $"{Era3PrefabsRoot}/Char_E3_MossColossus_01.prefab";
            bool baseHasBones = false;
            int baseBoneCount = 0;
            GameObject baseColAsset = AssetDatabase.LoadAssetAtPath<GameObject>(baseColFbx);
            if (baseColAsset != null)
            {
                var baseSmrs = baseColAsset.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int s = 0; s < baseSmrs.Length; s++)
                {
                    if (baseSmrs[s] != null && baseSmrs[s].bones != null && baseSmrs[s].bones.Length > 0)
                    {
                        baseHasBones = true;
                        baseBoneCount += baseSmrs[s].bones.Length;
                    }
                }
            }

            GameObject root = PrefabUtility.LoadPrefabContents(colPrefabPath);
            try
            {
                if (baseHasBones && baseColAsset != null)
                {
                    Transform oldVis = root.transform.Find("Visual");
                    Vector3 oldPos = oldVis != null ? oldVis.localPosition : Vector3.zero;
                    Quaternion oldRot = oldVis != null ? oldVis.localRotation : Quaternion.identity;
                    Vector3 oldScale = oldVis != null ? oldVis.localScale : Vector3.one;
                    if (oldVis != null)
                        UnityEngine.Object.DestroyImmediate(oldVis.gameObject);

                    GameObject newVis = (GameObject)PrefabUtility.InstantiatePrefab(baseColAsset, root.transform);
                    newVis.name = "Visual";
                    newVis.transform.localPosition = oldPos;
                    newVis.transform.localRotation = oldRot;
                    newVis.transform.localScale = oldScale;
                }

                // Desconectar/deshabilitar cualquier Animator y AC_E3_MossColossus
                var animators = root.GetComponentsInChildren<Animator>(true);
                for (int a = 0; a < animators.Length; a++)
                {
                    if (animators[a] == null) continue;
                    animators[a].runtimeAnimatorController = null;
                    animators[a].enabled = false;
                    if (!PrefabUtility.IsPartOfPrefabInstance(animators[a]))
                        UnityEngine.Object.DestroyImmediate(animators[a]);
                }

                int totalBones = 0;
                var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int s = 0; s < smrs.Length; s++)
                {
                    if (smrs[s] == null) continue;
                    smrs[s].updateWhenOffscreen = true;
                    if (smrs[s].bones != null) totalBones += smrs[s].bones.Length;
                }

                var loco = root.GetComponent<ProceduralRigLocomotion>();
                if (loco == null) loco = root.AddComponent<ProceduralRigLocomotion>();
                loco.ConfigureStyle(ProceduralRigLocomotion.LocomotionStyle.Colossus);

                PrefabUtility.SaveAsPrefabAsset(root, colPrefabPath);
                Debug.Log($"[RebakeEra3] MossColossus rebuilt cleanly: src={(baseHasBones ? "BaseFBX" : "WalkFBX_BindPose")}, baseBones={baseBoneCount}, prefabBones={totalBones}, AC_disconnected=True, bakedMaterials={bakedCount}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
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
