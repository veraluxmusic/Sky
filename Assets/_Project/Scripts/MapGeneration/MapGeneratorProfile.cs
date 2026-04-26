using Sky.Core;
using UnityEngine;

namespace Sky.MapGeneration
{
    public abstract class MapGeneratorProfile : ScriptableObject
    {
        public abstract string DisplayName { get; }

        public abstract GenerationSettings CreateSettings();

        protected abstract IMapGenerator CreateGenerator();

        public MapData GenerateMap()
        {
            GenerationSettings settings = CreateSettings();
            IMapGenerator generator = CreateGenerator();

            return generator.Generate(in settings);
        }

        protected static int ClampMapDimension(int value)
        {
            return Mathf.Clamp(value, 64, 4096);
        }

        protected static short ClampElevation(short value)
        {
            return (short)Mathf.Clamp(value, 0, 64);
        }
    }
}