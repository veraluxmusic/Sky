using System;

namespace Sky.Core
{
    public readonly struct MapSize : IEquatable<MapSize>
    {
        public readonly int Width;
        public readonly int Height;

        public int TileCount
        {
            get { return Width * Height; }
        }

        public MapSize(int width, int height)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Map width must be positive.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Map height must be positive.");
            }

            Width = width;
            Height = height;
        }

        public bool Contains(TileCoord coord)
        {
            return coord.X >= 0 &&
                   coord.Y >= 0 &&
                   coord.X < Width &&
                   coord.Y < Height;
        }

        public bool Equals(MapSize other)
        {
            return Width == other.Width && Height == other.Height;
        }

        public override bool Equals(object obj)
        {
            return obj is MapSize other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Width * 397) ^ Height;
            }
        }

        public override string ToString()
        {
            return Width + "x" + Height;
        }
    }
}