using UnityEngine;

namespace Primordia.Economy
{
    /// <summary>
    /// Configuracion espacial, atmosferica y economica por Acto (Escala 1 a 5).
    /// </summary>
    [CreateAssetMenu(menuName = "Primordia/Scale Config", fileName = "Scale_New")]
    public class ScaleConfig : ScriptableObject
    {
        [Range(1, 5)] public int scaleIndex = 1;
        public string shortName = "MICROSCÓPICA";
        public string subtitle = "Placa de Petri fracturada · Escala en micras";

        [Header("Economia y Maestria (~45-60 min/escala)")]
        public double baseNodeYield = 1.0;
        public double ascensionBiomassRequired = 250000.0;

        [Header("Arena Navegable y 3 Zonas")]
        public float playableRadius = 26.0f;
        public float zone1Radius = 10.5f;
        public float zone2Radius = 18.5f;
        public float playPlaneHeight = 0.25f;

        [Header("Atmosfera y Post-Processing URP (Bloom Contenido)")]
        public Color backgroundColor = new Color(0.025f, 0.052f, 0.068f, 1f);
        public Color fogColor = new Color(0.038f, 0.080f, 0.098f, 1f);
        public float fogDensity = 0.012f;
        public Color ambientSky = new Color(0.09f, 0.22f, 0.26f, 1f);
        public Color ambientEquator = new Color(0.05f, 0.11f, 0.13f, 1f);
        public Color ambientGround = new Color(0.02f, 0.04f, 0.05f, 1f);
        [Range(0.30f, 0.55f)] public float baseBloomIntensity = 0.42f;

        [Header("Depth of Field y Camara de Seguimiento")]
        public bool useMacroDepthOfField = true;
        public float dofAperture = 5.4f;
        public float dofFocalLength = 52f;
        public float defaultDistance = 20.0f;
        public float minDistance = 12.0f;
        public float maxDistance = 32.0f;
        public float baseFov = 44f;
        public float pitchMin = 36f;
        public float pitchMax = 68f;
        public float defaultPitch = 52f;
        public float defaultYaw = 24f;
    }
}
