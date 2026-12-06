using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Primordia.Audio;
using Primordia.Core;
using Primordia.Economy;
using Primordia.Gameplay;
using Primordia.Persistence;
using Primordia.Player;
using Primordia.Scales;
using Primordia.UI;
using Primordia.Visuals;

namespace Primordia.Editor
{
    /// <summary>
    /// Constructor determinista de escena y activos para PRIMORDIA: Macro-Genesis (PC URP).
    /// Configura las 6 ramas de mejora (~60 min/escala), Bloom contenido, particulas circulares suaves,
    /// arenas navegables de 3 zonas, jugador evolutivo, ResourceNodeManager y SaveSystem.
    /// </summary>
    public static class PrimordiaSceneBuilder
    {
        private const string DataDir = "Assets/Primordia/Data";
        private const string MatDir = "Assets/Primordia/Materials";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Primordia/Rebuild Main Scene")]
        public static void RebuildAll()
        {
            EnsureFolder(DataDir);
            EnsureFolder(MatDir);
            EnsureFolder("Assets/Primordia/GeneratedMeshes");
            EnsureFolder("Assets/Primordia/GeneratedTextures");

            ConfigurePcProjectSettings();
            ConfigureVolumeProfile();

            // 1. ScriptableObjects de las 6 ramas y las 2 escalas conectadas
            List<UpgradeBranchDefinition> branches = CreateUpgradeBranchAssets();
            ScaleConfig scale1Cfg = CreateScaleConfigAsset("Scale_1_Microscopic", 1, "MICROSCÓPICA",
                "Placa de Petri fracturada · Escala en micras",
                baseYield: 1.0, ascensionReq: 250000.0,
                playableR: 26.0f, z1R: 10.5f, z2R: 18.5f, planeY: 0.35f,
                bg: PrimordiaPalette.S1BgAbyssal,
                fog: new Color(0.036f, 0.075f, 0.095f, 1f), fogDens: 0.011f,
                ambSky: new Color(0.09f, 0.22f, 0.26f, 1f), ambEq: new Color(0.05f, 0.11f, 0.13f, 1f), ambGrd: new Color(0.02f, 0.04f, 0.05f, 1f),
                bloom: 0.42f, macroDof: true, aperture: 5.4f, focalLen: 52f,
                defDist: 20.0f, minDist: 12.0f, maxDist: 32.0f, fov: 44f);

            ScaleConfig scale2Cfg = CreateScaleConfigAsset("Scale_2_Puddle", 2, "CHARCO / ESTANQUE",
                "Laboratorio en ruinas · Escala en centímetros",
                baseYield: 25.0, ascensionReq: 6500000.0,
                playableR: 36.0f, z1R: 14.0f, z2R: 25.5f, planeY: 0.55f,
                bg: new Color(0.028f, 0.048f, 0.060f, 1f),
                fog: new Color(0.052f, 0.090f, 0.100f, 1f), fogDens: 0.0085f,
                ambSky: new Color(0.11f, 0.22f, 0.24f, 1f), ambEq: new Color(0.06f, 0.10f, 0.11f, 1f), ambGrd: new Color(0.03f, 0.04f, 0.05f, 1f),
                bloom: 0.38f, macroDof: false, aperture: 8.0f, focalLen: 42f,
                defDist: 28.0f, minDist: 16.0f, maxDist: 44.0f, fov: 46f);

            // 2. Texturas y mallas procedurales
            Texture2D texPetri = SaveTextureAsset(ProceduralTextureFactory.CreatePetriGlassTexture(512), "Tex_PetriGlass");
            Texture2D texConcrete = SaveTextureAsset(ProceduralTextureFactory.CreateCrackedConcreteTexture(512), "Tex_CrackedConcrete");
            Texture2D texRust = SaveTextureAsset(ProceduralTextureFactory.CreateRustMetalTexture(256), "Tex_RustMetal");
            Texture2D texSoftGlow = SaveTextureAsset(ProceduralTextureFactory.CreateSoftGlowCircleTexture(128), "Tex_SoftGlowCircle");

            Mesh petriArenaMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(28.5f, 72), "Mesh_PetriArenaFloor");
            Mesh dropletMeniscusMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSessileDropletMesh(27.8f, 4.2f, 22, 56), "Mesh_BioDropletMeniscus");
            Mesh bacillusMesh = SaveMeshAsset(ProceduralMeshFactory.CreateBacillusBodyMesh(0.24f, 0.42f, 18, 20), "Mesh_BacillusBody");
            Mesh flagellumMesh = SaveMeshAsset(ProceduralMeshFactory.CreateTaperedFlagellumMesh(0.95f, 0.055f, 12, 8), "Mesh_Flagellum");
            Mesh crystalMesh = SaveMeshAsset(ProceduralMeshFactory.CreateResourceCrystalMesh(0.36f, 0.62f), "Mesh_ResourceCrystal");
            Mesh ringMesh = SaveMeshAsset(ProceduralMeshFactory.CreateThinRingMesh(0.962f, 1.0f, 64), "Mesh_AbsorptionRing");

