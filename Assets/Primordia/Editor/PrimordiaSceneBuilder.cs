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
using Primordia.Scales;
using Primordia.UI;
using Primordia.Visuals;

namespace Primordia.Editor
{
    /// <summary>
    /// Constructor determinista de escena y activos para PRIMORDIA: Macro-Genesis (PC URP).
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

            // 1. ScriptableObjects de Mutaciones y Escalas
            List<MutationDefinition> mutations = CreateMutationAssets();
            ScaleConfig scale1Cfg = CreateScaleConfigAsset("Scale_1_Microscopic", 1, "MICROSCÓPICA",
                "Placa de Petri fracturada · Escala en micras", 250.0,
                PrimordiaPalette.S1BgAbyssal,
                new Color(0.045f, 0.095f, 0.118f, 1f), 0.022f,
                new Color(0.08f, 0.22f, 0.25f, 1f), new Color(0.04f, 0.10f, 0.12f, 1f), new Color(0.02f, 0.04f, 0.05f, 1f),
                0.56f, true, 2.0f, 94f, 11.8f, 6.2f, 19.5f, 38f);

            ScaleConfig scale2Cfg = CreateScaleConfigAsset("Scale_2_Puddle", 2, "CHARCO / ESTANQUE",
                "Laboratorio en ruinas · Escala en centímetros", 25000.0,
                new Color(0.035f, 0.055f, 0.068f, 1f),
                new Color(0.068f, 0.112f, 0.122f, 1f), 0.015f,
                new Color(0.11f, 0.22f, 0.24f, 1f), new Color(0.06f, 0.10f, 0.11f, 1f), new Color(0.03f, 0.04f, 0.05f, 1f),
                0.48f, false, 6.5f, 48f, 25.0f, 14.0f, 38.0f, 45f);

            // 2. Texturas y Mallas procedurales serializadas en disco
            Texture2D texPetri = SaveTextureAsset(ProceduralTextureFactory.CreatePetriGlassTexture(512), "Tex_PetriGlass");
            Texture2D texConcrete = SaveTextureAsset(ProceduralTextureFactory.CreateCrackedConcreteTexture(512), "Tex_CrackedConcrete");
            Texture2D texRust = SaveTextureAsset(ProceduralTextureFactory.CreateRustMetalTexture(256), "Tex_RustMetal");
            Texture2D texSoftParticle = SaveTextureAsset(ProceduralTextureFactory.CreateSoftRadialParticleTexture(128), "Tex_SoftParticle");

