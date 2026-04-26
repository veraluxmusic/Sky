using Sky.Core;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;

namespace Sky.Rendering
{
    public sealed class ChunkedMapRenderer : MonoBehaviour
    {
        private const int MinimumChunkSize = 8;
        private const int MaximumChunkSize = 128;

        private static readonly int TerrainColorMapId =
            Shader.PropertyToID("_TerrainColorMap");

        private static readonly int MapWidthId =
            Shader.PropertyToID("_MapWidth");

        private static readonly int MapHeightId =
            Shader.PropertyToID("_MapHeight");

        private static readonly int TileSizeId =
            Shader.PropertyToID("_TileSize");

        private static readonly int MapOriginId =
            Shader.PropertyToID("_MapOrigin");

        private static readonly ProfilerMarker RenderMarker =
            new ProfilerMarker("Sky.Rendering.ChunkedMapRenderer.Render");

        private static readonly ProfilerMarker BuildChunkDescriptorsMarker =
            new ProfilerMarker("Sky.Rendering.ChunkedMapRenderer.BuildChunkDescriptors");

        private static readonly ProfilerMarker CreateChunkObjectsMarker =
            new ProfilerMarker("Sky.Rendering.ChunkedMapRenderer.CreateChunkObjects");

        [SerializeField] private Material terrainMaterial;
        [SerializeField] private int chunkSize = 128;
        [SerializeField] private float tileSize = 1f;
        [SerializeField] private float elevationStep = 0.55f;

        private Material runtimeTerrainMaterial;
        private Texture2D runtimeTerrainColorTexture;

        public void Render(MapData mapData)
        {
            using (RenderMarker.Auto())
            {
                if (mapData == null)
                {
                    Debug.LogError($"{nameof(ChunkedMapRenderer)} cannot render a null map.");
                    return;
                }

                if (!mapData.IsCreated)
                {
                    Debug.LogError($"{nameof(ChunkedMapRenderer)} cannot render disposed or invalid map data.");
                    return;
                }

                if (terrainMaterial == null)
                {
                    Debug.LogError($"{nameof(ChunkedMapRenderer)} requires a terrain material.");
                    return;
                }

                ClearExistingChunks();
                ReleaseRuntimeResources();

                runtimeTerrainColorTexture =
                    TerrainTextureBuilder.BuildTerrainColorTexture(mapData);

                runtimeTerrainMaterial = new Material(terrainMaterial)
                {
                    name = terrainMaterial.name + "_Runtime"
                };

                ApplyTerrainMaterialProperties(
                    runtimeTerrainMaterial,
                    mapData.Size,
                    runtimeTerrainColorTexture);

                MapSize mapSize = mapData.Size;

                int chunkCountX = CeilDivide(mapSize.Width, chunkSize);
                int chunkCountY = CeilDivide(mapSize.Height, chunkSize);
                int chunkCount = chunkCountX * chunkCountY;

                NativeArray<MapChunkMeshBuilder.ChunkBuildDescriptor> chunkDescriptors =
                    new NativeArray<MapChunkMeshBuilder.ChunkBuildDescriptor>(
                        chunkCount,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);

                using (BuildChunkDescriptorsMarker.Auto())
                {
                    BuildChunkDescriptors(
                        mapSize,
                        chunkCountX,
                        chunkCountY,
                        chunkDescriptors);
                }

                Mesh[] meshes =
                    MapChunkMeshBuilder.BuildChunkMeshes(
                        mapData,
                        chunkDescriptors,
                        tileSize,
                        elevationStep);

                using (CreateChunkObjectsMarker.Auto())
                {
                    CreateChunkObjects(
                        chunkDescriptors,
                        meshes);
                }

                chunkDescriptors.Dispose();

                Debug.Log($"Created {meshes.Length} map chunks.");
            }
        }

