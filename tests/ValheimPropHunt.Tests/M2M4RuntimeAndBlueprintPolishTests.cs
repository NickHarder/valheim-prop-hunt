#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public sealed class M2M4RuntimeAndBlueprintPolishTests
    {
        private static readonly string[] AllTenArenaFiles =
        {
            "TavernCourtyard.blueprint",
            "BlackForestOutpost.blueprint",
            "VikingMeadhall.blueprint",
            "VikingGreatHall.blueprint",
            "MountainKeep.blueprint",
            "DvergrDockyard.blueprint",
            "AshlandsCitadel.blueprint",
            "MistlandsLibrary.blueprint",
            "SunkenCryptCourtyard.blueprint",
            "DeepNorthMeadhall.blueprint"
        };

        [Theory]
        [InlineData("TavernCourtyard.blueprint")]
        [InlineData("BlackForestOutpost.blueprint")]
        [InlineData("VikingMeadhall.blueprint")]
        [InlineData("VikingGreatHall.blueprint")]
        [InlineData("MountainKeep.blueprint")]
        [InlineData("DvergrDockyard.blueprint")]
        [InlineData("AshlandsCitadel.blueprint")]
        [InlineData("MistlandsLibrary.blueprint")]
        [InlineData("SunkenCryptCourtyard.blueprint")]
        [InlineData("DeepNorthMeadhall.blueprint")]
        public void AllTenArenas_NoFloatingColumnsBlocksOrUnsupportedArches(string fileName)
        {
            BlueprintDefinition def = BlueprintParser.ParseFile(GetArenaBlueprintPath(fileName));

            // 1. Zero floating blackmarble_2x2x1 (height=1m center-pivot -> grounded Y <= 0.55f)
            var floatingMarbleSlabs = def.Pieces
                .Where(p => string.Equals(p.Prefab, "blackmarble_2x2x1", StringComparison.OrdinalIgnoreCase) && p.Position.Y > 0.55f)
                .ToList();
            Assert.True(
                floatingMarbleSlabs.Count == 0,
                $"{fileName}: Found floating blackmarble_2x2x1 above Y=0.55f (count={floatingMarbleSlabs.Count}).");

            // 2. Every blackmarble_column_2 stack has a grounded base at Y <= 0.05f
            var marbleColumnStacks = def.Pieces
                .Where(p => string.Equals(p.Prefab, "blackmarble_column_2", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => (X: MathF.Round(p.Position.X, 1), Z: MathF.Round(p.Position.Z, 1)));
            foreach (var stack in marbleColumnStacks)
            {
                float minY = stack.Min(p => p.Position.Y);
                Assert.True(
                    minY <= 0.05f,
                    $"{fileName}: Floating blackmarble_column_2 stack at ({stack.Key.X}, {stack.Key.Z}) starts at Y={minY:F2}m.");
            }

            // 3. Every darkwood_pole stack has a grounded base at Y <= 0.05f
            var darkwoodPoleStacks = def.Pieces
                .Where(p => string.Equals(p.Prefab, "darkwood_pole", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => (X: MathF.Round(p.Position.X, 1), Z: MathF.Round(p.Position.Z, 1)));
            foreach (var stack in darkwoodPoleStacks)
            {
                float minY = stack.Min(p => p.Position.Y);
                Assert.True(
                    minY <= 0.05f,
                    $"{fileName}: Floating darkwood_pole stack at ({stack.Key.X}, {stack.Key.Z}) starts at Y={minY:F2}m.");
            }

            // 4. Every elevated stone_arch or blackmarble_arch (Y >= 2.5m) has flanking pillars/columns on both sides
            var elevatedArches = def.Pieces.Where(p =>
                (string.Equals(p.Prefab, "stone_arch", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(p.Prefab, "blackmarble_arch", StringComparison.OrdinalIgnoreCase)) &&
                p.Position.Y >= 2.5f).ToList();

            var supportColumns = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "stone_pillar", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.Prefab, "blackmarble_column_2", StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (BlueprintPiece arch in elevatedArches)
            {
                bool rot90 = Math.Abs(Math.Abs(arch.Rotation.Y) - 0.7071068f) < 0.15f;
                bool hasNegSide = supportColumns.Any(c => rot90
                    ? Math.Abs(c.Position.X - arch.Position.X) <= 0.5f && (c.Position.Z - arch.Position.Z) is >= -2.6f and <= -0.8f
                    : Math.Abs(c.Position.Z - arch.Position.Z) <= 0.5f && (c.Position.X - arch.Position.X) is >= -2.6f and <= -0.8f);
                bool hasPosSide = supportColumns.Any(c => rot90
                    ? Math.Abs(c.Position.X - arch.Position.X) <= 0.5f && (c.Position.Z - arch.Position.Z) is >= 0.8f and <= 2.6f
                    : Math.Abs(c.Position.Z - arch.Position.Z) <= 0.5f && (c.Position.X - arch.Position.X) is >= 0.8f and <= 2.6f);

                Assert.True(
                    hasNegSide && hasPosSide,
                    $"{fileName}: Arch {arch.Prefab} at ({arch.Position.X},{arch.Position.Y},{arch.Position.Z}) lacks flanking grounded pillars/columns (neg={hasNegSide}, pos={hasPosSide}).");
            }

            // 5. Zero closely stacked (< 1.5m) piece_brazierfloor01 pairs
            var floorBraziers = def.Pieces
                .Where(p => string.Equals(p.Prefab, "piece_brazierfloor01", StringComparison.OrdinalIgnoreCase))
                .ToList();
            for (int i = 0; i < floorBraziers.Count; i++)
            {
                for (int j = i + 1; j < floorBraziers.Count; j++)
                {
                    float dx = floorBraziers[i].Position.X - floorBraziers[j].Position.X;
                    float dy = floorBraziers[i].Position.Y - floorBraziers[j].Position.Y;
                    float dz = floorBraziers[i].Position.Z - floorBraziers[j].Position.Z;
                    float dist = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                    Assert.True(
                        dist >= 1.5f,
                        $"{fileName}: Overlapping piece_brazierfloor01 pair (dist={dist:F2}m < 1.5m) at ({floorBraziers[i].Position.X},{floorBraziers[i].Position.Y},{floorBraziers[i].Position.Z}) and ({floorBraziers[j].Position.X},{floorBraziers[j].Position.Y},{floorBraziers[j].Position.Z}).");
                }
            }
        }

        [Fact]
        public void SlopedRoofBlueprints_HaveNonInvertedRoofTileRotations()
        {
            AssertRoofSlopes("VikingMeadhall.blueprint", "darkwood_roof", _ => 0f);
            AssertRoofSlopes("DeepNorthMeadhall.blueprint", "darkwood_roof", _ => 9f);
            AssertRoofSlopes("BlackForestOutpost.blueprint", "wood_roof_45", _ => 8f);
            AssertRoofSlopes("TavernCourtyard.blueprint", "wood_roof_45", p => p.Position.X < 0f ? 0f : 8f);
        }

        [Fact]
        public void PropCatalog_BiomeVanillaPropsIndexedAndLateBiomeArenasShowRichBiomeDiversity()
        {
            // Preserve exact catalog count guardrails
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.Equal(14, PropCatalog.NaturalOpenWorldProps.Count);

            // Every BiomeAndFeastHallVanillaProps entry (including piece_blackmarble_table) is indexed in ByPrefabName
            Assert.Contains(PropCatalog.BiomeAndFeastHallVanillaProps, p =>
                string.Equals(p.PrefabName, "piece_blackmarble_table", StringComparison.Ordinal));
            foreach (PropSeedDefinition biomeProp in PropCatalog.BiomeAndFeastHallVanillaProps)
            {
                Assert.True(
                    PropCatalog.ByPrefabName.ContainsKey(biomeProp.PrefabName),
                    $"PropCatalog.ByPrefabName must index biome vanilla prop '{biomeProp.PrefabName}'.");
            }

            var biomeSet = new HashSet<string>(
                PropCatalog.BiomeAndFeastHallVanillaProps.Select(p => p.PrefabName),
                StringComparer.OrdinalIgnoreCase);

            string[] lateBiomeArenas =
            {
                "MistlandsLibrary.blueprint",
                "DvergrDockyard.blueprint",
                "DeepNorthMeadhall.blueprint",
                "MountainKeep.blueprint",
                "AshlandsCitadel.blueprint"
            };

            foreach (string arena in lateBiomeArenas)
            {
                BlueprintDefinition def = BlueprintParser.ParseFile(GetArenaBlueprintPath(arena));
                var distinctBiomeProps = def.Pieces
                    .Select(p => p.Prefab)
                    .Where(pf => biomeSet.Contains(pf))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                Assert.True(
                    distinctBiomeProps.Count >= 6,
                    $"{arena}: Expected >= 6 distinct biome-matched vanilla props, found {distinctBiomeProps.Count} ({string.Join(", ", distinctBiomeProps)}).");
            }
        }

        [Fact]
        public void DynamicKeyFormatting_FormatsKeyNamesAndRoleObjectiveCues()
        {
            Assert.Equal("None", PropCatalog.FormatKeyLabelName("None"));
            Assert.Equal("1", PropCatalog.FormatKeyLabelName("Alpha1"));
            Assert.Equal("Num5", PropCatalog.FormatKeyLabelName("Keypad5"));
            Assert.Equal("LMB", PropCatalog.FormatKeyLabelName("Mouse0"));
            Assert.Equal("RMB", PropCatalog.FormatKeyLabelName("Mouse1"));
            Assert.Equal("MMB", PropCatalog.FormatKeyLabelName("Mouse2"));
            Assert.Equal("MB4", PropCatalog.FormatKeyLabelName("Mouse3"));
            Assert.Equal("LCtrl", PropCatalog.FormatKeyLabelName("LeftControl"));
            Assert.Equal("LShift", PropCatalog.FormatKeyLabelName("LeftShift"));
            Assert.Equal("Enter", PropCatalog.FormatKeyLabelName("Return"));
            Assert.Equal("Esc", PropCatalog.FormatKeyLabelName("Escape"));
            Assert.Equal(";", PropCatalog.FormatKeyLabelName("Semicolon"));
            Assert.Equal("F4", PropCatalog.FormatKeyLabelName("F4"));
            Assert.Equal("H", PropCatalog.FormatKeyLabelName("H"));

            // Rebound keybinds flow cleanly into FormatRoleObjectiveCue and GetModeDescription
            string customGuessWhoDesc = PropCatalog.GetModeDescription(MatchMode.GuessWho, "H");
            Assert.Contains("[H]", customGuessWhoDesc, StringComparison.Ordinal);
            Assert.DoesNotContain("[G]", customGuessWhoDesc, StringComparison.Ordinal);

            string customHiderCue = PropCatalog.FormatRoleObjectiveCue(
                MatchMode.Standard,
                isSeeker: false,
                disguiseKey: "H",
                rotLeftKey: "Z",
                rotRightKey: "V",
                lockKey: "L",
                tauntKey: "Y",
                smokeKey: "B",
                tackleKey: "MB4",
                reconKey: "Tab",
                useKey: "E");
            Assert.Contains("[H]", customHiderCue, StringComparison.Ordinal);
            Assert.Contains("[L]", customHiderCue, StringComparison.Ordinal);
            Assert.DoesNotContain("[G]", customHiderCue, StringComparison.Ordinal);
            Assert.DoesNotContain("[F]", customHiderCue, StringComparison.Ordinal);

            string customSeekerCue = PropCatalog.FormatRoleObjectiveCue(
                MatchMode.HunterRevenge,
                isSeeker: true,
                disguiseKey: "H",
                rotLeftKey: "Z",
                rotRightKey: "V",
                lockKey: "L",
                tauntKey: "Y",
                smokeKey: "B",
                tackleKey: "MB4",
                reconKey: "Tab",
                useKey: "E");
            Assert.Contains("[Tab]", customSeekerCue, StringComparison.Ordinal);
            Assert.Contains("[MB4]", customSeekerCue, StringComparison.Ordinal);
            Assert.DoesNotContain("[R]", customSeekerCue, StringComparison.Ordinal);
            Assert.DoesNotContain("[K]", customSeekerCue, StringComparison.Ordinal);
        }

        [Fact]
        public void CecilAudit_PromptCacheKeyIncludesDisplayNameAndP0FixesAreWired()
        {
            using var modAssembly = LoadModAssembly();

            // 1. HoverSpoofPatches.s_promptLineCache includes promptDisplayName (string) in ValueTuple key
            TypeDefinition? hoverType = modAssembly.MainModule.GetType("ValheimPropHunt.Stealth.HoverSpoofPatches");
            Assert.NotNull(hoverType);
            FieldDefinition? cacheField = hoverType!.Fields.FirstOrDefault(f => f.Name == "s_promptLineCache");
            Assert.NotNull(cacheField);
            var dictType = Assert.IsType<GenericInstanceType>(cacheField!.FieldType);
            var keyTuple = Assert.IsType<GenericInstanceType>(dictType.GenericArguments[0]);
            Assert.Equal(4, keyTuple.GenericArguments.Count);
            Assert.Equal("Int32", keyTuple.GenericArguments[0].Name);
            Assert.Equal("String", keyTuple.GenericArguments[1].Name);
            Assert.Equal("KeyCode", keyTuple.GenericArguments[2].Name);
            Assert.Equal("Boolean", keyTuple.GenericArguments[3].Name);

            MethodDefinition? getPromptMethod = hoverType.Methods.FirstOrDefault(m => m.Name == "GetOrBuildPromptLine" && m.HasBody);
            Assert.NotNull(getPromptMethod);
            Assert.True(CallsMethod(getPromptMethod!, "PropHuntConfig", "FormatKeyCode"));

            // 2. P0 Particle velocityOverLifetime curves use 2-arg MinMaxCurve(float, float) everywhere (zero 1-arg Constant mix)
            TypeDefinition? modelBuilderType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.PropHuntCustomModelBuilder");
            Assert.NotNull(modelBuilderType);
            MethodDefinition? attachFlames = modelBuilderType!.Methods.FirstOrDefault(m => m.Name == "AttachIronChandelierCandleFlamesAndLight" && m.HasBody);
            Assert.NotNull(attachFlames);
            AssertVelocityCurvesUseTwoConstantsOnly(attachFlames!, "PropHuntCustomModelBuilder.AttachIronChandelierCandleFlamesAndLight");

            TypeDefinition? skyArenaType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.SkyArenaManager");
            Assert.NotNull(skyArenaType);
            MethodDefinition? tuneChandelier = skyArenaType!.Methods.FirstOrDefault(m => m.Name == "TuneGreatHallChandelierLighting" && m.HasBody);
            Assert.NotNull(tuneChandelier);
            AssertVelocityCurvesUseTwoConstantsOnly(tuneChandelier!, "SkyArenaManager.TuneGreatHallChandelierLighting");

            // 3. DisguiseVisualController materials use HideFlags.HideAndDontSave & DestroyMaterials() wired into MatchStateMachine
            TypeDefinition? disguiseType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.DisguiseVisualController");
            Assert.NotNull(disguiseType);
            MethodDefinition? wispMat = disguiseType!.Methods.FirstOrDefault(m => m.Name == "GetOrCreateWispSparkMaterial" && m.HasBody);
            MethodDefinition? footprintMat = disguiseType.Methods.FirstOrDefault(m => m.Name == "GetOrCreateFootprintMaterial" && m.HasBody);
            MethodDefinition? destroyMats = disguiseType.Methods.FirstOrDefault(m => m.Name == "DestroyMaterials" && m.HasBody);
            Assert.NotNull(wispMat);
            Assert.NotNull(footprintMat);
            Assert.NotNull(destroyMats);
            Assert.True(CallsMethod(wispMat!, "Object", "set_hideFlags"), "GetOrCreateWispSparkMaterial must set HideFlags.HideAndDontSave.");
            Assert.True(CallsMethod(footprintMat!, "Object", "set_hideFlags"), "GetOrCreateFootprintMaterial must set HideFlags.HideAndDontSave.");

            TypeDefinition? msmType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");
            Assert.NotNull(msmType);
            bool msmCallsDestroyMats = msmType!.Methods.Where(m => m.HasBody)
                .Any(m => CallsMethod(m, "DisguiseVisualController", "DestroyMaterials"));
            Assert.True(msmCallsDestroyMats, "MatchStateMachine teardown must invoke DisguiseVisualController.DestroyMaterials().");

            // 4. PropHuntTacticalRadar sets HideFlags.HideAndDontSave and compares against defaultMaterial
            TypeDefinition? radarType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntTacticalRadar");
            Assert.NotNull(radarType);
            MethodDefinition? ensureSwap = radarType!.Methods.FirstOrDefault(m => m.Name == "EnsureRadarTextureAndSwap" && m.HasBody);
            Assert.NotNull(ensureSwap);
            Assert.True(CallsMethod(ensureSwap!, "Object", "set_hideFlags"), "PropHuntTacticalRadar must set HideFlags.HideAndDontSave on _radarTex.");
            bool checksDefaultMaterial = ensureSwap!.Body.Instructions.Any(i =>
                i.Operand is MethodReference mr &&
                string.Equals(mr.Name, "get_defaultMaterial", StringComparison.Ordinal));
            Assert.True(checksDefaultMaterial, "PropHuntTacticalRadar must check Graphic.defaultMaterial to avoid per-frame dirtying.");

            // 5. Bonfire & open-world fire_pit ignition wired in SkyArenaManager
            MethodDefinition? isPreFueled = skyArenaType.Methods.FirstOrDefault(m => m.Name == "IsPreFueledArenaFireplacePrefab" && m.HasBody);
            MethodDefinition? popOpenWorld = skyArenaType.Methods.FirstOrDefault(m => m.Name == "PopulateOpenWorldCampAndSpawns" && m.HasBody);
            Assert.NotNull(isPreFueled);
            Assert.NotNull(popOpenWorld);
            Assert.Contains("bonfire", CollectStringLiterals(isPreFueled!));
            Assert.True(CallsMethod(popOpenWorld!, "SkyArenaManager", "PreFuelArenaFireplace"));

            // 6. All Hoverable implementations implement 3 methods & localize $KEY_Use
            TypeDefinition? wardBellType = skyArenaType.NestedTypes.FirstOrDefault(t => t.Name == "DvergrWardBellInteractable");
            Assert.NotNull(wardBellType);
            MethodDefinition? wardHover = wardBellType!.Methods.FirstOrDefault(m => m.Name == "GetHoverText" && m.HasBody);
            Assert.NotNull(wardHover);
            Assert.Contains("$KEY_Use", string.Join(" ", CollectStringLiterals(wardHover!)), StringComparison.Ordinal);
            Assert.True(CallsMethod(wardHover!, "SkyArenaManager", "LocalizeHoverText"));

            // 7. PropHuntConfig.FormatKeyCode exists and exact 12 ConfigEntry<KeyCode> properties preserved (zero new hotkeys)
            TypeDefinition? cfgType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(cfgType);
            Assert.NotNull(cfgType!.Methods.FirstOrDefault(m => m.Name == "FormatKeyCode" && m.HasBody));
            int keyCodeEntries = cfgType.Properties.Count(p =>
                p.PropertyType is GenericInstanceType git &&
                git.ElementType.Name == "ConfigEntry`1" &&
                git.GenericArguments.Count == 1 &&
                git.GenericArguments[0].Name == "KeyCode");
            Assert.Equal(12, keyCodeEntries);

            // 8. PropHuntHud dirty-checks world prompt discrete state and de-duplicates Guess Who top banners
            TypeDefinition? hudType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntHud");
            Assert.NotNull(hudType);
            Assert.NotNull(hudType!.Fields.FirstOrDefault(f => f.Name == "_lastWorldPromptKind"));
            MethodDefinition? formatKeyHud = hudType.Methods.FirstOrDefault(m => m.Name == "FormatKeyCode" && m.HasBody);
            Assert.NotNull(formatKeyHud);
            Assert.True(CallsMethod(formatKeyHud!, "PropHuntConfig", "FormatKeyCode"));
        }

        [Fact]
        public void CecilAudit_M1Strip04MorphTauntVisibility_AndM5GuessWhoNordicGoldBeaconAndLowerDock()
        {
            using var modAssembly = LoadModAssembly();

            // 1. DisguiseVisualController: modest short-lived morph puff, unmistakable jump-pirouette constants,
            //    and guaranteed active/grounded prop mesh renderers.
            TypeDefinition? disguiseType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.DisguiseVisualController");
            Assert.NotNull(disguiseType);

            float puffMaxSize = GetConstFloat(disguiseType!, "MorphPuffMaxStartSize");
            float puffMaxRadius = GetConstFloat(disguiseType!, "MorphPuffMaxRadius");
            float puffLifetime = GetConstFloat(disguiseType!, "MorphPuffLifetimeSeconds");
            Assert.InRange(puffMaxSize, 0.05f, 0.45f);
            Assert.InRange(puffMaxRadius, 0.05f, 0.55f);
            Assert.InRange(puffLifetime, 0.15f, 0.35f);

            Assert.Equal(0.88f, GetConstFloat(disguiseType!, "TauntBouncePeakHeightMeters"), 3);
            Assert.Equal(0.42f, GetConstFloat(disguiseType!, "TauntBounceApexNormalizedT"), 3);
            float takeoffEnd = GetConstFloat(disguiseType!, "TauntBounceTakeoffEndT");
            float landingStart = GetConstFloat(disguiseType!, "TauntBounceLandingStartT");
            Assert.Equal(0.42f, (takeoffEnd + landingStart) * 0.5f, 3);
            Assert.Equal(1.22f, GetConstFloat(disguiseType!, "TauntBounceSquashXZ"), 3);
            Assert.Equal(0.78f, GetConstFloat(disguiseType!, "TauntBounceSquashY"), 3);
            Assert.Equal(0.86f, GetConstFloat(disguiseType!, "TauntBounceStretchXZ"), 3);
            Assert.Equal(1.24f, GetConstFloat(disguiseType!, "TauntBounceStretchY"), 3);
            Assert.Equal(360f, GetConstFloat(disguiseType!, "TauntBounceSpinDegrees"), 3);

            MethodDefinition? applyPrepared = disguiseType!.Methods.FirstOrDefault(m => m.Name == "ApplyPreparedDisguise" && m.HasBody);
            MethodDefinition? applyDisguise = disguiseType.Methods.FirstOrDefault(m => m.Name == "ApplyDisguise" && m.HasBody);
            MethodDefinition? triggerTaunt = disguiseType.Methods.FirstOrDefault(m => m.Name == "TriggerTauntBounce" && m.HasBody);
            MethodDefinition? spawnMorphPuff = disguiseType.Methods.FirstOrDefault(m => m.Name == "SpawnMorphPuffVfx" && m.HasBody);
            Assert.NotNull(applyPrepared);
            Assert.NotNull(applyDisguise);
            Assert.NotNull(triggerTaunt);
            Assert.NotNull(spawnMorphPuff);

            Assert.True(CallsMethod(applyPrepared!, "DisguiseVisualController", "SpawnMorphPuffVfx"));
            Assert.True(CallsMethod(applyPrepared!, "DisguiseVisualController", "EnsureDisguiseHolderRenderersEnabled"));
            Assert.True(CallsMethod(applyPrepared!, "DisguiseVisualController", "EnsureDisguiseHolderGrounded"));
            Assert.True(CallsMethod(applyDisguise!, "DisguiseVisualController", "SpawnMorphPuffVfx"));
            Assert.True(CallsMethod(applyDisguise!, "DisguiseVisualController", "EnsureDisguiseHolderRenderersEnabled"));
            Assert.True(CallsMethod(applyDisguise!, "DisguiseVisualController", "EnsureDisguiseHolderGrounded"));
            Assert.True(CallsMethod(triggerTaunt!, "DisguiseVisualController", "EnsureDisguiseHolderRenderersEnabled"));
            Assert.True(CallsMethod(spawnMorphPuff!, "ParticleSystem", "Stop"), "SpawnMorphPuffVfx must stop/clear playOnAwake bursts before clamping.");
            Assert.True(CallsMethod(spawnMorphPuff!, "ParticleSystemRenderer", "set_maxParticleSize"), "SpawnMorphPuffVfx must cap maxParticleSize to prevent camera occlusion.");

            // 2. GuessWhoNpcController: subtle translucent Nordic gold runic beacon ring & marker (never garish/opaque)
            TypeDefinition? gwType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            Assert.NotNull(gwType);
            Assert.InRange(GetConstFloat(gwType!, "BeaconRingWidthMeters"), 0.02f, 0.055f);
            Assert.InRange(GetConstFloat(gwType!, "BeaconRingAlpha"), 0.20f, 0.50f);
            Assert.InRange(GetConstFloat(gwType!, "BeaconIdleLightIntensity"), 0.35f, 1.0f);

            MethodDefinition? ensureMats = gwType!.Methods.FirstOrDefault(m => m.Name == "EnsureMaterials" && m.HasBody);
            MethodDefinition? createBeacon = gwType.Methods.FirstOrDefault(m => m.Name == "CreateTaskBeaconVisual" && m.HasBody);
            Assert.NotNull(ensureMats);
            Assert.NotNull(createBeacon);
            Assert.True(ReferencesField(ensureMats!, "GuessWhoNpcController", "NordicGoldBeaconCoreColor"));
            Assert.True(ReferencesField(ensureMats!, "GuessWhoNpcController", "NordicGoldBeaconRingMaterialColor"));
            Assert.True(ReferencesField(createBeacon!, "GuessWhoNpcController", "NordicGoldBeaconRingVertexColor"));
            Assert.True(ReferencesField(createBeacon!, "GuessWhoNpcController", "NordicGoldBeaconLightColor"));
            Assert.True(CallsMethod(createBeacon!, "LineRenderer", "set_startColor"));

            // 3. PropHuntHud: lower-dock canvas-anchored [G] Body-Swap Villager prompt + mutually exclusive top banners
            TypeDefinition? hudType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntHud");
            Assert.NotNull(hudType);
            float lowerDockY = GetConstFloat(hudType!, "LowerDockPromptBottomOffsetY");
            Assert.InRange(lowerDockY, 126f, 150f);

            MethodDefinition? updateWorldPrompt = hudType!.Methods.FirstOrDefault(m => m.Name == "UpdateWorldProximityPrompt" && m.HasBody);
            Assert.NotNull(updateWorldPrompt);
            Assert.True(CallsMethod(updateWorldPrompt!, "RectTransform", "set_anchoredPosition"),
                "UpdateWorldProximityPrompt must anchor [G] Body-Swap Villager in canvas space in the lower dock.");

            MethodDefinition? updateRoleCue = hudType.Methods.FirstOrDefault(m => m.Name == "UpdateRoleObjectiveCueBanner" && m.HasBody);
            Assert.NotNull(updateRoleCue);
            Assert.False(CallsMethod(updateRoleCue!, "RectTransform", "set_offsetMin"),
                "UpdateRoleObjectiveCueBanner must stay mutually exclusive with _statusPillObj (never stack a second top banner).");
        }

        private static float GetConstFloat(TypeDefinition type, string fieldName)
        {
            FieldDefinition? field = type.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, fieldName, StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(field);
            return Convert.ToSingle(field!.Constant);
        }

        private static bool ReferencesField(MethodDefinition method, string declaringTypeName, string fieldName)
        {
            if (!method.HasBody) return false;
            foreach (Instruction instr in method.Body.Instructions)
            {
                if (instr.Operand is FieldReference fr &&
                    string.Equals(fr.DeclaringType?.Name, declaringTypeName, StringComparison.Ordinal) &&
                    string.Equals(fr.Name, fieldName, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static void AssertRoofSlopes(string fileName, string roofPrefab, Func<BlueprintPiece, float> ridgeZForPiece)
        {
            BlueprintDefinition def = BlueprintParser.ParseFile(GetArenaBlueprintPath(fileName));
            var tiles = def.Pieces
                .Where(p => string.Equals(p.Prefab, roofPrefab, StringComparison.OrdinalIgnoreCase))
                .ToList();
            Assert.NotEmpty(tiles);

            foreach (BlueprintPiece tile in tiles)
            {
                float ridgeZ = ridgeZForPiece(tile);
                if (tile.Position.Z < ridgeZ - 0.05f)
                {
                    Assert.True(
                        Math.Abs(tile.Rotation.Y) > 0.99f && Math.Abs(tile.Rotation.W) < 0.05f,
                        $"{fileName}: South roof tile {tile.Prefab} at ({tile.Position.X},{tile.Position.Y},{tile.Position.Z}) must use 180-deg rotation (0,1,0,0) to slope UP toward ridge Z={ridgeZ}.");
                }
                else if (tile.Position.Z > ridgeZ + 0.05f)
                {
                    Assert.True(
                        Math.Abs(tile.Rotation.Y) < 0.05f && Math.Abs(tile.Rotation.W) > 0.99f,
                        $"{fileName}: North roof tile {tile.Prefab} at ({tile.Position.X},{tile.Position.Y},{tile.Position.Z}) must use 0-deg rotation (0,0,0,1) to slope UP toward ridge Z={ridgeZ}.");
                }
            }
        }

        private static void AssertVelocityCurvesUseTwoConstantsOnly(MethodDefinition method, string label)
        {
            var instrs = method.Body.Instructions;
            int setAxisCalls = 0;
            for (int i = 1; i < instrs.Count; i++)
            {
                if (instrs[i].Operand is MethodReference mr &&
                    mr.DeclaringType?.Name == "VelocityOverLifetimeModule" &&
                    (mr.Name == "set_x" || mr.Name == "set_y" || mr.Name == "set_z"))
                {
                    setAxisCalls++;
                    // Previous instruction must be newobj ParticleSystem.MinMaxCurve(float, float)
                    Assert.True(
                        instrs[i - 1].OpCode == OpCodes.Newobj &&
                        instrs[i - 1].Operand is MethodReference ctor &&
                        ctor.DeclaringType?.Name == "MinMaxCurve" &&
                        ctor.Parameters.Count == 2 &&
                        ctor.Parameters[0].ParameterType.Name == "Single" &&
                        ctor.Parameters[1].ParameterType.Name == "Single",
                        $"{label}: {mr.Name} must use 2-arg MinMaxCurve(float, float) TwoConstants mode so x/y/z curve modes match.");
                }
            }

            Assert.True(setAxisCalls >= 3, $"{label}: Expected >= 3 velocityOverLifetime axis assignments, found {setAxisCalls}.");
        }

        private static bool CallsMethod(MethodDefinition method, string declaringTypeName, string methodName)
        {
            if (!method.HasBody) return false;
            foreach (Instruction instr in method.Body.Instructions)
            {
                if (instr.Operand is MethodReference mr &&
                    string.Equals(mr.DeclaringType?.Name, declaringTypeName, StringComparison.Ordinal) &&
                    string.Equals(mr.Name, methodName, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<string> CollectStringLiterals(MethodDefinition method)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            if (!method.HasBody) return result;
            foreach (Instruction instr in method.Body.Instructions)
            {
                if (instr.OpCode == OpCodes.Ldstr && instr.Operand is string s)
                {
                    result.Add(s);
                }
            }
            return result;
        }

        private static AssemblyDefinition LoadModAssembly()
        {
            string repoRoot = FindRepoRoot();
            string releaseDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Release", "net48", "ValheimPropHunt.dll");
            string debugDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Debug", "net48", "ValheimPropHunt.dll");

            bool runningDebug = AppContext.BaseDirectory.Contains(
                $"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase);

            string? modPath = runningDebug
                ? (File.Exists(debugDll) ? debugDll : File.Exists(releaseDll) ? releaseDll : null)
                : (File.Exists(releaseDll) ? releaseDll : File.Exists(debugDll) ? debugDll : null);

            Assert.True(
                modPath != null && File.Exists(modPath),
                $"Built ValheimPropHunt.dll not found at '{releaseDll}' or '{debugDll}'. Run dotnet build first.");

            return AssemblyDefinition.ReadAssembly(modPath!, new ReaderParameters { ReadSymbols = false });
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate ValheimPropHunt.sln.");
        }

        private static string GetArenaBlueprintPath(string fileName)
        {
            return Path.Combine(FindRepoRoot(), "src", "ValheimPropHunt", "Arena", "DefaultArenas", fileName);
        }
    }
}
