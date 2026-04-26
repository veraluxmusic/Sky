using Sky.Core;

namespace Sky.MapGeneration
{
    public readonly struct GenerationSettings
    {
        public readonly int Seed;
        public readonly MapSize MapSize;
        public readonly short BaseElevation;

        public GenerationSettings(int seed, MapSize mapSize, short baseElevation)
        {
            Seed = seed;
            MapSize = mapSize;
            BaseElevation = baseElevation;
        }

        public static GenerationSettings Default1024()
        {
            return new GenerationSettings(
                seed: 12345,
                mapSize: new MapSize(1024, 1024),
                baseElevation: 8);
        }
    }
}