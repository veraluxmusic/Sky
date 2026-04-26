using System;
using Sky.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;

namespace Sky.MapGeneration
{
    public readonly struct ConnectedComponentAnalysisSettings
    {
        public readonly int TinyLandComponentMaxTileCount;
        public readonly int TinyWaterComponentMaxTileCount;
        public readonly bool UseEightConnectedNeighbors;

        public ConnectedComponentAnalysisSettings(
            int tinyLandComponentMaxTileCount,
            int tinyWaterComponentMaxTileCount,
            bool useEightConnectedNeighbors)
        {
            if (tinyLandComponentMaxTileCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tinyLandComponentMaxTileCount),
                    "Tiny land component threshold cannot be negative.");
            }

            if (tinyWaterComponentMaxTileCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tinyWaterComponentMaxTileCount),
                    "Tiny water component threshold cannot be negative.");
            }

            TinyLandComponentMaxTileCount = tinyLandComponentMaxTileCount;
            TinyWaterComponentMaxTileCount = tinyWaterComponentMaxTileCount;
            UseEightConnectedNeighbors = useEightConnectedNeighbors;
        }

        public static ConnectedComponentAnalysisSettings Default
        {
            get
            {
                return new ConnectedComponentAnalysisSettings(
                    tinyLandComponentMaxTileCount: 256,
                    tinyWaterComponentMaxTileCount: 64,
                    useEightConnectedNeighbors: false);
            }
        }
    }

    public static class ConnectedComponentAnalyzer
    {
        private static readonly ProfilerMarker AnalyzeMarker =
            new ProfilerMarker("Sky.MapGeneration.ConnectedComponentAnalyzer.Analyze");

        public static WorldTopologyData Analyze(
            MapData mapData,
            in ConnectedComponentAnalysisSettings settings,
            Allocator componentAllocator = Allocator.Persistent)
        {
            using (AnalyzeMarker.Auto())
            {
                if (mapData == null)
                {
                    throw new ArgumentNullException(nameof(mapData));
                }

                if (!mapData.IsCreated)
                {
                    throw new ArgumentException(
                        "Map data native buffers are not created.",
                        nameof(mapData));
                }

                MapSize mapSize = mapData.Size;
                int tileCount = mapSize.TileCount;

                if (mapSize.Width <= 0 || mapSize.Height <= 0 || tileCount <= 0)
                {
                    NativeArray<int> emptyComponents =
                        new NativeArray<int>(0, componentAllocator);

                    return new WorldTopologyData(
                        emptyComponents,
                        MapTopologyDiagnostics.Empty);
                }

                NativeArray<int> componentIds =
                    new NativeArray<int>(
                        tileCount,
                        componentAllocator,
                        NativeArrayOptions.ClearMemory);

                NativeArray<int> queue =
                    new NativeArray<int>(
                        tileCount,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);

                NativeArray<ComponentAnalysisCounters> counters =
                    new NativeArray<ComponentAnalysisCounters>(
                        1,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);

                try
                {
                    AnalyzeConnectedComponentsJob job =
                        new AnalyzeConnectedComponentsJob
                        {
                            Width = mapSize.Width,
                            Height = mapSize.Height,
                            TinyLandComponentMaxTileCount = settings.TinyLandComponentMaxTileCount,
                            TinyWaterComponentMaxTileCount = settings.TinyWaterComponentMaxTileCount,
                            UseEightConnectedNeighbors = settings.UseEightConnectedNeighbors ? (byte)1 : (byte)0,

                            TerrainTypes = mapData.TerrainTypes,
                            ComponentIds = componentIds,
                            Queue = queue,
                            Counters = counters
                        };

                    JobHandle handle = job.Schedule();
                    handle.Complete();

                    ComponentAnalysisCounters result = counters[0];

                    MapTopologyDiagnostics diagnostics =
                        new MapTopologyDiagnostics(
                            result.TileCount,
                            result.LandTileCount,
                            result.WaterTileCount,
                            result.IgnoredTileCount,
                            result.LandComponentCount,
                            result.WaterComponentCount,
                            result.LargestLandComponentId,
                            result.LargestWaterComponentId,
                            result.LargestLandComponentTileCount,
                            result.LargestWaterComponentTileCount,
                            result.TinyIslandCount,
                            result.TinyPondCount);

                    return new WorldTopologyData(
                        componentIds,
                        in diagnostics);
                }
                catch
                {
                    if (componentIds.IsCreated)
                    {
                        componentIds.Dispose();
                    }

                    throw;
                }
                finally
                {
                    if (counters.IsCreated)
                    {
                        counters.Dispose();
                    }

                    if (queue.IsCreated)
                    {
                        queue.Dispose();
                    }
                }
            }
        }

        private struct ComponentAnalysisCounters
        {
            public int TileCount;

            public int LandTileCount;
            public int WaterTileCount;
            public int IgnoredTileCount;

            public int LandComponentCount;
            public int WaterComponentCount;

            public int LargestLandComponentId;
            public int LargestWaterComponentId;

            public int LargestLandComponentTileCount;
            public int LargestWaterComponentTileCount;

            public int TinyIslandCount;
            public int TinyPondCount;
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct AnalyzeConnectedComponentsJob : IJob
        {
            private const byte IgnoredCategory = 0;
            private const byte LandCategory = 1;
            private const byte WaterCategory = 2;

            [ReadOnly] public NativeArray<byte> TerrainTypes;

            public NativeArray<int> ComponentIds;
            public NativeArray<int> Queue;

            [WriteOnly] public NativeArray<ComponentAnalysisCounters> Counters;

            public int Width;
            public int Height;
            public int TinyLandComponentMaxTileCount;
            public int TinyWaterComponentMaxTileCount;
            public byte UseEightConnectedNeighbors;

            public void Execute()
            {
                int tileCount = TerrainTypes.Length;

                ComponentAnalysisCounters counters =
                    new ComponentAnalysisCounters
                    {
                        TileCount = tileCount
                    };

                int nextComponentId = 1;

                for (int tileIndex = 0; tileIndex < tileCount; tileIndex++)
                {
                    if (ComponentIds[tileIndex] != 0)
                    {
                        continue;
                    }

                    byte category = GetTerrainCategory(TerrainTypes[tileIndex]);

                    if (category == IgnoredCategory)
                    {
                        ComponentIds[tileIndex] = -1;
                        counters.IgnoredTileCount++;
                        continue;
                    }

                    int componentId = nextComponentId;
                    nextComponentId++;

                    int componentTileCount =
                        FloodFillComponent(
                            tileIndex,
                            componentId,
                            category);

                    if (category == LandCategory)
                    {
                        counters.LandComponentCount++;
                        counters.LandTileCount += componentTileCount;

                        if (componentTileCount > counters.LargestLandComponentTileCount)
                        {
                            counters.LargestLandComponentTileCount = componentTileCount;
                            counters.LargestLandComponentId = componentId;
                        }

                        if (componentTileCount <= TinyLandComponentMaxTileCount)
                        {
                            counters.TinyIslandCount++;
                        }
                    }
                    else if (category == WaterCategory)
                    {
                        counters.WaterComponentCount++;
                        counters.WaterTileCount += componentTileCount;

                        if (componentTileCount > counters.LargestWaterComponentTileCount)
                        {
                            counters.LargestWaterComponentTileCount = componentTileCount;
                            counters.LargestWaterComponentId = componentId;
                        }

                        if (componentTileCount <= TinyWaterComponentMaxTileCount)
                        {
                            counters.TinyPondCount++;
                        }
                    }
                }

                Counters[0] = counters;
            }

            private int FloodFillComponent(
                int startIndex,
                int componentId,
                byte category)
            {
                int queueHead = 0;
                int queueTail = 0;

                Queue[queueTail] = startIndex;
                queueTail++;

                ComponentIds[startIndex] = componentId;

                int componentTileCount = 0;

                while (queueHead < queueTail)
                {
                    int currentIndex = Queue[queueHead];
                    queueHead++;

                    componentTileCount++;

                    int x = currentIndex % Width;
                    int y = currentIndex / Width;

                    TryEnqueue(x - 1, y, componentId, category, ref queueTail);
                    TryEnqueue(x + 1, y, componentId, category, ref queueTail);
                    TryEnqueue(x, y - 1, componentId, category, ref queueTail);
                    TryEnqueue(x, y + 1, componentId, category, ref queueTail);

                    if (UseEightConnectedNeighbors != 0)
                    {
                        TryEnqueue(x - 1, y - 1, componentId, category, ref queueTail);
                        TryEnqueue(x + 1, y - 1, componentId, category, ref queueTail);
                        TryEnqueue(x - 1, y + 1, componentId, category, ref queueTail);
                        TryEnqueue(x + 1, y + 1, componentId, category, ref queueTail);
                    }
                }

                return componentTileCount;
            }

            private void TryEnqueue(
                int x,
                int y,
                int componentId,
                byte requiredCategory,
                ref int queueTail)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height)
                {
                    return;
                }

                int index = y * Width + x;

                if (ComponentIds[index] != 0)
                {
                    return;
                }

                byte category = GetTerrainCategory(TerrainTypes[index]);

                if (category != requiredCategory)
                {
                    return;
                }

                ComponentIds[index] = componentId;
                Queue[queueTail] = index;
                queueTail++;
            }

            private static byte GetTerrainCategory(byte terrainTypeValue)
            {
                TerrainType terrainType = (TerrainType)terrainTypeValue;

                switch (terrainType)
                {
                    case TerrainType.Water:
                        return WaterCategory;

                    case TerrainType.Grass:
                    case TerrainType.Forest:
                    case TerrainType.Mountain:
                    case TerrainType.Coast:
                        return LandCategory;

                    default:
                        return IgnoredCategory;
                }
            }
        }
    }
}