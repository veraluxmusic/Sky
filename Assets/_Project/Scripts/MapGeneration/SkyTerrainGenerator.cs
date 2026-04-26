using Sky.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;

namespace Sky.MapGeneration
{
    public sealed class SkyTerrainGenerator : IMapGenerator
    {
        private static readonly ProfilerMarker GenerateMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.Generate");

        private static readonly ProfilerMarker GenerateHeightFieldMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.GenerateHeightField");

        private static readonly ProfilerMarker SmoothHeightFieldMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.SmoothHeightField");

        private static readonly ProfilerMarker ResolveSeaLevelMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.ResolveSeaLevel");

        private static readonly ProfilerMarker QuantizeElevationMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.QuantizeElevation");

        private static readonly ProfilerMarker BuildSlopeFieldMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.BuildSlopeField");

        private static readonly ProfilerMarker ClassifyTerrainMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.ClassifyTerrain");

        private static readonly ProfilerMarker ApplyCoastAndBuildabilityMarker =
            new("Sky.MapGeneration.SkyTerrainGenerator.ApplyCoastAndBuildability");

        private readonly SkyTerrainGenerationParameters _parameters;

        public SkyTerrainGenerator()
            : this(SkyTerrainGenerationParameters.Default)
        {
        }

        public SkyTerrainGenerator(SkyTerrainGenerationParameters parameters)
        {
            _parameters = parameters;
        }

