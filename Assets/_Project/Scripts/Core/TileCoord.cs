using System;

namespace Sky.Core
{
    public readonly struct TileCoord : IEquatable<TileCoord>
    {
        public readonly int X;
        public readonly int Y;

        public TileCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int ToIndex(MapSize mapSize)
        {
            if (!mapSize.Contains(this))
            {
                throw new ArgumentOutOfRangeException(nameof(mapSize), "Tile coordinate is outside map bounds.");
            }

            return Y * mapSize.Width + X;
        }

        public bool Equals(TileCoord other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is TileCoord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public override string ToString()
        {
            return "(" + X + ", " + Y + ")";
        }
    }
}