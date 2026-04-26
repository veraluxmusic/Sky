using Sky.Core;

namespace Sky.MapGeneration
{
    public interface IMapGenerator
    {
        MapData Generate(in GenerationSettings settings);
    }
}