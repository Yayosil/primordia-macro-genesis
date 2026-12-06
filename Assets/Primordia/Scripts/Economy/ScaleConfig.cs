using UnityEngine;

namespace Primordia.Economy
{
    /// <summary>
    /// Configuracion por acto espacial (Escala 1 a 5): umbrales, atmosfera, niebla y enfoque macro.
    /// </summary>
    [CreateAssetMenu(menuName = "Primordia/Scale Config", fileName = "Scale_New")]
    public class ScaleConfig : ScriptableObject
    {
        [Range(1, 5)] public int scaleIndex = 1;
        public string shortName = "MICROSCÓPICA";
        public string subtitle = "Placa de Petri fracturada · Escala en micras";
        public double unlockBiomassThreshold = 250.0;

        [Header("Atmosfera y Post-Processing URP")]
        public Color backgroundColor = new Color(0.031f, 0.063f, 0.078f, 1f);
        public Color fogColor = new Color(0.055f, 0.118f, 0.145f, 1f);
        public float fogDensity = 0.022f;
        public Color ambientSky = new Color(0.09f, 0.22f, 0.26f, 1f);
        public Color ambientEquator = new Color(0.05f, 0.11f, 0.13f, 1f);
        public Color ambientGround = new Color(0.02f, 0.04f, 0.05f, 1f);
        public float baseBloomIntensity = 0.55f;

        [Header("Depth of Field y Camara")]
        public bool useMacroDepthOfField = true;
        public float dofAperture = 2.2f;
        public float dofFocalLength = 92f;
        public float defaultDistance = 12.5f;
        public float minDistance = 6.5f;
        public float maxDistance = 20.0f;
        public float baseFov = 40f;
        public float pitchMin = 16f;
        public float pitchMax = 72f;
        public float defaultPitch = 32f;
        public float defaultYaw = 28f;
    }
}
