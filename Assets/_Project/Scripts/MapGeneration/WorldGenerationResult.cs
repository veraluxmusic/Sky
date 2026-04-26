using System;
using Sky.Core;

namespace Sky.MapGeneration
{
    public sealed class WorldGenerationResult : IDisposable
    {
        private bool _disposed;

        public MapData MapData { get; private set; }

        public WorldTopologyData TopologyData { get; private set; }

        public WorldGenerationDiagnostics Diagnostics { get; }

        public bool Succeeded
        {
            get { return Diagnostics.Succeeded; }
        }

        public bool HasMapData
        {
            get
            {
                return !_disposed &&
                       MapData != null &&
                       MapData.IsCreated;
            }
        }

        public bool HasTopologyData
        {
            get
            {
                return !_disposed &&
                       TopologyData != null &&
                       TopologyData.IsCreated;
            }
        }

        public WorldGenerationResult(
            MapData mapData,
            WorldTopologyData topologyData,
            in WorldGenerationDiagnostics diagnostics)
        {
            MapData = mapData;
            TopologyData = topologyData;
            Diagnostics = diagnostics;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (TopologyData != null)
            {
                TopologyData.Dispose();
                TopologyData = null;
            }

            if (MapData != null)
            {
                MapData.Dispose();
                MapData = null;
            }

            _disposed = true;
        }
    }
}