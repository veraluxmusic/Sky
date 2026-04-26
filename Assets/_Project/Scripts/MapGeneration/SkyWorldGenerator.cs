using System;
using Sky.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;

namespace Sky.MapGeneration
{
    public sealed class SkyWorldGenerator : IWorldGenerator
    {
        private const float MinimumBuildableTileRatio = 0.05f;

        private static readonly ProfilerMarker GenerateMarker =
            new ProfilerMarker("Sky.MapGeneration.SkyWorldGenerator.Generate");

        private static readonly ProfilerMarker BuildDiagnosticsMarker =
            new ProfilerMarker("Sky.MapGeneration.SkyWorldGenerator.BuildDiagnostics");

        public WorldGenerationResult Generate(MapGeneratorProfile generatorProfile)
        {
            using (GenerateMarker.Auto())
            {
                if (generatorProfile == null)
                {
                    WorldGenerationDiagnostics diagnostics =
                        CreateFailureDiagnostics(
                            generatorName: "None",
                            seed: 0,
                            width: 0,
                            height: 0,
                            failureReason: "Generator profile is null.");

                    return new WorldGenerationResult(null, null, in diagnostics);
                }

                GenerationSettings settings = generatorProfile.CreateSettings();
                MapData mapData = null;
                WorldTopologyData topologyData = null;

                try
                {
                    mapData = generatorProfile.GenerateMap();

                    WorldGenerationDiagnostics diagnostics =
                        BuildDiagnostics(
                            generatorProfile.DisplayName,
                            in settings,
                            mapData,
                            out topologyData);

                    if (!diagnostics.Succeeded)
                    {
                        if (topologyData != null)
                        {
                            topologyData.Dispose();
                            topologyData = null;
                        }

                        mapData.Dispose();
                        mapData = null;
                    }

                    return new WorldGenerationResult(
                        mapData,
                        topologyData,
                        in diagnostics);
                }
                catch (Exception exception)
                {
                    if (topologyData != null)
                    {
                        topologyData.Dispose();
                        topologyData = null;
                    }

                    if (mapData != null)
                    {
                        mapData.Dispose();
                        mapData = null;
                    }

                    WorldGenerationDiagnostics diagnostics =
                        CreateFailureDiagnostics(
                            generatorProfile.DisplayName,
                            settings.Seed,
                            settings.MapSize.Width,
                            settings.MapSize.Height,
                            "World generation threw an exception: " + exception.Message);

                    return new WorldGenerationResult(null, null, in diagnostics);
                }
            }
        }

        private static WorldGenerationDiagnostics BuildDiagnostics(
            string generatorName,
            in GenerationSettings settings,
            MapData mapData,
            out WorldTopologyData topologyData)
        {
            topologyData = null;

            using (BuildDiagnosticsMarker.Auto())
            {
                if (mapData == null)
                {
                    return CreateFailureDiagnostics(
                        generatorName,
                        settings.Seed,
                        settings.MapSize.Width,
                        settings.MapSize.Height,
                        "Generated MapData is null.");
                }

                if (!mapData.IsCreated)
                {
                    return CreateFailureDiagnostics(
                        generatorName,
                        settings.Seed,
                        settings.MapSize.Width,
                        settings.MapSize.Height,
                        "Generated MapData native buffers are not created.");
                }

                MapSize mapSize = mapData.Size;
                int tileCount = mapSize.TileCount;

                if (mapSize.Width <= 0 || mapSize.Height <= 0 || tileCount <= 0)
                {
                    return CreateFailureDiagnostics(
                        generatorName,
                        settings.Seed,
                        mapSize.Width,
                        mapSize.Height,
                        "Generated map dimensions are invalid.");
                }

                NativeArray<byte> terrainTypes = mapData.TerrainTypes;
                NativeArray<short> elevations = mapData.Elevations;
                NativeArray<byte> buildabilityValues = mapData.Buildability;

                if (!terrainTypes.IsCreated ||
                    !elevations.IsCreated ||
                    !buildabilityValues.IsCreated ||
                    terrainTypes.Length != tileCount ||
                    elevations.Length != tileCount ||
                    buildabilityValues.Length != tileCount)
                {
                    return CreateFailureDiagnostics(
                        generatorName,
                        settings.Seed,
                        mapSize.Width,
                        mapSize.Height,
                        "Generated map buffers are invalid or have mismatched lengths.");
                }

                NativeArray<WorldGenerationDiagnosticCounters> counters =
                    new NativeArray<WorldGenerationDiagnosticCounters>(
                        1,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);

                try
                {
                    BuildDiagnosticsJob job =
                        new BuildDiagnosticsJob
                        {
                            TerrainTypes = terrainTypes,
                            Elevations = elevations,
                            BuildabilityValues = buildabilityValues,
                            Counters = counters
                        };

                    JobHandle handle = job.Schedule();
                    handle.Complete();

                    WorldGenerationDiagnosticCounters result = counters[0];

                    topologyData =
                        ConnectedComponentAnalyzer.Analyze(
                            mapData,
                            ConnectedComponentAnalysisSettings.Default,
                            Allocator.Persistent);

                    MapTopologyDiagnostics topology =
                        topologyData.Diagnostics;

                    string failureReason =
                        ValidateDiagnostics(
                            result.TileCount,
                            result.WaterTileCount,
                            result.LandTileCount,
                            result.BuildableTileCount,
                            result.InvalidTileCount);

                    bool succeeded = string.IsNullOrEmpty(failureReason);

                    double averageElevation = result.TileCount > 0
                        ? result.ElevationSum / (double)result.TileCount
                        : 0.0;

                    return new WorldGenerationDiagnostics(
                        generatorName,
                        settings.Seed,
                        mapSize.Width,
                        mapSize.Height,
                        result.TileCount,
                        result.GrassTileCount,
                        result.WaterTileCount,
                        result.ForestTileCount,
                        result.MountainTileCount,
                        result.CoastTileCount,
                        result.InvalidTileCount,
                        result.LandTileCount,
                        result.BuildableTileCount,
                        result.BlockedTileCount,
                        result.MinElevation,
                        result.MaxElevation,
                        averageElevation,
                        in topology,
                        succeeded,
                        failureReason);
                }
                finally
                {
                    if (counters.IsCreated)
                    {
                        counters.Dispose();
                    }
                }
            }
        }

