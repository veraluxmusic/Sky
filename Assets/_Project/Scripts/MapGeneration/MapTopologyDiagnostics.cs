namespace Sky.MapGeneration
{
    public readonly struct MapTopologyDiagnostics
    {
        public readonly int TileCount;

        public readonly int LandTileCount;
        public readonly int WaterTileCount;
        public readonly int IgnoredTileCount;

        public readonly int LandComponentCount;
        public readonly int WaterComponentCount;

        public readonly int LargestLandComponentId;
        public readonly int LargestWaterComponentId;

        public readonly int LargestLandComponentTileCount;
        public readonly int LargestWaterComponentTileCount;

        public readonly int TinyIslandCount;
        public readonly int TinyPondCount;

        public MapTopologyDiagnostics(
            int tileCount,
            int landTileCount,
            int waterTileCount,
            int ignoredTileCount,
            int landComponentCount,
            int waterComponentCount,
            int largestLandComponentId,
            int largestWaterComponentId,
            int largestLandComponentTileCount,
            int largestWaterComponentTileCount,
            int tinyIslandCount,
            int tinyPondCount)
        {
            TileCount = tileCount;

            LandTileCount = landTileCount;
            WaterTileCount = waterTileCount;
            IgnoredTileCount = ignoredTileCount;

            LandComponentCount = landComponentCount;
            WaterComponentCount = waterComponentCount;

            LargestLandComponentId = largestLandComponentId;
            LargestWaterComponentId = largestWaterComponentId;

            LargestLandComponentTileCount = largestLandComponentTileCount;
            LargestWaterComponentTileCount = largestWaterComponentTileCount;

            TinyIslandCount = tinyIslandCount;
            TinyPondCount = tinyPondCount;
        }

        public static MapTopologyDiagnostics Empty
        {
            get
            {
                return new MapTopologyDiagnostics(
                    tileCount: 0,
                    landTileCount: 0,
                    waterTileCount: 0,
                    ignoredTileCount: 0,
                    landComponentCount: 0,
                    waterComponentCount: 0,
                    largestLandComponentId: 0,
                    largestWaterComponentId: 0,
                    largestLandComponentTileCount: 0,
                    largestWaterComponentTileCount: 0,
                    tinyIslandCount: 0,
                    tinyPondCount: 0);
            }
        }

        public bool HasData
        {
            get { return TileCount > 0; }
        }

        public float LargestLandComponentCoverageRatio
        {
            get
            {
                if (LandTileCount <= 0)
                {
                    return 0f;
                }

                return LargestLandComponentTileCount / (float)LandTileCount;
            }
        }

        public float LargestWaterComponentCoverageRatio
        {
            get
            {
                if (WaterTileCount <= 0)
                {
                    return 0f;
                }

                return LargestWaterComponentTileCount / (float)WaterTileCount;
            }
        }
    }
}