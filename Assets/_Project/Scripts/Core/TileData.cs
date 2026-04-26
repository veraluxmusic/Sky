namespace Sky.Core
{
    public struct TileData
    {
        public TerrainType TerrainType;
        public short Elevation;

        public TileData(TerrainType terrainType, short elevation)
        {
            TerrainType = terrainType;
            Elevation = elevation;
        }

        public bool IsWater
        {
            get { return TerrainType == TerrainType.Water; }
        }

        public bool IsBuildableLand
        {
            get
            {
                return TerrainType != TerrainType.Water &&
                       TerrainType != TerrainType.Invalid;
            }
        }
    }
}