            Mesh puddleArenaMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(36.0f, 72), "Mesh_PuddleArenaWater");
            Mesh basinFloorMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(54.0f, 72), "Mesh_BasinFloor");
            Mesh pipeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateCorrodedPipeMesh(7.2f, 0.45f, 0.48f), "Mesh_CorrodedPipe");
            Mesh algaeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAlgaeClusterMesh(5), "Mesh_AlgaeCluster");
            Mesh miniPetriDiscMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(9.2f, 48), "Mesh_PetriDisc");
            Mesh miniDropletMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSessileDropletMesh(0.75f, 0.45f, 16, 24), "Mesh_MiniDroplet");

            var tmpSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphereMesh = tmpSphere.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmpSphere);

            // 3. Materiales URP y HLSL (con tope HDR y particulas circulares suaves)
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader softPartShader = Shader.Find("Primordia/SoftParticle");

            Material matScale1Floor = CreateOrUpdateMaterial("Mat_Scale1ArenaFloor", Shader.Find("Primordia/ZoneArenaFloor"), m =>
            {
                m.SetTexture("_BaseMap", texPetri);
                m.SetColor("_SafeColor", new Color(0.055f, 0.115f, 0.145f, 1f));
                m.SetColor("_MidColor", new Color(0.065f, 0.180f, 0.155f, 1f));
                m.SetColor("_ToxicColor", new Color(0.265f, 0.185f, 0.052f, 1f));
                m.SetColor("_RingColorSafe", PrimordiaPalette.S1BioCyan);
                m.SetColor("_RingColorToxic", PrimordiaPalette.S1ToxinAcid);
                m.SetFloat("_Zone1Radius", scale1Cfg.zone1Radius);
                m.SetFloat("_Zone2Radius", scale1Cfg.zone2Radius);
                m.SetFloat("_MaxRadius", 28.5f);
                m.SetFloat("_ResistanceFactor", 0f);
            });

            Material matDroplet = CreateOrUpdateMaterial("Mat_BioDroplet", Shader.Find("Primordia/BioDroplet"), m =>
            {
                m.SetColor("_ToxicColor", new Color(PrimordiaPalette.S1ToxinAmber.r, PrimordiaPalette.S1ToxinAmber.g, PrimordiaPalette.S1ToxinAmber.b, 0.20f));
                m.SetColor("_AcidRimColor", PrimordiaPalette.S1ToxinAcid);
                m.SetColor("_PureColor", new Color(0.047f, 0.145f, 0.175f, 0.14f));
                m.SetColor("_BioRimColor", PrimordiaPalette.S1BioCyan);
                m.SetColor("_BioInnerColor", PrimordiaPalette.S1BioEmerald);
                m.SetFloat("_Purity", 0.35f);
                m.SetFloat("_Symbiosis", 0.25f);
                m.SetFloat("_FresnelPower", 3.6f);
            });

            Material matOrganism = CreateOrUpdateMaterial("Mat_MicrobeHero", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.055f, 0.22f, 0.27f, 0.88f));
                m.SetColor("_RimColor", PrimordiaPalette.S1BioCyan);
                m.SetColor("_CoreColor", PrimordiaPalette.S1BioEmerald);
                m.SetFloat("_EmissionGain", 1.15f);
            });

            Material matRingUnlit = CreateOrUpdateMaterial("Mat_AbsorptionRing", Shader.Find("Universal Render Pipeline/Unlit"), m =>
            {
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.42f));
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3020;
            });

            Material matGlassShard = CreateOrUpdateMaterial("Mat_PetriShard", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.18f, 0.36f, 0.42f, 0.45f));
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 2950;
                m.SetFloat("_Smoothness", 0.92f);
                m.SetFloat("_Metallic", 0.1f);
            });

            Material matPetriBase = CreateOrUpdateMaterial("Mat_PetriGlass", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texPetri);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Metallic", 0.15f);
                m.SetFloat("_Smoothness", 0.82f);
            });

            Material matConcrete = CreateOrUpdateMaterial("Mat_ConcreteSlab", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texConcrete);
                m.SetColor("_BaseColor", new Color(1.05f, 1.10f, 1.14f, 1f));
                m.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
                m.SetFloat("_Metallic", 0.04f);
                m.SetFloat("_Smoothness", 0.34f);
            });

            Material matRustPipe = CreateOrUpdateMaterial("Mat_RustPipe", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texRust);
                m.SetColor("_BaseColor", new Color(1.30f, 1.12f, 1.02f, 1f));
                m.SetFloat("_Metallic", 0.45f);
                m.SetFloat("_Smoothness", 0.40f);
            });

            Material matPuddleWater = CreateOrUpdateMaterial("Mat_PuddleWater", Shader.Find("Primordia/PuddleWater"), m =>
            {
                m.SetColor("_ToxicWaterColor", new Color(0.14f, 0.21f, 0.13f, 0.86f));
                m.SetColor("_ClearWaterColor", new Color(0.055f, 0.26f, 0.31f, 0.82f));
                m.SetColor("_ToxicZoneTint", new Color(0.38f, 0.26f, 0.07f, 0.90f));
                m.SetColor("_AlgaeGlowColor", new Color(0.20f, 0.80f, 0.46f, 1f));
                m.SetColor("_RingColorSafe", PrimordiaPalette.S1BioCyan);
                m.SetColor("_RingColorToxic", PrimordiaPalette.S1ToxinAcid);
                m.SetFloat("_Zone1Radius", scale2Cfg.zone1Radius);
                m.SetFloat("_Zone2Radius", scale2Cfg.zone2Radius);
                m.SetFloat("_MaxRadius", scale2Cfg.playableRadius);
                m.SetFloat("_Purity", 0.35f);
                m.SetFloat("_Symbiosis", 0.25f);
                m.SetFloat("_ResistanceFactor", 0f);
            });

            Material matAlgaeGlow = CreateOrUpdateMaterial("Mat_AlgaeGlow", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.SetColor("_MembraneColor", new Color(0.08f, 0.32f, 0.24f, 0.92f));
                m.SetColor("_RimColor", PrimordiaPalette.S2AlgaeBio);
                m.SetColor("_CoreColor", PrimordiaPalette.S2AlgaeBio);
                m.SetFloat("_EmissionGain", 0.95f);
                m.SetFloat("_WobbleAmp", 0.015f);
            });

            Material matToxinParticle = CreateOrUpdateMaterial("Mat_ToxinParticle", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1ToxinAmber.r, PrimordiaPalette.S1ToxinAmber.g, PrimordiaPalette.S1ToxinAmber.b, 0.65f));
                m.SetFloat("_HdrScale", 1.0f);
                m.SetFloat("_MaxHdr", 1.25f);
                m.SetFloat("_Softness", 4.0f);
            });

            Material matBioParticle = CreateOrUpdateMaterial("Mat_BioParticle", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.72f));
                m.SetFloat("_HdrScale", 1.2f);
                m.SetFloat("_MaxHdr", 1.55f);
                m.SetFloat("_Softness", 4.2f);
            });

            // 4. Nueva escena limpia
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var mainCamGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var mainCam = mainCamGo.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = PrimordiaPalette.S1BgAbyssal;
            mainCam.nearClipPlane = 0.25f;
            mainCam.farClipPlane = 500f;
            var urpCamData = mainCamGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;
            urpCamData.volumeLayerMask = -1;
            mainCamGo.AddComponent<CinemachineBrain>();
            mainCamGo.AddComponent<AudioListener>();

            var orbitTarget = new GameObject("OrbitTarget");
            orbitTarget.transform.position = Vector3.zero;

            var vcamGo = new GameObject("PrimordiaOrbitVCam");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Priority = 20;
            var lens = vcam.Lens;
            lens.FieldOfView = 44f;
            lens.NearClipPlane = 0.25f;
            lens.FarClipPlane = 500f;
            vcam.Lens = lens;

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");

            // Iluminacion equilibrada (sin quemar centros)
            var keyLightGo = new GameObject("KeyLabLight");
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.65f, 0.88f, 0.96f, 1f);
            keyLight.intensity = 1.25f;
            keyLight.shadows = LightShadows.Soft;
            keyLightGo.transform.rotation = Quaternion.Euler(52f, -34f, 0f);

            var rimLightGo = new GameObject("AbyssalRimLight");
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.18f, 0.56f, 0.64f, 1f);
            rimLight.intensity = 0.55f;
            rimLight.shadows = LightShadows.None;
            rimLightGo.transform.rotation = Quaternion.Euler(24f, 148f, 0f);

            // Rigs de Escala 1 y Escala 2
            var scaleRoot = new GameObject("ScaleSpaceRoot");
            var rig1 = BuildScale1Rig(scaleRoot.transform, scale1Cfg, petriArenaMesh, dropletMeniscusMesh,
                matScale1Floor, matDroplet, matGlassShard, matToxinParticle, matBioParticle);
            var rig2 = BuildScale2Rig(scaleRoot.transform, scale2Cfg, basinFloorMesh, puddleArenaMesh, pipeMesh, algaeMesh,
                miniPetriDiscMesh, miniDropletMesh, matConcrete, matRustPipe, matPuddleWater, matAlgaeGlow,
                matPetriBase, matGlassShard, matDroplet, matBioParticle);

            // Organismo Jugador Evolutivo + Anillo de Absorcion
            var playerObj = BuildPlayerOrganism(bacillusMesh, flagellumMesh, sphereMesh, ringMesh, matOrganism, matRingUnlit);

            // Managers
            var managersGo = new GameObject("PrimordiaManagers");
            managersGo.AddComponent<PrimordiaGameController>();
            var ecoMgr = managersGo.AddComponent<EconomyManager>();
            ecoMgr.SetDefinitions(branches);

            var nodeMgr = managersGo.AddComponent<ResourceNodeManager>();
            nodeMgr.InitializeAssets(sphereMesh, bacillusMesh, crystalMesh, flagellumMesh, matOrganism);

            var scaleMgr = managersGo.AddComponent<ScaleSpaceManager>();
            scaleMgr.RegisterScaleRigs(rig1, rig2);

            var orbitRig = managersGo.AddComponent<OrbitalCameraRig>();
            orbitRig.BindReferences(vcam, orbitTarget.transform);
            orbitRig.ConfigureForScale(scale1Cfg, snapImmediately: true);

            var volCtrl = managersGo.AddComponent<VolumeAtmosphereController>();
            volCtrl.BindReferences(vol, mainCam, keyLight);
            volCtrl.SetScaleImmediate(scale1Cfg);

            managersGo.AddComponent<ShockwavePulseEffect>();
            managersGo.AddComponent<PrimordiaAudio>();
            managersGo.AddComponent<SaveSystem>();
            managersGo.AddComponent<PrimordiaHUD>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PRIMORDIA] Escena reconstruida para recoleccion activa en " + ScenePath);
        }

        private static PlayerOrganismController BuildPlayerOrganism(
            Mesh bacillusMesh,
            Mesh flagellumMesh,
            Mesh sphereMesh,
            Mesh ringMesh,
            Material matOrganism,
            Material matRing)
        {
            var playerGo = new GameObject("PlayerOrganism");
            playerGo.transform.position = new Vector3(0f, 0.35f, 0f);
            var ctrl = playerGo.AddComponent<PlayerOrganismController>();

            // Avatar Escala 1: Bacilo translucido + 2 flagelos
            var s1Root = new GameObject("Scale1Avatar");
            s1Root.transform.SetParent(playerGo.transform, false);
            s1Root.transform.localScale = Vector3.one * 1.45f;
            s1Root.AddComponent<MeshFilter>().sharedMesh = bacillusMesh;
            var s1Mr = s1Root.AddComponent<MeshRenderer>();
            s1Mr.sharedMaterial = matOrganism;
            s1Mr.shadowCastingMode = ShadowCastingMode.Off;

            var flagella = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var fg = new GameObject($"PlayerFlagellum_{i}");
                fg.transform.SetParent(s1Root.transform, false);
                fg.transform.localPosition = new Vector3((i == 0 ? -0.07f : 0.07f), 0f, -0.38f);
                fg.AddComponent<MeshFilter>().sharedMesh = flagellumMesh;
                var fmr = fg.AddComponent<MeshRenderer>();
                fmr.sharedMaterial = matOrganism;
                fmr.shadowCastingMode = ShadowCastingMode.Off;
                flagella[i] = fg.transform;
            }

            // Avatar Escala 2: Nucleo de Colonia Simbiotica + 5 satelites orbitales
            var s2Root = new GameObject("Scale2Avatar");
            s2Root.transform.SetParent(playerGo.transform, false);
            s2Root.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var s2Mr = s2Root.AddComponent<MeshRenderer>();
            s2Mr.sharedMaterial = matOrganism;
            s2Mr.shadowCastingMode = ShadowCastingMode.Off;
            s2Root.transform.localScale = Vector3.one * 1.25f;

            var sats = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                var sat = new GameObject($"ColonyTendril_{i}");
                sat.transform.SetParent(s2Root.transform, false);
                sat.transform.localScale = Vector3.one * 0.42f;
                sat.AddComponent<MeshFilter>().sharedMesh = bacillusMesh;
                var smr = sat.AddComponent<MeshRenderer>();
                smr.sharedMaterial = matOrganism;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                sats[i] = sat.transform;
            }
            s2Root.SetActive(false);

            // Anillo fisico en el suelo indicando Radio de Absorcion actual
            var ringGo = new GameObject("AbsorptionRadiusRing");
            ringGo.transform.SetParent(playerGo.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var ringMr = ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = matRing;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            ctrl.BindAvatarReferences(s1Root.transform, flagella, s2Root.transform, sats, ringGo.transform, ringMr);
            return ctrl;
        }

        private static Scale1MicroscopicRig BuildScale1Rig(
            Transform parent,
            ScaleConfig cfg,
            Mesh arenaMesh,
            Mesh meniscusMesh,
            Material matArenaFloor,
            Material matDroplet,
            Material matGlassShard,
            Material matToxinParticle,
            Material matBioParticle)
        {
            var go = new GameObject("Scale1_MicroscopicRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<Scale1MicroscopicRig>();

            // Sustrato navegable de placa de Petri con 3 zonas visuales claras
            var floorGo = new GameObject("PetriArenaFloor");
            floorGo.transform.SetParent(go.transform, false);
            floorGo.AddComponent<MeshFilter>().sharedMesh = arenaMesh;
            var floorMr = floorGo.AddComponent<MeshRenderer>();
            floorMr.sharedMaterial = matArenaFloor;

            // 6 fragmentos fracturados de la pared de placa de Petri en el borde exterior (r = 28.5)
            float[] starts = { 8f, 68f, 128f, 188f, 248f, 308f };
            float[] sweeps = { 44f, 48f, 42f, 50f, 44f, 46f };
            for (int i = 0; i < starts.Length; i++)
            {
                Mesh shardMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateBrokenPetriShardMesh(28.0f, 29.2f, 2.8f, starts[i], sweeps[i], i + 2.1f),
                    $"Mesh_PetriRimWide_{i}");
                var shardGo = new GameObject($"PetriBrokenRim_{i}");
                shardGo.transform.SetParent(go.transform, false);
                shardGo.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                shardGo.AddComponent<MeshRenderer>().sharedMaterial = matGlassShard;
            }

            // Domo liquido ultra-translucido (solo menisco periferico sutil, centro limpio)
            var dropGo = new GameObject("LiquidMeniscusDome");
            dropGo.transform.SetParent(go.transform, false);
            dropGo.AddComponent<MeshFilter>().sharedMesh = meniscusMesh;
            var dropMr = dropGo.AddComponent<MeshRenderer>();
            dropMr.sharedMaterial = matDroplet;
            dropMr.shadowCastingMode = ShadowCastingMode.Off;

            // Capa A: Particulas circulares ambar concentradas en Zona 3 Toxica
            var toxinPs = CreateRingParticleLayer(go.transform, "AmberToxinParticles", matToxinParticle,
                22f, 21.5f, 4.2f, 0.25f, 0.55f, PrimordiaPalette.S1ToxinAmber, PrimordiaPalette.S1ToxinAcid, 0.22f);

            // Capa B: Micro-motas suaves bioluminiscentes distribuidas por toda la placa
            var bioPs = CreateRingParticleLayer(go.transform, "BioMoteParticles", matBioParticle,
                14f, 14.0f, 8.0f, 0.14f, 0.30f, PrimordiaPalette.S1BioCyan, PrimordiaPalette.S1BioEmerald, 0.28f);

            rig.SetConfig(cfg, null);
            rig.BindRuntimeAssets(floorMr, dropMr, toxinPs, bioPs);
            return rig;
        }

        private static Scale2PuddleRig BuildScale2Rig(
            Transform parent,
            ScaleConfig cfg,
            Mesh basinFloorMesh,
            Mesh puddleDiscMesh,
            Mesh pipeMesh,
            Mesh algaeMesh,
            Mesh petriDiscMesh,
            Mesh miniDropletMesh,
            Material matConcrete,
            Material matRustPipe,
            Material matPuddleWater,
            Material matAlgaeGlow,
            Material matPetriBase,
            Material matGlassShard,
            Material matDroplet,
            Material matBioParticle)
        {
            var go = new GameObject("Scale2_PuddleRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<Scale2PuddleRig>();
            var obstacles = new List<Vector3>();

            // Suelo base oscuro del laboratorio en ruinas
            var baseFloor = new GameObject("RuinedLabFloor");
            baseFloor.transform.SetParent(go.transform, false);
            baseFloor.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            baseFloor.AddComponent<MeshFilter>().sharedMesh = basinFloorMesh;
            baseFloor.AddComponent<MeshRenderer>().sharedMaterial = matConcrete;

            // 12 losas fracturadas de hormigon delimitando el charco (r = 37..43)
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f + 0.14f;
                float dist = 38.0f + (i % 3) * 2.4f;
                Mesh slabMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateFracturedConcreteSlab(6.8f + (i % 2) * 1.6f, 1.4f + (i % 3) * 0.45f, i * 2.3f, 9),
                    $"Mesh_ConcreteSlabWide_{i}");
                var slabGo = new GameObject($"ConcreteSlab_{i}");
                slabGo.transform.SetParent(go.transform, false);
                slabGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, -0.10f, Mathf.Sin(ang) * dist);
                slabGo.transform.localRotation = Quaternion.Euler(0f, i * 33f, 0f);
                slabGo.AddComponent<MeshFilter>().sharedMesh = slabMesh;
                slabGo.AddComponent<MeshRenderer>().sharedMaterial = matConcrete;
            }

            // 6 bloques bajos de escombros navegables dentro de Zona 2/3 como obstaculos suaves
            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f + 0.55f;
                float dist = 17.5f + (i % 2) * 5.0f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                Mesh rockMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateFracturedConcreteSlab(1.85f, 1.05f, i + 7.4f, 8),
                    $"Mesh_LabDebris_{i}");
                var rGo = new GameObject($"LabDebris_{i}");
                rGo.transform.SetParent(go.transform, false);
                rGo.transform.localPosition = pos;
                rGo.transform.localRotation = Quaternion.Euler(0f, i * 57f, 0f);
                rGo.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                rGo.AddComponent<MeshRenderer>().sharedMaterial = matConcrete;
                obstacles.Add(new Vector3(pos.x, pos.z, 1.85f));
            }

            // Tuberias oxidadas navegables hacia el borde del charco
            float[] pipeAngles = { 28f, 118f, 208f, 298f };
            for (int i = 0; i < pipeAngles.Length; i++)
            {
                float rad = pipeAngles[i] * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 32.5f, 0.45f, Mathf.Sin(rad) * 32.5f);
                var pGo = new GameObject($"RustedLabPipe_{i}");
                pGo.transform.SetParent(go.transform, false);
                pGo.transform.localPosition = pos;
                pGo.transform.localRotation = Quaternion.Euler(6f, -pipeAngles[i] + 90f, 0f);
                pGo.AddComponent<MeshFilter>().sharedMesh = pipeMesh;
                pGo.AddComponent<MeshRenderer>().sharedMaterial = matRustPipe;
                obstacles.Add(new Vector3(pos.x, pos.z, 1.35f));
            }

            // Monumento central: Placa de Petri fracturada del Acto 1 en (0, 0, 0)
            var centerPetri = new GameObject("CenterBrokenPetriDish");
            centerPetri.transform.SetParent(go.transform, false);
            centerPetri.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            centerPetri.transform.localScale = Vector3.one * 0.34f;
            var petriFloor = new GameObject("PetriBase");
            petriFloor.transform.SetParent(centerPetri.transform, false);
            petriFloor.AddComponent<MeshFilter>().sharedMesh = petriDiscMesh;
            petriFloor.AddComponent<MeshRenderer>().sharedMaterial = matPetriBase;

            Mesh centerShard = SaveMeshAsset(
                ProceduralMeshFactory.CreateBrokenPetriShardMesh(5.35f, 5.75f, 1.4f, 15f, 210f, 4.1f),
                "Mesh_CenterPetriShard");
            var cShardGo = new GameObject("PetriRim");
            cShardGo.transform.SetParent(centerPetri.transform, false);
            cShardGo.AddComponent<MeshFilter>().sharedMesh = centerShard;
            cShardGo.AddComponent<MeshRenderer>().sharedMaterial = matGlassShard;

            var miniDrop = new GameObject("CenterBioDrop");
            miniDrop.transform.SetParent(centerPetri.transform, false);
            miniDrop.AddComponent<MeshFilter>().sharedMesh = miniDropletMesh;
            miniDrop.AddComponent<MeshRenderer>().sharedMaterial = matDroplet;

            // Agua amplia del charco con 3 zonas radiales
            var waterGo = new GameObject("PuddleWaterSurface");
            waterGo.transform.SetParent(go.transform, false);
            waterGo.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            waterGo.AddComponent<MeshFilter>().sharedMesh = puddleDiscMesh;
            var waterMr = waterGo.AddComponent<MeshRenderer>();
            waterMr.sharedMaterial = matPuddleWater;
            waterMr.shadowCastingMode = ShadowCastingMode.Off;

            // Colonias volumetricas de algas en zonas medias
            var algaeRoots = new List<Transform>();
            for (int i = 0; i < 16; i++)
            {
                float ang = (i / 16f) * Mathf.PI * 2f + (i % 2) * 0.25f;
                float r = 6.5f + (i % 4) * 4.8f;
                var aGo = new GameObject($"AlgaeColony_{i}");
                aGo.transform.SetParent(go.transform, false);
                aGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.14f, Mathf.Sin(ang) * r);
                aGo.transform.localRotation = Quaternion.Euler(0f, i * 43f, 0f);
                aGo.AddComponent<MeshFilter>().sharedMesh = algaeMesh;
                aGo.AddComponent<MeshRenderer>().sharedMaterial = matAlgaeGlow;
                algaeRoots.Add(aGo.transform);
            }

            var mistPs = CreateRingParticleLayer(go.transform, "PuddleBioSpores", matBioParticle,
                14f, 18.0f, 10.0f, 0.20f, 0.42f, PrimordiaPalette.S2AlgaeBio, PrimordiaPalette.S2WaterPure, 0.30f);

            rig.SetConfig(cfg, obstacles);
            rig.BindRuntimeAssets(waterMr, algaeRoots, mistPs);
            go.SetActive(false);
            return rig;
        }

        private static ParticleSystem CreateRingParticleLayer(
            Transform parent,
            string name,
            Material mat,
            float rate,
            float shapeRadius,
            float thickness,
            float minSize,
            float maxSize,
            Color colA,
            Color colB,
            float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.maxParticles = 240;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = shapeRadius;
            shape.donutRadius = thickness;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0.75f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private static List<UpgradeBranchDefinition> CreateUpgradeBranchAssets()
        {
            return new List<UpgradeBranchDefinition>
            {
                CreateOrUpdateBranch("Upgrade_Motility", UpgradeBranchId.Motility, "Propulsión Flagelar",
                    "Aumenta la velocidad y agilidad de desplazamiento.", 14, 18.0, 450.0, 1.56),
                CreateOrUpdateBranch("Upgrade_Chemotaxis", UpgradeBranchId.Chemotaxis, "Campo Quimiotáctico",
                    "Amplía el radio físico de absorción y fuerza del imán.", 14, 24.0, 600.0, 1.58),
                CreateOrUpdateBranch("Upgrade_Metabolism", UpgradeBranchId.Metabolism, "Metabolismo Enzimático",
                    "Multiplica la Biomasa extraída de cada nodo recolectado.", 14, 32.0, 800.0, 1.60),
                CreateOrUpdateBranch("Upgrade_Resistance", UpgradeBranchId.Resistance, "Resistencia Extremófila",
                    "Mitiga la penalización tóxica y acelera la absorción Tier 3.", 14, 45.0, 1125.0, 1.60),
                CreateOrUpdateBranch("Upgrade_Fecundity", UpgradeBranchId.Fecundity, "Fecundidad del Ecosistema",
                    "Aumenta densidad, respawn y probabilidad de nodos Tier 2 y 3.", 14, 60.0, 1500.0, 1.62),
                CreateOrUpdateBranch("Upgrade_SymbioticColony", UpgradeBranchId.SymbioticColony, "Colonia Simbiótica",
                    "Instancia organismos aliados autónomos que cosechan nodos.", 14, 85.0, 2125.0, 1.64)
            };
        }

        private static UpgradeBranchDefinition CreateOrUpdateBranch(string fileName, UpgradeBranchId id, string title, string desc, int maxLvl, double s1Cost, double s2Cost, double growth)
        {
            string path = $"{DataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UpgradeBranchDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<UpgradeBranchDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.id = id;
            asset.displayName = title;
            asset.description = desc;
            asset.maxLevel = maxLvl;
            asset.scale1BaseCost = s1Cost;
            asset.scale2BaseCost = s2Cost;
            asset.costGrowth = growth;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static ScaleConfig CreateScaleConfigAsset(
            string fileName, int scaleIdx, string shortName, string subtitle,
            double baseYield, double ascensionReq, float playableR, float z1R, float z2R, float planeY,
            Color bg, Color fog, float fogDens, Color ambSky, Color ambEq, Color ambGrd,
            float bloom, bool macroDof, float aperture, float focalLen,
            float defDist, float minDist, float maxDist, float fov)
        {
            string path = $"{DataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<ScaleConfig>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ScaleConfig>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.scaleIndex = scaleIdx;
            asset.shortName = shortName;
            asset.subtitle = subtitle;
            asset.baseNodeYield = baseYield;
            asset.ascensionBiomassRequired = ascensionReq;
            asset.playableRadius = playableR;
            asset.zone1Radius = z1R;
            asset.zone2Radius = z2R;
            asset.playPlaneHeight = planeY;
            asset.backgroundColor = bg;
            asset.fogColor = fog;
            asset.fogDensity = fogDens;
            asset.ambientSky = ambSky;
            asset.ambientEquator = ambEq;
            asset.ambientGround = ambGrd;
            asset.baseBloomIntensity = bloom;
            asset.useMacroDepthOfField = macroDof;
            asset.dofAperture = aperture;
            asset.dofFocalLength = focalLen;
            asset.defaultDistance = defDist;
            asset.minDistance = minDist;
            asset.maxDistance = maxDist;
            asset.baseFov = fov;
            asset.defaultPitch = 52f;
            asset.pitchMin = 36f;
            asset.pitchMax = 68f;
            asset.defaultYaw = 24f;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void ConfigurePcProjectSettings()
        {
            PlayerSettings.productName = "PRIMORDIA: Macro-Genesis";
            PlayerSettings.companyName = "PRIMORDIA Studio";

            var pcRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pcRp != null)
            {
                pcRp.supportsHDR = true;
                EditorUtility.SetDirty(pcRp);
                int pcLevel = -1;
                string[] names = QualitySettings.names;
                for (int i = 0; i < names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = pcRp;
                    if (names[i] == "PC") pcLevel = i;
                }
                if (pcLevel >= 0)
                    QualitySettings.SetQualityLevel(pcLevel, true);
            }
        }

        private static void ConfigureVolumeProfile()
        {
            string profilePath = "Assets/Settings/SampleSceneProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) != null)
                AssetDatabase.DeleteAsset(profilePath);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.25f);
            bloom.intensity.Override(0.42f);
            bloom.clamp.Override(3.2f);
            bloom.scatter.Override(0.55f);
            bloom.highQualityFiltering.Override(true);

            var dof = profile.Add<DepthOfField>(true);
            dof.active = true;
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(20.0f);
            dof.aperture.Override(5.4f);
            dof.focalLength.Override(52f);

            var vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.color.Override(new Color(0.02f, 0.043f, 0.055f, 1f));
            vig.intensity.Override(0.26f);
            vig.smoothness.Override(0.45f);

            var cadj = profile.Add<ColorAdjustments>(true);
            cadj.active = true;
            cadj.contrast.Override(10f);
            cadj.saturation.Override(8f);

            foreach (var comp in profile.components)
            {
                if (comp != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(comp)))
                    AssetDatabase.AddObjectToAsset(comp, profile);
            }

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static Material CreateOrUpdateMaterial(string name, Shader shader, System.Action<Material> setup)
        {
            if (shader == null)
                throw new System.Exception($"Shader no encontrado para material {name}");

            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            setup?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D SaveTextureAsset(Texture2D tex, string assetName)
        {
            string path = $"Assets/Primordia/GeneratedTextures/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string assetName)
        {
            string path = $"Assets/Primordia/GeneratedMeshes/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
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
