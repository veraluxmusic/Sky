namespace Sky.MapGeneration
{
    public interface IWorldGenerator
    {
        WorldGenerationResult Generate(MapGeneratorProfile generatorProfile);
    }
}