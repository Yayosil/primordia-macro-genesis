using UnityEngine;

namespace Primordia.Core
{
    /// <summary>
    /// Registro ligero en Resources con referencias directas a los 12 prefabs PBR y controladores hibridos de Era III
    /// para carga segura en Editor y builds Release sin modificar SampleScene.unity.
    /// </summary>
    [CreateAssetMenu(fileName = "Era3AssetRegistry", menuName = "Primordia/Era3 Asset Registry")]
    public sealed class Era3AssetRegistry : ScriptableObject
    {
        public const string ResourcePath = "Era3AssetRegistry";
        public const string AssetFilePath = "Assets/Primordia/Resources/Era3AssetRegistry.asset";

        [Header("Props Era III")]
        public GameObject propGiantMushroom;
        public GameObject propMossyRootArch;
        public GameObject propMushroomCluster;
        public GameObject propMossyLog;
        public GameObject propMotherNode;
        public GameObject propStratifiedRock;
        public GameObject propMutagenicRelic;
        public GameObject propSporePod;
        public GameObject propAmberResin;

        [Header("Criaturas Rigged Era III")]
        public GameObject charArmoredIsopod;
        public GameObject charFungalSalamander;
        public GameObject charGiantCentipede;
        public GameObject charMossColossus;
        public GameObject charJumpingAmphipod;
        public GameObject charSovereign;
        public GameObject charSymbioticMite;
        public GameObject charAshArachnid;

        [Header("Recolectables PBR Era III")]
        public GameObject pickupSporeCluster;
        public GameObject pickupAmberDrop;
        public GameObject pickupTruffleBulb;

        [Header("Animaciones Hibridas Era III")]
        public RuntimeAnimatorController acMossColossus;
        public RuntimeAnimatorController acSovereign;

        [Header("Entorno y Horizonte Era III")]
        public Texture2D backdropPanorama;
        public Shader backdropSilhouetteShader;

        [Header("Ruinas Post-Humanas Era III (Opcionales Tripo3D)")]
        public GameObject ruinBatteryCellPrefab;
        public GameObject ruinSolarPanelPrefab;
        public GameObject ruinPipeDebrisPrefab;

        [Header("Acoples de Evolucion Era III (Opcionales Tripo3D)")]
        public GameObject propSovereignWing;

        private static Era3AssetRegistry _cached;

        public static Era3AssetRegistry Load()
        {
            if (_cached == null)
                _cached = Resources.Load<Era3AssetRegistry>(ResourcePath);
            return _cached;
        }

        public static void ClearCache()
        {
            _cached = null;
        }

        public bool HasAllAssets()
        {
            return propGiantMushroom != null
                && propMossyRootArch != null
                && propMushroomCluster != null
                && propMossyLog != null
                && propMotherNode != null
                && propStratifiedRock != null
                && propMutagenicRelic != null
                && propSporePod != null
                && propAmberResin != null
                && charArmoredIsopod != null
                && charFungalSalamander != null
                && charGiantCentipede != null
                && charMossColossus != null
                && charJumpingAmphipod != null
                && charSovereign != null
                && charSymbioticMite != null
                && charAshArachnid != null
                && pickupSporeCluster != null
                && pickupAmberDrop != null
                && pickupTruffleBulb != null;
        }
    }
}
