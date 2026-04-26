using System;
using Unity.Collections;

namespace Sky.Core
{
    public sealed class MapData : IDisposable
    {
        private NativeArray<byte> _terrainTypes;
        private NativeArray<short> _elevations;
        private NativeArray<byte> _buildability;
        private bool _disposed;

        public MapSize Size { get; }

        public bool IsCreated
        {
            get
            {
                return !_disposed &&
                       _terrainTypes.IsCreated &&
                       _elevations.IsCreated &&
                       _buildability.IsCreated;
            }
        }

        public NativeArray<byte> TerrainTypes
        {
            get
            {
                ThrowIfDisposed();
                return _terrainTypes;
            }
        }

        public NativeArray<short> Elevations
        {
            get
            {
                ThrowIfDisposed();
                return _elevations;
            }
        }

        public NativeArray<byte> Buildability
        {
            get
            {
                ThrowIfDisposed();
                return _buildability;
            }
        }

        public MapData(MapSize size, Allocator allocator)
        {
            Size = size;

            _terrainTypes = new NativeArray<byte>(
                size.TileCount,
                allocator,
                NativeArrayOptions.UninitializedMemory);

            _elevations = new NativeArray<short>(
                size.TileCount,
                allocator,
                NativeArrayOptions.UninitializedMemory);

            _buildability = new NativeArray<byte>(
                size.TileCount,
                allocator,
                NativeArrayOptions.UninitializedMemory);
        }

        public TerrainType GetTerrainType(TileCoord coord)
        {
            return GetTerrainTypeUnchecked(coord.ToIndex(Size));
        }

        public short GetElevation(TileCoord coord)
        {
            return GetElevationUnchecked(coord.ToIndex(Size));
        }

        public TileBuildability GetBuildability(TileCoord coord)
        {
            return GetBuildabilityUnchecked(coord.ToIndex(Size));
        }

        public TileData GetTile(TileCoord coord)
        {
            return GetTileUnchecked(coord.ToIndex(Size));
        }

        public void SetTile(
            TileCoord coord,
            TerrainType terrainType,
            short elevation,
            TileBuildability buildability)
        {
            SetTileUnchecked(
                coord.ToIndex(Size),
                terrainType,
                elevation,
                buildability);
        }

        public void SetTile(TileCoord coord, TileData tileData)
        {
            SetTileUnchecked(coord.ToIndex(Size), tileData);
        }

        public TerrainType GetTerrainTypeUnchecked(int index)
        {
            ThrowIfDisposed();
            return (TerrainType)_terrainTypes[index];
        }

        public short GetElevationUnchecked(int index)
        {
            ThrowIfDisposed();
            return _elevations[index];
        }

        public TileBuildability GetBuildabilityUnchecked(int index)
        {
            ThrowIfDisposed();
            return (TileBuildability)_buildability[index];
        }

        public TileData GetTileUnchecked(int index)
        {
            ThrowIfDisposed();

            return new TileData(
                (TerrainType)_terrainTypes[index],
                _elevations[index]);
        }

        public void SetTileUnchecked(
            int index,
            TerrainType terrainType,
            short elevation,
            TileBuildability buildability)
        {
            ThrowIfDisposed();

            _terrainTypes[index] = (byte)terrainType;
            _elevations[index] = elevation;
            _buildability[index] = (byte)buildability;
        }

        public void SetTileUnchecked(int index, TileData tileData)
        {
            ThrowIfDisposed();

            _terrainTypes[index] = (byte)tileData.TerrainType;
            _elevations[index] = tileData.Elevation;
            _buildability[index] = (byte)GetDefaultBuildability(tileData.TerrainType);
        }

        public TileCoord IndexToCoord(int index)
        {
            ThrowIfDisposed();

            if (index < 0 || index >= Size.TileCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            int x = index % Size.Width;
            int y = index / Size.Width;

            return new TileCoord(x, y);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_terrainTypes.IsCreated)
            {
                _terrainTypes.Dispose();
            }

            if (_elevations.IsCreated)
            {
                _elevations.Dispose();
            }

            if (_buildability.IsCreated)
            {
                _buildability.Dispose();
            }

            _disposed = true;
        }

        private static TileBuildability GetDefaultBuildability(TerrainType terrainType)
        {
            return terrainType switch
            {
                TerrainType.Water => TileBuildability.Water | TileBuildability.BlocksConstruction,
                TerrainType.Invalid => TileBuildability.BlocksConstruction,
                _ => TileBuildability.Land | TileBuildability.Buildable,
            };
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(MapData));
            }

            if (!_terrainTypes.IsCreated ||
                !_elevations.IsCreated ||
                !_buildability.IsCreated)
            {
                throw new ObjectDisposedException(nameof(MapData));
            }
        }
    }
}