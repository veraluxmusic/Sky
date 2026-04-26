using System;

namespace Sky.Core
{
    [Flags]
    public enum TileBuildability : byte
    {
        None = 0,
        Land = 1 << 0,
        Water = 1 << 1,
        Buildable = 1 << 2,
        BlocksConstruction = 1 << 3
    }
}