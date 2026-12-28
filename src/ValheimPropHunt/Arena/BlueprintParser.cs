using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ValheimPropHunt.Arena
{
    public struct BlueprintVector3
    {
        public float X;
        public float Y;
        public float Z;

        public BlueprintVector3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static BlueprintVector3 Zero => new BlueprintVector3(0f, 0f, 0f);
        public static BlueprintVector3 One => new BlueprintVector3(1f, 1f, 1f);
    }

    public struct BlueprintQuaternion
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public BlueprintQuaternion(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static BlueprintQuaternion Identity => new BlueprintQuaternion(0f, 0f, 0f, 1f);
    }

    public sealed class BlueprintSnapPoint
    {
        public string Name { get; set; } = string.Empty;
        public BlueprintVector3 Position { get; set; }
        public BlueprintQuaternion Rotation { get; set; } = BlueprintQuaternion.Identity;
    }

    public sealed class BlueprintPiece
    {
        public string Prefab { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public BlueprintVector3 Position { get; set; }
        public BlueprintQuaternion Rotation { get; set; } = BlueprintQuaternion.Identity;
        public string AdditionalInfo { get; set; } = string.Empty;
        public BlueprintVector3 Scale { get; set; } = BlueprintVector3.One;
        public float Chance { get; set; } = 1f;
        public string ChanceGroup { get; set; } = string.Empty;
        public int ColumnCount { get; set; } = 9;
    }

    public sealed class BlueprintDefinition
    {
        public string Name { get; set; } = string.Empty;
        public string Creator { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string CenterPiece { get; set; } = string.Empty;
        public List<BlueprintSnapPoint> SnapPoints { get; } = new List<BlueprintSnapPoint>();
        public List<BlueprintPiece> Pieces { get; } = new List<BlueprintPiece>();

        public bool TryGetSnapPoint(string name, out BlueprintSnapPoint snapPoint)
        {
            for (int i = 0; i < SnapPoints.Count; i++)
            {
                if (string.Equals(SnapPoints[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    snapPoint = SnapPoints[i];
                    return true;
                }
            }

            snapPoint = null;
            return false;
        }
    }

    public static class BlueprintParser
    {
        private enum Section
        {
            None,
            SnapPoints,
            Pieces,
            Ignored
        }

        public static BlueprintDefinition Parse(string content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            var definition = new BlueprintDefinition();
            var section = Section.None;

            using (var reader = new StringReader(content))
            {
                string rawLine;
                int lineNumber = 0;
                while ((rawLine = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("#", StringComparison.Ordinal))
                    {
                        if (TryParseHeader(line, definition, ref section))
                        {
                            continue;
                        }

                        // Unrecognized #Header sections (e.g. PlanBuild #Terrain) switch to Ignored
                        if (line.Length > 1 && char.IsLetter(line[1]))
                        {
                            section = Section.Ignored;
                        }

                        continue;
                    }

                    if (section == Section.Ignored)
                    {
                        continue;
                    }

                    if (section == Section.SnapPoints)
                    {
                        definition.SnapPoints.Add(ParseSnapPoint(line, lineNumber));
                    }
                    else if (section == Section.Pieces || (section == Section.None && line.IndexOf(';') >= 0))
                    {
                        definition.Pieces.Add(ParsePieceRow(line, lineNumber));
                    }
                }
            }

            return definition;
        }

        public static BlueprintDefinition ParseFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Blueprint file path cannot be empty.", nameof(filePath));
            }

            return Parse(File.ReadAllText(filePath));
        }

        public static List<BlueprintPiece> ResolvePieces(BlueprintDefinition definition, Random rng = null)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            rng = rng ?? new Random();

            var resolved = new List<BlueprintPiece>(definition.Pieces.Count);
            var groupBuckets = new Dictionary<string, List<BlueprintPiece>>(StringComparer.OrdinalIgnoreCase);
            var groupOrder = new List<string>();

            for (int i = 0; i < definition.Pieces.Count; i++)
            {
                BlueprintPiece piece = definition.Pieces[i];
                if (string.IsNullOrEmpty(piece.ChanceGroup))
                {
                    if (piece.Chance >= 1f || (piece.Chance > 0f && rng.NextDouble() <= piece.Chance))
                    {
                        resolved.Add(piece);
                    }
                }
                else
                {
                    if (!groupBuckets.TryGetValue(piece.ChanceGroup, out List<BlueprintPiece> bucket))
                    {
                        bucket = new List<BlueprintPiece>();
                        groupBuckets[piece.ChanceGroup] = bucket;
                        groupOrder.Add(piece.ChanceGroup);
                    }

                    bucket.Add(piece);
                }
            }

            for (int g = 0; g < groupOrder.Count; g++)
            {
                List<BlueprintPiece> bucket = groupBuckets[groupOrder[g]];
                BlueprintPiece winner = PickFromExclusiveGroup(bucket, rng);
                if (winner != null)
                {
                    resolved.Add(winner);
                }
            }

            return resolved;
        }

        private static BlueprintPiece PickFromExclusiveGroup(List<BlueprintPiece> bucket, Random rng)
        {
            if (bucket == null || bucket.Count == 0)
            {
                return null;
            }

            double totalWeight = 0.0;
            for (int i = 0; i < bucket.Count; i++)
            {
                totalWeight += Math.Max(0f, bucket[i].Chance);
            }

            if (totalWeight <= 0.0)
            {
                return null;
            }

            double scale = totalWeight > 1.0 ? (1.0 / totalWeight) : 1.0;
            double roll = rng.NextDouble();
            double cumulative = 0.0;
            BlueprintPiece lastPositive = null;

            for (int i = 0; i < bucket.Count; i++)
            {
                double rawWeight = Math.Max(0f, bucket[i].Chance);
                if (rawWeight > 0.0)
                {
                    lastPositive = bucket[i];
                }

                double weight = rawWeight * scale;
                cumulative += weight;
                if (roll < cumulative)
                {
                    return bucket[i];
                }
            }

            if (totalWeight >= 1.0)
            {
                return lastPositive ?? bucket[bucket.Count - 1];
            }

            return null;
        }

        private static bool TryParseHeader(string line, BlueprintDefinition definition, ref Section section)
        {
            if (TryExtractHeaderValue(line, "#Name", out string name))
            {
                definition.Name = name;
                section = Section.None;
                return true;
            }

            if (TryExtractHeaderValue(line, "#Creator", out string creator))
            {
                definition.Creator = creator;
                section = Section.None;
                return true;
            }

            if (TryExtractHeaderValue(line, "#Description", out string description))
            {
                definition.Description = description;
                section = Section.None;
                return true;
            }

            if (TryExtractHeaderValue(line, "#Category", out string category))
            {
                definition.Category = category;
                section = Section.None;
                return true;
            }

            if (TryExtractHeaderValue(line, "#CenterPiece", out string centerPiece))
            {
                definition.CenterPiece = centerPiece;
                section = Section.None;
                return true;
            }

            if (line.Equals("#SnapPoints", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("#SnapPoints:", StringComparison.OrdinalIgnoreCase))
            {
                section = Section.SnapPoints;
                return true;
            }

            if (line.Equals("#Pieces", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("#Pieces:", StringComparison.OrdinalIgnoreCase))
            {
                section = Section.Pieces;
                return true;
            }

            return false;
        }

        private static bool TryExtractHeaderValue(string line, string headerPrefix, out string value)
        {
            if (line.Equals(headerPrefix, StringComparison.OrdinalIgnoreCase))
            {
                value = string.Empty;
                return true;
            }

            if (line.StartsWith(headerPrefix + ":", StringComparison.OrdinalIgnoreCase))
            {
                value = line.Substring(headerPrefix.Length + 1).Trim();
                return true;
            }

            if (line.StartsWith(headerPrefix + " ", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith(headerPrefix + "\t", StringComparison.OrdinalIgnoreCase))
            {
                value = line.Substring(headerPrefix.Length + 1).Trim();
                return true;
            }

            value = string.Empty;
            return false;
        }

        private static BlueprintSnapPoint ParseSnapPoint(string line, int lineNumber)
        {
            string[] cols = line.Split(';');
            if (cols.Length < 3)
            {
                throw new FormatException($"Line {lineNumber}: SnapPoint expected at least 3 columns (x;y;z).");
            }

            float x = ParseFloat(cols[0], lineNumber, "snap.x");
            float y = ParseFloat(cols[1], lineNumber, "snap.y");
            float z = ParseFloat(cols[2], lineNumber, "snap.z");

            var snap = new BlueprintSnapPoint
            {
                Position = new BlueprintVector3(x, y, z)
            };

            if (cols.Length == 4)
            {
                snap.Name = cols[3].Trim();
            }
            else if (cols.Length >= 7)
            {
                float qx = ParseFloat(cols[3], lineNumber, "snap.qx");
                float qy = ParseFloat(cols[4], lineNumber, "snap.qy");
                float qz = ParseFloat(cols[5], lineNumber, "snap.qz");
                float qw = ParseFloat(cols[6], lineNumber, "snap.qw");
                snap.Rotation = new BlueprintQuaternion(qx, qy, qz, qw);
                if (cols.Length >= 8)
                {
                    snap.Name = cols[7].Trim();
                }
            }

            return snap;
        }

        private static BlueprintPiece ParsePieceRow(string line, int lineNumber)
        {
            string[] cols = line.Split(';');
            if (cols.Length < 9)
            {
                throw new FormatException($"Line {lineNumber}: Blueprint piece row requires 9 or 15 columns, found {cols.Length}.");
            }

            string prefab = cols[0].Trim();
            if (string.IsNullOrEmpty(prefab))
            {
                throw new FormatException($"Line {lineNumber}: Blueprint piece prefab name cannot be empty.");
            }

            var piece = new BlueprintPiece
            {
                Prefab = prefab,
                Category = cols[1].Trim(),
                Position = new BlueprintVector3(
                    ParseFloat(cols[2], lineNumber, "x"),
                    ParseFloat(cols[3], lineNumber, "y"),
                    ParseFloat(cols[4], lineNumber, "z")),
                Rotation = new BlueprintQuaternion(
                    ParseFloat(cols[5], lineNumber, "qx"),
                    ParseFloat(cols[6], lineNumber, "qy"),
                    ParseFloat(cols[7], lineNumber, "qz"),
                    ParseFloat(cols[8], lineNumber, "qw")),
                ColumnCount = cols.Length
            };

            if (cols.Length >= 10)
            {
                piece.AdditionalInfo = cols[9].Trim();
            }

            if (cols.Length >= 13)
            {
                float sx = string.IsNullOrWhiteSpace(cols[10]) ? 1f : ParseFloat(cols[10], lineNumber, "scaleX");
                float sy = string.IsNullOrWhiteSpace(cols[11]) ? 1f : ParseFloat(cols[11], lineNumber, "scaleY");
                float sz = string.IsNullOrWhiteSpace(cols[12]) ? 1f : ParseFloat(cols[12], lineNumber, "scaleZ");
                piece.Scale = new BlueprintVector3(sx, sy, sz);
            }

            if (cols.Length >= 14 && !string.IsNullOrWhiteSpace(cols[13]))
            {
                ParseChanceToken(cols[13].Trim(), lineNumber, out float chance, out string group);
                piece.Chance = chance;
                piece.ChanceGroup = group;
            }

            if (cols.Length >= 15 && !string.IsNullOrWhiteSpace(cols[14]) && string.IsNullOrEmpty(piece.ChanceGroup))
            {
                piece.ChanceGroup = cols[14].Trim();
            }

            return piece;
        }

        private static void ParseChanceToken(string token, int lineNumber, out float chance, out string group)
        {
            int underscore = token.IndexOf('_');
            if (underscore >= 0)
            {
                string probPart = token.Substring(0, underscore).Trim();
                group = token.Substring(underscore + 1).Trim();
                chance = string.IsNullOrEmpty(probPart) ? 1f : Clamp01(ParseFloat(probPart, lineNumber, "chance"));
            }
            else
            {
                group = string.Empty;
                chance = Clamp01(ParseFloat(token, lineNumber, "chance"));
            }
        }

        private static float ParseFloat(string raw, int lineNumber, string fieldName)
        {
            if (!float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ||
                float.IsNaN(value) ||
                float.IsInfinity(value))
            {
                throw new FormatException($"Line {lineNumber}: Invalid float '{raw}' for field '{fieldName}'.");
            }

            return value;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
            {
                return 0f;
            }

            if (value > 1f)
            {
                return 1f;
            }

            return value;
        }
    }
}
