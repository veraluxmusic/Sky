using System;
using System.Runtime.InteropServices;
using Sky.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sky.Rendering
{
    public static class MapChunkMeshBuilder
    {
        private static readonly ProfilerMarker BuildChunkMeshesMarker =
            new ProfilerMarker("Sky.Rendering.MapChunkMeshBuilder.BuildChunkMeshes");

        [StructLayout(LayoutKind.Sequential)]
        public struct ChunkBuildDescriptor
        {
            public int StartX;
            public int StartY;
            public int Width;
            public int Height;

            public ChunkBuildDescriptor(
                int startX,
                int startY,
                int width,
                int height)
            {
                StartX = startX;
                StartY = startY;
                Width = width;
                Height = height;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TerrainVertex
        {
            public float3 Position;
            public float3 Normal;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ChunkBoundsData
        {
            public float3 Center;
            public float3 Size;
        }

        public static Mesh[] BuildChunkMeshes(
            MapData mapData,
            NativeArray<ChunkBuildDescriptor> chunkDescriptors,
            float tileSize,
            float elevationStep)
        {
            using (BuildChunkMeshesMarker.Auto())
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

                if (!chunkDescriptors.IsCreated)
                {
                    throw new ArgumentException(
                        "Chunk descriptors buffer is not created.",
                        nameof(chunkDescriptors));
                }

                if (tileSize <= 0f)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(tileSize),
                        "Tile size must be positive.");
                }

                if (elevationStep <= 0f)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(elevationStep),
                        "Elevation step must be positive.");
                }

                int chunkCount = chunkDescriptors.Length;

                if (chunkCount == 0)
                {
                    return Array.Empty<Mesh>();
                }

                MapSize mapSize = mapData.Size;

                Mesh.MeshDataArray meshDataArray =
                    Mesh.AllocateWritableMeshData(chunkCount);

                Mesh[] meshes = new Mesh[chunkCount];

                NativeArray<ChunkBoundsData> boundsData =
                    new NativeArray<ChunkBoundsData>(
                        chunkCount,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);

                for (int chunkIndex = 0; chunkIndex < chunkCount; chunkIndex++)
                {
                    ChunkBuildDescriptor descriptor = chunkDescriptors[chunkIndex];

                    ValidateChunkDescriptor(
                        descriptor,
                        mapSize,
                        chunkIndex);

                    int vertexCount = CalculateVertexCount(
                        descriptor.Width,
                        descriptor.Height);

                    int indexCount = CalculateIndexCount(
                        descriptor.Width,
                        descriptor.Height);

                    if (vertexCount > ushort.MaxValue)
                    {
                        throw new InvalidOperationException(
                            $"Chunk {chunkIndex} has {vertexCount} vertices. " +
                            $"Reduce chunk size or switch this renderer path to UInt32 indices.");
                    }

                    Mesh.MeshData meshData = meshDataArray[chunkIndex];

                    meshData.SetVertexBufferParams(
                        vertexCount,
                        new VertexAttributeDescriptor(
                            VertexAttribute.Position,
                            VertexAttributeFormat.Float32,
                            dimension: 3),
                        new VertexAttributeDescriptor(
                            VertexAttribute.Normal,
                            VertexAttributeFormat.Float32,
                            dimension: 3));

                    meshData.SetIndexBufferParams(indexCount, IndexFormat.UInt16);

                    meshes[chunkIndex] = new Mesh
                    {
                        name = $"MapChunk_{descriptor.StartX}_{descriptor.StartY}"
                    };
                }

                BuildChunkMeshesJob job =
                    new BuildChunkMeshesJob
                    {
                        MapWidth = mapSize.Width,
                        MapHeight = mapSize.Height,
                        TileSize = tileSize,
                        ElevationStep = elevationStep,

                        Elevations = mapData.Elevations,
                        ChunkDescriptors = chunkDescriptors,
                        MeshDataArray = meshDataArray,
                        BoundsData = boundsData
                    };

                JobHandle handle = job.ScheduleParallel(
                    chunkCount,
                    1,
                    default(JobHandle));

                handle.Complete();

                for (int chunkIndex = 0; chunkIndex < chunkCount; chunkIndex++)
                {
                    ChunkBuildDescriptor descriptor = chunkDescriptors[chunkIndex];
                    ChunkBoundsData bounds = boundsData[chunkIndex];

                    int vertexCount = CalculateVertexCount(
                        descriptor.Width,
                        descriptor.Height);

                    int indexCount = CalculateIndexCount(
                        descriptor.Width,
                        descriptor.Height);

                    Mesh.MeshData meshData = meshDataArray[chunkIndex];

                    Bounds unityBounds = new Bounds(
                        new Vector3(bounds.Center.x, bounds.Center.y, bounds.Center.z),
                        new Vector3(bounds.Size.x, bounds.Size.y, bounds.Size.z));

                    meshData.subMeshCount = 1;
                    meshData.SetSubMesh(
                        0,
                        new SubMeshDescriptor(0, indexCount)
                        {
                            bounds = unityBounds,
                            vertexCount = vertexCount
                        },
                        MeshUpdateFlags.DontRecalculateBounds);
                }

                Mesh.ApplyAndDisposeWritableMeshData(
                    meshDataArray,
                    meshes,
                    MeshUpdateFlags.DontRecalculateBounds |
                    MeshUpdateFlags.DontValidateIndices |
                    MeshUpdateFlags.DontNotifyMeshUsers);

                for (int chunkIndex = 0; chunkIndex < chunkCount; chunkIndex++)
                {
                    ChunkBoundsData bounds = boundsData[chunkIndex];

                    meshes[chunkIndex].bounds = new Bounds(
                        new Vector3(bounds.Center.x, bounds.Center.y, bounds.Center.z),
                        new Vector3(bounds.Size.x, bounds.Size.y, bounds.Size.z));
                }

                boundsData.Dispose();

                return meshes;
            }
        }

        private static int CalculateVertexCount(int width, int height)
        {
            return (width + 1) * (height + 1);
        }

        private static int CalculateIndexCount(int width, int height)
        {
            return width * height * 6;
        }

        private static void ValidateChunkDescriptor(
            ChunkBuildDescriptor descriptor,
            MapSize mapSize,
            int chunkIndex)
        {
            if (descriptor.StartX < 0 ||
                descriptor.StartY < 0 ||
                descriptor.Width <= 0 ||
                descriptor.Height <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(descriptor),
                    $"Chunk descriptor {chunkIndex} has invalid coordinates or dimensions.");
            }

            if (descriptor.StartX >= mapSize.Width ||
                descriptor.StartY >= mapSize.Height)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(descriptor),
                    $"Chunk descriptor {chunkIndex} starts outside the map.");
            }

            if (descriptor.StartX + descriptor.Width > mapSize.Width ||
                descriptor.StartY + descriptor.Height > mapSize.Height)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(descriptor),
                    $"Chunk descriptor {chunkIndex} extends outside the map.");
            }
        }

        [BurstCompile(
            FloatMode = FloatMode.Strict,
            FloatPrecision = FloatPrecision.Standard,
            OptimizeFor = OptimizeFor.Performance)]
        private struct BuildChunkMeshesJob : IJobFor
        {
            [ReadOnly] public NativeArray<short> Elevations;
            [ReadOnly] public NativeArray<ChunkBuildDescriptor> ChunkDescriptors;

            public Mesh.MeshDataArray MeshDataArray;

            [WriteOnly] public NativeArray<ChunkBoundsData> BoundsData;

            public int MapWidth;
            public int MapHeight;
            public float TileSize;
            public float ElevationStep;

            public void Execute(int chunkIndex)
            {
                ChunkBuildDescriptor descriptor = ChunkDescriptors[chunkIndex];
                Mesh.MeshData meshData = MeshDataArray[chunkIndex];

                int vertexGridWidth = descriptor.Width + 1;

                NativeArray<TerrainVertex> vertices =
                    meshData.GetVertexData<TerrainVertex>();

                NativeArray<ushort> indices =
                    meshData.GetIndexData<ushort>();

                float minY = float.PositiveInfinity;
                float maxY = float.NegativeInfinity;

                BuildVertices(
                    descriptor,
                    vertexGridWidth,
                    vertices,
                    ref minY,
                    ref maxY);

                BuildIndices(
                    descriptor.Width,
                    descriptor.Height,
                    vertexGridWidth,
                    indices);

                if (float.IsPositiveInfinity(minY))
                {
                    minY = 0f;
                    maxY = 0f;
                }

                float chunkWorldWidth = descriptor.Width * TileSize;
                float chunkWorldHeight = descriptor.Height * TileSize;

                BoundsData[chunkIndex] =
                    new ChunkBoundsData
                    {
                        Center = new float3(
                            chunkWorldWidth * 0.5f,
                            (minY + maxY) * 0.5f,
                            chunkWorldHeight * 0.5f),

                        Size = new float3(
                            chunkWorldWidth,
                            math.max(1f, maxY - minY + 1f),
                            chunkWorldHeight)
                    };
            }

            private void BuildVertices(
                ChunkBuildDescriptor descriptor,
                int vertexGridWidth,
                NativeArray<TerrainVertex> vertices,
                ref float minY,
                ref float maxY)
            {
                for (int localY = 0; localY <= descriptor.Height; localY++)
                {
                    int mapY = math.min(
                        descriptor.StartY + localY,
                        MapHeight - 1);

                    for (int localX = 0; localX <= descriptor.Width; localX++)
                    {
                        int mapX = math.min(
                            descriptor.StartX + localX,
                            MapWidth - 1);

                        int vertexIndex = localY * vertexGridWidth + localX;

                        float y = SampleWorldHeight(mapX, mapY);

                        if (y < minY)
                        {
                            minY = y;
                        }

                        if (y > maxY)
                        {
                            maxY = y;
                        }

                        vertices[vertexIndex] =
                            new TerrainVertex
                            {
                                Position = new float3(
                                    localX * TileSize,
                                    y,
                                    localY * TileSize),

                                Normal = CalculateNormal(mapX, mapY)
                            };
                    }
                }
            }

            private static void BuildIndices(
                int width,
                int height,
                int vertexGridWidth,
                NativeArray<ushort> indices)
            {
                int indexIndex = 0;

                for (int localY = 0; localY < height; localY++)
                {
                    int rowVertexOffset = localY * vertexGridWidth;
                    int nextRowVertexOffset = rowVertexOffset + vertexGridWidth;

                    for (int localX = 0; localX < width; localX++)
                    {
                        ushort bottomLeft = (ushort)(rowVertexOffset + localX);
                        ushort bottomRight = (ushort)(bottomLeft + 1);
                        ushort topLeft = (ushort)(nextRowVertexOffset + localX);
                        ushort topRight = (ushort)(topLeft + 1);

                        indices[indexIndex + 0] = bottomLeft;
                        indices[indexIndex + 1] = topLeft;
                        indices[indexIndex + 2] = bottomRight;

                        indices[indexIndex + 3] = topLeft;
                        indices[indexIndex + 4] = topRight;
                        indices[indexIndex + 5] = bottomRight;

                        indexIndex += 6;
                    }
                }
            }

            private float3 CalculateNormal(int mapX, int mapY)
            {
                float left = SampleWorldHeight(mapX - 1, mapY);
                float right = SampleWorldHeight(mapX + 1, mapY);
                float down = SampleWorldHeight(mapX, mapY - 1);
                float up = SampleWorldHeight(mapX, mapY + 1);

                return math.normalize(
                    new float3(
                        left - right,
                        TileSize * 2f,
                        down - up));
            }

            private float SampleWorldHeight(int mapX, int mapY)
            {
                mapX = math.clamp(mapX, 0, MapWidth - 1);
                mapY = math.clamp(mapY, 0, MapHeight - 1);

                int index = mapY * MapWidth + mapX;
                return Elevations[index] * ElevationStep;
            }
        }
    }
}