        private static string ValidateDiagnostics(
            int tileCount,
            int waterTileCount,
            int landTileCount,
            int buildableTileCount,
            int invalidTileCount)
        {
            if (tileCount <= 0)
            {
                return "Generated map has no tiles.";
            }

            if (invalidTileCount > 0)
            {
                return "Generated map contains invalid terrain tiles.";
            }

            if (landTileCount <= 0)
            {
                return "Generated map has no land tiles.";
            }

            if (waterTileCount >= tileCount)
            {
                return "Generated map is entirely water.";
            }

            int minimumBuildableTileCount =
                (int)(tileCount * MinimumBuildableTileRatio);

            if (buildableTileCount < minimumBuildableTileCount)
            {
                return "Generated map has too few buildable tiles.";
            }

            return string.Empty;
        }

        private static WorldGenerationDiagnostics CreateFailureDiagnostics(
            string generatorName,
            int seed,
            int width,
            int height,
            string failureReason)
        {
            int tileCount = width > 0 && height > 0
                ? width * height
                : 0;

            MapTopologyDiagnostics topology = MapTopologyDiagnostics.Empty;

            return new WorldGenerationDiagnostics(
                generatorName,
                seed,
                width,
                height,
                tileCount,
                grassTileCount: 0,
                waterTileCount: 0,
                forestTileCount: 0,
                mountainTileCount: 0,
                coastTileCount: 0,
                invalidTileCount: 0,
                landTileCount: 0,
                buildableTileCount: 0,
                blockedTileCount: 0,
                minElevation: 0,
                maxElevation: 0,
                averageElevation: 0.0,
                in topology,
                succeeded: false,
                failureReason: failureReason);
        }

        private struct WorldGenerationDiagnosticCounters
        {
            public int TileCount;

            public int GrassTileCount;
            public int WaterTileCount;
            public int ForestTileCount;
            public int MountainTileCount;
            public int CoastTileCount;
            public int InvalidTileCount;

            public int LandTileCount;
            public int BuildableTileCount;
            public int BlockedTileCount;

            public short MinElevation;
            public short MaxElevation;
            public long ElevationSum;
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct BuildDiagnosticsJob : IJob
        {
            [ReadOnly] public NativeArray<byte> TerrainTypes;
            [ReadOnly] public NativeArray<short> Elevations;
            [ReadOnly] public NativeArray<byte> BuildabilityValues;

            [WriteOnly] public NativeArray<WorldGenerationDiagnosticCounters> Counters;

            public void Execute()
            {
                int tileCount = TerrainTypes.Length;

                WorldGenerationDiagnosticCounters counters =
                    new WorldGenerationDiagnosticCounters
                    {
                        TileCount = tileCount,
                        MinElevation = short.MaxValue,
                        MaxElevation = short.MinValue,
                        ElevationSum = 0L
                    };

                for (int index = 0; index < tileCount; index++)
                {
                    TerrainType terrainType = (TerrainType)TerrainTypes[index];
                    short elevation = Elevations[index];
                    TileBuildability buildability = (TileBuildability)BuildabilityValues[index];

                    switch (terrainType)
                    {
                        case TerrainType.Grass:
                            counters.GrassTileCount++;
                            counters.LandTileCount++;
                            break;

                        case TerrainType.Water:
                            counters.WaterTileCount++;
                            break;

                        case TerrainType.Forest:
                            counters.ForestTileCount++;
                            counters.LandTileCount++;
                            break;

                        case TerrainType.Mountain:
                            counters.MountainTileCount++;
                            counters.LandTileCount++;
                            break;

                        case TerrainType.Coast:
                            counters.CoastTileCount++;
                            counters.LandTileCount++;
                            break;

                        case TerrainType.Invalid:
                            counters.InvalidTileCount++;
                            break;

                        default:
                            counters.InvalidTileCount++;
                            break;
                    }

                    if ((buildability & TileBuildability.Buildable) != 0)
                    {
                        counters.BuildableTileCount++;
                    }

                    if ((buildability & TileBuildability.BlocksConstruction) != 0)
                    {
                        counters.BlockedTileCount++;
                    }

                    if (elevation < counters.MinElevation)
                    {
                        counters.MinElevation = elevation;
                    }

                    if (elevation > counters.MaxElevation)
                    {
                        counters.MaxElevation = elevation;
                    }

                    counters.ElevationSum += elevation;
                }

                if (tileCount == 0)
                {
                    counters.MinElevation = 0;
                    counters.MaxElevation = 0;
                }

                Counters[0] = counters;
            }
        }
    }
}