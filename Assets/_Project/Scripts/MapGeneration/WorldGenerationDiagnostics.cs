using System.Text;

namespace Sky.MapGeneration
{
    public readonly struct WorldGenerationDiagnostics
    {
        public readonly string GeneratorName;
        public readonly int Seed;

        public readonly int Width;
        public readonly int Height;
        public readonly int TileCount;

        public readonly int GrassTileCount;
        public readonly int WaterTileCount;
        public readonly int ForestTileCount;
        public readonly int MountainTileCount;
        public readonly int CoastTileCount;
        public readonly int InvalidTileCount;

        public readonly int LandTileCount;
        public readonly int BuildableTileCount;
        public readonly int BlockedTileCount;

        public readonly short MinElevation;
        public readonly short MaxElevation;
        public readonly double AverageElevation;

        public readonly MapTopologyDiagnostics Topology;

        public readonly bool Succeeded;
        public readonly string FailureReason;

        public WorldGenerationDiagnostics(
            string generatorName,
            int seed,
            int width,
            int height,
            int tileCount,
            int grassTileCount,
            int waterTileCount,
            int forestTileCount,
            int mountainTileCount,
            int coastTileCount,
            int invalidTileCount,
            int landTileCount,
            int buildableTileCount,
            int blockedTileCount,
            short minElevation,
            short maxElevation,
            double averageElevation,
            in MapTopologyDiagnostics topology,
            bool succeeded,
            string failureReason)
        {
            GeneratorName = generatorName;
            Seed = seed;

            Width = width;
            Height = height;
            TileCount = tileCount;

            GrassTileCount = grassTileCount;
            WaterTileCount = waterTileCount;
            ForestTileCount = forestTileCount;
            MountainTileCount = mountainTileCount;
            CoastTileCount = coastTileCount;
            InvalidTileCount = invalidTileCount;

            LandTileCount = landTileCount;
            BuildableTileCount = buildableTileCount;
            BlockedTileCount = blockedTileCount;

            MinElevation = minElevation;
            MaxElevation = maxElevation;
            AverageElevation = averageElevation;

            Topology = topology;

            Succeeded = succeeded;
            FailureReason = failureReason ?? string.Empty;
        }

        public float LandRatio
        {
            get { return GetRatio(LandTileCount); }
        }

        public float WaterRatio
        {
            get { return GetRatio(WaterTileCount); }
        }

        public float BuildableRatio
        {
            get { return GetRatio(BuildableTileCount); }
        }

        public string ToLogString()
        {
            StringBuilder builder = new StringBuilder(1024);

            builder.AppendLine("Sky World Generation");

            builder.Append("Generator: ");
            builder.AppendLine(string.IsNullOrWhiteSpace(GeneratorName) ? "Unknown" : GeneratorName);

            builder.Append("Seed: ");
            builder.AppendLine(Seed.ToString());

            builder.Append("Map: ");
            builder.Append(Width);
            builder.Append("x");
            builder.Append(Height);
            builder.Append(" / ");
            builder.Append(TileCount);
            builder.AppendLine(" tiles");

            AppendCountAndPercent(builder, "Land", LandTileCount);
            AppendCountAndPercent(builder, "Water", WaterTileCount);
            AppendCountAndPercent(builder, "Buildable", BuildableTileCount);
            AppendCountAndPercent(builder, "Blocked", BlockedTileCount);

            AppendCountAndPercent(builder, "Grass", GrassTileCount);
            AppendCountAndPercent(builder, "Forest", ForestTileCount);
            AppendCountAndPercent(builder, "Mountain", MountainTileCount);
            AppendCountAndPercent(builder, "Coast", CoastTileCount);
            AppendCountAndPercent(builder, "Invalid", InvalidTileCount);

            builder.Append("Elevation: ");
            builder.Append(MinElevation);
            builder.Append("..");
            builder.Append(MaxElevation);
            builder.Append(" avg ");
            builder.Append(AverageElevation.ToString("0.00"));
            builder.AppendLine();

            AppendTopology(builder);

            builder.Append("Status: ");
            builder.AppendLine(Succeeded ? "Success" : "Failed");

            if (!Succeeded && !string.IsNullOrWhiteSpace(FailureReason))
            {
                builder.Append("Reason: ");
                builder.AppendLine(FailureReason);
            }

            return builder.ToString();
        }

        private void AppendTopology(StringBuilder builder)
        {
            if (!Topology.HasData)
            {
                return;
            }

            builder.AppendLine("Topology:");

            builder.Append("  Land Components: ");
            builder.AppendLine(Topology.LandComponentCount.ToString());

            builder.Append("  Largest Land Component: ");
            builder.Append(Topology.LargestLandComponentTileCount);
            builder.Append(" / ");
            builder.Append(FormatPercent(Topology.LargestLandComponentCoverageRatio));
            builder.AppendLine(" of land");

            builder.Append("  Tiny Islands: ");
            builder.AppendLine(Topology.TinyIslandCount.ToString());

            builder.Append("  Water Components: ");
            builder.AppendLine(Topology.WaterComponentCount.ToString());

            builder.Append("  Largest Water Component: ");
            builder.Append(Topology.LargestWaterComponentTileCount);
            builder.Append(" / ");
            builder.Append(FormatPercent(Topology.LargestWaterComponentCoverageRatio));
            builder.AppendLine(" of water");

            builder.Append("  Tiny Ponds: ");
            builder.AppendLine(Topology.TinyPondCount.ToString());
        }

        private float GetRatio(int count)
        {
            if (TileCount <= 0)
            {
                return 0f;
            }

            return count / (float)TileCount;
        }

        private void AppendCountAndPercent(
            StringBuilder builder,
            string label,
            int count)
        {
            builder.Append(label);
            builder.Append(": ");
            builder.Append(count);
            builder.Append(" / ");
            builder.Append(FormatPercent(GetRatio(count)));
            builder.AppendLine();
        }

        private static string FormatPercent(float ratio)
        {
            return (ratio * 100f).ToString("0.0") + "%";
        }
    }
}