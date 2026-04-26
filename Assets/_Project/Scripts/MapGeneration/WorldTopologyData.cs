using System;
using Unity.Collections;

namespace Sky.MapGeneration
{
    public sealed class WorldTopologyData : IDisposable
    {
        private bool _disposed;

        public NativeArray<int> ComponentIds { get; private set; }

        public MapTopologyDiagnostics Diagnostics { get; }

        public int MainLandComponentId
        {
            get { return Diagnostics.LargestLandComponentId; }
        }

        public int MainWaterComponentId
        {
            get { return Diagnostics.LargestWaterComponentId; }
        }

        public bool IsCreated
        {
            get
            {
                return !_disposed &&
                       ComponentIds.IsCreated &&
                       Diagnostics.HasData;
            }
        }

        public WorldTopologyData(
            NativeArray<int> componentIds,
            in MapTopologyDiagnostics diagnostics)
        {
            ComponentIds = componentIds;
            Diagnostics = diagnostics;
        }

        public bool IsMainLandTile(int tileIndex)
        {
            if (!IsCreated)
            {
                return false;
            }

            if (tileIndex < 0 || tileIndex >= ComponentIds.Length)
            {
                return false;
            }

            return ComponentIds[tileIndex] == MainLandComponentId;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (ComponentIds.IsCreated)
            {
                ComponentIds.Dispose();
            }

            _disposed = true;
        }
    }
}