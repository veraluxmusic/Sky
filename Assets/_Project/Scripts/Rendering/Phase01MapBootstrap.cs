using Sky.MapGeneration;
using UnityEngine;

namespace Sky.Rendering
{
    public sealed class Phase01MapBootstrap : MonoBehaviour
    {
        [SerializeField] private ChunkedMapRenderer mapRenderer;
        [SerializeField] private MapGeneratorProfile generatorProfile;

        private WorldGenerationResult _worldGenerationResult;

        private void Start()
        {
            if (mapRenderer == null)
            {
                Debug.LogError($"{nameof(Phase01MapBootstrap)} requires a {nameof(ChunkedMapRenderer)} reference.");
                return;
            }

            if (generatorProfile == null)
            {
                Debug.LogError($"{nameof(Phase01MapBootstrap)} requires a {nameof(MapGeneratorProfile)} asset.");
                return;
            }

            IWorldGenerator worldGenerator = new SkyWorldGenerator();
            _worldGenerationResult = worldGenerator.Generate(generatorProfile);

            Debug.Log(_worldGenerationResult.Diagnostics.ToLogString());

            if (!_worldGenerationResult.Succeeded)
            {
                Debug.LogError(
                    $"World generation failed: {_worldGenerationResult.Diagnostics.FailureReason}");

                return;
            }

            if (!_worldGenerationResult.HasMapData)
            {
                Debug.LogError("World generation succeeded but did not return valid map data.");
                return;
            }

            mapRenderer.Render(_worldGenerationResult.MapData);

            Debug.Log(
                $"Rendered map {_worldGenerationResult.MapData.Size} with " +
                $"{_worldGenerationResult.MapData.Size.TileCount} tiles using " +
                $"{generatorProfile.DisplayName}.");
        }

        private void OnDestroy()
        {
            if (_worldGenerationResult != null)
            {
                _worldGenerationResult.Dispose();
                _worldGenerationResult = null;
            }
        }
    }
}