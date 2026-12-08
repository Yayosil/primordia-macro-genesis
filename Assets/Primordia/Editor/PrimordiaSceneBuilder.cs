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
    /// Constructor determinista del Vertical Slice Comercial Escala 1-2:
    /// - Zonas organicas FBM + causticas (sin anillos radar duros)
    /// - Capas de paralaje sumergidas (Y = -2.5..-6.0) con fibras, sedimento y burbujas ascendentes
    /// - Mutacion fisica del jugador, 6 ramas unicas por escala, Flujo Metabolico y Micro-Eventos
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
            EnsureAllPrimordiaShadersAlwaysIncluded();
            ConfigureVolumeProfile();

            // 1. ScriptableObjects con identidades unicas por escala
            List<UpgradeBranchDefinition> branches = CreateUpgradeBranchAssets();
            ScaleConfig scale1Cfg = CreateScaleConfigAsset("Scale_1_Microscopic", 1, "I. ERA PROCARIOTA · ABIOGÉNESIS",
                "Placa de Petri — Caldo Primordial",
                baseYield: 1.0, ascensionReq: 250000.0,
                playableR: 26.0f, z1R: 10.5f, z2R: 18.5f, planeY: 0.35f,
                bg: PrimordiaPalette.S1BgAbyssal,
                fog: new Color(0.032f, 0.068f, 0.088f, 1f), fogDens: 0.010f,
                ambSky: new Color(0.09f, 0.22f, 0.26f, 1f), ambEq: new Color(0.05f, 0.11f, 0.13f, 1f), ambGrd: new Color(0.02f, 0.04f, 0.05f, 1f),
                bloom: 0.42f, macroDof: true, aperture: 5.4f, focalLen: 52f,
                defDist: 20.0f, minDist: 12.0f, maxDist: 32.0f, fov: 44f);

            ScaleConfig scale2Cfg = CreateScaleConfigAsset("Scale_2_Puddle", 2, "II. ERA METAZOA · SIMBIOGÉNESIS",
                "Charco de Laboratorio — Ecosistema Colonial",
                baseYield: 3.5, ascensionReq: 1200000.0,
                playableR: 32.5f, z1R: 12.5f, z2R: 23.0f, planeY: 0.55f,
                bg: new Color(0.025f, 0.044f, 0.056f, 1f),
                fog: new Color(0.045f, 0.080f, 0.092f, 1f), fogDens: 0.0082f,
                ambSky: new Color(0.11f, 0.22f, 0.24f, 1f), ambEq: new Color(0.06f, 0.10f, 0.11f, 1f), ambGrd: new Color(0.03f, 0.04f, 0.05f, 1f),
                bloom: 0.38f, macroDof: false, aperture: 8.0f, focalLen: 42f,
                defDist: 28.0f, minDist: 16.0f, maxDist: 44.0f, fov: 46f);

            // 2. Texturas y mallas procedurales
            Texture2D texPetri = SaveTextureAsset(ProceduralTextureFactory.CreatePetriGlassTexture(512), "Tex_PetriGlass");
            Texture2D texConcrete = SaveTextureAsset(ProceduralTextureFactory.CreateCrackedConcreteTexture(512), "Tex_CrackedConcrete");
            Texture2D texRust = SaveTextureAsset(ProceduralTextureFactory.CreateRustMetalTexture(256), "Tex_RustMetal");
            Texture2D texSoftGlow = SaveTextureAsset(ProceduralTextureFactory.CreateSoftGlowCircleTexture(256), "Tex_SoftGlowCircle");

            Mesh petriArenaMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(64.0f, 72), "Mesh_PetriArenaFloor");
            Mesh abyssalBedMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(220.0f, 64), "Mesh_AbyssalBed");
            Mesh dropletMeniscusMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSessileDropletMesh(27.2f, 1.15f, 22, 56), "Mesh_BioDropletMeniscus");
            Mesh bacillusMesh = SaveMeshAsset(ProceduralMeshFactory.CreateBacillusBodyMesh(0.24f, 0.42f, 18, 20), "Mesh_BacillusBody");
            Mesh flagellumMesh = SaveMeshAsset(ProceduralMeshFactory.CreateTaperedFlagellumMesh(1.35f, 0.072f, 14, 8), "Mesh_Flagellum");
            Mesh crystalMesh = SaveMeshAsset(ProceduralMeshFactory.CreateResourceCrystalMesh(0.36f, 0.62f), "Mesh_ResourceCrystal");
            Mesh auraDiscMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(1.0f, 56), "Mesh_AbsorptionAuraDisc");
            Mesh cystMesh = SaveMeshAsset(ProceduralMeshFactory.CreateCystSphereMesh(1.45f, 16, 22), "Mesh_NutrientCyst");

            Mesh[] fiberMeshes =
            {
                SaveMeshAsset(ProceduralMeshFactory.CreateOrganicFiberMesh(8.0f, 0.25f, 1.1f), "Mesh_OrganicFiber_0"),
                SaveMeshAsset(ProceduralMeshFactory.CreateOrganicFiberMesh(10.5f, 0.30f, 2.7f), "Mesh_OrganicFiber_1"),
                SaveMeshAsset(ProceduralMeshFactory.CreateOrganicFiberMesh(6.5f, 0.20f, 4.3f), "Mesh_OrganicFiber_2")
            };

            Mesh puddleArenaMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(118.0f, 72), "Mesh_PuddleArenaWater");
            Mesh shorelineMesh = SaveMeshAsset(ProceduralMeshFactory.CreateIrregularShorelineRingMesh(42.0f, 210.0f, 1.45f, 96), "Mesh_PuddleIrregularShoreline");
            Mesh pipeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateFlangedCorrodedPipeMesh(7.2f, 0.45f, 0.48f), "Mesh_FlangedPipe");
            Mesh algaeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAlgaeClusterMesh(5), "Mesh_AlgaeCluster");
            Mesh centerPetriBaseMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiscMesh(4.35f, 48), "Mesh_CenterPetriBase");
            Mesh miniDropletMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSessileDropletMesh(0.75f, 0.45f, 16, 24), "Mesh_MiniDroplet");

            // Nuevas mallas taxonomicas (8 especies), aliados evolucionados, joyas ARN y flora bentonica
            Mesh diatomMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDiatomStarFrustuleMesh(1.05f, 0.30f), "Mesh_DiatomFrustule");
            Mesh jellyBellMesh = SaveMeshAsset(ProceduralMeshFactory.CreateJellyfishBellMesh(0.88f, 0.74f), "Mesh_JellyfishBell");
            Mesh nudiBodyMesh = SaveMeshAsset(ProceduralMeshFactory.CreateNudibranchBodyMesh(1.65f, 0.58f), "Mesh_NudibranchBody");
            Mesh nudiCerataMesh = SaveMeshAsset(ProceduralMeshFactory.CreateNudibranchCerataMesh(0.62f, 0.085f), "Mesh_NudibranchCerata");
            Mesh anomBodyMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAnomalocarisBodyMesh(1.95f, 0.54f), "Mesh_AnomalocarisBody");
            Mesh anomFinMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAnomalocarisFinMesh(0.62f, 0.30f), "Mesh_AnomalocarisFin");
            Mesh anomAppMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAnomalocarisAppendageMesh(0.72f, 0.065f), "Mesh_AnomalocarisAppendage");
            Mesh tardigradeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateTardigradeAllyMesh(0.68f, 0.24f), "Mesh_TardigradeAlly");
            Mesh mantaMesh = SaveMeshAsset(ProceduralMeshFactory.CreateMantaRayAllyMesh(1.05f, 0.85f), "Mesh_MantaRayAlly");
            Mesh rnaHelixMesh = SaveMeshAsset(ProceduralMeshFactory.CreateRnaHelixRibbonMesh(0.66f, 0.18f), "Mesh_RnaHelix");
            Mesh benthicFilamentMesh = SaveMeshAsset(ProceduralMeshFactory.CreateBenthicFilamentMesh(1.15f, 0.14f, 1.3f), "Mesh_BenthicFilament");
            Mesh seaAnemoneMesh = SaveMeshAsset(ProceduralMeshFactory.CreateSeaAnemoneMesh(0.45f, 0.68f), "Mesh_SeaAnemone");
            Mesh phageMesh = SaveMeshAsset(ProceduralMeshFactory.CreateBacteriophageMesh(1.0f), "Mesh_Bacteriophage");
            Mesh chaetognathMesh = SaveMeshAsset(ProceduralMeshFactory.CreateChaetognathMesh(1.0f), "Mesh_Chaetognath");
            Mesh phageCapsidMesh = SaveMeshAsset(ProceduralMeshFactory.CreatePhageCapsidMesh(1.0f), "Mesh_PhageCapsid");
            Mesh phageSheathMesh = SaveMeshAsset(ProceduralMeshFactory.CreatePhageSheathMesh(1.0f), "Mesh_PhageSheath");
            Mesh phageLegMesh = SaveMeshAsset(ProceduralMeshFactory.CreatePhageLegMesh(1.0f), "Mesh_PhageLeg");
            Mesh amoebaCoreMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAmoebaCoreMesh(1.0f), "Mesh_AmoebaCore");
            Mesh amoebaPodMesh = SaveMeshAsset(ProceduralMeshFactory.CreateAmoebaPseudopodMesh(1.0f), "Mesh_AmoebaPseudopod");
            Mesh chaetSegMesh = SaveMeshAsset(ProceduralMeshFactory.CreateChaetognathSegmentMesh(0.20f, 0.44f, false), "Mesh_ChaetognathSeg");
            Mesh chaetFinSegMesh = SaveMeshAsset(ProceduralMeshFactory.CreateChaetognathSegmentMesh(0.18f, 0.46f, true), "Mesh_ChaetognathFinSeg");
            Mesh chaetJawMesh = SaveMeshAsset(ProceduralMeshFactory.CreateChaetognathJawMesh(1.0f), "Mesh_ChaetognathJaw");
            Mesh hydraBodyMesh = SaveMeshAsset(ProceduralMeshFactory.CreateHydraBodyMesh(1.0f), "Mesh_HydraBody");
            Mesh levBellMesh = SaveMeshAsset(ProceduralMeshFactory.CreateLeviathanMedusaBellMesh(1.0f, 0.85f), "Mesh_LeviathanBell");
            Mesh euryHeadMesh = SaveMeshAsset(ProceduralMeshFactory.CreateEurypteridHeadMesh(1.0f), "Mesh_EurypteridHead");
            Mesh eurySegMesh = SaveMeshAsset(ProceduralMeshFactory.CreateEurypteridSegmentMesh(0.56f, 0.42f), "Mesh_EurypteridSeg");
            Mesh euryPadMesh = SaveMeshAsset(ProceduralMeshFactory.CreateEurypteridPaddleMesh(1.0f), "Mesh_EurypteridPaddle");
            Mesh dashProwMesh = SaveMeshAsset(ProceduralMeshFactory.CreateDashProwArcMesh(1.12f, 128f, 1.32f), "Mesh_DashProwArc");
            Mesh cavitationMesh = SaveMeshAsset(ProceduralMeshFactory.CreateCavitationRingMesh(0.68f, 1.0f, 40), "Mesh_CavitationRing");
            Mesh mutagenicOctaMesh = SaveMeshAsset(ProceduralMeshFactory.CreateMutagenicOctahedronMesh(0.78f, 1.38f), "Mesh_MutagenicOctahedron");
            Mesh energyRingMesh = SaveMeshAsset(ProceduralMeshFactory.CreateEnergyTorusRingMesh(1.05f, 0.055f, 40, 10), "Mesh_EnergyTorusRing");
            Mesh verticalHelixMesh = SaveMeshAsset(ProceduralMeshFactory.CreateVerticalDoubleHelixMesh(1.85f, 0.36f, 0.056f, 2.0f, 36, 7), "Mesh_VerticalDoubleHelix");
            Mesh multiLobedCystMesh = SaveMeshAsset(ProceduralMeshFactory.CreateMultiLobedCystMesh(1.05f), "Mesh_MultiLobedCyst");
            Mesh cometSporeMesh = SaveMeshAsset(ProceduralMeshFactory.CreateCometSporeMesh(1.05f, 0.18f), "Mesh_CometSpore");
            Mesh detritusChunkMesh = SaveMeshAsset(ProceduralMeshFactory.CreateJaggedDetritusChunkMesh(0.85f), "Mesh_JaggedDetritusChunk");

            var tmpSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphereMesh = tmpSphere.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmpSphere);

            var tmpQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Mesh quadMesh = SaveMeshAsset(Object.Instantiate(tmpQuad.GetComponent<MeshFilter>().sharedMesh), "Mesh_Quad");
            Object.DestroyImmediate(tmpQuad);

            // 3. Materiales URP y Custom HLSL
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader softPartShader = Shader.Find("Primordia/SoftParticle");

            Material matScale1Floor = CreateOrUpdateMaterial("Mat_Scale1ArenaFloor", Shader.Find("Primordia/ZoneArenaFloor"), m =>
            {
                m.SetTexture("_BaseMap", texPetri);
                m.SetColor("_SafeColor", new Color(0.042f, 0.105f, 0.135f, 1f));
                m.SetColor("_CausticColor", new Color(0.098f, 0.880f, 0.820f, 1f));
                m.SetColor("_MidColor", new Color(0.045f, 0.185f, 0.140f, 1f));
                m.SetColor("_ToxicAmber", new Color(0.420f, 0.310f, 0.075f, 1f));
                m.SetColor("_ToxicAcid", new Color(0.580f, 0.235f, 0.085f, 1f));
                m.SetFloat("_Zone1Radius", scale1Cfg.zone1Radius);
                m.SetFloat("_Zone2Radius", scale1Cfg.zone2Radius);
                m.SetFloat("_LethalRadius", scale1Cfg.playableRadius);
                m.SetFloat("_MaxRadius", 62.0f);
                m.SetFloat("_ResistanceFactor", 0f);
                m.SetFloat("_MasteryProgress", 0f);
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
                m.SetColor("_MembraneColor", new Color(0.32f, 0.38f, 0.42f, 0.92f));
                m.SetColor("_RimColor", new Color(0.75f, 0.92f, 0.98f, 1f));
                m.SetColor("_CoreColor", new Color(0.88f, 0.98f, 1.0f, 1f));
                m.SetFloat("_EmissionGain", 1.15f);
            });

            Material matCuticle = CreateOrUpdateMaterial("Mat_PlayerCuticle", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.09f, 0.30f, 0.42f, 0.08f));
                m.SetColor("_RimColor", PrimordiaPalette.Hex("#7DD3FC"));
                m.SetColor("_CoreColor", new Color(0f, 0f, 0f, 0f));
                m.SetFloat("_EmissionGain", 0.55f);
            });

            Material matOrganicAura = CreateOrUpdateMaterial("Mat_OrganicAura", Shader.Find("Primordia/OrganicAura"), m =>
            {
                m.SetColor("_BaseColor", PrimordiaPalette.S1BioCyan);
                m.SetColor("_ToxicColor", PrimordiaPalette.S1ToxinAcid);
                m.SetFloat("_ToxicPulse", 0f);
                m.SetFloat("_FlowBoost", 0f);
                m.SetFloat("_AscensionGlow", 0f);
                m.SetFloat("_MaxHdr", 1.38f);
            });

            Material matTrail = CreateOrUpdateMaterial("Mat_LiquidTrail", urpUnlit, m =>
            {
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.35f));
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3010;
            });

            Material matGlassShard = CreateOrUpdateMaterial("Mat_EvaporationMeniscus", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.14f, 0.42f, 0.50f, 0.24f));
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 2950;
                m.SetFloat("_Smoothness", 0.92f);
                m.SetFloat("_Metallic", 0.05f);
            });

            Material matAbyssalManta = CreateOrUpdateMaterial("Mat_AbyssalManta", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.02f, 0.34f, 0.46f, 0.82f));
                m.SetColor("_RimColor", new Color(0.56f, 0.28f, 0.98f, 1.0f));
                m.SetColor("_CoreColor", new Color(0.04f, 0.72f, 0.76f, 1.0f));
                m.SetColor("_WingTipColor", new Color(0.54f, 0.24f, 0.98f, 1.0f));
                m.SetFloat("_TintStrength", 0.18f);
                m.SetFloat("_EmissionGain", 0.42f);
                m.SetFloat("_MaxHdr", 1.05f);
                m.SetFloat("_WobbleAmp", 0.025f);
            });

            Material matPetriGlassLandmark = CreateOrUpdateMaterial("Mat_PetriGlassLandmark", Shader.Find("Primordia/PetriGlassLandmark"), m =>
            {
                m.SetColor("_GlassTint", new Color(0.10f, 0.34f, 0.40f, 0.34f));
                m.SetColor("_RimColor", new Color(0.65f, 0.96f, 1.0f, 1.0f));
                m.SetFloat("_FresnelPower", 2.2f);
                m.SetFloat("_SpecStrength", 0.78f);
                m.SetFloat("_MaxHdr", 1.45f);
            });

            Material matPetriBase = CreateOrUpdateMaterial("Mat_PetriGlass", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texPetri);
                m.SetColor("_BaseColor", new Color(0.75f, 0.90f, 0.96f, 1f));
                m.SetFloat("_Metallic", 0.18f);
                m.SetFloat("_Smoothness", 0.88f);
            });

            Material matConcrete = CreateOrUpdateMaterial("Mat_ConcreteSlab", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texConcrete);
                m.SetColor("_BaseColor", PrimordiaPalette.Hex("#829098"));
                m.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
                m.SetFloat("_Metallic", 0.05f);
                m.SetFloat("_Smoothness", 0.52f);
            });

            Material matWetConcreteShore = CreateOrUpdateMaterial("Mat_WetConcreteShore", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texConcrete);
                m.SetColor("_BaseColor", PrimordiaPalette.Hex("#768B96"));
                m.SetColor("_EmissionColor", new Color(0.032f, 0.056f, 0.068f, 1f));
                m.EnableKeyword("_EMISSION");
                m.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
                m.SetFloat("_Metallic", 0.06f);
                m.SetFloat("_Smoothness", 0.70f);
            });

            Material matDampMoss = CreateOrUpdateMaterial("Mat_DampMoss", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.08f, 0.24f, 0.15f, 1f));
                m.SetColor("_EmissionColor", PrimordiaPalette.S2AlgaeBio * 0.32f);
                m.EnableKeyword("_EMISSION");
                m.SetFloat("_Smoothness", 0.72f);
            });

            Material matRustPipe = CreateOrUpdateMaterial("Mat_RustPipe", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texRust);
                m.SetColor("_BaseColor", new Color(1.30f, 1.12f, 1.02f, 1f));
                m.SetFloat("_Metallic", 0.48f);
                m.SetFloat("_Smoothness", 0.42f);
            });

            Material matParallaxSilhouette = CreateOrUpdateMaterial("Mat_ParallaxDeep", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.055f, 0.135f, 0.165f, 1f));
                m.SetFloat("_Smoothness", 0.25f);
            });

            Material matAbyssalBed = CreateOrUpdateMaterial("Mat_AbyssalBed", urpUnlit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.014f, 0.032f, 0.042f, 1f));
            });

            Material matPuddleWater = CreateOrUpdateMaterial("Mat_PuddleWater", Shader.Find("Primordia/PuddleWater"), m =>
            {
                m.SetColor("_ToxicWaterColor", new Color(0.06f, 0.13f, 0.14f, 0.80f));
                m.SetColor("_ClearWaterColor", new Color(0.03f, 0.25f, 0.35f, 0.68f));
                m.SetColor("_ToxicZoneTint", new Color(0.44f, 0.28f, 0.06f, 0.84f));
                m.SetColor("_ToxicAcidTint", new Color(0.52f, 0.21f, 0.08f, 0.86f));
                m.SetColor("_AlgaeGlowColor", new Color(0.18f, 0.76f, 0.44f, 1f));
                m.SetColor("_CausticColor", new Color(0.11f, 0.72f, 0.80f, 1f));
                m.SetFloat("_Zone1Radius", scale2Cfg.zone1Radius);
                m.SetFloat("_Zone2Radius", scale2Cfg.zone2Radius);
                m.SetFloat("_LethalRadius", scale2Cfg.playableRadius);
                m.SetFloat("_MaxRadius", 112.0f);
                m.SetFloat("_Purity", 0.35f);
                m.SetFloat("_Symbiosis", 0.25f);
                m.SetFloat("_ResistanceFactor", 0f);
                m.SetFloat("_MasteryProgress", 0f);
            });

            Material matAlgaeGlow = CreateOrUpdateMaterial("Mat_AlgaeGlow", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.SetColor("_MembraneColor", new Color(0.08f, 0.32f, 0.24f, 0.92f));
                m.SetColor("_RimColor", PrimordiaPalette.S2AlgaeBio);
                m.SetColor("_CoreColor", PrimordiaPalette.S2AlgaeBio);
                m.SetFloat("_EmissionGain", 0.90f);
                m.SetFloat("_WobbleAmp", 0.015f);
            });

            Material matToxinParticle = CreateOrUpdateMaterial("Mat_ToxinParticle", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1ToxinAmber.r, PrimordiaPalette.S1ToxinAmber.g, PrimordiaPalette.S1ToxinAmber.b, 0.62f));
                m.SetFloat("_HdrScale", 1.0f);
                m.SetFloat("_MaxHdr", 1.25f);
                m.SetFloat("_Softness", 4.0f);
            });

            Material matBioParticle = CreateOrUpdateMaterial("Mat_BioParticle", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.70f));
                m.SetFloat("_HdrScale", 1.15f);
                m.SetFloat("_MaxHdr", 1.50f);
                m.SetFloat("_Softness", 4.2f);
            });

            Material matDiatomCrystal = CreateOrUpdateMaterial("Mat_DiatomCrystal", Shader.Find("Primordia/DiatomCrystal"), m =>
            {
                m.SetColor("_BaseCrystal", new Color(0.26f, 0.72f, 0.80f, 0.86f));
                m.SetColor("_CoreAqua", PrimordiaPalette.DiatomAqua);
                m.SetColor("_RimCyan", PrimordiaPalette.DiatomAqua);
                m.SetColor("_IridescenceTint", PrimordiaPalette.DiatomMagenta);
                m.SetColor("_GoldShift", PrimordiaPalette.DiatomGold);
                m.SetFloat("_MaxHdr", 1.65f);
            });

            Material matPredatorCrimson = CreateOrUpdateMaterial("Mat_PredatorCrimson", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.52f, 0.08f, 0.14f, 0.94f));
                m.SetColor("_RimColor", PrimordiaPalette.PredatorCrimson);
                m.SetColor("_CoreColor", PrimordiaPalette.PredatorVolcanic);
                m.SetFloat("_EmissionGain", 1.20f);
            });

            Material matPredatorAmoeba = CreateOrUpdateMaterial("Mat_PredatorAmoeba", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.68f, 0.16f, 0.08f, 0.72f));
                m.SetColor("_RimColor", PrimordiaPalette.AmoebaAmber);
                m.SetColor("_CoreColor", PrimordiaPalette.AmoebaCore);
                m.SetFloat("_EmissionGain", 1.10f);
            });

            Material matLeviathanColossus = CreateOrUpdateMaterial("Mat_LeviathanColossus", Shader.Find("Primordia/MicrobeOrganism"), m =>
            {
                m.enableInstancing = true;
                m.SetColor("_MembraneColor", new Color(0.14f, 0.24f, 0.42f, 0.78f));
                m.SetColor("_RimColor", PrimordiaPalette.Leviathan1Rib);
                m.SetColor("_CoreColor", PrimordiaPalette.Leviathan1Bell);
                m.SetFloat("_EmissionGain", 1.25f);
            });

            Shader levAreaShader = Shader.Find("Primordia/LeviathanOrganicArea");
            Material matLeviathanArea = CreateOrUpdateMaterial("Mat_LeviathanArea", levAreaShader != null ? levAreaShader : urpUnlit, m =>
            {
                if (levAreaShader != null)
                {
                    m.SetColor("_CoreColor", PrimordiaPalette.Leviathan1Rib);
                    m.SetColor("_VeinColor", PrimordiaPalette.Leviathan1Tentacle);
                    m.SetFloat("_ChargeProgress", 0f);
                    m.SetFloat("_DetonateFlash", 0f);
                    m.SetFloat("_Alpha", 0f);
                    m.SetFloat("_MaxHdr", 1.65f);
                }
            });

            Material matDashProw = CreateOrUpdateMaterial("Mat_DashProw", urpUnlit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.32f, 1.0f, 0.85f, 0.72f));
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3015;
            });

            Shader diegeticArcShader = Shader.Find("Primordia/DiegeticAbilityArc");
            Material matDiegeticDashArc = CreateOrUpdateMaterial("Mat_DiegeticDashArc", diegeticArcShader != null ? diegeticArcShader : urpUnlit, m =>
            {
                if (diegeticArcShader != null)
                {
                    m.SetColor("_Color", PrimordiaPalette.S1BioEmerald);
                    m.SetColor("_TrackColor", new Color(0.06f, 0.22f, 0.22f, 0.45f));
                    m.SetFloat("_FillAmount", 1f);
                    m.SetFloat("_ArcCenterDeg", 222f);
                    m.SetFloat("_ArcHalfSpanDeg", 40f);
                    m.SetFloat("_InnerRadius", 0.78f);
                    m.SetFloat("_OuterRadius", 0.90f);
                    m.SetFloat("_ReadyGlint", 0f);
                    m.SetFloat("_Alpha", 0.32f);
                    m.SetFloat("_MaxHdr", 1.45f);
                }
            });

            Material matDiegeticVortexArc = CreateOrUpdateMaterial("Mat_DiegeticVortexArc", diegeticArcShader != null ? diegeticArcShader : urpUnlit, m =>
            {
                if (diegeticArcShader != null)
                {
                    m.SetColor("_Color", PrimordiaPalette.MedusaMagenta);
                    m.SetColor("_TrackColor", new Color(0.24f, 0.06f, 0.24f, 0.45f));
                    m.SetFloat("_FillAmount", 1f);
                    m.SetFloat("_ArcCenterDeg", 318f);
                    m.SetFloat("_ArcHalfSpanDeg", 40f);
                    m.SetFloat("_InnerRadius", 0.79f);
                    m.SetFloat("_OuterRadius", 0.90f);
                    m.SetFloat("_ReadyGlint", 0f);
                    m.SetFloat("_Alpha", 0.32f);
                    m.SetFloat("_MaxHdr", 1.45f);
                }
            });

            Material matLeviathanShadow = CreateOrUpdateMaterial("Mat_LeviathanShadow", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(0.01f, 0.02f, 0.03f, 0.65f));
                m.SetFloat("_HdrScale", 0.35f);
                m.SetFloat("_MaxHdr", 0.50f);
                m.SetFloat("_Softness", 2.4f);
            });

            Material matPlayerBaseHalo = CreateOrUpdateMaterial("Mat_PlayerBaseHalo", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(0.2f, 0.95f, 0.95f, 0.34f));
                m.SetFloat("_HdrScale", 1.05f);
                m.SetFloat("_MaxHdr", 1.35f);
                m.SetFloat("_Softness", 3.2f);
            });

            Material matBenthicFlora = CreateOrUpdateMaterial("Mat_BenthicFlora", urpUnlit, m =>
            {
                m.enableInstancing = true;
                m.SetColor("_BaseColor", new Color(0.12f, 0.60f, 0.50f, 0.62f));
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 2990;
            });

            Material matHaloSoft = CreateOrUpdateMaterial("Mat_HaloSoft", softPartShader, m =>
            {
                m.SetTexture("_BaseMap", texSoftGlow);
                m.SetColor("_BaseColor", new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.36f));
                m.SetFloat("_HdrScale", 1.1f);
                m.SetFloat("_MaxHdr", 1.38f);
                m.SetFloat("_Softness", 3.6f);
            });

            Material matShockwavePulse = CreateOrUpdateMaterial("Mat_ShockwavePulse", Shader.Find("Primordia/ShockwavePulse"), m =>
            {
                m.SetColor("_Color", PrimordiaPalette.S1BioCyan);
                m.SetFloat("_Alpha", 0.90f);
                m.SetFloat("_MaxHdr", 1.45f);
            });

            Material matVortexSwirl = CreateOrUpdateMaterial("Mat_VortexSwirl", Shader.Find("Primordia/VortexSwirl"), m =>
            {
                m.SetColor("_PrimaryColor", PrimordiaPalette.DiatomAqua);
                m.SetColor("_SecondaryColor", PrimordiaPalette.MedusaMagenta);
                m.SetFloat("_Progress", 0.25f);
                m.SetFloat("_Opacity", 0.85f);
                m.SetFloat("_SwirlSpeed", 7.5f);
                m.SetFloat("_Arms", 4.0f);
            });

            // 4. Escena limpia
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

            // Rigs Escala 1 y Escala 2 con capa paralaje y transformacion viva por Maestria
            var scaleRoot = new GameObject("ScaleSpaceRoot");
            var rig1 = BuildScale1Rig(scaleRoot.transform, scale1Cfg, petriArenaMesh, abyssalBedMesh, dropletMeniscusMesh,
                miniDropletMesh, fiberMeshes, sphereMesh, algaeMesh, matScale1Floor, matAbyssalBed, matParallaxSilhouette,
                matDroplet, matGlassShard, matAlgaeGlow, matToxinParticle, matBioParticle);
            var rig2 = BuildScale2Rig(scaleRoot.transform, scale2Cfg, abyssalBedMesh, puddleArenaMesh, shorelineMesh, pipeMesh, algaeMesh,
                centerPetriBaseMesh, miniDropletMesh, matConcrete, matWetConcreteShore, matDampMoss, matRustPipe, matAbyssalBed,
                matParallaxSilhouette, matPuddleWater, matAlgaeGlow, matPetriBase, matPetriGlassLandmark, matDroplet, matBioParticle);

            // Jugador evolutivo (8 Formas Taxonomicas en Eras I y II)
            PlayerOrganismController playerCtrl = BuildPlayerOrganism(bacillusMesh, flagellumMesh, sphereMesh, crystalMesh, auraDiscMesh,
                diatomMesh, jellyBellMesh, nudiBodyMesh, nudiCerataMesh, anomBodyMesh, anomFinMesh, anomAppMesh,
                dashProwMesh, matOrganism, matCuticle, matDiatomCrystal, matOrganicAura, matTrail, matBioParticle,
                matPlayerBaseHalo, matDashProw, matDiegeticDashArc, matDiegeticVortexArc);

            // Managers
            var managersGo = new GameObject("PrimordiaManagers");
            managersGo.AddComponent<PrimordiaGameController>();
            var ecoMgr = managersGo.AddComponent<EconomyManager>();
            ecoMgr.SetDefinitions(branches);

            var nodeMgr = managersGo.AddComponent<ResourceNodeManager>();
            nodeMgr.InitializeAssets(sphereMesh, bacillusMesh, rnaHelixMesh, crystalMesh, flagellumMesh,
                tardigradeMesh, jellyBellMesh, mantaMesh, matOrganism, matAbyssalManta, matHaloSoft, matTrail, cometSporeMesh);

            var evtMgr = managersGo.AddComponent<EcosystemEventManager>();
            evtMgr.InitializeAssets(cystMesh, auraDiscMesh, matOrganism, matOrganicAura, matBioParticle,
                rnaHelixMesh, crystalMesh, bacillusMesh, sphereMesh,
                mutagenicOctaMesh, energyRingMesh, verticalHelixMesh, multiLobedCystMesh, detritusChunkMesh);

            var ambEco = managersGo.AddComponent<AmbientEcosystemController>();
            ambEco.InitializeAssets(benthicFilamentMesh, algaeMesh, seaAnemoneMesh, bacillusMesh, matBenthicFlora, matOrganism);

            var predMgr = managersGo.AddComponent<PredatorManager>();
            predMgr.InitializeAssets(phageMesh, chaetognathMesh, matPredatorCrimson);
            predMgr.InitializeExtendedAssets(
                phageCapsidMesh, phageSheathMesh, phageLegMesh,
                amoebaCoreMesh, amoebaPodMesh,
                chaetSegMesh, chaetFinSegMesh, chaetJawMesh,
                hydraBodyMesh, flagellumMesh, sphereMesh, auraDiscMesh,
                levBellMesh, anomFinMesh,
                euryHeadMesh, eurySegMesh, euryPadMesh,
                matPredatorCrimson, matPredatorAmoeba, matLeviathanColossus, matLeviathanShadow, matLeviathanArea,
                matBioParticle, matOrganism, matTrail, quadMesh, detritusChunkMesh);

            var scaleMgr = managersGo.AddComponent<ScaleSpaceManager>();
            scaleMgr.RegisterScaleRigs(rig1, rig2);

            var orbitRig = managersGo.AddComponent<OrbitalCameraRig>();
            orbitRig.BindReferences(vcam, orbitTarget.transform);
            orbitRig.ConfigureForScale(scale1Cfg, snapImmediately: true);

            var volCtrl = managersGo.AddComponent<VolumeAtmosphereController>();
            volCtrl.BindReferences(vol, mainCam, keyLight);
            volCtrl.SetScaleImmediate(scale1Cfg);

            var pulseFx = managersGo.AddComponent<ShockwavePulseEffect>();
            pulseFx.InitializeAssets(auraDiscMesh, cavitationMesh, matShockwavePulse, matVortexSwirl, matBioParticle);
            managersGo.AddComponent<PrimordiaAudio>();
            managersGo.AddComponent<SaveSystem>();
            var hud = managersGo.AddComponent<PrimordiaHUD>();

            var bakedPortraits = PrimordiaCodexIconBaker.BakeAllCodexIcons(playerCtrl, new CodexBakeAssets
            {
                sphereMesh = sphereMesh,
                bacillusMesh = bacillusMesh,
                flagellumMesh = flagellumMesh,
                crystalMesh = crystalMesh,
                rnaHelixMesh = rnaHelixMesh,
                cystMesh = cystMesh,
                tardigradeMesh = tardigradeMesh,
                jellyBellMesh = jellyBellMesh,
                mantaMesh = mantaMesh,
                phageCapsidMesh = phageCapsidMesh,
                phageSheathMesh = phageSheathMesh,
                phageLegMesh = phageLegMesh,
                amoebaCoreMesh = amoebaCoreMesh,
                amoebaPodMesh = amoebaPodMesh,
                chaetSegMesh = chaetSegMesh,
                chaetFinSegMesh = chaetFinSegMesh,
                chaetJawMesh = chaetJawMesh,
                hydraBodyMesh = hydraBodyMesh,
                levBellMesh = levBellMesh,
                anomFinMesh = anomFinMesh,
                euryHeadMesh = euryHeadMesh,
                eurySegMesh = eurySegMesh,
                euryPadMesh = euryPadMesh,
                mutagenicOctaMesh = mutagenicOctaMesh,
                energyRingMesh = energyRingMesh,
                verticalHelixMesh = verticalHelixMesh,
                multiLobedCystMesh = multiLobedCystMesh,
                cometSporeMesh = cometSporeMesh,
                detritusChunkMesh = detritusChunkMesh,
                matOrganism = matOrganism,
                matCuticle = matCuticle,
                matDiatomCrystal = matDiatomCrystal,
                matAbyssalManta = matAbyssalManta,
                matPredatorCrimson = matPredatorCrimson,
                matPredatorAmoeba = matPredatorAmoeba,
                matLeviathanColossus = matLeviathanColossus
            });
            hud.SetBakedCodexPortraits(bakedPortraits);
            EditorUtility.SetDirty(hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PRIMORDIA] Escena pulida (Escala 1-2 paralaje/FBM/eventos) reconstruida en " + ScenePath);
        }

        private static PlayerOrganismController BuildPlayerOrganism(
            Mesh bacillusMesh,
            Mesh flagellumMesh,
            Mesh sphereMesh,
            Mesh crystalMesh,
            Mesh auraDiscMesh,
            Mesh diatomMesh,
            Mesh jellyBellMesh,
            Mesh nudiBodyMesh,
            Mesh nudiCerataMesh,
            Mesh anomBodyMesh,
            Mesh anomFinMesh,
            Mesh anomAppMesh,
            Mesh dashProwMesh,
            Material matOrganism,
            Material matCuticle,
            Material matDiatomCrystal,
            Material matOrganicAura,
            Material matTrail,
            Material matBioParticle,
            Material matPlayerBaseHalo,
            Material matDashProw,
            Material matDiegeticDashArc,
            Material matDiegeticVortexArc)
        {
            var playerGo = new GameObject("PlayerOrganism");
            playerGo.transform.position = new Vector3(0f, 0.35f, 0f);
            var ctrl = playerGo.AddComponent<PlayerOrganismController>();

            var trail = playerGo.AddComponent<TrailRenderer>();
            trail.time = 0.55f;
            trail.startWidth = 0.48f;
            trail.endWidth = 0.04f;
            trail.minVertexDistance = 0.12f;
            trail.sharedMaterial = matTrail;
            trail.startColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0.42f);
            trail.endColor = new Color(PrimordiaPalette.S1BioCyan.r, PrimordiaPalette.S1BioCyan.g, PrimordiaPalette.S1BioCyan.b, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;

            var outerTrailGo = new GameObject("OuterLiquidTrail");
            outerTrailGo.transform.SetParent(playerGo.transform, false);
            var outerTrail = outerTrailGo.AddComponent<TrailRenderer>();
            outerTrail.time = 0.72f;
            outerTrail.startWidth = 0.85f;
            outerTrail.endWidth = 0.08f;
            outerTrail.minVertexDistance = 0.12f;
            outerTrail.sharedMaterial = matTrail;
            outerTrail.startColor = new Color(PrimordiaPalette.S1BioEmerald.r, PrimordiaPalette.S1BioEmerald.g, PrimordiaPalette.S1BioEmerald.b, 0.24f);
            outerTrail.endColor = new Color(PrimordiaPalette.S1BioEmerald.r, PrimordiaPalette.S1BioEmerald.g, PrimordiaPalette.S1BioEmerald.b, 0f);
            outerTrail.shadowCastingMode = ShadowCastingMode.Off;

            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(playerGo.transform, false);

            // Cuticula protectora Fresnel externa (Resistencia Nvl 1+)
            var cuticleGo = new GameObject("ProtectiveCuticle");
            cuticleGo.transform.SetParent(visualRoot.transform, false);
            cuticleGo.transform.localScale = Vector3.one * 1.55f;
            cuticleGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var cuticleMr = cuticleGo.AddComponent<MeshRenderer>();
            cuticleMr.sharedMaterial = matCuticle;
            cuticleMr.shadowCastingMode = ShadowCastingMode.Off;
            cuticleGo.SetActive(false);

            // ================= ERA I (4 FORMAS TAXONOMICAS) =================
            var era1Forms = new Transform[4];

            // 1.0 Coacervado (0%)
            var fCoac = new GameObject("Era1_0_Coacervate");
            fCoac.transform.SetParent(visualRoot.transform, false);
            era1Forms[0] = fCoac.transform;
            var coacMem = CreateBioChild("OuterDroplet", fCoac.transform, sphereMesh, matCuticle, 1.28f,
                PrimordiaPalette.CoacervatePearl, 0.55f);
            var coacCore = CreateBioChild("PulsingCore", fCoac.transform, sphereMesh, matOrganism, 0.48f,
                PrimordiaPalette.ArchaeaTurquoise, 0.95f).transform;

            // 1.1 Arquea Flagelada (20%)
            var fArch = new GameObject("Era1_1_Archaea");
            fArch.transform.SetParent(visualRoot.transform, false);
            era1Forms[1] = fArch.transform;
            CreateBioChild("ArchaeaBody", fArch.transform, bacillusMesh, matOrganism, 1.48f, PrimordiaPalette.ArchaeaTurquoise, 0.72f);
            var archFlagella = new Transform[6];
            Vector3[] archPos =
            {
                new Vector3(-0.09f, 0f, -0.48f), new Vector3(0.09f, 0f, -0.48f),
                new Vector3(-0.22f, 0.04f, -0.34f), new Vector3(0.22f, 0.04f, -0.34f),
                new Vector3(-0.28f, -0.02f, -0.16f), new Vector3(0.28f, -0.02f, -0.16f)
            };
            for (int i = 0; i < 6; i++)
            {
                Color flagCol = (i % 2 == 0) ? PrimordiaPalette.ArchaeaLime : PrimordiaPalette.CoacervatePearl;
                var fg = CreateBioChild($"WhipFlagellum_{i}", fArch.transform, flagellumMesh, matOrganism, 1.25f,
                    flagCol, 0.85f);
                fg.transform.localPosition = archPos[i];
                archFlagella[i] = fg.transform;
            }
            fArch.SetActive(false);

            // 1.2 Eucariota Endosimbiotico (45%)
            var fEuk = new GameObject("Era1_2_Eukaryote");
            fEuk.transform.SetParent(visualRoot.transform, false);
            era1Forms[2] = fEuk.transform;
            CreateBioChild("EukMembrane", fEuk.transform, sphereMesh, matCuticle, 1.52f,
                PrimordiaPalette.EukaryoteIndigo, 0.45f);
            var eukNucleus = CreateBioChild("FacetedNucleus", fEuk.transform, crystalMesh, matOrganism, 0.74f,
                PrimordiaPalette.EukaryoteIndigo, 0.95f).transform;
            var eukMito = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                eukMito[i] = CreateBioChild($"Mitochondrion_{i}", fEuk.transform, bacillusMesh, matOrganism, 0.44f,
                    PrimordiaPalette.EukaryoteGold, 0.95f).transform;
            }
            fEuk.SetActive(false);

            // 1.3 Diatomea Cristalina (75%)
            var fDiatom = new GameObject("Era1_3_Diatom");
            fDiatom.transform.SetParent(visualRoot.transform, false);
            era1Forms[3] = fDiatom.transform;
            var diatomStar = CreateBioChild("SilicaFrustule", fDiatom.transform, diatomMesh, matDiatomCrystal, 1.24f).transform;
            CreateBioChild("SilicaInnerHub", fDiatom.transform, sphereMesh, matOrganism, 0.46f, PrimordiaPalette.DiatomGold, 0.95f);
            fDiatom.SetActive(false);

            // ================= ERA II (4 FORMAS TAXONOMICAS) =================
            var era2Forms = new Transform[4];

            // 2.0 Colonia Volvox (0%)
            var fVolvox = new GameObject("Era2_0_Volvox");
            fVolvox.transform.SetParent(visualRoot.transform, false);
            era2Forms[0] = fVolvox.transform;
            CreateBioChild("VolvoxOuterSphere", fVolvox.transform, sphereMesh, matCuticle, 1.56f,
                PrimordiaPalette.VolvoxAqua, 0.45f);
            var volvoxSubs = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                Color subCol = (i % 2 == 0) ? PrimordiaPalette.VolvoxEmeraldGold : PrimordiaPalette.VolvoxGold;
                volvoxSubs[i] = CreateBioChild($"DaughterColony_{i}", fVolvox.transform, sphereMesh, matOrganism, 0.26f,
                    subCol, 0.88f).transform;
            }
            fVolvox.SetActive(false);

            // 2.1 Medusa Cnidaria (20%)
            var fMedusa = new GameObject("Era2_1_Medusa");
            fMedusa.transform.SetParent(visualRoot.transform, false);
            era2Forms[1] = fMedusa.transform;
            var jBell = CreateBioChild("CnidarianBell", fMedusa.transform, jellyBellMesh, matOrganism, 1.05f,
                PrimordiaPalette.MedusaMagenta, 0.82f).transform;
            jBell.localPosition = new Vector3(0f, 0.14f, 0.12f);
            jBell.localRotation = Quaternion.Euler(28f, 0f, 0f);
            var jTents = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                float ang = (i / 8f) * Mathf.PI * 2f;
                Color tentCol = (i % 2 == 0) ? PrimordiaPalette.MedusaPink : PrimordiaPalette.DiatomAqua;
                var tg = CreateBioChild($"Tentacle_{i}", fMedusa.transform, flagellumMesh, matOrganism, 1.25f,
                    tentCol, 0.85f);
                tg.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.42f, -0.02f, Mathf.Sin(ang) * 0.42f - 0.10f);
                jTents[i] = tg.transform;
            }
            fMedusa.SetActive(false);

            // 2.2 Nudibranquio Abisal (45%)
            var fNudi = new GameObject("Era2_2_Nudibranch");
            fNudi.transform.SetParent(visualRoot.transform, false);
            era2Forms[2] = fNudi.transform;
            CreateBioChild("NudibranchBody", fNudi.transform, nudiBodyMesh, matOrganism, 1.05f,
                PrimordiaPalette.NudibranchBlue, 0.78f);
            var nCerata = new Transform[10];
            Color[] cerataPalette =
            {
                PrimordiaPalette.NudibranchCoral, PrimordiaPalette.NudibranchFuchsia, PrimordiaPalette.AnomalocarisGold
            };
            for (int i = 0; i < 10; i++)
            {
                int pair = i / 2;
                float side = (i % 2 == 0) ? 1f : -1f;
                float zOff = Mathf.Lerp(0.45f, -0.52f, pair / 4f);
                var cg = CreateBioChild($"Cerata_{i}", fNudi.transform, nudiCerataMesh, matOrganism, 1.05f,
                    cerataPalette[pair % cerataPalette.Length], 0.95f);
                cg.transform.localPosition = new Vector3(side * 0.22f, 0.14f, zOff);
                nCerata[i] = cg.transform;
            }
            fNudi.SetActive(false);

            // 2.3 Anomalocaris Primordial (75%)
            var fAnom = new GameObject("Era2_3_Anomalocaris");
            fAnom.transform.SetParent(visualRoot.transform, false);
            era2Forms[3] = fAnom.transform;
            CreateBioChild("AnomalocarisCarapace", fAnom.transform, anomBodyMesh, matOrganism, 1.08f,
                PrimordiaPalette.AnomalocarisPurple, 0.82f);
            for (int e = 0; e < 2; e++)
            {
                var eye = CreateBioChild($"CompoundEye_{e}", fAnom.transform, sphereMesh, matOrganism, 0.18f,
                    PrimordiaPalette.AnomalocarisEye, 1.0f);
                eye.transform.localPosition = new Vector3(e == 0 ? -0.28f : 0.28f, 0.14f, 0.78f);
            }
            var aFins = new Transform[10];
            for (int i = 0; i < 10; i++)
            {
                int pair = i / 2;
                float side = (i % 2 == 0) ? -1f : 1f;
                float zOff = Mathf.Lerp(0.48f, -0.62f, pair / 4f);
                Color finCol = (pair % 2 == 0) ? PrimordiaPalette.AnomalocarisGold : PrimordiaPalette.MedusaMagenta;
                var fin = CreateBioChild($"LateralFlap_{i}", fAnom.transform, anomFinMesh, matOrganism, 1.0f,
                    finCol, 0.85f);
                fin.transform.localPosition = new Vector3(side * 0.24f, 0.02f, zOff);
                fin.transform.localScale = new Vector3(side, 1f, 1f);
                aFins[i] = fin.transform;
            }
            var aApps = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var app = CreateBioChild($"FrontalAppendage_{i}", fAnom.transform, anomAppMesh, matOrganism, 1.0f,
                    PrimordiaPalette.AnomalocarisGold, 0.95f);
                app.transform.localPosition = new Vector3(side * 0.18f, -0.02f, 0.88f);
                app.transform.localScale = new Vector3(side, 1f, 1f);
                aApps[i] = app.transform;
            }
            fAnom.SetActive(false);

            // Halo base de contraste bajo el protagonista
            var baseHaloGo = new GameObject("PlayerBaseHalo");
            baseHaloGo.transform.SetParent(playerGo.transform, false);
            baseHaloGo.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            baseHaloGo.transform.localScale = new Vector3(2.3f, 1f, 2.3f);
            baseHaloGo.AddComponent<MeshFilter>().sharedMesh = auraDiscMesh;
            var baseHaloMr = baseHaloGo.AddComponent<MeshRenderer>();
            baseHaloMr.sharedMaterial = matPlayerBaseHalo;
            baseHaloMr.shadowCastingMode = ShadowCastingMode.Off;
            baseHaloMr.receiveShadows = false;

            // Aura organica de absorcion + 8 motas sensoriales en el borde
            var auraGo = new GameObject("AbsorptionOrganicAura");
            auraGo.transform.SetParent(playerGo.transform, false);
            auraGo.AddComponent<MeshFilter>().sharedMesh = auraDiscMesh;
            var auraMr = auraGo.AddComponent<MeshRenderer>();
            auraMr.sharedMaterial = matOrganicAura;
            auraMr.shadowCastingMode = ShadowCastingMode.Off;
            auraMr.receiveShadows = false;

            var sensorMotes = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                var sm = new GameObject($"AuraSensorMote_{i}");
                sm.transform.SetParent(playerGo.transform, false);
                sm.transform.localScale = Vector3.one * 0.16f;
                sm.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                var smr = sm.AddComponent<MeshRenderer>();
                smr.sharedMaterial = matOrganism;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                sensorMotes[i] = sm.transform;
            }

            var overchargePs = CreateRingParticleLayer(playerGo.transform, "FlowOverchargeParticles", matBioParticle,
                0f, 0.9f, 0.45f, 0.18f, 0.36f, PrimordiaPalette.S1BioEmerald, PrimordiaPalette.S1BioCyan, 0.9f, 0.25f);
            var overMain = overchargePs.main;
            overMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var dashPs = CreateBurstParticleLayer(playerGo.transform, "DashBurstParticles", matBioParticle);

            ctrl.BindTaxonomicForms(
                visualRoot.transform,
                era1Forms, era2Forms,
                coacCore, archFlagella, eukNucleus, eukMito, diatomStar,
                volvoxSubs, jBell, jTents, nCerata, aFins, aApps,
                cuticleMr, trail, auraGo.transform, auraMr, sensorMotes, overchargePs, dashPs);
            var prowGo = new GameObject("DashProwCrest");
            prowGo.transform.SetParent(playerGo.transform, false);
            prowGo.transform.localPosition = new Vector3(0f, 0.04f, 0.62f);
            prowGo.AddComponent<MeshFilter>().sharedMesh = dashProwMesh;
            var prowMr = prowGo.AddComponent<MeshRenderer>();
            prowMr.sharedMaterial = matDashProw;
            prowMr.shadowCastingMode = ShadowCastingMode.Off;
            prowMr.receiveShadows = false;
            prowGo.SetActive(false);

            ctrl.BindBaseHalo(baseHaloMr);
            ctrl.BindOuterTrail(outerTrail);
            ctrl.BindDashProw(prowGo.transform, prowMr);

            // Arcos diegeticos mundo-espacio alineados a camara (Shift siempre; Vórtice solo Era II)
            var dashArcGo = new GameObject("DashDiegeticArc");
            dashArcGo.transform.SetParent(playerGo.transform, false);
            dashArcGo.AddComponent<MeshFilter>().sharedMesh = auraDiscMesh;
            var dashArcMr = dashArcGo.AddComponent<MeshRenderer>();
            dashArcMr.sharedMaterial = matDiegeticDashArc;
            dashArcMr.shadowCastingMode = ShadowCastingMode.Off;
            dashArcMr.receiveShadows = false;
            dashArcGo.SetActive(false);

            var vortexArcGo = new GameObject("VortexDiegeticArc");
            vortexArcGo.transform.SetParent(playerGo.transform, false);
            vortexArcGo.AddComponent<MeshFilter>().sharedMesh = auraDiscMesh;
            var vortexArcMr = vortexArcGo.AddComponent<MeshRenderer>();
            vortexArcMr.sharedMaterial = matDiegeticVortexArc;
            vortexArcMr.shadowCastingMode = ShadowCastingMode.Off;
            vortexArcMr.receiveShadows = false;

            var vortexNodes = new Transform[3];
            for (int n = 0; n < vortexNodes.Length; n++)
            {
                var nodeGo = new GameObject($"VortexArcNode_{n}");
                nodeGo.transform.SetParent(vortexArcGo.transform, false);
                nodeGo.transform.localScale = Vector3.one * 0.036f;
                nodeGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                var nmr = nodeGo.AddComponent<MeshRenderer>();
                nmr.sharedMaterial = matOrganism;
                nmr.shadowCastingMode = ShadowCastingMode.Off;
                nmr.receiveShadows = false;
                vortexNodes[n] = nodeGo.transform;
            }
            vortexArcGo.SetActive(false);

            ctrl.BindDiegeticArcs(dashArcGo.transform, dashArcMr, vortexArcGo.transform, vortexArcMr, vortexNodes);
            return ctrl;
        }

        private static GameObject CreateBioChild(string name, Transform parent, Mesh mesh, Material mat, float scale, Color? tint = null, float boost = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            if (tint.HasValue)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_InstanceTint", tint.Value);
                mpb.SetFloat("_InstanceBoost", boost);
                mr.SetPropertyBlock(mpb);
            }
            return go;
        }

        private static ParticleSystem CreateBurstParticleLayer(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            main.startColor = new ParticleSystem.MinMaxGradient(PrimordiaPalette.S1BioEmerald, PrimordiaPalette.Hex("#FFD166"));
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.4f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static Scale1MicroscopicRig BuildScale1Rig(
            Transform parent, ScaleConfig cfg,
            Mesh arenaMesh, Mesh abyssalBedMesh, Mesh meniscusMesh, Mesh miniDropletMesh,
            Mesh[] fiberMeshes, Mesh sphereMesh, Mesh algaeMesh,
            Material matArenaFloor, Material matAbyssalBed, Material matParallax,
            Material matDroplet, Material matGlassShard, Material matAlgaeGlow,
            Material matToxinParticle, Material matBioParticle)
        {
            var go = new GameObject("Scale1_MicroscopicRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<Scale1MicroscopicRig>();

            // Lecho abisal profundo en Y = -6.5
            var bed = new GameObject("DeepAbyssalBed");
            bed.transform.SetParent(go.transform, false);
            bed.transform.localPosition = new Vector3(0f, -6.5f, 0f);
            bed.AddComponent<MeshFilter>().sharedMesh = abyssalBedMesh;
            bed.AddComponent<MeshRenderer>().sharedMaterial = matAbyssalBed;

            // Capa de paralaje sumergida (Y = -2.5..-5.8): fibras organicas y siluetas celulares profundas
            var parallaxRoot = new GameObject("Scale1_ParallaxDepth");
            parallaxRoot.transform.SetParent(go.transform, false);
            for (int i = 0; i < 18; i++)
            {
                float ang = (i / 18f) * Mathf.PI * 2f + i * 0.35f;
                float r = 4f + (i % 5) * 4.6f;
                float y = -2.6f - (i % 4) * 0.85f;
                var fib = new GameObject($"DeepFiber_{i}");
                fib.transform.SetParent(parallaxRoot.transform, false);
                fib.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                fib.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
                fib.AddComponent<MeshFilter>().sharedMesh = fiberMeshes[i % fiberMeshes.Length];
                fib.AddComponent<MeshRenderer>().sharedMaterial = matParallax;
            }
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f + 0.25f;
                float r = 6f + (i % 4) * 5.2f;
                float y = -3.2f - (i % 3) * 0.9f;
                var sed = new GameObject($"DeepSediment_{i}");
                sed.transform.SetParent(parallaxRoot.transform, false);
                sed.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                sed.transform.localScale = new Vector3(1.8f + (i % 3) * 0.7f, 0.35f, 1.8f + (i % 3) * 0.7f);
                sed.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                sed.AddComponent<MeshRenderer>().sharedMaterial = matParallax;
            }

            // Particulas lentas en suspension profunda (bokeh aumenta al subir Maestria)
            var deepParallaxPs = CreateRingParticleLayer(parallaxRoot.transform, "DeepParallaxParticles", matBioParticle,
                10f, 16f, 9f, 0.26f, 0.56f,
                new Color(0.08f, 0.45f, 0.52f, 0.50f), new Color(0.06f, 0.32f, 0.38f, 0.38f), 0.14f, -3.8f);

            // Sustrato gelatinoso translucido con FBM + causticas (sin anillos duros)
            var floorGo = new GameObject("PetriArenaFloor");
            floorGo.transform.SetParent(go.transform, false);
            floorGo.AddComponent<MeshFilter>().sharedMesh = arenaMesh;
            var floorMr = floorGo.AddComponent<MeshRenderer>();
            floorMr.sharedMaterial = matArenaFloor;

            // Menisco liquido bajo y translucido de evaporacion (sin muro solido que corte al salir a Desecacion UV)
            float[] starts = { 8f, 68f, 128f, 188f, 248f, 308f };
            float[] sweeps = { 44f, 48f, 42f, 50f, 44f, 46f };
            for (int i = 0; i < starts.Length; i++)
            {
                Mesh shardMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateBrokenPetriShardMesh(27.0f, 28.4f, 0.22f, starts[i], sweeps[i], i + 2.1f),
                    $"Mesh_PetriRimWide_{i}");
                var shardGo = new GameObject($"EvaporationMeniscus_{i}");
                shardGo.transform.SetParent(go.transform, false);
                var smf = shardGo.AddComponent<MeshFilter>();
                smf.sharedMesh = shardMesh;
                var smr = shardGo.AddComponent<MeshRenderer>();
                smr.sharedMaterial = matGlassShard;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }
            for (int d = 0; d < 28; d++)
            {
                float ang = (d / 28f) * Mathf.PI * 2f + 0.12f;
                float r = 27.6f + (d % 3) * 0.42f;
                var drop = new GameObject($"PetriMicroDrop_{d}");
                drop.transform.SetParent(go.transform, false);
                drop.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.04f, Mathf.Sin(ang) * r);
                drop.transform.localScale = Vector3.one * (0.28f + (d % 4) * 0.14f);
                drop.AddComponent<MeshFilter>().sharedMesh = miniDropletMesh;
                drop.AddComponent<MeshRenderer>().sharedMaterial = matDroplet;
            }

            var rimColonies = new List<Transform>();
            for (int c = 0; c < 18; c++)
            {
                float ang = (c / 18f) * Mathf.PI * 2f + 0.18f;
                float r = 26.8f + (c % 3) * 0.35f;
                var colGo = new GameObject($"RimMicroColony_{c}");
                colGo.transform.SetParent(go.transform, false);
                colGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.08f, Mathf.Sin(ang) * r);
                colGo.transform.localRotation = Quaternion.Euler(0f, c * 39f, 0f);
                colGo.AddComponent<MeshFilter>().sharedMesh = algaeMesh;
                colGo.AddComponent<MeshRenderer>().sharedMaterial = matAlgaeGlow;
                colGo.SetActive(false);
                rimColonies.Add(colGo.transform);
            }

            var dropGo = new GameObject("LiquidMeniscusDome");
            dropGo.transform.SetParent(go.transform, false);
            dropGo.AddComponent<MeshFilter>().sharedMesh = meniscusMesh;
            var dropMr = dropGo.AddComponent<MeshRenderer>();
            dropMr.sharedMaterial = matDroplet;
            dropMr.shadowCastingMode = ShadowCastingMode.Off;

            var toxinPs = CreateRingParticleLayer(go.transform, "AmberToxinParticles", matToxinParticle,
                22f, 22.0f, 4.4f, 0.28f, 0.60f, PrimordiaPalette.S1ToxinAmber, PrimordiaPalette.S1ToxinAcid, 0.22f, 1.1f);
            var bioPs = CreateRingParticleLayer(go.transform, "BioMoteParticles", matBioParticle,
                14f, 14.0f, 8.0f, 0.14f, 0.30f, PrimordiaPalette.S1BioCyan, PrimordiaPalette.S1BioEmerald, 0.28f, 1.1f);
            CreateRingParticleLayer(go.transform, "DesiccationOuterParticles", matToxinParticle,
                22f, 33.5f, 8.0f, 0.24f, 0.54f,
                new Color(0.92f, 0.24f, 0.14f, 0.58f), new Color(0.96f, 0.56f, 0.18f, 0.58f), 0.34f, 1.15f);

            rig.SetConfig(cfg, null);
            rig.BindRuntimeAssets(floorMr, dropMr, parallaxRoot.transform, toxinPs, bioPs, deepParallaxPs, rimColonies);
            return rig;
        }

        private static Scale2PuddleRig BuildScale2Rig(
            Transform parent, ScaleConfig cfg,
            Mesh abyssalBedMesh, Mesh puddleDiscMesh, Mesh shorelineMesh, Mesh pipeMesh, Mesh algaeMesh,
            Mesh centerPetriBaseMesh, Mesh miniDropletMesh,
            Material matConcrete, Material matWetConcreteShore, Material matDampMoss, Material matRustPipe, Material matAbyssalBed,
            Material matParallax, Material matPuddleWater, Material matAlgaeGlow,
            Material matPetriBase, Material matPetriGlassLandmark, Material matDroplet, Material matBioParticle)
        {
            var go = new GameObject("Scale2_PuddleRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<Scale2PuddleRig>();
            var obstacles = new List<Vector3>();
            var mossRoots = new List<Transform>();

            // Lecho sumergido oscuro Y = -4.9 y rocas subacuaticas Y = -2.4..-4.4
            var deepBed = new GameObject("PuddleSubmergedBed");
            deepBed.transform.SetParent(go.transform, false);
            deepBed.transform.localPosition = new Vector3(0f, -4.9f, 0f);
            deepBed.AddComponent<MeshFilter>().sharedMesh = abyssalBedMesh;
            deepBed.AddComponent<MeshRenderer>().sharedMaterial = matAbyssalBed;

            var parallaxBedRoot = new GameObject("Scale2_ParallaxBed");
            parallaxBedRoot.transform.SetParent(go.transform, false);
            for (int i = 0; i < 20; i++)
            {
                float ang = (i / 20f) * Mathf.PI * 2f + 0.22f;
                float dist = 4.5f + (i % 5) * 6.0f;
                float y = -4.2f + (i % 4) * 0.45f;
                Mesh bedRock = SaveMeshAsset(
                    ProceduralMeshFactory.CreateBeveledConcreteSlabMesh(2.6f + (i % 3) * 0.9f, 1.3f, i + 11.2f, 8),
                    $"Mesh_SubmergedRock_{i}");
                var rGo = new GameObject($"SubmergedBedRock_{i}");
                rGo.transform.SetParent(parallaxBedRoot.transform, false);
                rGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, y, Mathf.Sin(ang) * dist);
                rGo.transform.localRotation = Quaternion.Euler(0f, i * 41f, 0f);
                rGo.AddComponent<MeshFilter>().sharedMesh = bedRock;
                rGo.AddComponent<MeshRenderer>().sharedMaterial = matParallax;
            }

            // Burbujas ascendentes desde el fondo
            var bubblesPs = CreateRisingBubbleLayer(parallaxBedRoot.transform, "SubmergedRisingBubbles", matBioParticle);

            // Base continua de hormigon humedo exterior (>=180m) bajo la orilla para cero cortes negros
            var outerApron = new GameObject("OuterWetConcreteApron");
            outerApron.transform.SetParent(go.transform, false);
            outerApron.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            outerApron.AddComponent<MeshFilter>().sharedMesh = abyssalBedMesh;
            outerApron.AddComponent<MeshRenderer>().sharedMaterial = matWetConcreteShore;

            // Orilla perimetral irregular de hormigon agrietado y humedo (360° rompiendo el plato circular)
            var shoreGo = new GameObject("IrregularConcreteShoreline");
            shoreGo.transform.SetParent(go.transform, false);
            shoreGo.AddComponent<MeshFilter>().sharedMesh = shorelineMesh;
            shoreGo.AddComponent<MeshRenderer>().sharedMaterial = matWetConcreteShore;

            for (int m = 0; m < 14; m++)
            {
                float ang = (m / 14f) * Mathf.PI * 2f + 0.21f;
                float dist = 42.0f + (m % 3) * 2.2f;
                Mesh sMossMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateMossPatchMesh(2.2f + (m % 3) * 0.65f, m + 9.4f),
                    $"Mesh_ShoreMoss_{m}");
                var smGo = new GameObject($"ShorelineMoss_{m}");
                smGo.transform.SetParent(go.transform, false);
                smGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, 1.38f, Mathf.Sin(ang) * dist);
                smGo.AddComponent<MeshFilter>().sharedMesh = sMossMesh;
                smGo.AddComponent<MeshRenderer>().sharedMaterial = matDampMoss;
                mossRoots.Add(smGo.transform);
            }

            // 4 losas arquitectonicas alargadas con chaflan, varillas y musgo en Zona 2 (con colision multi-circulo)
            float[] slabAngles = { 38f, 128f, 218f, 308f };
            float[] slabDists = { 16.5f, 20.5f, 18.0f, 22.0f };
            float[] slabLengths = { 6.6f, 7.8f, 6.2f, 8.2f };
            float[] slabWidths = { 2.3f, 2.7f, 2.2f, 2.8f };
            float[] slabHeights = { 1.45f, 1.75f, 1.35f, 1.85f };
            for (int i = 0; i < 4; i++)
            {
                float rad = slabAngles[i] * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * slabDists[i], 0f, Mathf.Sin(rad) * slabDists[i]);
                float yaw = slabAngles[i] + 62f + i * 19f;

                Mesh slabMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateElongatedBrokenSlabMesh(slabLengths[i], slabWidths[i], slabHeights[i], i + 3.7f),
                    $"Mesh_ElongatedSlab_{i}");
                var sGo = new GameObject($"ArchitecturalSlab_{i}");
                sGo.transform.SetParent(go.transform, false);
                sGo.transform.localPosition = pos;
                sGo.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                sGo.AddComponent<MeshFilter>().sharedMesh = slabMesh;
                sGo.AddComponent<MeshRenderer>().sharedMaterial = matConcrete;

                Mesh slabMoss = SaveMeshAsset(
                    ProceduralMeshFactory.CreateMossPatchMesh(slabWidths[i] * 0.62f, i + 4.3f),
                    $"Mesh_SlabMoss_{i}");
                var smGo = new GameObject("SlabMoss");
                smGo.transform.SetParent(sGo.transform, false);
                smGo.transform.localPosition = new Vector3(-slabLengths[i] * 0.14f, slabHeights[i] + 0.02f, 0f);
                smGo.AddComponent<MeshFilter>().sharedMesh = slabMoss;
                smGo.AddComponent<MeshRenderer>().sharedMaterial = matDampMoss;
                mossRoots.Add(smGo.transform);

                // Multi-circle obstacle approximation along the rotated length axis
                Vector3 axis = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                float rCol = slabWidths[i] * 0.62f;
                float step = slabLengths[i] * 0.30f;
                obstacles.Add(new Vector3(pos.x, pos.z, rCol));
                Vector3 pA = pos + axis * step;
                Vector3 pB = pos - axis * step;
                obstacles.Add(new Vector3(pA.x, pA.z, rCol));
                obstacles.Add(new Vector3(pB.x, pB.z, rCol));
            }

            // 6 tuberias oxidadas con bridas saliendo diagonalmente desde la orilla hacia el charco
            float[] pipeAngles = { 18f, 78f, 144f, 202f, 266f, 326f };
            for (int i = 0; i < pipeAngles.Length; i++)
            {
                float rad = pipeAngles[i] * Mathf.Deg2Rad;
                float pDist = 29.0f + (i % 2) * 3.8f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * pDist, 0.45f, Mathf.Sin(rad) * pDist);
                var pGo = new GameObject($"FlangedLabPipe_{i}");
                pGo.transform.SetParent(go.transform, false);
                pGo.transform.localPosition = pos;
                pGo.transform.localRotation = Quaternion.Euler(7f, -pipeAngles[i] + 90f, 0f);
                pGo.AddComponent<MeshFilter>().sharedMesh = pipeMesh;
                pGo.AddComponent<MeshRenderer>().sharedMaterial = matRustPipe;
                obstacles.Add(new Vector3(pos.x, pos.z, 1.45f));
            }

            // Monumento central inconfundible: Placa de Petri fracturada en 3 segmentos especulares (Escala 1)
            var centerPetri = new GameObject("CenterBrokenPetriDish");
            centerPetri.transform.SetParent(go.transform, false);
            centerPetri.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            centerPetri.transform.localScale = Vector3.one;

            var petriFloor = new GameObject("PetriBase");
            petriFloor.transform.SetParent(centerPetri.transform, false);
            petriFloor.AddComponent<MeshFilter>().sharedMesh = centerPetriBaseMesh;
            petriFloor.AddComponent<MeshRenderer>().sharedMaterial = matPetriBase;

            float[] arcStarts = { 0f, 126f, 248f };
            float[] arcSweeps = { 102f, 92f, 84f };
            for (int a = 0; a < 3; a++)
            {
                Mesh arcMesh = SaveMeshAsset(
                    ProceduralMeshFactory.CreateBrokenPetriShardMesh(4.15f, 4.55f, 1.45f, arcStarts[a], arcSweeps[a], 4.1f + a * 2.3f, 22),
                    $"Mesh_CenterPetriArc_{a}");
                float bisector = (arcStarts[a] + arcSweeps[a] * 0.5f) * Mathf.Deg2Rad;
                var cShardGo = new GameObject($"PetriRimArc_{a}");
                cShardGo.transform.SetParent(centerPetri.transform, false);
                cShardGo.transform.localPosition = new Vector3(Mathf.Cos(bisector) * 0.20f, 0f, Mathf.Sin(bisector) * 0.20f);
                cShardGo.AddComponent<MeshFilter>().sharedMesh = arcMesh;
                var smr = cShardGo.AddComponent<MeshRenderer>();
                smr.sharedMaterial = matPetriGlassLandmark;
                smr.shadowCastingMode = ShadowCastingMode.Off;
            }

            var miniDrop = new GameObject("CenterBioDrop");
            miniDrop.transform.SetParent(centerPetri.transform, false);
            miniDrop.transform.localScale = Vector3.one * 2.1f;
            miniDrop.AddComponent<MeshFilter>().sharedMesh = miniDropletMesh;
            miniDrop.AddComponent<MeshRenderer>().sharedMaterial = matDroplet;

            var waterGo = new GameObject("PuddleWaterSurface");
            waterGo.transform.SetParent(go.transform, false);
            waterGo.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            waterGo.AddComponent<MeshFilter>().sharedMesh = puddleDiscMesh;
            var waterMr = waterGo.AddComponent<MeshRenderer>();
            waterMr.sharedMaterial = matPuddleWater;
            waterMr.shadowCastingMode = ShadowCastingMode.Off;

            // 24 frondas algales que florecen alrededor de los escombros, orilla y monumento central
            var algaeRoots = new List<Transform>();
            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f + (i % 3) * 0.17f;
                float r = 5.4f + (i % 5) * 5.2f;
                var aGo = new GameObject($"AlgaeColony_{i}");
                aGo.transform.SetParent(go.transform, false);
                aGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.14f, Mathf.Sin(ang) * r);
                aGo.transform.localRotation = Quaternion.Euler(0f, i * 43f, 0f);
                aGo.AddComponent<MeshFilter>().sharedMesh = algaeMesh;
                aGo.AddComponent<MeshRenderer>().sharedMaterial = matAlgaeGlow;
                algaeRoots.Add(aGo.transform);
            }

            var mistPs = CreateRingParticleLayer(go.transform, "PuddleBioSpores", matBioParticle,
                14f, 18.0f, 10.0f, 0.20f, 0.42f, PrimordiaPalette.S2AlgaeBio, PrimordiaPalette.S2WaterPure, 0.30f, 1.1f);
            CreateRingParticleLayer(go.transform, "AnoxicOuterParticles", matBioParticle,
                22f, 40.5f, 8.5f, 0.24f, 0.52f,
                new Color(0.68f, 0.10f, 0.42f, 0.56f), new Color(0.92f, 0.18f, 0.32f, 0.56f), 0.32f, 1.15f);

            rig.SetConfig(cfg, obstacles);
            rig.BindRuntimeAssets(waterMr, parallaxBedRoot.transform, algaeRoots, mistPs, bubblesPs, mossRoots);
            go.SetActive(false);
            return rig;
        }

        private static ParticleSystem CreateRingParticleLayer(
            Transform parent, string name, Material mat, float rate, float shapeRadius,
            float thickness, float minSize, float maxSize, Color colA, Color colB, float speed, float yOffset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, yOffset, 0f);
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

        private static ParticleSystem CreateRisingBubbleLayer(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -4.2f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // Emision hacia +Y ascendente

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.12f, 0.65f, 0.72f, 0.45f),
                new Color(0.32f, 0.90f, 0.62f, 0.45f));
            main.maxParticles = 180;

            var em = ps.emission;
            em.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 28f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.3f), new GradientAlphaKey(0f, 1f) }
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
                CreateOrUpdateBranch("Upgrade_Motility", UpgradeBranchId.Motility,
                    "Propulsión Flagelar", "Aumenta significativamente la velocidad y acorta la estela de escape.", "#19F5D8",
                    "Nado Hidrodinámico", "Potencia la natación colonial y el impulso hidrodinámico.", "#19F5D8",
                    5, 18.0, 180.0, 1.58),
                CreateOrUpdateBranch("Upgrade_Chemotaxis", UpgradeBranchId.Chemotaxis,
                    "Campo Quimiotáctico", "Expande notablemente el radio de atracción hacia ATP y ARN.", "#38BDF8",
                    "Red de Absorción", "Amplía tu campo sensorial para atraer ATP, ARN y plásmidos.", "#38BDF8",
                    5, 24.0, 240.0, 1.60),
                CreateOrUpdateBranch("Upgrade_Metabolism", UpgradeBranchId.Metabolism,
                    "Metabolismo Enzimático", "Dispara la biomasa y XP extraída de ATP, ARN y Plásmidos.", "#4DFF88",
                    "Digestión Simbiótica", "Optimiza de golpe el rendimiento metabólico de cada nutriente.", "#4DFF88",
                    5, 32.0, 320.0, 1.62),
                CreateOrUpdateBranch("Upgrade_Resistance", UpgradeBranchId.Resistance,
                    "Resistencia Extremófila", "Refuerza la cutícula para cosechar Plásmidos y amortiguar impactos.", "#F59E0B",
                    "Cutícula Anticorrosiva", "Blinda la membrana en derrames ácidos y reduce pérdidas ante depredadores.", "#F59E0B",
                    5, 45.0, 450.0, 1.62),
                CreateOrUpdateBranch("Upgrade_Fecundity", UpgradeBranchId.Fecundity,
                    "Fecundidad del Sustrato", "Multiplica la densidad y regeneración de nutrientes en la placa.", "#56FF9F",
                    "Floración Algal", "Aumenta de forma marcada el brote de nutrientes en el estanque.", "#56FF9F",
                    5, 60.0, 620.0, 1.64),
                CreateOrUpdateBranch("Upgrade_SymbioticColony", UpgradeBranchId.SymbioticColony,
                    "Colonia Simbiótica", "Recluta pares de aliados evolutivos (hasta Tardígrados bioluminiscentes).", "#A855F7",
                    "Enjambre Colonial", "Despliega pares de aliados evolutivos (hasta Mantarrayas Abisales).", "#A855F7",
                    5, 85.0, 880.0, 1.66)
            };
        }

        private static UpgradeBranchDefinition CreateOrUpdateBranch(
            string fileName, UpgradeBranchId id,
            string s1Name, string s1Desc, string s1Hex,
            string s2Name, string s2Desc, string s2Hex,
            int maxLvl, double s1Cost, double s2Cost, double growth)
        {
            string path = $"{DataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UpgradeBranchDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<UpgradeBranchDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.id = id;
            asset.scale1Name = s1Name;
            asset.scale1Description = s1Desc;
            asset.scale1AccentHex = s1Hex;
            asset.scale2Name = s2Name;
            asset.scale2Description = s2Desc;
            asset.scale2AccentHex = s2Hex;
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

        private static void EnsureAllPrimordiaShadersAlwaysIncluded()
        {
            Object[] gsObjects = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gsObjects == null || gsObjects.Length == 0) return;

            Object gsObj = gsObjects[0];
            var so = new SerializedObject(gsObj);
            SerializedProperty prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null || !prop.isArray) return;

            var existing = new HashSet<Shader>();
            for (int i = 0; i < prop.arraySize; i++)
            {
                var sh = prop.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) existing.Add(sh);
            }

            var toEnsure = new List<Shader>();
            string[] shaderGuids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Primordia/Shaders" });
            for (int i = 0; i < shaderGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(shaderGuids[i]);
                Shader sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh != null) toEnsure.Add(sh);
            }
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpUnlit != null) toEnsure.Add(urpUnlit);
            Shader spritesDefault = Shader.Find("Sprites/Default");
            if (spritesDefault != null) toEnsure.Add(spritesDefault);

            int added = 0;
            for (int i = 0; i < toEnsure.Count; i++)
            {
                Shader sh = toEnsure[i];
                if (sh == null || existing.Contains(sh)) continue;
                int idx = prop.arraySize;
                prop.InsertArrayElementAtIndex(idx);
                prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                existing.Add(sh);
                added++;
            }

            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(gsObj);
                AssetDatabase.SaveAssets();
                Debug.Log($"[PRIMORDIA] Añadidos {added} shaders a m_AlwaysIncludedShaders (total={prop.arraySize}).");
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
