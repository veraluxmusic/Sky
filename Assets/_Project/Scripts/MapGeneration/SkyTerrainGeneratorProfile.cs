using Sky.Core;
using UnityEngine;

namespace Sky.MapGeneration
{
    [CreateAssetMenu(
        fileName = "SkyTerrainGeneratorProfile",
        menuName = "Sky/Map Generation/Sky Terrain Generator Profile")]
    public sealed class SkyTerrainGeneratorProfile : MapGeneratorProfile
    {
        [Header("Generation")]
        [SerializeField] private int seed = 12345;
        [SerializeField] private int width = 1024;
        [SerializeField] private int height = 1024;
        [SerializeField] private short baseElevation = 8;

        [Header("Elevation")]
        [SerializeField] private short maxElevation = 42;
        [SerializeField] private short mountainLevel = 28;

        [Header("Sea Level")]
        [SerializeField, Range(0f, 1f)] private float seaLevelPercentile = 0.34f;
        [SerializeField] private int seaLevelHistogramBinCount = 2048;

        [Header("Noise Scales")]
        [SerializeField] private float continentalScale = 0.0020f;
        [SerializeField] private float hillsScale = 0.0065f;
        [SerializeField] private float detailScale = 0.012f;
        [SerializeField] private float ridgeScale = 0.0032f;

        [Header("Domain Warp")]
        [SerializeField] private float warpScale = 0.0018f;
        [SerializeField] private float warpAmplitude = 18f;

        [Header("Forests")]
        [SerializeField] private float forestScale = 0.018f;
        [SerializeField, Range(0f, 1f)] private float forestThreshold = 0.58f;

        [Header("Macro Shape")]
        [SerializeField, Range(0f, 0.5f)] private float edgeFalloffStart = 0.03f;
        [SerializeField, Range(0f, 0.5f)] private float edgeFalloffEnd = 0.18f;
        [SerializeField] private float heightPower = 1.10f;
        [SerializeField] private float heightContrast = 1.55f;
        [SerializeField] private float heightBias = -0.03f;

        [Header("Height Cleanup")]
        [SerializeField, Range(0, 4)] private int heightSmoothingPassCount = 2;
        [SerializeField, Range(0f, 1f)] private float heightSmoothingStrength = 0.38f;

        [Header("Slope / Buildability")]
        [SerializeField] private float fullSlopeRiseOverRun = 4.5f;
        [SerializeField, Range(0f, 1f)] private float maxBuildableSlope01 = 0.52f;
        [SerializeField, Range(0f, 1f)] private float mountainSlopeThreshold01 = 0.80f;

        public override string DisplayName
        {
            get { return "Sky Terrain"; }
        }

        public override GenerationSettings CreateSettings()
        {
            return new GenerationSettings(
                seed,
                new MapSize(width, height),
                baseElevation);
        }

        protected override IMapGenerator CreateGenerator()
        {
            return new SkyTerrainGenerator(CreateParameters());
        }

        private SkyTerrainGenerationParameters CreateParameters()
        {
            return new SkyTerrainGenerationParameters(
                maxElevation,
                mountainLevel,
                seaLevelPercentile,
                seaLevelHistogramBinCount,
                continentalScale,
                hillsScale,
                detailScale,
                ridgeScale,
                warpScale,
                warpAmplitude,
                forestScale,
                forestThreshold,
                edgeFalloffStart,
                edgeFalloffEnd,
                heightPower,
                heightContrast,
                heightBias,
                heightSmoothingPassCount,
                heightSmoothingStrength,
                fullSlopeRiseOverRun,
                maxBuildableSlope01,
                mountainSlopeThreshold01);
        }

        private void OnValidate()
        {
            width = ClampMapDimension(width);
            height = ClampMapDimension(height);
            baseElevation = ClampElevation(baseElevation);

            maxElevation = (short)Mathf.Clamp(maxElevation, 8, 64);
            mountainLevel = (short)Mathf.Clamp(mountainLevel, 1, maxElevation);

            seaLevelPercentile = Mathf.Clamp01(seaLevelPercentile);
            seaLevelHistogramBinCount = Mathf.Clamp(seaLevelHistogramBinCount, 128, 8192);

            continentalScale = Mathf.Max(0.00001f, continentalScale);
            hillsScale = Mathf.Max(0.00001f, hillsScale);
            detailScale = Mathf.Max(0.00001f, detailScale);
            ridgeScale = Mathf.Max(0.00001f, ridgeScale);

            warpScale = Mathf.Max(0.00001f, warpScale);
            warpAmplitude = Mathf.Max(0f, warpAmplitude);

            forestScale = Mathf.Max(0.00001f, forestScale);
            forestThreshold = Mathf.Clamp01(forestThreshold);

            if (edgeFalloffEnd < edgeFalloffStart)
            {
                edgeFalloffEnd = edgeFalloffStart;
            }

            heightPower = Mathf.Max(0.1f, heightPower);
            heightContrast = Mathf.Max(0.01f, heightContrast);
            heightBias = Mathf.Clamp(heightBias, -1f, 1f);

            heightSmoothingPassCount = Mathf.Clamp(heightSmoothingPassCount, 0, 4);
            heightSmoothingStrength = Mathf.Clamp01(heightSmoothingStrength);

            fullSlopeRiseOverRun = Mathf.Max(0.0001f, fullSlopeRiseOverRun);
            maxBuildableSlope01 = Mathf.Clamp01(maxBuildableSlope01);
            mountainSlopeThreshold01 = Mathf.Clamp01(mountainSlopeThreshold01);
        }
    }
}