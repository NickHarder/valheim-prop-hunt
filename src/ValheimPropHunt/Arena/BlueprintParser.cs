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

    public enum GroundedBiomeKind
    {
        Other = 0,
        Meadows = 1,
        BlackForest = 2,
        Swamp = 3,
        Mountain = 4,
        Plains = 5,
        Mistlands = 6,
        AshLands = 7
    }

    public readonly struct ArenaBiomeProfile
    {
        public ArenaBiomeProfile(
            GroundedBiomeKind primaryBiome,
            GroundedBiomeKind fallbackBiome,
            bool preferCoastal = false,
            float minGroundY = GroundedArenaLocator.MinSafeGroundY,
            float maxGroundY = 500f,
            bool preferHighland = false,
            bool useBlackMarbleSkirt = false)
        {
            PrimaryBiome = primaryBiome;
            FallbackBiome = fallbackBiome;
            PreferCoastal = preferCoastal;
            MinGroundY = minGroundY;
            MaxGroundY = maxGroundY;
            PreferHighland = preferHighland;
            UseBlackMarbleSkirt = useBlackMarbleSkirt;
        }

        public GroundedBiomeKind PrimaryBiome { get; }
        public GroundedBiomeKind FallbackBiome { get; }
        public bool PreferCoastal { get; }
        public float MinGroundY { get; }
        public float MaxGroundY { get; }
        public bool PreferHighland { get; }
        public bool UseBlackMarbleSkirt { get; }
    }

    public readonly struct SiteCandidateEvaluation
    {
        public SiteCandidateEvaluation(bool accepted, float score, float minY, float maxY, float slopeRange)
        {
            Accepted = accepted;
            Score = score;
            MinY = minY;
            MaxY = maxY;
            SlopeRange = slopeRange;
        }

        public bool Accepted { get; }
        public float Score { get; }
        public float MinY { get; }
        public float MaxY { get; }
        public float SlopeRange { get; }
    }

    public readonly struct FootprintBounds
    {
        public FootprintBounds(float minX, float maxX, float minZ, float maxZ, bool valid)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
            Valid = valid;
        }

        public float MinX { get; }
        public float MaxX { get; }
        public float MinZ { get; }
        public float MaxZ { get; }
        public bool Valid { get; }

        public float HalfExtentMax => Math.Max(Math.Max(Math.Abs(MinX), Math.Abs(MaxX)), Math.Max(Math.Abs(MinZ), Math.Abs(MaxZ)));
    }

    public readonly struct SkirtPiecePlacement
    {
        public SkirtPiecePlacement(string prefab, float x, float y, float z, float rotYawDeg)
        {
            Prefab = prefab;
            X = x;
            Y = y;
            Z = z;
            RotYawDeg = rotYawDeg;
        }

        public string Prefab { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public float RotYawDeg { get; }
    }

    public readonly struct RealVillageCandidate
    {
        public RealVillageCandidate(
            string locationName,
            float x,
            float y,
            float z,
            GroundedBiomeKind biome,
            bool isPlaced,
            bool hasNearbyPrivateArea)
        {
            LocationName = locationName ?? string.Empty;
            X = x;
            Y = y;
            Z = z;
            Biome = biome;
            IsPlaced = isPlaced;
            HasNearbyPrivateArea = hasNearbyPrivateArea;
        }

        public string LocationName { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public GroundedBiomeKind Biome { get; }
        public bool IsPlaced { get; }
        public bool HasNearbyPrivateArea { get; }
    }

    public readonly struct RunicBoundaryStonePlacement
    {
        public RunicBoundaryStonePlacement(int index, float x, float y, float z, float yawDeg)
        {
            Index = index;
            X = x;
            Y = y;
            Z = z;
            YawDeg = yawDeg;
        }

        public int Index { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public float YawDeg { get; }
    }

    /// <summary>
    /// Pure-math site scouting, footprint calculation, foundation skirt generation,
    /// bottom-pivot wall compensation, open-world arena recognition, and tag-safe ZDO cleanup rules.
    /// Runtime Valheim WorldGenerator / ZoneSystem integration lives in GroundedArenaLocator.cs.
    /// </summary>
    public static partial class GroundedArenaLocator
    {
        public const int RunicBoundaryStoneCount = 16;
        public const string OpenWorldHereName = "OpenWorldHere";
        public const string OpenWorldRealVillageName = "OpenWorldRealVillage";
        public const string OpenWorldMeadowsName = "OpenWorldMeadows";
        public const string OpenWorldBlackForestName = "OpenWorldBlackForest";
        public const string OpenWorldPlainsName = "OpenWorldPlains";

        public static readonly string[] OpenWorldArenaNames =
        {
            OpenWorldHereName,
            OpenWorldRealVillageName,
            OpenWorldMeadowsName,
            OpenWorldBlackForestName,
            OpenWorldPlainsName
        };

        public static readonly string[] RealValheimVillageLocationNames =
        {
            "WoodVillage1",
            "WoodFarm1",
            "DraugrVillage",
            "GoblinCamp2",
            "StoneTowerRuins03",
            "StoneTowerRuins07",
            "StoneTowerRuins08",
            "DvergrTown",
            "Mistlands_Harbor1"
        };

        public static readonly string[] OpenWorldCampPropPrefabs =
        {
            "fire_pit",
            "piece_workbench",
            "piece_chest_barrel",
            "piece_chair",
            "piece_table_round",
            "wood_stack",
            "stone_pile",
            "piece_bench01"
        };

        /// <summary>
        /// Natural outdoor Valheim objects for non-village wilderness Open-World arenas
        /// (OpenWorldMeadows, OpenWorldBlackForest, OpenWorldPlains, OpenWorldHere) —
        /// strictly excludes indoor tavern barrels/furniture.
        /// </summary>
        public static readonly string[] WildernessOpenWorldPropPrefabs =
        {
            "Rock_4",
            "Rock_3",
            "stubbe",
            "shrub_2",
            "Beech_small1",
            "wood_stack",
            "fire_pit",
            "piece_beehive"
        };

        public static readonly string[] MeadowsHomesteadOpenWorldPropPrefabs =
        {
            "Cart",
            "piece_chest_wood",
            "piece_chest_barrel",
            "piece_table",
            "piece_chair",
            "fermenter",
            "wood_stack",
            "stone_pile",
            "piece_cookingstation",
            "piece_beehive",
            "Rock_3",
            "stubbe",
            "Beech_small1"
        };

        public static readonly string[] BlackForestOpenWorldPropPrefabs =
        {
            "FirTree_small",
            "PineTree_log",
            "BlueberryBush",
            "Pickable_Thistle",
            "smelter",
            "charcoal_kiln",
            "Cart",
            "Rock_3",
            "wood_stack"
        };

        public static readonly string[] PlainsOpenWorldPropPrefabs =
        {
            "goblin_totemholder",
            "CloudberryBush",
            "wood_stack",
            "stone_pile",
            "Rock_4",
            "fire_pit"
        };

        public static string[] GetOpenWorldCampPropPrefabsForArena(string arenaName, GroundedBiomeKind detectedBiome)
        {
            string normalized = NormalizeArenaToken(arenaName);
            if (normalized == "openworldblackforest" ||
                (normalized != "openworldmeadows" && normalized != "openworldplains" && detectedBiome == GroundedBiomeKind.BlackForest))
            {
                return BlackForestOpenWorldPropPrefabs;
            }

            if (normalized == "openworldplains" ||
                (normalized != "openworldmeadows" && normalized != "openworldblackforest" && detectedBiome == GroundedBiomeKind.Plains))
            {
                return PlainsOpenWorldPropPrefabs;
            }

            if (normalized == "openworldrealvillage")
            {
                return OpenWorldCampPropPrefabs;
            }

            return MeadowsHomesteadOpenWorldPropPrefabs;
        }

        private static readonly HashSet<string> WildernessAllowedPropNameSet =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Rock_4",
                "Rock_3",
                "stubbe",
                "shrub_2",
                "Beech_small1",
                "Beech_small2",
                "Beech_log",
                "Birch1",
                "Birch_log",
                "Bush01",
                "Bush02_en",
                "wood_stack",
                "fire_pit",
                "piece_beehive",
                "stone_pile",
                "bonfire",
                "RaspberryBush",
                "Beech_Sapling",
                "BlueberryBush",
                "CloudberryBush",
                "FirTree_small",
                "FirTree_oldLog",
                "PineTree_log",
                "Pickable_Branch",
                "Pickable_Stone",
                "Pickable_Flint",
                "Pickable_Mushroom",
                "Pickable_Mushroom_yellow",
                "Pickable_Dandelion",
                "Pickable_Thistle",
                "goblin_totemholder"
            };

        public const float NeScanMinCoord = 1500f;
        public const float NeScanMaxCoord = 6200f;
        public const float SiteSlopeSampleHalfSpan = 18f;
        public const float MinSafeGroundY = 32.5f;
        public const float WaterAvoidanceY = 30.5f;
        public const float BotWaterAvoidanceY = 30.4f;
        public const float PrivateAreaExclusionRadius = 150f;
        public const float GroundedOriginClearanceY = 0.48f;
        public const float FootprintGridStepMeters = 4f;
        public const float FoliageHideMarginMeters = 1.5f;
        public const float MaxSlopeRangeMeters = 14f;
        public const float PreferredFlatReliefMeters = 6f;

        public static bool IsOpenWorldArenaName(string arenaName)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                return false;
            }

            string normalized = NormalizeArenaToken(arenaName);
            return normalized == "openworldhere" ||
                   normalized == "openworldrealvillage" ||
                   normalized == "openworldmeadows" ||
                   normalized == "openworldblackforest" ||
                   normalized == "openworldplains";
        }

        public static bool IsWildernessOpenWorldArenaName(string arenaName)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                return false;
            }

            string normalized = NormalizeArenaToken(arenaName);
            return normalized == "openworldhere" ||
                   normalized == "openworldmeadows" ||
                   normalized == "openworldblackforest" ||
                   normalized == "openworldplains";
        }

        /// <summary>
        /// Curated authentic Viking feast-hall prop prefabs for indoor halls
        /// (VikingGreatHall, VikingMeadhall, DeepNorthMeadhall) — strictly verified Valheim 1.0 prefabs
        /// with zero outdoor boulders, bushes, stumps, or trees.
        /// </summary>
        public static readonly string[] IndoorHallPreferredPropPrefabs =
        {
            "piece_chest_barrel",
            "piece_chair",
            "piece_chair02",
            "piece_chair03",
            "piece_chest_wood",
            "piece_chest",
            "piece_chest_private",
            "wood_stack",
            "piece_table",
            "piece_table_round",
            "piece_table_oak",
            "piece_bench01",
            "piece_logbench01",
            "piece_spinningwheel",
            "piece_artisanstation",
            "fermenter",
            "piece_cartographytable",
            "piece_brazierfloor01",
            "piece_workbench_ext1",
            "piece_workbench_ext3"
        };

        private static readonly HashSet<string> OutdoorNaturePropNameSet =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Rock_4",
                "Rock_3",
                "Rock_7",
                "rock4_coast",
                "rock4_forest",
                "rock4_heath",
                "stubbe",
                "shrub_2",
                "shrub_2_heath",
                "Bush01",
                "Bush02_en",
                "Beech_small1",
                "Beech_small2",
                "Beech_Sapling",
                "Beech_log",
                "Beech1",
                "FirTree_small",
                "FirTree_small_dead",
                "FirTree_oldLog",
                "FirTree",
                "PineTree_01",
                "PineTree_log",
                "PineTree_log_half",
                "Birch1",
                "Birch2",
                "Birch1_aut",
                "Birch2_aut",
                "Birch_log",
                "Oak1",
                "RaspberryBush",
                "BlueberryBush",
                "CloudberryBush",
                "Pickable_Branch",
                "Pickable_Stone",
                "Pickable_Mushroom",
                "Pickable_Mushroom_yellow",
                "Pickable_Dandelion",
                "Pickable_Thistle",
                "Pickable_Flint"
            };

        public static bool IsIndoorHallArenaName(string arenaName)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                return false;
            }

            string normalized = NormalizeArenaToken(arenaName);
            return normalized == "vikinggreathall" ||
                   normalized == "vikingmeadhall" ||
                   normalized == "deepnorthmeadhall";
        }

        public static bool IsOutdoorNaturePropName(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return false;
            }

            string trimmed = prefabName.Trim();
            if (trimmed.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - "(Clone)".Length).Trim();
            }

            if (OutdoorNaturePropNameSet.Contains(trimmed))
            {
                return true;
            }

            return trimmed.StartsWith("Rock_", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("FirTree", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("PineTree", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("Birch", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("Beech_", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("shrub_", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("Pickable_", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.EndsWith("Bush", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAllowedPropInArena(string arenaName, string prefabName)
        {
            if (IsWildernessOpenWorldArenaName(arenaName))
            {
                return IsWildernessNaturalPropName(prefabName);
            }

            if (IsIndoorHallArenaName(arenaName))
            {
                return !IsOutdoorNaturePropName(prefabName);
            }

            return true;
        }

        public static bool IsWildernessNaturalPropName(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return false;
            }

            string trimmed = prefabName.Trim();
            if (trimmed.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - "(Clone)".Length).Trim();
            }

            return WildernessAllowedPropNameSet.Contains(trimmed);
        }

        public static bool IsRealValheimVillageLocationName(string locationName)
        {
            if (string.IsNullOrWhiteSpace(locationName))
            {
                return false;
            }

            string trimmed = locationName.Trim();
            for (int i = 0; i < RealValheimVillageLocationNames.Length; i++)
            {
                if (string.Equals(trimmed, RealValheimVillageLocationNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return trimmed.StartsWith("DraugrVillage", StringComparison.OrdinalIgnoreCase);
        }

        public static bool ScoreRealVillageCandidate(
            RealVillageCandidate candidate,
            float nearX,
            float nearZ,
            out float score)
        {
            score = float.NegativeInfinity;
            if (candidate.HasNearbyPrivateArea ||
                !IsRealValheimVillageLocationName(candidate.LocationName) ||
                float.IsNaN(candidate.X) || float.IsInfinity(candidate.X) ||
                float.IsNaN(candidate.Y) || float.IsInfinity(candidate.Y) ||
                float.IsNaN(candidate.Z) || float.IsInfinity(candidate.Z) ||
                candidate.Y < WaterAvoidanceY)
            {
                return false;
            }

            float typeScore = GetRealVillageLocationWeight(candidate.LocationName);
            float biomeScore;
            switch (candidate.Biome)
            {
                case GroundedBiomeKind.Meadows:
                    biomeScore = 60f;
                    break;
                case GroundedBiomeKind.BlackForest:
                    biomeScore = 45f;
                    break;
                case GroundedBiomeKind.Plains:
                    biomeScore = 35f;
                    break;
                case GroundedBiomeKind.Mistlands:
                    biomeScore = 10f;
                    break;
                default:
                    biomeScore = 0f;
                    break;
            }

            float placedBonus = candidate.IsPlaced ? 15f : 0f;
            float dx = candidate.X - nearX;
            float dz = candidate.Z - nearZ;
            float distXz = (float)Math.Sqrt(dx * dx + dz * dz);
            float distancePenalty = Math.Min(40f, distXz / 200f);

            score = typeScore + biomeScore + placedBonus - distancePenalty;
            return true;
        }

        public static bool TrySelectBestRealVillage(
            IReadOnlyList<RealVillageCandidate> candidates,
            float nearX,
            float nearZ,
            out RealVillageCandidate bestCandidate,
            out float bestScore)
        {
            bestCandidate = default;
            bestScore = float.NegativeInfinity;
            if (candidates == null || candidates.Count == 0)
            {
                return false;
            }

            bool found = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                RealVillageCandidate candidate = candidates[i];
                if (ScoreRealVillageCandidate(candidate, nearX, nearZ, out float score) &&
                    (!found || score > bestScore))
                {
                    found = true;
                    bestScore = score;
                    bestCandidate = candidate;
                }
            }

            return found;
        }

        private static float GetRealVillageLocationWeight(string locationName)
        {
            string trimmed = (locationName ?? string.Empty).Trim();
            if (string.Equals(trimmed, "WoodVillage1", StringComparison.OrdinalIgnoreCase))
            {
                return 120f;
            }

            if (string.Equals(trimmed, "DraugrVillage", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("DraugrVillage", StringComparison.OrdinalIgnoreCase))
            {
                return 110f;
            }

            if (string.Equals(trimmed, "WoodFarm1", StringComparison.OrdinalIgnoreCase))
            {
                return 105f;
            }

            if (string.Equals(trimmed, "GoblinCamp2", StringComparison.OrdinalIgnoreCase))
            {
                return 95f;
            }

            if (string.Equals(trimmed, "DvergrTown", StringComparison.OrdinalIgnoreCase))
            {
                return 85f;
            }

            if (string.Equals(trimmed, "Mistlands_Harbor1", StringComparison.OrdinalIgnoreCase))
            {
                return 75f;
            }

            if (string.Equals(trimmed, "StoneTowerRuins03", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "StoneTowerRuins07", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "StoneTowerRuins08", StringComparison.OrdinalIgnoreCase))
            {
                return 65f;
            }

            return 50f;
        }

        public static bool IsZoneGridBlockedByLocation(
            int centerZoneX,
            int centerZoneZ,
            Func<int, int, bool> zoneHasLocation)
        {
            if (zoneHasLocation == null)
            {
                return false;
            }

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (zoneHasLocation(centerZoneX + dx, centerZoneZ + dz))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static ArenaBiomeProfile GetBiomeProfileForArena(string arenaName)
        {
            string normalized = NormalizeArenaToken(arenaName);
            switch (normalized)
            {
                case "taverncourtyard":
                case "vikingmeadhall":
                case "vikinggreathall":
                case "openworldmeadows":
                case "openworldhere":
                case "openworldrealvillage":
                    return new ArenaBiomeProfile(GroundedBiomeKind.Meadows, GroundedBiomeKind.Meadows);

                case "blackforestoutpost":
                case "openworldblackforest":
                    return new ArenaBiomeProfile(GroundedBiomeKind.BlackForest, GroundedBiomeKind.Meadows);

                case "dvergrdockyard":
                    return new ArenaBiomeProfile(
                        GroundedBiomeKind.BlackForest,
                        GroundedBiomeKind.Meadows,
                        preferCoastal: true,
                        minGroundY: 31.0f,
                        maxGroundY: 36.0f);

                case "sunkencryptcourtyard":
                    return new ArenaBiomeProfile(GroundedBiomeKind.Swamp, GroundedBiomeKind.BlackForest);

                case "mountainkeep":
                case "deepnorthmeadhall":
                    return new ArenaBiomeProfile(
                        GroundedBiomeKind.Mountain,
                        GroundedBiomeKind.Meadows,
                        preferHighland: true);

                case "mistlandslibrary":
                    return new ArenaBiomeProfile(
                        GroundedBiomeKind.Mistlands,
                        GroundedBiomeKind.BlackForest,
                        useBlackMarbleSkirt: true);

                case "ashlandscitadel":
                    return new ArenaBiomeProfile(
                        GroundedBiomeKind.Plains,
                        GroundedBiomeKind.AshLands,
                        useBlackMarbleSkirt: true);

                case "openworldplains":
                    return new ArenaBiomeProfile(GroundedBiomeKind.Plains, GroundedBiomeKind.Meadows);

                default:
                    return new ArenaBiomeProfile(GroundedBiomeKind.Meadows, GroundedBiomeKind.BlackForest);
            }
        }

        public static SiteCandidateEvaluation EvaluateSiteCandidate(
            float centerY,
            IReadOnlyList<float> sampleHeights,
            bool matchesPrimaryBiome,
            bool matchesFallbackBiome,
            bool hasNearbyPrivateArea,
            ArenaBiomeProfile profile)
        {
            if (hasNearbyPrivateArea ||
                (!matchesPrimaryBiome && !matchesFallbackBiome) ||
                float.IsNaN(centerY) ||
                float.IsInfinity(centerY) ||
                centerY < profile.MinGroundY ||
                centerY > profile.MaxGroundY)
            {
                return new SiteCandidateEvaluation(false, float.NegativeInfinity, centerY, centerY, float.PositiveInfinity);
            }

            float minY = centerY;
            float maxY = centerY;
            float sum = centerY;
            int count = 1;

            if (sampleHeights != null)
            {
                for (int i = 0; i < sampleHeights.Count; i++)
                {
                    float h = sampleHeights[i];
                    if (float.IsNaN(h) || float.IsInfinity(h))
                    {
                        return new SiteCandidateEvaluation(false, float.NegativeInfinity, minY, maxY, float.PositiveInfinity);
                    }

                    if (h < WaterAvoidanceY)
                    {
                        return new SiteCandidateEvaluation(false, float.NegativeInfinity, h, maxY, float.PositiveInfinity);
                    }

                    if (h < minY) minY = h;
                    if (h > maxY) maxY = h;
                    sum += h;
                    count++;
                }
            }

            float slopeRange = maxY - minY;
            if (slopeRange > MaxSlopeRangeMeters)
            {
                return new SiteCandidateEvaluation(false, float.NegativeInfinity, minY, maxY, slopeRange);
            }

            float mean = sum / count;
            float variance = (centerY - mean) * (centerY - mean);
            if (sampleHeights != null)
            {
                for (int i = 0; i < sampleHeights.Count; i++)
                {
                    float diff = sampleHeights[i] - mean;
                    variance += diff * diff;
                }
            }

            float stdDev = (float)Math.Sqrt(variance / count);
            float score = 100f;
            score += matchesPrimaryBiome ? 45f : 15f;

            if (slopeRange <= PreferredFlatReliefMeters)
            {
                score += 65f + (PreferredFlatReliefMeters - slopeRange) * 6f;
            }
            else
            {
                score -= (slopeRange - PreferredFlatReliefMeters) * 24f;
            }

            if (profile.PreferCoastal)
            {
                float coastalTarget = 33.5f;
                score += Math.Max(0f, 25f - Math.Abs(centerY - coastalTarget) * 6f);
            }
            else if (profile.PreferHighland)
            {
                score += Math.Min(25f, Math.Max(0f, (centerY - 38f) * 0.35f));
            }

            score -= slopeRange * 12f;
            score -= stdDev * 10f;

            return new SiteCandidateEvaluation(true, score, minY, maxY, slopeRange);
        }

        public static bool TrySelectBestSite(
            float minCoord,
            float maxCoord,
            float step,
            ArenaBiomeProfile profile,
            Func<float, float, GroundedBiomeKind> biomeSampler,
            Func<float, float, float> heightSampler,
            Func<float, float, bool> privateAreaBlocked,
            out float bestX,
            out float bestY,
            out float bestZ,
            out float bestScore)
        {
            return TrySelectBestSite(
                minCoord,
                maxCoord,
                step,
                profile,
                biomeSampler,
                heightSampler,
                privateAreaBlocked,
                locationBlocked: null,
                out bestX,
                out bestY,
                out bestZ,
                out bestScore);
        }

        public static bool TrySelectBestSite(
            float minCoord,
            float maxCoord,
            float step,
            ArenaBiomeProfile profile,
            Func<float, float, GroundedBiomeKind> biomeSampler,
            Func<float, float, float> heightSampler,
            Func<float, float, bool> privateAreaBlocked,
            Func<float, float, bool> locationBlocked,
            out float bestX,
            out float bestY,
            out float bestZ,
            out float bestScore)
        {
            bestX = 0f;
            bestY = 0f;
            bestZ = 0f;
            bestScore = float.NegativeInfinity;

            if (biomeSampler == null || heightSampler == null || step <= 0f || maxCoord < minCoord)
            {
                return false;
            }

            float[] samples = new float[8];
            const float half = SiteSlopeSampleHalfSpan;
            const float diag = SiteSlopeSampleHalfSpan * 0.7071068f;
            bool found = false;

            for (float x = minCoord; x <= maxCoord + 0.01f; x += step)
            {
                for (float z = minCoord; z <= maxCoord + 0.01f; z += step)
                {
                    GroundedBiomeKind biome = biomeSampler(x, z);
                    bool primary = biome == profile.PrimaryBiome;
                    bool fallback = biome == profile.FallbackBiome;
                    if (!primary && !fallback)
                    {
                        continue;
                    }

                    if ((privateAreaBlocked != null && privateAreaBlocked(x, z)) ||
                        (locationBlocked != null && locationBlocked(x, z)))
                    {
                        continue;
                    }

                    float centerY = heightSampler(x, z);
                    if (centerY < profile.MinGroundY || centerY > profile.MaxGroundY)
                    {
                        continue;
                    }

                    samples[0] = heightSampler(x + half, z);
                    samples[1] = heightSampler(x - half, z);
                    samples[2] = heightSampler(x, z + half);
                    samples[3] = heightSampler(x, z - half);
                    samples[4] = heightSampler(x + diag, z + diag);
                    samples[5] = heightSampler(x - diag, z + diag);
                    samples[6] = heightSampler(x + diag, z - diag);
                    samples[7] = heightSampler(x - diag, z - diag);

                    SiteCandidateEvaluation eval = EvaluateSiteCandidate(
                        centerY,
                        samples,
                        primary,
                        fallback,
                        hasNearbyPrivateArea: false,
                        profile);

                    if (eval.Accepted && eval.Score > bestScore)
                    {
                        bestScore = eval.Score;
                        bestX = x;
                        bestY = centerY;
                        bestZ = z;
                        found = true;
                    }
                }
            }

            return found;
        }

        public static FootprintBounds ComputeBlueprintFootprint(BlueprintDefinition definition)
        {
            if (definition == null || definition.Pieces == null || definition.Pieces.Count == 0)
            {
                return new FootprintBounds(-16f, 16f, -16f, 16f, false);
            }

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;
            bool foundFloor = false;

            for (int i = 0; i < definition.Pieces.Count; i++)
            {
                BlueprintPiece p = definition.Pieces[i];
                if (p == null || !BlueprintParser.IsFloorLikePrefab(p.Prefab) || p.Position.Y > 0.75f)
                {
                    continue;
                }

                if (p.Position.X < minX) minX = p.Position.X;
                if (p.Position.X > maxX) maxX = p.Position.X;
                if (p.Position.Z < minZ) minZ = p.Position.Z;
                if (p.Position.Z > maxZ) maxZ = p.Position.Z;
                foundFloor = true;
            }

            if (foundFloor)
            {
                return new FootprintBounds(minX - 1.0f, maxX + 1.0f, minZ - 1.0f, maxZ + 1.0f, true);
            }

            for (int i = 0; i < definition.Pieces.Count; i++)
            {
                BlueprintPiece p = definition.Pieces[i];
                if (p == null)
                {
                    continue;
                }

                if (p.Position.X < minX) minX = p.Position.X;
                if (p.Position.X > maxX) maxX = p.Position.X;
                if (p.Position.Z < minZ) minZ = p.Position.Z;
                if (p.Position.Z > maxZ) maxZ = p.Position.Z;
            }

            if (minX > maxX || minZ > maxZ)
            {
                return new FootprintBounds(-16f, 16f, -16f, 16f, false);
            }

            return new FootprintBounds(minX, maxX, minZ, maxZ, true);
        }

        public static float ComputeGroundedOriginY(float maxFootprintGroundY)
        {
            return maxFootprintGroundY + GroundedOriginClearanceY;
        }

        public static List<SkirtPiecePlacement> ComputeFoundationSkirtPieces(
            FootprintBounds footprint,
            float originY,
            float minFootprintGroundY,
            bool useBlackMarble)
        {
            var results = new List<SkirtPiecePlacement>(96);
            if (!footprint.Valid || footprint.MaxX <= footprint.MinX || footprint.MaxZ <= footprint.MinZ)
            {
                return results;
            }

            float topRowY = originY - 1.0f;
            float bottomLimitY = minFootprintGroundY - 2.0f;
            const int maxSkirtRows = 8;

            string wallPrefab = useBlackMarble ? "blackmarble_2x2x2" : "stone_wall_4x2";
            string cornerPrefab = useBlackMarble ? "blackmarble_2x2x2" : "stone_pillar";
            float spanStep = useBlackMarble ? 2.0f : 4.0f;

            int rowIndex = 0;
            for (float rowY = topRowY; rowY >= bottomLimitY && rowIndex < maxSkirtRows; rowY -= 2.0f, rowIndex++)
            {
                // South (minZ) and North (maxZ) edges along X
                EmitSkirtEdge(results, wallPrefab, footprint.MinX, footprint.MaxX, footprint.MinZ, rowY, spanStep, alongX: true);
                EmitSkirtEdge(results, wallPrefab, footprint.MinX, footprint.MaxX, footprint.MaxZ, rowY, spanStep, alongX: true);

                // West (minX) and East (maxX) edges along Z
                EmitSkirtEdge(results, wallPrefab, footprint.MinZ, footprint.MaxZ, footprint.MinX, rowY, spanStep, alongX: false);
                EmitSkirtEdge(results, wallPrefab, footprint.MinZ, footprint.MaxZ, footprint.MaxX, rowY, spanStep, alongX: false);

                // Four corners
                results.Add(new SkirtPiecePlacement(cornerPrefab, footprint.MinX, rowY, footprint.MinZ, 0f));
                results.Add(new SkirtPiecePlacement(cornerPrefab, footprint.MaxX, rowY, footprint.MinZ, 0f));
                results.Add(new SkirtPiecePlacement(cornerPrefab, footprint.MinX, rowY, footprint.MaxZ, 0f));
                results.Add(new SkirtPiecePlacement(cornerPrefab, footprint.MaxX, rowY, footprint.MaxZ, 0f));
            }

            return results;
        }

        public static List<SkirtPiecePlacement> ComputeExteriorEntranceSteps(
            FootprintBounds footprint,
            float originX,
            float originY,
            float originZ,
            Func<float, float, float> groundHeightSampler)
        {
            var results = new List<SkirtPiecePlacement>(16);
            if (!footprint.Valid || groundHeightSampler == null || footprint.MaxX <= footprint.MinX || footprint.MaxZ <= footprint.MinZ)
            {
                return results;
            }

            float centerLocalX = (footprint.MinX + footprint.MaxX) * 0.5f;
            EmitExteriorStairRun(
                results,
                centerLocalX,
                startLocalZ: footprint.MinZ - 1.0f,
                stepDeltaZ: -2.0f,
                yawDeg: 0f,
                originX,
                originY,
                originZ,
                groundHeightSampler);

            EmitExteriorStairRun(
                results,
                centerLocalX,
                startLocalZ: footprint.MaxZ + 1.0f,
                stepDeltaZ: 2.0f,
                yawDeg: 180f,
                originX,
                originY,
                originZ,
                groundHeightSampler);

            return results;
        }

        private static void EmitExteriorStairRun(
            List<SkirtPiecePlacement> target,
            float localX,
            float startLocalZ,
            float stepDeltaZ,
            float yawDeg,
            float originX,
            float originY,
            float originZ,
            Func<float, float, float> groundHeightSampler)
        {
            const int maxSteps = 6;
            for (int step = 0; step < maxSteps; step++)
            {
                float localZ = startLocalZ + step * stepDeltaZ;
                float stepY = originY - 1.0f - step * 1.0f;
                float groundY = groundHeightSampler(originX + localX, originZ + localZ);
                if (float.IsNaN(groundY) || float.IsInfinity(groundY) || groundY < WaterAvoidanceY)
                {
                    break;
                }

                target.Add(new SkirtPiecePlacement("stone_stair", localX, stepY, localZ, yawDeg));
                if (stepY <= groundY + 0.15f)
                {
                    break;
                }
            }
        }

        private static void EmitSkirtEdge(
            List<SkirtPiecePlacement> target,
            string prefab,
            float start,
            float end,
            float fixedCoord,
            float rowY,
            float step,
            bool alongX)
        {
            float halfStep = step * 0.5f;
            float yaw = alongX ? 0f : 90f;
            for (float cursor = start; cursor < end - 0.05f; cursor += step)
            {
                float center = Math.Min(cursor + halfStep, end - halfStep);
                if (center < start + halfStep)
                {
                    center = (start + end) * 0.5f;
                }

                target.Add(alongX
                    ? new SkirtPiecePlacement(prefab, center, rowY, fixedCoord, yaw)
                    : new SkirtPiecePlacement(prefab, fixedCoord, rowY, center, yaw));
            }
        }

        /// <summary>
        /// Runtime bottom-pivot wall seal: Valheim's bottom-pivoted timber walls
        /// ("woodwall", "wood_wall_half", "ashwood_wall_2x2") placed at odd center-Y rows
        /// (1, 3, 5, 7) in blueprints need a -1.0m Y shift at spawn time so 1.0m slits seal cleanly
        /// without mutating the .blueprint files.
        /// </summary>
        public static float ComputeBottomPivotWallYOffset(string prefabName, float pieceLocalY)
        {
            if (string.IsNullOrWhiteSpace(prefabName) || float.IsNaN(pieceLocalY) || float.IsInfinity(pieceLocalY))
            {
                return 0f;
            }

            bool isBottomPivotTimberWall =
                string.Equals(prefabName, "woodwall", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(prefabName, "wood_wall_half", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(prefabName, "ashwood_wall_2x2", StringComparison.OrdinalIgnoreCase);

            if (!isBottomPivotTimberWall)
            {
                return 0f;
            }

            int rounded = (int)Math.Round(pieceLocalY, MidpointRounding.AwayFromZero);
            if ((rounded == 1 || rounded == 3 || rounded == 5 || rounded == 7) &&
                Math.Abs(pieceLocalY - rounded) <= 0.15f)
            {
                return -1.0f;
            }

            return 0f;
        }

        /// <summary>
        /// Tag-safe ZDO cleanup predicate:
        /// - Destroys HashArenaTag != 0 (matching targetArenaInstanceId or any when 0) or HashDecoyTag != 0 at ANY altitude.
        /// - Requires posY >= skyMinAltY before destroying untagged non-persistent or transient sky debris ZDOs,
        ///   so grounded and open-world matches NEVER delete untagged world ZDOs.
        /// </summary>
        public static bool ShouldDestroyZdoInArenaCleanup(
            bool isProtectedPlayer,
            bool hasRoleTag,
            bool isPlayerPrefab,
            int zdoArenaTag,
            int zdoDecoyTag,
            int targetArenaInstanceId,
            bool isPersistent,
            float posY,
            float skyMinAltY,
            bool withinCleanupRadius,
            bool isTransientSkyDebris)
        {
            if (isProtectedPlayer || hasRoleTag || isPlayerPrefab)
            {
                return false;
            }

            bool matchesArenaTag = zdoArenaTag != 0 &&
                                   (targetArenaInstanceId == 0 || zdoArenaTag == targetArenaInstanceId);
            bool matchesDecoyTag = zdoDecoyTag != 0;

            if (matchesArenaTag || matchesDecoyTag)
            {
                return true;
            }

            if (posY < skyMinAltY)
            {
                return false;
            }

            if (!isPersistent)
            {
                return withinCleanupRadius;
            }

            return withinCleanupRadius && isTransientSkyDebris;
        }

        public static bool ShouldDestroyOrphanedArenaZdo(
            bool isProtectedPlayer,
            bool hasRoleTag,
            bool isPlayerPrefab,
            bool isPersistent,
            int zdoArenaTag,
            int zdoDecoyTag)
        {
            if (isProtectedPlayer || hasRoleTag || isPlayerPrefab || isPersistent)
            {
                return false;
            }

            return zdoArenaTag != 0 || zdoDecoyTag != 0;
        }

        private static readonly string[] StructuralArenaPieceTokens =
        {
            "floor",
            "wall",
            "roof",
            "beam",
            "pole",
            "stair",
            "door",
            "gate",
            "arch",
            "pillar",
            "window",
            "hearth",
            "chimney",
            "foundation",
            "fence",
            "stakewall",
            "bridge",
            "dock",
            "pier"
        };

        public static bool IsStructuralArenaPiecePrefab(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return true;
            }

            for (int i = 0; i < StructuralArenaPieceTokens.Length; i++)
            {
                if (prefabName.IndexOf(StructuralArenaPieceTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool ShouldSnapOutdoorPropToTerrain(
            string prefabName,
            float localY,
            float localX,
            float localZ,
            int floorTileCount,
            Func<int, float> getFloorX,
            Func<int, float> getFloorZ,
            float floorSnapRadius = 2.35f)
        {
            if (float.IsNaN(localY) || float.IsInfinity(localY) || localY > 0.60f ||
                float.IsNaN(localX) || float.IsInfinity(localX) ||
                float.IsNaN(localZ) || float.IsInfinity(localZ) ||
                IsStructuralArenaPiecePrefab(prefabName))
            {
                return false;
            }

            if (floorTileCount > 0 && getFloorX != null && getFloorZ != null)
            {
                float clampedRadius = Math.Max(0f, floorSnapRadius);
                float radiusSq = clampedRadius * clampedRadius;
                for (int i = 0; i < floorTileCount; i++)
                {
                    float dx = localX - getFloorX(i);
                    float dz = localZ - getFloorZ(i);
                    if ((dx * dx + dz * dz) <= radiusSq)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

#if UNIT_TESTS
        public static bool ShouldSnapOutdoorPropToTerrain(
            string prefabName,
            float localY,
            float localX,
            float localZ,
            IReadOnlyList<(float X, float Z)> floorTileXZ,
            float floorSnapRadius = 2.35f)
        {
            return ShouldSnapOutdoorPropToTerrain(
                prefabName,
                localY,
                localX,
                localZ,
                floorTileXZ != null ? floorTileXZ.Count : 0,
                floorTileXZ != null ? (Func<int, float>)(i => floorTileXZ[i].X) : null,
                floorTileXZ != null ? (Func<int, float>)(i => floorTileXZ[i].Z) : null,
                floorSnapRadius);
        }
#endif

        public static bool IsShrubOrBushDestructibleName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return false;
            }

            string lower = rawName.Trim().ToLowerInvariant();
            if (lower.StartsWith("piece_", StringComparison.Ordinal) ||
                lower.Contains("guard_stone") ||
                lower.Contains("portal") ||
                lower.Contains("ward"))
            {
                return false;
            }

            return lower.Contains("bush") ||
                   lower.Contains("shrub") ||
                   lower.Contains("stub") ||
                   lower.Contains("sapling") ||
                   lower.Contains("small") ||
                   lower.Contains("birch") ||
                   lower.Contains("beech") ||
                   lower.Contains("firtree") ||
                   lower.Contains("pinetree") ||
                   lower.Contains("oak") ||
                   lower.Contains("pickable") ||
                   lower.Contains("fern") ||
                   lower.Contains("briar") ||
                   lower.Contains("vine") ||
                   lower.Contains("bracken") ||
                   lower.Contains("reed") ||
                   lower.Contains("root") ||
                   lower.Contains("tree") ||
                   lower.Contains("log") ||
                   lower.Contains("rock") ||
                   lower.Contains("boulder") ||
                   lower.Contains("stone_") ||
                   lower.Contains("heath");
        }

        /// <summary>
        /// Computes evenly spaced perimeter positions for the zero-ZDO Runic Boundary Wisp Stones
        /// around an Open-World venue, snapping each stone's Y to <paramref name="groundHeightSampler"/>
        /// (falling back to <paramref name="originY"/>) and facing inward toward the arena center.
        /// </summary>
        public static List<RunicBoundaryStonePlacement> ComputeRunicBoundaryStoneRing(
            float originX,
            float originY,
            float originZ,
            float radius,
            int count = RunicBoundaryStoneCount,
            Func<float, float, float?> groundHeightSampler = null)
        {
            var result = new List<RunicBoundaryStonePlacement>(Math.Max(0, count));
            if (count <= 0 ||
                radius <= 0.5f ||
                float.IsNaN(originX) || float.IsInfinity(originX) ||
                float.IsNaN(originY) || float.IsInfinity(originY) ||
                float.IsNaN(originZ) || float.IsInfinity(originZ) ||
                float.IsNaN(radius) || float.IsInfinity(radius))
            {
                return result;
            }

            double stepRadians = (Math.PI * 2.0) / count;
            for (int i = 0; i < count; i++)
            {
                double angle = i * stepRadians;
                float x = originX + (float)(Math.Cos(angle) * radius);
                float z = originZ + (float)(Math.Sin(angle) * radius);
                float y = originY;

                if (groundHeightSampler != null)
                {
                    float? sampled = groundHeightSampler(x, z);
                    if (sampled.HasValue &&
                        !float.IsNaN(sampled.Value) &&
                        !float.IsInfinity(sampled.Value) &&
                        sampled.Value > -500f)
                    {
                        y = sampled.Value;
                    }
                }

                float dx = originX - x;
                float dz = originZ - z;
                float yawDeg = (float)((Math.Atan2(dx, dz) * 180.0) / Math.PI);
                if (yawDeg < 0f)
                {
                    yawDeg += 360f;
                }

                result.Add(new RunicBoundaryStonePlacement(i, x, y, z, yawDeg));
            }

            return result;
        }

        /// <summary>
        /// Pure-C# formatter for the live 2.0s-cached venue readiness strip in the [F4] lobby panel.
        /// Example: "Here: Meadows (Y=34m, Ward-Clear) | Nearest Village: WoodVillage1 (410m) | Placement: Grounded"
        /// </summary>
        public static string FormatLiveVenueReadinessLine(
            string biomeName,
            float elevationY,
            bool wardClear,
            string nearestVillageName,
            float nearestVillageDistMeters,
            string placementMode)
        {
            string safeBiome = string.IsNullOrWhiteSpace(biomeName) ? "Unknown" : biomeName.Trim();
            string elevText = (!float.IsNaN(elevationY) && !float.IsInfinity(elevationY))
                ? string.Format(CultureInfo.InvariantCulture, "Y={0}m", (int)Math.Round(elevationY, MidpointRounding.AwayFromZero))
                : "Y=?m";
            string wardText = wardClear ? "Ward-Clear" : "Ward-Blocked";

            string villageText;
            if (!string.IsNullOrWhiteSpace(nearestVillageName))
            {
                string trimmedVillage = nearestVillageName.Trim();
                if (!float.IsNaN(nearestVillageDistMeters) &&
                    !float.IsInfinity(nearestVillageDistMeters) &&
                    nearestVillageDistMeters >= 0f)
                {
                    int roundedDist = (int)Math.Round(nearestVillageDistMeters, MidpointRounding.AwayFromZero);
                    villageText = string.Format(CultureInfo.InvariantCulture, "{0} ({1}m)", trimmedVillage, roundedDist);
                }
                else
                {
                    villageText = trimmedVillage;
                }
            }
            else
            {
                villageText = "None";
            }

            string safePlacement = string.IsNullOrWhiteSpace(placementMode) ? "Grounded" : placementMode.Trim();
            return string.Format(
                CultureInfo.InvariantCulture,
                "Here: {0} ({1}, {2}) | Nearest Village: {3} | Placement: {4}",
                safeBiome,
                elevText,
                wardText,
                villageText,
                safePlacement);
        }

        private static string NormalizeArenaToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            char[] buf = new char[raw.Length];
            int count = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c))
                {
                    buf[count++] = char.ToLowerInvariant(c);
                }
            }

            return new string(buf, 0, count);
        }
    }
}