            Mesh dropletMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSessileDropletMesh(4.4f, 2.75f), "Mesh_BioDroplet");
            Mesh bacillusMesh = SaveMeshAsset(ProceduralMeshFactory.CreateBacillusBodyMesh(), "Mesh_BacillusBody");
            Mesh flagellumMesh = SaveMeshAsset(ProceduralMeshFactory.CreateTaperedFlagellumMesh(), "Mesh_Flagellum");
            Mesh petriDiscMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(9.2f, 64), "Mesh_PetriDisc");
            Mesh puddleDiscMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(13.5f, 64), "Mesh_PuddleDisc");
            Mesh basinFloorMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(32.0f, 64), "Mesh_BasinFloor");
            Mesh pipeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateCorrodedPipeMesh(5.2f, 0.36f, 0.38f), "Mesh_CorrodedPipe");
            Mesh algaeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAlgaeClusterMesh(5), "Mesh_AlgaeCluster");
            Mesh miniDropletMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSessileDropletMesh(0.75f, 0.45f, 16, 24), "Mesh_MiniDroplet");

            var tmpSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphereMesh = tmpSphere.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmpSphere);

            // 3. Materiales URP y Custom HLSL
            Material matDroplet = CreateOrUpdateMaterial("Mat_BioDroplet", Shader.Find("Primordia/BioDroplet"), m =>
            {
                m.SetColor("_ToxicColor", new Color(PrimordiaPalette.S1ToxinAmber.r, PrimordiaPalette.S1ToxinAmber.g, PrimordiaPalette.S1ToxinAmber.b, 0.56f));
                m.SetColor("_AcidRimColor", PrimordiaPalette.S1ToxinAcid);
                m.SetColor("_PureColor", new Color(0.047f, 0.145f, 0.175f, 0.36f));
                m.SetColor("_BioRimColor", PrimordiaPalette.S1BioCyan * 1.4f);
                m.SetColor("_BioInnerColor", PrimordiaPalette.S1BioEmerald);
                m.SetFloat("_Purity", 0f);
                m.SetFloat("_Symbiosis", 0.25f);
            });

            Material matMicrobe = CreateOrUpdateMaterial("Mat_MicrobeHero", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.055f, 0.22f, 0.27f, 0.86f));
                m.SetColor("_RimColor", PrimordiaPalette.S1BioCyan * 1.25f);
                m.SetColor("_CoreColor", PrimordiaPalette.S1BioEmerald * 1.25f);
                m.SetFloat("_EmissionGain", 1.35f);
            });

            Material matSporeInst = CreateOrUpdateMaterial("Mat_SporeInstanced", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.08f, 0.24f, 0.28f, 0.85f));
                m.SetColor("_RimColor", PrimordiaPalette.S1BioCyan * 1.2f);
                m.SetColor("_CoreColor", PrimordiaPalette.S1BioCyan * 1.5f);
                m.SetFloat("_EmissionGain", 1.55f);
            });

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

            Material matPetriBase = CreateOrUpdateMaterial("Mat_PetriGlass", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texPetri);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Metallic", 0.15f);
                m.SetFloat("_Smoothness", 0.86f);
            });

            Material matGlassShard = CreateOrUpdateMaterial("Mat_PetriShard", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.18f, 0.36f, 0.42f, 0.48f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 2950;
                m.SetFloat("_Smoothness", 0.94f);
                m.SetFloat("_Metallic", 0.1f);
            });

            Material matConcrete = CreateOrUpdateMaterial("Mat_ConcreteSlab", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texConcrete);
                m.SetColor("_BaseColor", new Color(1.1f, 1.15f, 1.18f, 1f));
                m.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
                m.SetFloat("_Metallic", 0.04f);
                m.SetFloat("_Smoothness", 0.34f);
            });

            Material matRustPipe = CreateOrUpdateMaterial("Mat_RustPipe", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texRust);
                m.SetColor("_BaseColor", new Color(1.35f, 1.15f, 1.05f, 1f));
                m.SetFloat("_Metallic", 0.45f);
                m.SetFloat("_Smoothness", 0.42f);
            });

            Material matPuddleWater = CreateOrUpdateMaterial("Mat_PuddleWater", Shader.Find("Primordia/PuddleWater"), m =>
            {
                m.SetColor("_ToxicWaterColor", new Color(PrimordiaPalette.S2WaterToxic.r, PrimordiaPalette.S2WaterToxic.g, PrimordiaPalette.S2WaterToxic.b, 0.88f));
                m.SetColor("_ClearWaterColor", new Color(PrimordiaPalette.S2WaterPure.r, PrimordiaPalette.S2WaterPure.g, PrimordiaPalette.S2WaterPure.b, 0.74f));
                m.SetColor("_AlgaeGlowColor", PrimordiaPalette.S2AlgaeBio * 1.5f);
                m.SetFloat("_Purity", 0.2f);
                m.SetFloat("_Symbiosis", 0.35f);
            });

            Material matAlgaeGlow = CreateOrUpdateMaterial("Mat_AlgaeGlow", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.SetColor("_MembraneColor", new Color(0.08f, 0.34f, 0.25f, 0.92f));
                m.SetColor("_RimColor", PrimordiaPalette.S2AlgaeBio * 1.4f);
                m.SetColor("_CoreColor", PrimordiaPalette.S2AlgaeBio * 1.8f);
                m.SetFloat("_EmissionGain", 1.5f);
                m.SetFloat("_WobbleAmp", 0.015f);
            });

            Material matToxinParticle = CreateOrUpdateMaterial("Mat_ToxinParticle", urpUnlit, m =>
            {
                m.SetTexture("_BaseMap", texSoftParticle);
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1ToxinAmber.r, PrimordiaPalette.S1ToxinAmber.g, PrimordiaPalette.S1ToxinAmber.b, 0.65f));
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3050;
            });

            Material matBioParticle = CreateOrUpdateMaterial("Mat_BioParticle", urpUnlit, m =>
            {
                m.SetTexture("_BaseMap", texSoftParticle);
                m.SetColor("_BaseColor", PrimordiaPalette.S1BioCyan * 2.2f);
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3080;
            });

            // 4. Nueva escena limpia
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camara Principal + Cinemachine Brain
            var mainCamGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var mainCam = mainCamGo.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = PrimordiaPalette.S1BgAbyssal;
            mainCam.nearClipPlane = 0.25f;
            mainCam.farClipPlane = 450f;
            var urpCamData = mainCamGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;
            urpCamData.volumeLayerMask = -1;
            mainCamGo.AddComponent<CinemachineBrain>();
            mainCamGo.AddComponent<AudioListener>();

            // Orbit Target y CinemachineCamera
            var orbitTarget = new GameObject("OrbitTarget");
            orbitTarget.transform.position = new Vector3(0f, 1.05f, 0f);

            var vcamGo = new GameObject("PrimordiaOrbitVCam");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Priority = 20;
            var lens = vcam.Lens;
            lens.FieldOfView = 38f;
            lens.NearClipPlane = 0.25f;
            lens.FarClipPlane = 450f;
            vcam.Lens = lens;

            // Global Volume
            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");

            // Iluminacion Cientifica Oscura + Sub-iluminacion Bioluminiscente
            var keyLightGo = new GameObject("KeyLabLight");
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.62f, 0.88f, 0.96f, 1f);
            keyLight.intensity = 1.45f;
            keyLight.shadows = LightShadows.Soft;
            keyLightGo.transform.rotation = Quaternion.Euler(48f, -34f, 0f);

            var rimLightGo = new GameObject("AbyssalRimLight");
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.18f, 0.56f, 0.64f, 1f);
            rimLight.intensity = 0.65f;
            rimLight.shadows = LightShadows.None;
            rimLightGo.transform.rotation = Quaternion.Euler(22f, 148f, 0f);

            var bioLightGo = new GameObject("SubBioPointLight");
            var bioLight = bioLightGo.AddComponent<Light>();
            bioLight.type = LightType.Point;
            bioLight.color = PrimordiaPalette.S1BioCyan;
            bioLight.intensity = 3.2f;
            bioLight.range = 18f;
            bioLight.shadows = LightShadows.None;
            bioLightGo.transform.position = new Vector3(0f, -1.6f, 0f);

            // Escala 1 Rig
            var scaleRoot = new GameObject("ScaleSpaceRoot");
            var rig1 = BuildScale1Rig(scaleRoot.transform, scale1Cfg, dropletMesh, bacillusMesh, flagellumMesh, sphereMesh,
                petriDiscMesh, matDroplet, matMicrobe, matSporeInst, matPetriBase, matGlassShard, matToxinParticle, matBioParticle);

            // Escala 2 Rig
            var rig2 = BuildScale2Rig(scaleRoot.transform, scale2Cfg, basinFloorMesh, puddleDiscMesh, pipeMesh, algaeMesh,
                petriDiscMesh, miniDropletMesh, sphereMesh, matConcrete, matRustPipe, matPuddleWater, matAlgaeGlow,
                matSporeInst, matPetriBase, matGlassShard, matDroplet, matBioParticle);

            // Managers
            var managersGo = new GameObject("PrimordiaManagers");
            var gameCtrl = managersGo.AddComponent<PrimordiaGameController>();
            var ecoMgr = managersGo.AddComponent<EconomyManager>();
            ecoMgr.SetDefinitions(mutations);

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
            managersGo.AddComponent<PrimordiaHUD>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PRIMORDIA] Escena principal reconstruida correctamente en " + ScenePath);
        }

        private static Scale1MicroscopicRig BuildScale1Rig(
            Transform parent,
            ScaleConfig cfg,
            Mesh dropletMesh,
            Mesh bacillusMesh,
            Mesh flagellumMesh,
            Mesh sphereMesh,
            Mesh petriDiscMesh,
            Material matDroplet,
            Material matMicrobe,
            Material matSporeInst,
            Material matPetriBase,
            Material matGlassShard,
            Material matToxinParticle,
            Material matBioParticle)
        {
            var go = new GameObject("Scale1_MicroscopicRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<Scale1MicroscopicRig>();

            // Cristal rayado base de placa de Petri
            var petriFloor = new GameObject("PetriGlassSlide");
            petriFloor.transform.SetParent(go.transform, false);
            petriFloor.AddComponent<MeshFilter>().sharedMesh = petriDiscMesh;
            petriFloor.AddComponent<MeshRenderer>().sharedMaterial = matPetriBase;

            // Fragmentos rotos de la pared de la placa de Petri
            float[] shardStarts = { -15f, 48f, 128f, 205f, 282f };
            float[] shardSweeps = { 46f, 54f, 58f, 48f, 52f };
            for (int i = 0; i < shardStarts.Length; i++)
            {
                Mesh shardMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateBrokenPetriShardMesh(5.35f, 5.75f, 1.55f, shardStarts[i], shardSweeps[i], i + 1.3f),
                    $"Mesh_PetriShard1_{i}");
                var shardGo = new GameObject($"PetriBrokenRim_{i}");
                shardGo.transform.SetParent(go.transform, false);
                shardGo.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                shardGo.AddComponent<MeshRenderer>().sharedMaterial = matGlassShard;
            }

            // Gota 3D translucida con MeshCollider para raycast exacto de clic izquierdo
            var dropletGo = new GameObject("BioDroplet");
            dropletGo.transform.SetParent(go.transform, false);
            dropletGo.AddComponent<MeshFilter>().sharedMesh = dropletMesh;
            var dropletMr = dropletGo.AddComponent<MeshRenderer>();
            dropletMr.sharedMaterial = matDroplet;
            dropletMr.shadowCastingMode = ShadowCastingMode.Off;
            var dropletCol = dropletGo.AddComponent<MeshCollider>();
            dropletCol.sharedMesh = dropletMesh;

            // Contenedor de bacterias
            var bacteriaContainer = new GameObject("BacteriaColony");
            bacteriaContainer.transform.SetParent(go.transform, false);

            // Capa A: Particulas toxicas ambar en suspension
            var toxinPs = CreateAmbientParticleLayer(go.transform, "AmberToxinParticles", matToxinParticle,
                38f, new Vector3(0f, 1.15f, 0f), 3.15f, 0.14f, 0.34f,
                PrimordiaPalette.S1ToxinAmber, PrimordiaPalette.S1ToxinAcid, 0.18f);

            // Capa B: Micro-motas bioluminiscentes para Depth of Field macro
            var bioPs = CreateAmbientParticleLayer(go.transform, "BioMoteParticles", matBioParticle,
                16f, new Vector3(0f, 1.4f, 0f), 5.6f, 0.06f, 0.18f,
                PrimordiaPalette.S1BioCyan, PrimordiaPalette.S1BioEmerald, 0.28f);

            rig.SetConfig(cfg, dropletCol);
            rig.BindRuntimeAssets(dropletMr, matMicrobe, matSporeInst, bacillusMesh, flagellumMesh, sphereMesh, bacteriaContainer.transform, toxinPs, bioPs);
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
            Mesh sphereMesh,
            Material matConcrete,
            Material matRustPipe,
            Material matPuddleWater,
            Material matAlgaeGlow,
            Material matSporeInst,
            Material matPetriBase,
            Material matGlassShard,
            Material matDroplet,
            Material matBioParticle)
        {
            var go = new GameObject("Scale2_PuddleRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<Scale2PuddleRig>();

            // Suelo base oscuro del laboratorio en ruinas
            var baseFloor = new GameObject("RuinedLabFloor");
            baseFloor.transform.SetParent(go.transform, false);
            baseFloor.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            baseFloor.AddComponent<MeshFilter>().sharedMesh = basinFloorMesh;
            baseFloor.AddComponent<MeshRenderer>().sharedMaterial = matConcrete;

            // Losas irregulares de hormigon agrietado alrededor de la cuenca del charco
            for (int i = 0; i < 9; i++)
            {
                float ang = (i / 9f) * Mathf.PI * 2f + 0.18f;
                float dist = 13.5f + (i % 3) * 2.2f;
                Mesh slabMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateFracturedConcreteSlab(4.8f + (i % 2) * 1.4f, 0.85f + (i % 3) * 0.35f, i * 2.7f),
                    $"Mesh_ConcreteSlab_{i}");
                var slabGo = new GameObject($"ConcreteSlab_{i}");
                slabGo.transform.SetParent(go.transform, false);
                slabGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, -0.12f, Mathf.Sin(ang) * dist);
                slabGo.transform.localRotation = Quaternion.Euler((i % 2 == 0 ? 2f : -2f), i * 41f, 0f);
                slabGo.AddComponent<MeshFilter>().sharedMesh = slabMesh;
                slabGo.AddComponent<MeshRenderer>().sharedMaterial = matConcrete;
            }

            // Tuberias/restos metalicos oxidados emergiendo hacia el charco
            float[] pipeAngles = { 22f, 115f, 205f, 295f };
            for (int i = 0; i < pipeAngles.Length; i++)
            {
                float rad = pipeAngles[i] * Mathf.Deg2Rad;
                var pGo = new GameObject($"RustedLabPipe_{i}");
                pGo.transform.SetParent(go.transform, false);
                pGo.transform.localPosition = new Vector3(Mathf.Cos(rad) * 11.4f, 0.35f + (i % 2) * 0.18f, Mathf.Sin(rad) * 11.4f);
                pGo.transform.localRotation = Quaternion.Euler(8f + i * 3f, -pipeAngles[i] + 90f, 5f);
                pGo.AddComponent<MeshFilter>().sharedMesh = pipeMesh;
                pGo.AddComponent<MeshRenderer>().sharedMaterial = matRustPipe;
            }

            // Placa de Petri rota a escala real en el centro exacto del charco (conecta visualmente con Escala 1)
            var centerPetri = new GameObject("CenterBrokenPetriDish");
            centerPetri.transform.SetParent(go.transform, false);
            centerPetri.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            centerPetri.transform.localScale = Vector3.one * 0.38f;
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

            // Superficie del charco reflectante con shader PuddleWater
            var waterGo = new GameObject("PuddleWaterSurface");
            waterGo.transform.SetParent(go.transform, false);
            waterGo.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            waterGo.AddComponent<MeshFilter>().sharedMesh = puddleDiscMesh;
            var waterMr = waterGo.AddComponent<MeshRenderer>();
            waterMr.sharedMaterial = matPuddleWater;
            waterMr.shadowCastingMode = ShadowCastingMode.Off;
            var waterCol = waterGo.AddComponent<MeshCollider>();
            waterCol.sharedMesh = puddleDiscMesh;

            // Colonias volumetricas de algas bioluminiscentes
            var algaeRoots = new List<Transform>();
            for (int i = 0; i < 14; i++)
            {
                float ang = (i / 14f) * Mathf.PI * 2f + (i % 2) * 0.22f;
                float r = 2.6f + (i % 4) * 2.15f;
                var aGo = new GameObject($"AlgaeColony_{i}");
                aGo.transform.SetParent(go.transform, false);
                aGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.14f, Mathf.Sin(ang) * r);
                aGo.transform.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
                aGo.AddComponent<MeshFilter>().sharedMesh = algaeMesh;
                aGo.AddComponent<MeshRenderer>().sharedMaterial = matAlgaeGlow;
                algaeRoots.Add(aGo.transform);
            }

            var mistPs = CreateAmbientParticleLayer(go.transform, "PuddleBioSpores", matBioParticle,
                16f, new Vector3(0f, 0.7f, 0f), 10.5f, 0.12f, 0.28f,
                PrimordiaPalette.S2AlgaeBio, PrimordiaPalette.S2WaterPure, 0.35f);

            rig.SetConfig(cfg, waterCol);
            rig.BindRuntimeAssets(waterMr, matAlgaeGlow, matSporeInst, sphereMesh, algaeRoots, mistPs);
            go.SetActive(false);
            return rig;
        }

        private static ParticleSystem CreateAmbientParticleLayer(
            Transform parent,
            string name,
            Material mat,
            float rate,
            Vector3 center,
            float radius,
            float minSize,
            float maxSize,
            Color colA,
            Color colB,
            float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.maxParticles = 320;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static List<MutationDefinition> CreateMutationAssets()
        {
            var list = new List<MutationDefinition>
            {
                CreateOrUpdateMutation("Mutation_Mitosis", MutationId.MitosisExtremofila,
                    "Mitosis Extremófila",
                    "Acelera la división celular y añade nuevas bacterias activas dentro del espécimen.",
                    "+Biomasa/seg · Instancia nuevas bacterias", 12.0, 1.38, 1.8),
                CreateOrUpdateMutation("Mutation_Flagella", MutationId.FlagelosPropulsores,
                    "Flagelos Propulsores",
                    "Desarrolla flagelos ondulantes para propulsión fluida y mayor metabolismo celular.",
                    "+Motilidad y flagelos 3D · +14% tasa global", 24.0, 1.42, 2.6),
                CreateOrUpdateMutation("Mutation_Enzymes", MutationId.EnzimasPurificadoras,
                    "Enzimas Purificadoras",
                    "Degrada toxinas ámbar y aclara progresivamente el medio acuoso hacia turquesa puro.",
                    "-Toxinas ámbar · Aclara shader del líquido", 38.0, 1.45, 4.2),
                CreateOrUpdateMutation("Mutation_Symbiosis", MutationId.SimbiosisBioluminiscente,
                    "Simbiosis Bioluminiscente",
                    "Amplifica el resplandor orgánico HDR, añade esporas y potencia el Pulso Químico.",
                    "+Bloom bioluminiscente · +45% potencia pulso", 60.0, 1.48, 7.2)
            };
            return list;
        }

        private static MutationDefinition CreateOrUpdateMutation(string fileName, MutationId id, string title, string desc, string impact, double baseCost, double growth, double baseProd)
        {
            string path = $"{DataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<MutationDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MutationDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.id = id;
            asset.displayName = title;
            asset.description = desc;
            asset.impactTag = impact;
            asset.baseCost = baseCost;
            asset.costGrowth = growth;
            asset.baseProductionPerSec = baseProd;
            asset.visualSaturationLevel = 8;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static ScaleConfig CreateScaleConfigAsset(
            string fileName,
            int scaleIdx,
            string shortName,
            string subtitle,
            double threshold,
            Color bg,
            Color fog,
            float fogDens,
            Color ambSky,
            Color ambEq,
            Color ambGrd,
            float bloom,
            bool macroDof,
            float aperture,
            float focalLen,
            float defDist,
            float minDist,
            float maxDist,
            float fov)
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
            asset.unlockBiomassThreshold = threshold;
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
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void ConfigurePcProjectSettings()
        {
            PlayerSettings.productName = "PRIMORDIA: Macro-Genesis";
            PlayerSettings.companyName = "PRIMORDIA Studio";

            // Asegura calidad PC activa y asignada al RPAsset PC sin referencias moviles huerfanas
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
            bloom.threshold.Override(1.08f);
            bloom.intensity.Override(0.56f);
            bloom.scatter.Override(0.62f);
            bloom.highQualityFiltering.Override(true);

            var dof = profile.Add<DepthOfField>(true);
            dof.active = true;
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(11.8f);
            dof.aperture.Override(2.0f);
            dof.focalLength.Override(94f);

            var vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.color.Override(new Color(0.02f, 0.043f, 0.055f, 1f));
            vig.intensity.Override(0.28f);
            vig.smoothness.Override(0.45f);

            var cadj = profile.Add<ColorAdjustments>(true);
            cadj.active = true;
            cadj.contrast.Override(12f);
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