        public MapData Generate(in GenerationSettings settings)
        {
            using (GenerateMarker.Auto())
            {
                MapSize mapSize = settings.MapSize;
                int tileCount = mapSize.TileCount;

                MapData mapData = new(
                    mapSize,
                    Allocator.Persistent);

                NativeArray<float> height01 = new(
                    tileCount,
                    Allocator.TempJob,
                    NativeArrayOptions.UninitializedMemory);

                NativeArray<float> smoothedHeight01 = new(
                    tileCount,
                    Allocator.TempJob,
                    NativeArrayOptions.UninitializedMemory);

                NativeArray<float> seaLevel = new(
                    1,
                    Allocator.TempJob,
                    NativeArrayOptions.UninitializedMemory);

                NativeArray<int> seaLevelHistogram = new(
                    _parameters.SeaLevelHistogramBinCount,
                    Allocator.TempJob,
                    NativeArrayOptions.ClearMemory);

                NativeArray<float> slope01 = new(
                    tileCount,
                    Allocator.TempJob,
                    NativeArrayOptions.UninitializedMemory);

                NativeArray<byte> baseTerrainTypes = new(
                    tileCount,
                    Allocator.TempJob,
                    NativeArrayOptions.UninitializedMemory);

                NativeArray<float> activeHeight01 = height01;
                NativeArray<float> inactiveHeight01 = smoothedHeight01;

                JobHandle handle = default(JobHandle);

                using (GenerateHeightFieldMarker.Auto())
                {
                    GenerateHeightFieldJob job = new()
                    {
                        Width = mapSize.Width,
                        Height = mapSize.Height,
                        Seed = settings.Seed,

                        ContinentalScale = _parameters.ContinentalScale,
                        HillsScale = _parameters.HillsScale,
                        DetailScale = _parameters.DetailScale,
                        RidgeScale = _parameters.RidgeScale,

                        WarpScale = _parameters.WarpScale,
                        WarpAmplitude = _parameters.WarpAmplitude,

                        EdgeFalloffStart = _parameters.EdgeFalloffStart,
                        EdgeFalloffEnd = _parameters.EdgeFalloffEnd,
                        HeightPower = _parameters.HeightPower,
                        HeightContrast = _parameters.HeightContrast,
                        HeightBias = _parameters.HeightBias,

                        Height01 = height01
                    };

                    handle = job.ScheduleParallel(
                        tileCount,
                        1024,
                        handle);
                }

                int smoothingPassCount = math.clamp(
                    _parameters.HeightSmoothingPassCount,
                    0,
                    4);

                if (smoothingPassCount > 0 &&
                    _parameters.HeightSmoothingStrength > 0f)
                {
                    using (SmoothHeightFieldMarker.Auto())
                    {
                        for (int passIndex = 0; passIndex < smoothingPassCount; passIndex++)
                        {
                            SmoothHeightFieldJob job = new()
                            {
                                Width = mapSize.Width,
                                Height = mapSize.Height,
                                Strength = _parameters.HeightSmoothingStrength,
                                SourceHeight01 = activeHeight01,
                                DestinationHeight01 = inactiveHeight01
                            };

                            handle = job.ScheduleParallel(
                                tileCount,
                                1024,
                                handle);

                            NativeArray<float> swap = activeHeight01;
                            activeHeight01 = inactiveHeight01;
                            inactiveHeight01 = swap;
                        }
                    }
                }

                using (ResolveSeaLevelMarker.Auto())
                {
                    ResolveSeaLevelJob job = new()
                    {
                        SeaLevelPercentile = _parameters.SeaLevelPercentile,
                        Height01 = activeHeight01,
                        Histogram = seaLevelHistogram,
                        SeaLevel = seaLevel
                    };

                    handle = job.Schedule(handle);
                }

                using (QuantizeElevationMarker.Auto())
                {
                    QuantizeElevationJob job = new()
                    {
                        BaseElevation = settings.BaseElevation,
                        MaxElevation = _parameters.MaxElevation,
                        Height01 = activeHeight01,
                        Elevations = mapData.Elevations
                    };

                    handle = job.ScheduleParallel(
                        tileCount,
                        1024,
                        handle);
                }

                using (BuildSlopeFieldMarker.Auto())
                {
                    BuildSlopeFieldJob job = new()
                    {
                        Width = mapSize.Width,
                        Height = mapSize.Height,
                        FullSlopeRiseOverRun = _parameters.FullSlopeRiseOverRun,
                        Elevations = mapData.Elevations,
                        Slope01 = slope01
                    };

                    handle = job.ScheduleParallel(
                        tileCount,
                        1024,
                        handle);
                }

                using (ClassifyTerrainMarker.Auto())
                {
                    ClassifyTerrainJob job = new()
                    {
                        Width = mapSize.Width,
                        Height = mapSize.Height,
                        Seed = settings.Seed,

                        MountainLevel = _parameters.MountainLevel,
                        MountainSlopeThreshold01 = _parameters.MountainSlopeThreshold01,

                        ForestScale = _parameters.ForestScale,
                        ForestThreshold = _parameters.ForestThreshold,

                        Height01 = activeHeight01,
                        SeaLevel = seaLevel,
                        Elevations = mapData.Elevations,
                        Slope01 = slope01,
                        BaseTerrainTypes = baseTerrainTypes
                    };

                    handle = job.ScheduleParallel(
                        tileCount,
                        1024,
                        handle);
                }

                using (ApplyCoastAndBuildabilityMarker.Auto())
                {
                    ApplyCoastAndBuildabilityJob job = new()
                    {
                        Width = mapSize.Width,
                        Height = mapSize.Height,
                        MaxBuildableSlope01 = _parameters.MaxBuildableSlope01,

                        BaseTerrainTypes = baseTerrainTypes,
                        Slope01 = slope01,

                        FinalTerrainTypes = mapData.TerrainTypes,
                        Buildability = mapData.Buildability
                    };

                    handle = job.ScheduleParallel(
                        tileCount,
                        1024,
                        handle);
                }

                handle.Complete();

                baseTerrainTypes.Dispose();
                slope01.Dispose();
                seaLevelHistogram.Dispose();
                seaLevel.Dispose();
                smoothedHeight01.Dispose();
                height01.Dispose();

                return mapData;
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct GenerateHeightFieldJob : IJobFor
        {
            [WriteOnly] public NativeArray<float> Height01;

            public int Width;
            public int Height;
            public int Seed;

            public float ContinentalScale;
            public float HillsScale;
            public float DetailScale;
            public float RidgeScale;

            public float WarpScale;
            public float WarpAmplitude;

            public float EdgeFalloffStart;
            public float EdgeFalloffEnd;
            public float HeightPower;
            public float HeightContrast;
            public float HeightBias;

            public void Execute(int index)
            {
                int x = index % Width;
                int y = index / Width;

                float2 position = new(x, y);

                float2 warp = EvaluateWarp(position);
                float2 warpedPosition = position + warp * WarpAmplitude;

                float continental = OpenSimplexFractal01(
                    warpedPosition * ContinentalScale,
                    Seed + 101,
                    octaveCount: 7,
                    persistence: 0.55f,
                    lacunarity: 2.0f);

                float hills = OpenSimplexFractal01(
                    warpedPosition * HillsScale,
                    Seed + 211,
                    octaveCount: 5,
                    persistence: 0.50f,
                    lacunarity: 2.0f);

                float detail = OpenSimplexFractal01(
                    warpedPosition * DetailScale,
                    Seed + 307,
                    octaveCount: 3,
                    persistence: 0.45f,
                    lacunarity: 2.0f);

                float ridge = OpenSimplexRidged01(
                    warpedPosition * RidgeScale,
                    Seed + 409,
                    octaveCount: 5,
                    persistence: 0.52f,
                    lacunarity: 2.0f);

                float height =
                    continental * 0.62f +
                    hills * 0.21f +
                    ridge * 0.12f +
                    detail * 0.05f;

                height = ApplyHeightShaping(height);
                height *= GetSoftEdgeFalloff(x, y);
                height = math.pow(math.saturate(height), HeightPower);

                Height01[index] = math.saturate(height);
            }

            private float2 EvaluateWarp(float2 position)
            {
                if (WarpAmplitude <= 0f)
                {
                    return float2.zero;
                }

                float warpX = OpenSimplexFractalSigned(
                    position * WarpScale + GetSeedOffset(Seed + 701),
                    Seed + 701,
                    octaveCount: 3,
                    persistence: 0.55f,
                    lacunarity: 2.0f);

                float warpY = OpenSimplexFractalSigned(
                    position * WarpScale + GetSeedOffset(Seed + 809),
                    Seed + 809,
                    octaveCount: 3,
                    persistence: 0.55f,
                    lacunarity: 2.0f);

                return new float2(warpX, warpY);
            }

            private float ApplyHeightShaping(float height)
            {
                height = (height - 0.5f) * HeightContrast + 0.5f + HeightBias;
                return math.saturate(height);
            }

            private float GetSoftEdgeFalloff(int x, int y)
            {
                float normalizedX = Width <= 1
                    ? 0f
                    : x / (float)(Width - 1);

                float normalizedY = Height <= 1
                    ? 0f
                    : y / (float)(Height - 1);

                float distanceToEdge = math.min(
                    math.min(normalizedX, 1f - normalizedX),
                    math.min(normalizedY, 1f - normalizedY));

                return math.smoothstep(
                    EdgeFalloffStart,
                    EdgeFalloffEnd,
                    distanceToEdge);
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct SmoothHeightFieldJob : IJobFor
        {
            [ReadOnly] public NativeArray<float> SourceHeight01;

            [WriteOnly] public NativeArray<float> DestinationHeight01;

            public int Width;
            public int Height;
            public float Strength;

            public void Execute(int index)
            {
                int x = index % Width;
                int y = index / Width;

                float center = SourceHeight01[index];

                float weightedSum =
                    Sample(x, y) * 4f +
                    Sample(x - 1, y) * 2f +
                    Sample(x + 1, y) * 2f +
                    Sample(x, y - 1) * 2f +
                    Sample(x, y + 1) * 2f +
                    Sample(x - 1, y - 1) +
                    Sample(x + 1, y - 1) +
                    Sample(x - 1, y + 1) +
                    Sample(x + 1, y + 1);

                float smoothed = weightedSum * (1f / 16f);

                DestinationHeight01[index] = math.lerp(
                    center,
                    smoothed,
                    math.saturate(Strength));
            }

            private float Sample(int x, int y)
            {
                x = math.clamp(x, 0, Width - 1);
                y = math.clamp(y, 0, Height - 1);

                return SourceHeight01[y * Width + x];
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct ResolveSeaLevelJob : IJob
        {
            [ReadOnly] public NativeArray<float> Height01;

            public NativeArray<int> Histogram;
            public NativeArray<float> SeaLevel;

            public float SeaLevelPercentile;

            public void Execute()
            {
                int sampleCount = Height01.Length;
                int histogramBinCount = Histogram.Length;

                for (int index = 0; index < sampleCount; index++)
                {
                    float height = math.saturate(Height01[index]);
                    int binIndex = (int)math.floor(height * (histogramBinCount - 1));
                    binIndex = math.clamp(binIndex, 0, histogramBinCount - 1);

                    Histogram[binIndex] = Histogram[binIndex] + 1;
                }

                int targetWaterSampleCount = math.clamp(
                    (int)math.ceil(SeaLevelPercentile * sampleCount),
                    0,
                    sampleCount);

                if (targetWaterSampleCount <= 0)
                {
                    SeaLevel[0] = 0f;
                    return;
                }

                if (targetWaterSampleCount >= sampleCount)
                {
                    SeaLevel[0] = 1f;
                    return;
                }

                int cumulativeCount = 0;

                for (int binIndex = 0; binIndex < histogramBinCount; binIndex++)
                {
                    int binCount = Histogram[binIndex];

                    if (binCount <= 0)
                    {
                        continue;
                    }

                    int nextCumulativeCount = cumulativeCount + binCount;

                    if (targetWaterSampleCount <= nextCumulativeCount)
                    {
                        float fractionWithinBin =
                            (targetWaterSampleCount - cumulativeCount) /
                            (float)binCount;

                        SeaLevel[0] = math.saturate(
                            (binIndex + fractionWithinBin) /
                            histogramBinCount);

                        return;
                    }

                    cumulativeCount = nextCumulativeCount;
                }

                SeaLevel[0] = 1f;
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct QuantizeElevationJob : IJobFor
        {
            [ReadOnly] public NativeArray<float> Height01;

            [WriteOnly] public NativeArray<short> Elevations;

            public short BaseElevation;
            public short MaxElevation;

            public void Execute(int index)
            {
                int elevation = (int)math.round(
                    BaseElevation - 8 +
                    Height01[index] * MaxElevation);

                elevation = math.clamp(elevation, 0, 64);

                Elevations[index] = (short)elevation;
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct BuildSlopeFieldJob : IJobFor
        {
            [ReadOnly] public NativeArray<short> Elevations;

            [WriteOnly] public NativeArray<float> Slope01;

            public int Width;
            public int Height;
            public float FullSlopeRiseOverRun;

            public void Execute(int index)
            {
                int x = index % Width;
                int y = index / Width;

                float z00 = SampleElevation(x - 1, y - 1);
                float z10 = SampleElevation(x, y - 1);
                float z20 = SampleElevation(x + 1, y - 1);

                float z01 = SampleElevation(x - 1, y);
                float z21 = SampleElevation(x + 1, y);

                float z02 = SampleElevation(x - 1, y + 1);
                float z12 = SampleElevation(x, y + 1);
                float z22 = SampleElevation(x + 1, y + 1);

                float gradientX =
                    ((z20 + 2f * z21 + z22) -
                     (z00 + 2f * z01 + z02)) * 0.125f;

                float gradientY =
                    ((z02 + 2f * z12 + z22) -
                     (z00 + 2f * z10 + z20)) * 0.125f;

                float slopeMagnitude = math.length(new float2(gradientX, gradientY));

                Slope01[index] = math.saturate(
                    slopeMagnitude /
                    math.max(0.0001f, FullSlopeRiseOverRun));
            }

            private float SampleElevation(int x, int y)
            {
                x = math.clamp(x, 0, Width - 1);
                y = math.clamp(y, 0, Height - 1);

                return Elevations[y * Width + x];
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct ClassifyTerrainJob : IJobFor
        {
            [ReadOnly] public NativeArray<float> Height01;
            [ReadOnly] public NativeArray<float> SeaLevel;
            [ReadOnly] public NativeArray<short> Elevations;
            [ReadOnly] public NativeArray<float> Slope01;

            [WriteOnly] public NativeArray<byte> BaseTerrainTypes;

            public int Width;
            public int Height;
            public int Seed;

            public short MountainLevel;
            public float MountainSlopeThreshold01;

            public float ForestScale;
            public float ForestThreshold;

            public void Execute(int index)
            {
                int x = index % Width;
                int y = index / Width;

                float height = Height01[index];
                float seaLevel = SeaLevel[0];
                short elevation = Elevations[index];
                float slope = Slope01[index];

                TerrainType terrainType = Classify(
                    x,
                    y,
                    height,
                    seaLevel,
                    elevation,
                    slope);

                BaseTerrainTypes[index] = (byte)terrainType;
            }

            private TerrainType Classify(
                int x,
                int y,
                float height,
                float seaLevel,
                short elevation,
                float slope)
            {
                if (height <= seaLevel)
                {
                    return TerrainType.Water;
                }

                if (elevation >= MountainLevel ||
                    slope >= MountainSlopeThreshold01)
                {
                    return TerrainType.Mountain;
                }

                float forestNoise = OpenSimplexFractal01(
                    new float2(x, y) * ForestScale,
                    Seed + 503,
                    octaveCount: 3,
                    persistence: 0.55f,
                    lacunarity: 2.0f);

                bool isForest =
                    elevation < MountainLevel - 2 &&
                    slope < 0.70f &&
                    forestNoise > ForestThreshold;

                return isForest
                    ? TerrainType.Forest
                    : TerrainType.Grass;
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct ApplyCoastAndBuildabilityJob : IJobFor
        {
            [ReadOnly] public NativeArray<byte> BaseTerrainTypes;
            [ReadOnly] public NativeArray<float> Slope01;

            [WriteOnly] public NativeArray<byte> FinalTerrainTypes;
            [WriteOnly] public NativeArray<byte> Buildability;

            public int Width;
            public int Height;
            public float MaxBuildableSlope01;

            public void Execute(int index)
            {
                int x = index % Width;
                int y = index / Width;

                TerrainType baseTerrainType = (TerrainType)BaseTerrainTypes[index];
                TerrainType finalTerrainType = GetFinalTerrainType(
                    x,
                    y,
                    baseTerrainType);

                FinalTerrainTypes[index] = (byte)finalTerrainType;
                Buildability[index] = (byte)GetBuildability(
                    finalTerrainType,
                    Slope01[index]);
            }

            private TerrainType GetFinalTerrainType(
                int x,
                int y,
                TerrainType baseTerrainType)
            {
                if (baseTerrainType == TerrainType.Water)
                {
                    return TerrainType.Water;
                }

                if (baseTerrainType == TerrainType.Mountain)
                {
                    return TerrainType.Mountain;
                }

                if (HasAdjacentWater(x, y))
                {
                    return TerrainType.Coast;
                }

                return baseTerrainType;
            }

            private bool HasAdjacentWater(int x, int y)
            {
                return IsWater(x - 1, y) ||
                       IsWater(x + 1, y) ||
                       IsWater(x, y - 1) ||
                       IsWater(x, y + 1);
            }

            private bool IsWater(int x, int y)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height)
                {
                    return false;
                }

                int index = y * Width + x;
                return (TerrainType)BaseTerrainTypes[index] == TerrainType.Water;
            }

            private TileBuildability GetBuildability(
                TerrainType terrainType,
                float slope01)
            {
                switch (terrainType)
                {
                    case TerrainType.Water:
                        return TileBuildability.Water |
                               TileBuildability.BlocksConstruction;

                    case TerrainType.Mountain:
                        return TileBuildability.Land |
                               TileBuildability.BlocksConstruction;

                    case TerrainType.Invalid:
                        return TileBuildability.BlocksConstruction;

                    case TerrainType.Grass:
                    case TerrainType.Forest:
                    case TerrainType.Coast:
                        if (slope01 > MaxBuildableSlope01)
                        {
                            return TileBuildability.Land |
                                   TileBuildability.BlocksConstruction;
                        }

                        return TileBuildability.Land |
                               TileBuildability.Buildable;

                    default:
                        return TileBuildability.None;
                }
            }
        }

        private static float OpenSimplexFractal01(
            float2 position,
            int seed,
            int octaveCount,
            float persistence,
            float lacunarity)
        {
            float signed = OpenSimplexFractalSigned(
                position,
                seed,
                octaveCount,
                persistence,
                lacunarity);

            return math.saturate(0.5f + 0.5f * signed);
        }

        private static float OpenSimplexFractalSigned(
            float2 position,
            int seed,
            int octaveCount,
            float persistence,
            float lacunarity)
        {
            float total = 0f;
            float amplitude = 1f;
            float frequency = 1f;
            float amplitudeSum = 0f;

            for (int octave = 0; octave < octaveCount; octave++)
            {
                float sample = OpenSimplex2SNoise2(
                    seed + octave * 1299721,
                    position * frequency);

                total += sample * amplitude;

                amplitudeSum += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            if (amplitudeSum <= 0f)
            {
                return 0f;
            }

            return math.clamp(total / amplitudeSum, -1f, 1f);
        }

        private static float OpenSimplexRidged01(
            float2 position,
            int seed,
            int octaveCount,
            float persistence,
            float lacunarity)
        {
            float signed = OpenSimplexFractalSigned(
                position,
                seed,
                octaveCount,
                persistence,
                lacunarity);

            return math.saturate(1f - math.abs(signed));
        }

        private static float OpenSimplex2SNoise2(int seed, float2 position)
        {
            const float skew2D = 0.3660254037844386f;
            const float unskew2D = -0.21132486540518713f;
            const float rSquared2D = 0.5f;
            const float normalizer2D = 99.83685446303647f;

            float s = (position.x + position.y) * skew2D;
            float xs = position.x + s;
            float ys = position.y + s;

            int xsb = FastFloor(xs);
            int ysb = FastFloor(ys);

            float xi = xs - xsb;
            float yi = ys - ysb;

            float t = (xi + yi) * unskew2D;
            float dx0 = xi + t;
            float dy0 = yi + t;

            float value = 0f;

            float a0 = rSquared2D - dx0 * dx0 - dy0 * dy0;
            if (a0 > 0f)
            {
                float a0Squared = a0 * a0;
                value += a0Squared * a0Squared *
                         Gradient(seed, xsb, ysb, dx0, dy0);
            }

            float dx1 = dx0 - 1f - 2f * unskew2D;
            float dy1 = dy0 - 1f - 2f * unskew2D;

            float a1 = rSquared2D - dx1 * dx1 - dy1 * dy1;
            if (a1 > 0f)
            {
                float a1Squared = a1 * a1;
                value += a1Squared * a1Squared *
                         Gradient(seed, xsb + 1, ysb + 1, dx1, dy1);
            }

            if (dy0 > dx0)
            {
                float dx2 = dx0 - unskew2D;
                float dy2 = dy0 - 1f - unskew2D;

                float a2 = rSquared2D - dx2 * dx2 - dy2 * dy2;
                if (a2 > 0f)
                {
                    float a2Squared = a2 * a2;
                    value += a2Squared * a2Squared *
                             Gradient(seed, xsb, ysb + 1, dx2, dy2);
                }
            }
            else
            {
                float dx2 = dx0 - 1f - unskew2D;
                float dy2 = dy0 - unskew2D;

                float a2 = rSquared2D - dx2 * dx2 - dy2 * dy2;
                if (a2 > 0f)
                {
                    float a2Squared = a2 * a2;
                    value += a2Squared * a2Squared *
                             Gradient(seed, xsb + 1, ysb, dx2, dy2);
                }
            }

            return math.clamp(value * normalizer2D, -1f, 1f);
        }

        private static float Gradient(
            int seed,
            int x,
            int y,
            float dx,
            float dy)
        {
            uint hash = math.hash(new uint3(
                (uint)x,
                (uint)y,
                (uint)seed));

            uint gradientIndex = hash & 15u;

            float2 gradient = GetGradient2D(gradientIndex);
            return gradient.x * dx + gradient.y * dy;
        }

        private static float2 GetGradient2D(uint index)
        {
            return index switch
            {
                0u => new float2(1f, 0f),
                1u => new float2(-1f, 0f),
                2u => new float2(0f, 1f),
                3u => new float2(0f, -1f),
                4u => math.normalize(new float2(1f, 1f)),
                5u => math.normalize(new float2(-1f, 1f)),
                6u => math.normalize(new float2(1f, -1f)),
                7u => math.normalize(new float2(-1f, -1f)),
                8u => math.normalize(new float2(2f, 1f)),
                9u => math.normalize(new float2(-2f, 1f)),
                10u => math.normalize(new float2(2f, -1f)),
                11u => math.normalize(new float2(-2f, -1f)),
                12u => math.normalize(new float2(1f, 2f)),
                13u => math.normalize(new float2(-1f, 2f)),
                14u => math.normalize(new float2(1f, -2f)),
                _ => math.normalize(new float2(-1f, -2f)),
            };
        }

        private static int FastFloor(float value)
        {
            int integer = (int)value;
            return value < integer ? integer - 1 : integer;
        }

        private static float2 GetSeedOffset(int seed)
        {
            uint hashA = math.hash(new uint2(
                (uint)seed,
                0x9E3779B9u));

            uint hashB = math.hash(new uint2(
                (uint)seed,
                0x85EBCA6Bu));

            float x = (hashA & 0x00FFFFFFu) / 16777215f;
            float y = (hashB & 0x00FFFFFFu) / 16777215f;

            return new float2(
                x * 10000f + 1000f,
                y * 10000f + 2000f);
        }
    }
}