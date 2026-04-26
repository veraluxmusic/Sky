namespace Sky.MapGeneration
{
    public readonly struct SkyTerrainGenerationParameters
    {
        public readonly short MaxElevation;
        public readonly short MountainLevel;

        public readonly float SeaLevelPercentile;
        public readonly int SeaLevelHistogramBinCount;

        public readonly float ContinentalScale;
        public readonly float HillsScale;
        public readonly float DetailScale;
        public readonly float RidgeScale;

        public readonly float WarpScale;
        public readonly float WarpAmplitude;

        public readonly float ForestScale;
        public readonly float ForestThreshold;

        public readonly float EdgeFalloffStart;
        public readonly float EdgeFalloffEnd;
        public readonly float HeightPower;
        public readonly float HeightContrast;
        public readonly float HeightBias;

        public readonly int HeightSmoothingPassCount;
        public readonly float HeightSmoothingStrength;

        public readonly float FullSlopeRiseOverRun;
        public readonly float MaxBuildableSlope01;
        public readonly float MountainSlopeThreshold01;

        public SkyTerrainGenerationParameters(
            short maxElevation,
            short mountainLevel,
            float seaLevelPercentile,
            int seaLevelHistogramBinCount,
            float continentalScale,
            float hillsScale,
            float detailScale,
            float ridgeScale,
            float warpScale,
            float warpAmplitude,
            float forestScale,
            float forestThreshold,
            float edgeFalloffStart,
            float edgeFalloffEnd,
            float heightPower,
            float heightContrast,
            float heightBias,
            int heightSmoothingPassCount,
            float heightSmoothingStrength,
            float fullSlopeRiseOverRun,
            float maxBuildableSlope01,
            float mountainSlopeThreshold01)
        {
            MaxElevation = maxElevation;
            MountainLevel = mountainLevel;

            SeaLevelPercentile = seaLevelPercentile;
            SeaLevelHistogramBinCount = seaLevelHistogramBinCount;

            ContinentalScale = continentalScale;
            HillsScale = hillsScale;
            DetailScale = detailScale;
            RidgeScale = ridgeScale;

            WarpScale = warpScale;
            WarpAmplitude = warpAmplitude;

            ForestScale = forestScale;
            ForestThreshold = forestThreshold;

            EdgeFalloffStart = edgeFalloffStart;
            EdgeFalloffEnd = edgeFalloffEnd;
            HeightPower = heightPower;
            HeightContrast = heightContrast;
            HeightBias = heightBias;

            HeightSmoothingPassCount = heightSmoothingPassCount;
            HeightSmoothingStrength = heightSmoothingStrength;

            FullSlopeRiseOverRun = fullSlopeRiseOverRun;
            MaxBuildableSlope01 = maxBuildableSlope01;
            MountainSlopeThreshold01 = mountainSlopeThreshold01;
        }

        public static SkyTerrainGenerationParameters Default
        {
            get
            {
                return new SkyTerrainGenerationParameters(
                    maxElevation: 42,
                    mountainLevel: 28,
                    seaLevelPercentile: 0.34f,
                    seaLevelHistogramBinCount: 2048,
                    continentalScale: 0.0020f,
                    hillsScale: 0.0065f,
                    detailScale: 0.012f,
                    ridgeScale: 0.0032f,
                    warpScale: 0.0018f,
                    warpAmplitude: 18f,
                    forestScale: 0.018f,
                    forestThreshold: 0.58f,
                    edgeFalloffStart: 0.03f,
                    edgeFalloffEnd: 0.18f,
                    heightPower: 1.10f,
                    heightContrast: 1.55f,
                    heightBias: -0.03f,
                    heightSmoothingPassCount: 2,
                    heightSmoothingStrength: 0.38f,
                    fullSlopeRiseOverRun: 4.5f,
                    maxBuildableSlope01: 0.52f,
                    mountainSlopeThreshold01: 0.80f);
            }
        }
    }
}