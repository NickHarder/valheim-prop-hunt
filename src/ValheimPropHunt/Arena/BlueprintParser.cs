using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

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

        public static string SanitizeArenaName(string rawName)
        {
            const string fallback = "CapturedBase";
            const int maxLength = 40;

            if (string.IsNullOrWhiteSpace(rawName))
            {
                return fallback;
            }

            string trimmed = rawName.Trim();
            var sb = new StringBuilder(Math.Min(trimmed.Length, maxLength));

            for (int i = 0; i < trimmed.Length && sb.Length < maxLength; i++)
            {
                char c = trimmed[i];
                bool isAsciiAlphaNum =
                    (c >= 'a' && c <= 'z') ||
                    (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9');

                if (isAsciiAlphaNum)
                {
                    sb.Append(c);
                }
                else if (c == '_' || c == '-')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != c)
                    {
                        sb.Append(c);
                    }
                }
                else if (char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != '_' && sb[sb.Length - 1] != '-')
                    {
                        sb.Append('_');
                    }
                }
            }

            int end = sb.Length;
            while (end > 0 && (sb[end - 1] == '_' || sb[end - 1] == '-'))
            {
                end--;
            }

            if (end <= 0)
            {
                return fallback;
            }

            return sb.ToString(0, end);
        }

        public static string Serialize(BlueprintDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            var sb = new StringBuilder(1024);
            sb.Append("#Name:").Append(SanitizeHeaderValue(definition.Name)).Append('\n');
            sb.Append("#Creator:").Append(SanitizeHeaderValue(definition.Creator)).Append('\n');
            sb.Append("#Description:").Append(SanitizeHeaderValue(definition.Description)).Append('\n');
            sb.Append("#Category:").Append(SanitizeHeaderValue(definition.Category)).Append('\n');

            if (!string.IsNullOrWhiteSpace(definition.CenterPiece))
            {
                sb.Append("#CenterPiece:").Append(SanitizeHeaderValue(definition.CenterPiece)).Append('\n');
            }

            if (definition.SnapPoints.Count > 0)
            {
                sb.Append("#SnapPoints\n");
                for (int i = 0; i < definition.SnapPoints.Count; i++)
                {
                    BlueprintSnapPoint snap = definition.SnapPoints[i];
                    if (snap == null)
                    {
                        continue;
                    }

                    BlueprintQuaternion rot = NormalizeOrIdentity(snap.Rotation);
                    sb.Append(FormatFloat(SanitizeFinite(snap.Position.X, 0f))).Append(';')
                      .Append(FormatFloat(SanitizeFinite(snap.Position.Y, 0f))).Append(';')
                      .Append(FormatFloat(SanitizeFinite(snap.Position.Z, 0f))).Append(';')
                      .Append(FormatFloat(rot.X)).Append(';')
                      .Append(FormatFloat(rot.Y)).Append(';')
                      .Append(FormatFloat(rot.Z)).Append(';')
                      .Append(FormatFloat(rot.W)).Append(';')
                      .Append(SanitizeCellValue(snap.Name)).Append('\n');
                }
            }

            sb.Append("#Pieces\n");
            for (int i = 0; i < definition.Pieces.Count; i++)
            {
                BlueprintPiece piece = definition.Pieces[i];
                if (piece == null || string.IsNullOrWhiteSpace(piece.Prefab))
                {
                    continue;
                }

                string prefab = SanitizeCellValue(piece.Prefab);
                if (string.IsNullOrEmpty(prefab))
                {
                    continue;
                }

                string category = SanitizeCellValue(piece.Category);
                string info = SanitizeCellValue(piece.AdditionalInfo);
                BlueprintQuaternion rot = NormalizeOrIdentity(piece.Rotation);

                float sx = SanitizeFinite(piece.Scale.X, 1f);
                float sy = SanitizeFinite(piece.Scale.Y, 1f);
                float sz = SanitizeFinite(piece.Scale.Z, 1f);
                if (sx == 0f && sy == 0f && sz == 0f)
                {
                    sx = 1f;
                    sy = 1f;
                    sz = 1f;
                }

                float chance = Clamp01(SanitizeFinite(piece.Chance, 1f));
                string group = SanitizeCellValue(piece.ChanceGroup);
                string chanceToken = string.IsNullOrEmpty(group)
                    ? FormatFloat(chance)
                    : (FormatFloat(chance) + "_" + group);

                sb.Append(prefab).Append(';')
                  .Append(category).Append(';')
                  .Append(FormatFloat(SanitizeFinite(piece.Position.X, 0f))).Append(';')
                  .Append(FormatFloat(SanitizeFinite(piece.Position.Y, 0f))).Append(';')
                  .Append(FormatFloat(SanitizeFinite(piece.Position.Z, 0f))).Append(';')
                  .Append(FormatFloat(rot.X)).Append(';')
                  .Append(FormatFloat(rot.Y)).Append(';')
                  .Append(FormatFloat(rot.Z)).Append(';')
                  .Append(FormatFloat(rot.W)).Append(';')
                  .Append(info).Append(';')
                  .Append(FormatFloat(sx)).Append(';')
                  .Append(FormatFloat(sy)).Append(';')
                  .Append(FormatFloat(sz)).Append(';')
                  .Append(chanceToken).Append(';')
                  .Append(group).Append('\n');
            }

            return sb.ToString();
        }

        public static bool IsFloorLikePrefab(string prefab)
        {
            if (string.IsNullOrWhiteSpace(prefab))
            {
                return false;
            }

            return prefab.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static BlueprintDefinition BuildCapturedArenaDefinition(
            string arenaName,
            string creatorName,
            IReadOnlyList<BlueprintPiece> relativeCapturedPieces)
        {
            const float paddingMeters = 4f;
            const int minHalfExtent = 10;
            const int maxHalfExtent = 46;
            const float interiorMargin = 1.5f;
            const float baseplateY = -0.05f;
            const float floorCoverageRadiusSq = 1.6f * 1.6f;
            const float minSpawnSeparation = 12f;

            string cleanName = SanitizeArenaName(arenaName);
            string cleanCreator = string.IsNullOrWhiteSpace(creatorName)
                ? "ValheimPropHunt"
                : SanitizeHeaderValue(creatorName);

            var validInputs = new List<BlueprintPiece>();
            if (relativeCapturedPieces != null)
            {
                for (int i = 0; i < relativeCapturedPieces.Count; i++)
                {
                    BlueprintPiece p = relativeCapturedPieces[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.Prefab))
                    {
                        continue;
                    }

                    if (!IsFinite(p.Position.X) || !IsFinite(p.Position.Y) || !IsFinite(p.Position.Z))
                    {
                        continue;
                    }

                    validInputs.Add(p);
                }
            }

            int minX = -minHalfExtent;
            int maxX = minHalfExtent;
            int minZ = -minHalfExtent;
            int maxZ = minHalfExtent;

            if (validInputs.Count > 0)
            {
                float rawMinX = float.MaxValue;
                float rawMaxX = float.MinValue;
                float rawMinZ = float.MaxValue;
                float rawMaxZ = float.MinValue;

                for (int i = 0; i < validInputs.Count; i++)
                {
                    BlueprintVector3 pos = validInputs[i].Position;
                    if (pos.X < rawMinX) rawMinX = pos.X;
                    if (pos.X > rawMaxX) rawMaxX = pos.X;
                    if (pos.Z < rawMinZ) rawMinZ = pos.Z;
                    if (pos.Z > rawMaxZ) rawMaxZ = pos.Z;
                }

                minX = ClampInt(FloorToEven(rawMinX - paddingMeters), -maxHalfExtent, -minHalfExtent);
                maxX = ClampInt(CeilToEven(rawMaxX + paddingMeters), minHalfExtent, maxHalfExtent);
                minZ = ClampInt(FloorToEven(rawMinZ - paddingMeters), -maxHalfExtent, -minHalfExtent);
                maxZ = ClampInt(CeilToEven(rawMaxZ + paddingMeters), minHalfExtent, maxHalfExtent);
            }

            float innerMinX = minX + interiorMargin;
            float innerMaxX = maxX - interiorMargin;
            float innerMinZ = minZ + interiorMargin;
            float innerMaxZ = maxZ - interiorMargin;

            var preservedPieces = new List<BlueprintPiece>(validInputs.Count);
            var capturedFloors = new List<BlueprintPiece>();
            var capturedObstacles = new List<BlueprintPiece>();

            for (int i = 0; i < validInputs.Count; i++)
            {
                BlueprintPiece src = validInputs[i];
                float px = ClampFloat(src.Position.X, innerMinX, innerMaxX);
                float py = src.Position.Y;
                float pz = ClampFloat(src.Position.Z, innerMinZ, innerMaxZ);

                float sx = SanitizeFinite(src.Scale.X, 1f);
                float sy = SanitizeFinite(src.Scale.Y, 1f);
                float sz = SanitizeFinite(src.Scale.Z, 1f);
                if (sx <= 0f || sy <= 0f || sz <= 0f)
                {
                    sx = 1f;
                    sy = 1f;
                    sz = 1f;
                }

                var clone = new BlueprintPiece
                {
                    Prefab = src.Prefab.Trim(),
                    Category = string.IsNullOrWhiteSpace(src.Category) ? "Captured" : src.Category.Trim(),
                    Position = new BlueprintVector3(px, py, pz),
                    Rotation = NormalizeOrIdentity(src.Rotation),
                    AdditionalInfo = src.AdditionalInfo ?? string.Empty,
                    Scale = new BlueprintVector3(sx, sy, sz),
                    Chance = src.Chance > 0f ? Clamp01(SanitizeFinite(src.Chance, 1f)) : 1f,
                    ChanceGroup = src.ChanceGroup ?? string.Empty,
                    ColumnCount = 15
                };

                preservedPieces.Add(clone);
                if (IsFloorLikePrefab(clone.Prefab))
                {
                    capturedFloors.Add(clone);
                }
                else
                {
                    capturedObstacles.Add(clone);
                }
            }

            var definition = new BlueprintDefinition
            {
                Name = cleanName,
                Creator = cleanCreator,
                Description = $"Captured base arena ({maxX - minX}x{maxZ - minZ}m, {preservedPieces.Count} captured pieces) with solid sky baseplate and 8m anti-escape perimeter.",
                Category = "PropHuntArena",
                CenterPiece = "stone_floor_2x2"
            };

            // 1. Full continuous stone_floor_2x2 courtyard baseplate at Y = -0.05f so non-grid-aligned
            //    buildings, rotated floors, and 1x1 tiles can never leave sky-void gaps at Y = 5600m.
            for (int gx = minX + 1; gx <= maxX - 1; gx += 2)
            {
                for (int gz = minZ + 1; gz <= maxZ - 1; gz += 2)
                {
                    definition.Pieces.Add(new BlueprintPiece
                    {
                        Prefab = "stone_floor_2x2",
                        Category = "Building",
                        Position = new BlueprintVector3(gx, baseplateY, gz),
                        Rotation = BlueprintQuaternion.Identity,
                        Scale = BlueprintVector3.One,
                        Chance = 1f,
                        ColumnCount = 15
                    });
                }
            }

            // 2. Gap-free 8m anti-escape perimeter walls (Y = 1, 3, 5, 7) + corner stone pillars.
            var rotNS = BlueprintQuaternion.Identity;
            var rotWE = new BlueprintQuaternion(0f, 0.7071068f, 0f, 0.7071068f);

            for (int rowY = 1; rowY <= 7; rowY += 2)
            {
                // South (z = minZ) and North (z = maxZ) walls along X
                EmitPerimeterEdge(definition.Pieces, minX, maxX, minZ, rowY, alongX: true, rotNS);
                EmitPerimeterEdge(definition.Pieces, minX, maxX, maxZ, rowY, alongX: true, rotNS);

                // West (x = minX) and East (x = maxX) walls along Z
                EmitPerimeterEdge(definition.Pieces, minZ, maxZ, minX, rowY, alongX: false, rotWE);
                EmitPerimeterEdge(definition.Pieces, minZ, maxZ, maxX, rowY, alongX: false, rotWE);
            }

            // Corner pillars sealing the four wall intersections across all 8m height.
            float[] cornerXs = { minX + 0.5f, maxX - 0.5f };
            float[] cornerZs = { minZ + 0.5f, maxZ - 0.5f };
            for (int ix = 0; ix < cornerXs.Length; ix++)
            {
                for (int iz = 0; iz < cornerZs.Length; iz++)
                {
                    for (int rowY = 1; rowY <= 7; rowY += 2)
                    {
                        definition.Pieces.Add(new BlueprintPiece
                        {
                            Prefab = "stone_pillar",
                            Category = "Building",
                            Position = new BlueprintVector3(cornerXs[ix], rowY, cornerZs[iz]),
                            Rotation = BlueprintQuaternion.Identity,
                            Scale = BlueprintVector3.One,
                            Chance = 1f,
                            ColumnCount = 15
                        });
                    }
                }
            }

            // 3. Preserve all valid captured pieces inside the enclosed interior.
            for (int i = 0; i < preservedPieces.Count; i++)
            {
                definition.Pieces.Add(preservedPieces[i]);
            }

            // 4. Choose HiderSpawn & SeekerSpawn >= 12m apart on clear floor tiles facing (0, 0, 0).
            AddCapturedArenaSpawns(
                definition,
                minX,
                maxX,
                minZ,
                maxZ,
                capturedFloors,
                capturedObstacles,
                floorCoverageRadiusSq,
                minSpawnSeparation);

            return definition;
        }

        private static bool HasGroundFloorCoverage(
            List<BlueprintPiece> capturedFloors,
            float gx,
            float gz,
            float radiusSq,
            out float floorY)
        {
            floorY = 0f;
            bool found = false;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < capturedFloors.Count; i++)
            {
                BlueprintVector3 pos = capturedFloors[i].Position;
                if (pos.Y < -0.6f || pos.Y > 0.6f)
                {
                    continue;
                }

                float dx = pos.X - gx;
                float dz = pos.Z - gz;
                float distSq = dx * dx + dz * dz;
                if (distSq <= radiusSq && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    floorY = pos.Y;
                    found = true;
                }
            }

            return found;
        }

        private static void EmitPerimeterEdge(
            List<BlueprintPiece> pieces,
            int start,
            int end,
            float fixedCoord,
            int rowY,
            bool alongX,
            BlueprintQuaternion rotation)
        {
            int cursor = start;
            while (cursor + 4 <= end)
            {
                float center = cursor + 2f;
                pieces.Add(new BlueprintPiece
                {
                    Prefab = "stone_wall_4x2",
                    Category = "Building",
                    Position = alongX
                        ? new BlueprintVector3(center, rowY, fixedCoord)
                        : new BlueprintVector3(fixedCoord, rowY, center),
                    Rotation = rotation,
                    Scale = BlueprintVector3.One,
                    Chance = 1f,
                    ColumnCount = 15
                });
                cursor += 4;
            }

            // If edge length is an odd multiple of 2m (remainder == 2m), seal cleanly with stacked stone_wall_2x1.
            if (cursor < end)
            {
                float center = cursor + 1f;
                float[] subRows = { rowY - 0.5f, rowY + 0.5f };
                for (int r = 0; r < subRows.Length; r++)
                {
                    pieces.Add(new BlueprintPiece
                    {
                        Prefab = "stone_wall_2x1",
                        Category = "Building",
                        Position = alongX
                            ? new BlueprintVector3(center, subRows[r], fixedCoord)
                            : new BlueprintVector3(fixedCoord, subRows[r], center),
                        Rotation = rotation,
                        Scale = BlueprintVector3.One,
                        Chance = 1f,
                        ColumnCount = 15
                    });
                }
            }
        }

        private struct SpawnTileCandidate
        {
            public float X;
            public float Y;
            public float Z;
            public float Clearance;
        }

        private static void AddCapturedArenaSpawns(
            BlueprintDefinition definition,
            int minX,
            int maxX,
            int minZ,
            int maxZ,
            List<BlueprintPiece> capturedFloors,
            List<BlueprintPiece> capturedObstacles,
            float floorCoverageRadiusSq,
            float minSeparation)
        {
            var allCandidates = new List<SpawnTileCandidate>();
            int spawnMinX = minX + 3;
            int spawnMaxX = maxX - 3;
            int spawnMinZ = minZ + 3;
            int spawnMaxZ = maxZ - 3;

            for (int gx = spawnMinX; gx <= spawnMaxX; gx += 2)
            {
                for (int gz = spawnMinZ; gz <= spawnMaxZ; gz += 2)
                {
                    float floorY = HasGroundFloorCoverage(capturedFloors, gx, gz, floorCoverageRadiusSq, out float capY)
                        ? capY
                        : 0f;

                    float minObsDistSq = 36f; // cap clearance at 6m
                    for (int i = 0; i < capturedObstacles.Count; i++)
                    {
                        BlueprintVector3 obs = capturedObstacles[i].Position;
                        if (obs.Y < floorY - 0.35f || obs.Y > floorY + 2.5f)
                        {
                            continue;
                        }

                        float dx = obs.X - gx;
                        float dz = obs.Z - gz;
                        float dSq = dx * dx + dz * dz;
                        if (dSq < minObsDistSq)
                        {
                            minObsDistSq = dSq;
                        }
                    }

                    allCandidates.Add(new SpawnTileCandidate
                    {
                        X = gx,
                        Y = Math.Max(0.25f, floorY + 0.25f),
                        Z = gz,
                        Clearance = (float)Math.Sqrt(minObsDistSq)
                    });
                }
            }

            List<SpawnTileCandidate> pool = SelectBoundedSpawnPool(allCandidates);

            float minSepSq = minSeparation * minSeparation;
            bool foundPair = false;
            float bestScore = float.NegativeInfinity;
            SpawnTileCandidate bestSeeker = default;
            SpawnTileCandidate bestHider = default;

            for (int i = 0; i < pool.Count; i++)
            {
                SpawnTileCandidate a = pool[i];
                for (int j = i + 1; j < pool.Count; j++)
                {
                    SpawnTileCandidate b = pool[j];
                    float dx = b.X - a.X;
                    float dz = b.Z - a.Z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq < minSepSq)
                    {
                        continue;
                    }

                    float dist = (float)Math.Sqrt(distSq);
                    float clearA = Math.Min(a.Clearance, 3.0f);
                    float clearB = Math.Min(b.Clearance, 3.0f);
                    float bothClearBonus = (a.Clearance >= 1.5f && b.Clearance >= 1.5f) ? 20f : 0f;
                    float score = bothClearBonus + (clearA + clearB) * 10f - Math.Abs(dist - 22f) * 0.15f;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        foundPair = true;
                        if (a.X <= b.X)
                        {
                            bestSeeker = a;
                            bestHider = b;
                        }
                        else
                        {
                            bestSeeker = b;
                            bestHider = a;
                        }
                    }
                }
            }

            if (!foundPair)
            {
                bestSeeker = new SpawnTileCandidate { X = Math.Max(spawnMinX, -7f), Y = 0.25f, Z = 0f, Clearance = 2f };
                bestHider = new SpawnTileCandidate { X = Math.Min(spawnMaxX, 7f), Y = 0.25f, Z = 0f, Clearance = 2f };
            }

            definition.SnapPoints.Add(new BlueprintSnapPoint
            {
                Name = "HiderSpawn",
                Position = new BlueprintVector3(bestHider.X, bestHider.Y, bestHider.Z),
                Rotation = CreateLookTowardOriginRotation(bestHider.X, bestHider.Z)
            });

            definition.SnapPoints.Add(new BlueprintSnapPoint
            {
                Name = "SeekerSpawn",
                Position = new BlueprintVector3(bestSeeker.X, bestSeeker.Y, bestSeeker.Z),
                Rotation = CreateLookTowardOriginRotation(bestSeeker.X, bestSeeker.Z)
            });
        }

        private static List<SpawnTileCandidate> SelectBoundedSpawnPool(List<SpawnTileCandidate> allCandidates)
        {
            const int maxPerQuadrant = 40;
            if (allCandidates.Count <= maxPerQuadrant * 4)
            {
                return allCandidates;
            }

            var quadrants = new List<SpawnTileCandidate>[4];
            for (int q = 0; q < 4; q++)
            {
                quadrants[q] = new List<SpawnTileCandidate>();
            }

            for (int i = 0; i < allCandidates.Count; i++)
            {
                SpawnTileCandidate c = allCandidates[i];
                int q = (c.X >= 0f ? 1 : 0) + (c.Z >= 0f ? 2 : 0);
                quadrants[q].Add(c);
            }

            var pool = new List<SpawnTileCandidate>(maxPerQuadrant * 4);
            for (int q = 0; q < 4; q++)
            {
                List<SpawnTileCandidate> list = quadrants[q];
                list.Sort((a, b) =>
                {
                    int cmp = b.Clearance.CompareTo(a.Clearance);
                    if (cmp != 0) return cmp;
                    float distA = a.X * a.X + a.Z * a.Z;
                    float distB = b.X * b.X + b.Z * b.Z;
                    return distB.CompareTo(distA);
                });

                int take = Math.Min(list.Count, maxPerQuadrant);
                for (int i = 0; i < take; i++)
                {
                    pool.Add(list[i]);
                }
            }

            return pool;
        }

        private static BlueprintQuaternion CreateLookTowardOriginRotation(float x, float z)
        {
            float distSq = x * x + z * z;
            if (distSq < 0.0001f)
            {
                return BlueprintQuaternion.Identity;
            }

            double yaw = Math.Atan2(-x, -z);
            double half = yaw * 0.5;
            return new BlueprintQuaternion(0f, (float)Math.Sin(half), 0f, (float)Math.Cos(half));
        }

        private static string SanitizeHeaderValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static string SanitizeCellValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static BlueprintQuaternion NormalizeOrIdentity(BlueprintQuaternion q)
        {
            float qx = SanitizeFinite(q.X, 0f);
            float qy = SanitizeFinite(q.Y, 0f);
            float qz = SanitizeFinite(q.Z, 0f);
            float qw = SanitizeFinite(q.W, 1f);
            if (qx == 0f && qy == 0f && qz == 0f && qw == 0f)
            {
                return BlueprintQuaternion.Identity;
            }

            return new BlueprintQuaternion(qx, qy, qz, qw);
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static float SanitizeFinite(float v, float fallback)
        {
            if (!IsFinite(v))
            {
                return fallback;
            }

            return v == 0f ? 0f : v;
        }

        private static string FormatFloat(float v)
        {
            if (v == 0f)
            {
                return "0";
            }

            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        private static int FloorToEven(float v)
        {
            return (int)Math.Floor(v / 2.0) * 2;
        }

        private static int CeilToEven(float v)
        {
            return (int)Math.Ceiling(v / 2.0) * 2;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float ClampFloat(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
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