        private void ApplyTerrainMaterialProperties(
            Material material,
            MapSize mapSize,
            Texture2D terrainColorTexture)
        {
            material.SetTexture(TerrainColorMapId, terrainColorTexture);
            material.SetFloat(MapWidthId, mapSize.Width);
            material.SetFloat(MapHeightId, mapSize.Height);
            material.SetFloat(TileSizeId, tileSize);

            Vector3 position = transform.position;

            material.SetVector(
                MapOriginId,
                new Vector4(position.x, position.z, 0f, 0f));
        }

        private void BuildChunkDescriptors(
            MapSize mapSize,
            int chunkCountX,
            int chunkCountY,
            NativeArray<MapChunkMeshBuilder.ChunkBuildDescriptor> chunkDescriptors)
        {
            int chunkIndex = 0;

            for (int chunkY = 0; chunkY < chunkCountY; chunkY++)
            {
                int startY = chunkY * chunkSize;
                int height = Mathf.Min(chunkSize, mapSize.Height - startY);

                for (int chunkX = 0; chunkX < chunkCountX; chunkX++)
                {
                    int startX = chunkX * chunkSize;
                    int width = Mathf.Min(chunkSize, mapSize.Width - startX);

                    chunkDescriptors[chunkIndex] =
                        new MapChunkMeshBuilder.ChunkBuildDescriptor(
                            startX,
                            startY,
                            width,
                            height);

                    chunkIndex++;
                }
            }
        }

        private void CreateChunkObjects(
            NativeArray<MapChunkMeshBuilder.ChunkBuildDescriptor> chunkDescriptors,
            Mesh[] meshes)
        {
            for (int chunkIndex = 0; chunkIndex < meshes.Length; chunkIndex++)
            {
                MapChunkMeshBuilder.ChunkBuildDescriptor descriptor =
                    chunkDescriptors[chunkIndex];

                GameObject chunkObject =
                    new GameObject($"Chunk_{descriptor.StartX}_{descriptor.StartY}");

                chunkObject.transform.SetParent(transform, false);
                chunkObject.transform.localPosition =
                    new Vector3(
                        descriptor.StartX * tileSize,
                        0f,
                        descriptor.StartY * tileSize);

                MeshFilter meshFilter = chunkObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = chunkObject.AddComponent<MeshRenderer>();

                meshFilter.sharedMesh = meshes[chunkIndex];
                meshRenderer.sharedMaterial = runtimeTerrainMaterial;
            }
        }

        private void ClearExistingChunks()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);

                MeshFilter meshFilter = child.GetComponent<MeshFilter>();

                if (meshFilter != null && meshFilter.sharedMesh != null)
                {
                    Mesh mesh = meshFilter.sharedMesh;
                    meshFilter.sharedMesh = null;

                    if (Application.isPlaying)
                    {
                        Destroy(mesh);
                    }
                    else
                    {
                        DestroyImmediate(mesh);
                    }
                }

                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        private void ReleaseRuntimeResources()
        {
            if (runtimeTerrainColorTexture != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(runtimeTerrainColorTexture);
                }
                else
                {
                    DestroyImmediate(runtimeTerrainColorTexture);
                }

                runtimeTerrainColorTexture = null;
            }

            if (runtimeTerrainMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(runtimeTerrainMaterial);
                }
                else
                {
                    DestroyImmediate(runtimeTerrainMaterial);
                }

                runtimeTerrainMaterial = null;
            }
        }

        private void OnDestroy()
        {
            ClearExistingChunks();
            ReleaseRuntimeResources();
        }

        private void OnValidate()
        {
            chunkSize = Mathf.Clamp(
                chunkSize,
                MinimumChunkSize,
                MaximumChunkSize);

            if (tileSize <= 0f)
            {
                tileSize = 1f;
            }

            if (elevationStep <= 0f)
            {
                elevationStep = 0.55f;
            }
        }

        private static int CeilDivide(int value, int divisor)
        {
            return (value + divisor - 1) / divisor;
        }
    }
}