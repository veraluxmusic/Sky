using System;
using Sky.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;

namespace Sky.Rendering
{
    public static class TerrainTextureBuilder
    {
        private static readonly ProfilerMarker BuildTerrainColorTextureMarker =
            new ProfilerMarker("Sky.Rendering.TerrainTextureBuilder.BuildTerrainColorTexture");

        public static Texture2D BuildTerrainColorTexture(MapData mapData)
        {
            using (BuildTerrainColorTextureMarker.Auto())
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

                Texture2D texture = new Texture2D(
                    mapSize.Width,
                    mapSize.Height,
                    TextureFormat.RGBA32,
                    mipChain: false,
                    linear: true)
                {
                    name = "Runtime_TerrainColorMap",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 0
                };

                NativeArray<Color32> pixels = texture.GetRawTextureData<Color32>();

                FillTerrainColorTextureJob job =
                    new FillTerrainColorTextureJob
                    {
                        TerrainTypes = mapData.TerrainTypes,
                        Pixels = pixels
                    };

                JobHandle handle = job.ScheduleParallel(
                    mapSize.TileCount,
                    1024,
                    default);

                handle.Complete();

                texture.Apply(
                    updateMipmaps: false,
                    makeNoLongerReadable: false);

                return texture;
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct FillTerrainColorTextureJob : IJobFor
        {
            [ReadOnly] public NativeArray<byte> TerrainTypes;

            [WriteOnly] public NativeArray<Color32> Pixels;

            public void Execute(int index)
            {
                Pixels[index] = GetTerrainColor((TerrainType)TerrainTypes[index]);
            }

            private static Color32 GetTerrainColor(TerrainType terrainType)
            {
                switch (terrainType)
                {
                    case TerrainType.Water:
                        return new Color32(73, 124, 157, 255);

                    case TerrainType.Forest:
                        return new Color32(91, 135, 74, 255);

                    case TerrainType.Mountain:
                        return new Color32(139, 133, 121, 255);

                    case TerrainType.Coast:
                        return new Color32(213, 192, 126, 255);

                    case TerrainType.Grass:
                        return new Color32(151, 178, 96, 255);

                    default:
                        return new Color32(255, 0, 255, 255);
                }
            }
        }
    }
}