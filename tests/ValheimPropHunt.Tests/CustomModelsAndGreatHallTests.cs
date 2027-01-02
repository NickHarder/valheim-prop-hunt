#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public sealed class CustomModelsAndGreatHallTests
    {
        private static readonly string[] ExpectedCustomModelResources =
        {
            "ValheimPropHunt.Assets.CustomModels.ph_iron_chandelier.obj",
            "ValheimPropHunt.Assets.CustomModels.ph_iron_chandelier_albedo.png",
            "ValheimPropHunt.Assets.CustomModels.ph_iron_chandelier_normal.png",
            "ValheimPropHunt.Assets.CustomModels.ph_iron_chandelier_emission.png",
            "ValheimPropHunt.Assets.CustomModels.ph_feast_table_set.obj",
            "ValheimPropHunt.Assets.CustomModels.ph_feast_table_set_albedo.png",
            "ValheimPropHunt.Assets.CustomModels.ph_feast_table_set_normal.png",
            "ValheimPropHunt.Assets.CustomModels.ph_feast_table_set_emission.png",
            "ValheimPropHunt.Assets.CustomModels.ph_mead_barrel_rack.obj",
            "ValheimPropHunt.Assets.CustomModels.ph_mead_barrel_rack_albedo.png",
            "ValheimPropHunt.Assets.CustomModels.ph_mead_barrel_rack_normal.png",
            "ValheimPropHunt.Assets.CustomModels.ph_mead_barrel_rack_emission.png"
        };

        [Fact]
        public void CompiledModAssembly_EmbedsAll12Custom3DModelResourcesWithValidPayloads()
        {
            using var modAssembly = LoadModAssembly();

            var embeddedByName = modAssembly.MainModule.Resources
                .OfType<EmbeddedResource>()
                .ToDictionary(r => r.Name, r => r, StringComparer.Ordinal);

            Assert.Equal(12, ExpectedCustomModelResources.Length);

            foreach (string resName in ExpectedCustomModelResources)
            {
                Assert.True(
                    embeddedByName.TryGetValue(resName, out EmbeddedResource? res) && res != null,
                    $"Compiled ValheimPropHunt.dll is missing embedded custom model resource '{resName}'.");

                byte[] data = res!.GetResourceData();
                Assert.True(data.Length > 256, $"Embedded resource '{resName}' is unexpectedly small ({data.Length} bytes).");

                if (resName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    // PNG magic signature: 89 50 4E 47 0D 0A 1A 0A
                    Assert.Equal(0x89, data[0]);
                    Assert.Equal(0x50, data[1]);
                    Assert.Equal(0x4E, data[2]);
                    Assert.Equal(0x47, data[3]);
                }
                else if (resName.EndsWith(".obj", StringComparison.OrdinalIgnoreCase))
                {
                    string objText = Encoding.UTF8.GetString(data);
                    Assert.Contains("\nv ", objText, StringComparison.Ordinal);
                    Assert.Contains("\nvt ", objText, StringComparison.Ordinal);
                    Assert.Contains("\nvn ", objText, StringComparison.Ordinal);
                    Assert.Contains("\nf ", objText, StringComparison.Ordinal);
                }
            }
        }

        [Fact]
        public void CecilAudit_PropHuntCustomModelBuilder_StaticWiringHeadlessGateAndCleanup()
        {
            using var modAssembly = LoadModAssembly();

            // 1. PropHuntCustomModelBuilder type, headless guard, mesh/material setup, and DisposeAll
            TypeDefinition? builderType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.PropHuntCustomModelBuilder");
            Assert.NotNull(builderType);

            MethodDefinition? createMethod = builderType!.Methods.FirstOrDefault(m => m.Name == "CreateModelInstance" && m.HasBody);
            MethodDefinition? buildMeshMethod = builderType.Methods.FirstOrDefault(m => m.Name == "BuildMesh" && m.HasBody);
            MethodDefinition? buildMatMethod = builderType.Methods.FirstOrDefault(m => m.Name == "BuildMaterial" && m.HasBody);
            MethodDefinition? cloneMatMethod = builderType.Methods.FirstOrDefault(m => m.Name == "CloneValheimPieceMaterial" && m.HasBody);
            MethodDefinition? disposeAllMethod = builderType.Methods.FirstOrDefault(m => m.Name == "DisposeAll" && m.HasBody);
            MethodDefinition? parseObjMethod = builderType.Methods.FirstOrDefault(m => m.Name == "ParseObjText" && m.HasBody);

            Assert.NotNull(createMethod);
            Assert.NotNull(buildMeshMethod);
            Assert.NotNull(buildMatMethod);
            Assert.NotNull(cloneMatMethod);
            Assert.NotNull(disposeAllMethod);
            Assert.NotNull(parseObjMethod);

            Assert.True(CallsMethod(createMethod!, "GUIManager", "IsHeadless"), "CreateModelInstance must gate on GUIManager.IsHeadless().");
            Assert.True(CallsMethod(buildMeshMethod!, "Mesh", "RecalculateBounds"), "BuildMesh must call Mesh.RecalculateBounds().");
            Assert.True(CallsMethod(buildMeshMethod!, "Mesh", "RecalculateTangents"), "BuildMesh must call Mesh.RecalculateTangents().");
            Assert.True(CallsMethod(buildMatMethod!, "Material", "HasProperty"), "BuildMaterial must guard properties with Material.HasProperty().");
            Assert.True(CallsMethod(buildMatMethod!, "Material", "EnableKeyword"), "BuildMaterial must enable emission/normal keywords.");

            var matStrings = CollectStringLiterals(buildMatMethod!);
            Assert.Contains("_MainTex", matStrings);
            Assert.Contains("_Color", matStrings);
            Assert.Contains("_BumpMap", matStrings);
            Assert.Contains("_BumpScale", matStrings);
            Assert.Contains("_RippleDistance", matStrings);
            Assert.Contains("_ValueNoise", matStrings);
            Assert.Contains("_EmissionMap", matStrings);
            Assert.Contains("_EmissionColor", matStrings);
            Assert.Contains("_EMISSION", matStrings);

            var cloneStrings = CollectStringLiterals(cloneMatMethod!);
            Assert.Contains("wood_pole_log_4", cloneStrings);
            Assert.Contains("piece_table_oak", cloneStrings);
            Assert.Contains("Custom/Piece", cloneStrings);

            // 2. Plugin.OnDestroy invokes PropHuntCustomModelBuilder.DisposeAll()
            TypeDefinition? pluginType = modAssembly.MainModule.GetType("ValheimPropHunt.Plugin");
            Assert.NotNull(pluginType);
            MethodDefinition? onDestroy = pluginType!.Methods.FirstOrDefault(m => m.Name == "OnDestroy" && m.HasBody);
            Assert.NotNull(onDestroy);
            Assert.True(
                CallsMethod(onDestroy!, "PropHuntCustomModelBuilder", "DisposeAll"),
                "Plugin.OnDestroy must call PropHuntCustomModelBuilder.DisposeAll().");

            // 3. SkyArenaManager mounts Great Hall custom 3D models & raises indoor hall foundation (+0.45f)
            TypeDefinition? skyArenaType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.SkyArenaManager");
            Assert.NotNull(skyArenaType);

            FieldDefinition? extraClearanceField = skyArenaType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "IndoorHallExtraGroundClearanceY", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(extraClearanceField);
            Assert.Equal(0.45f, Convert.ToSingle(extraClearanceField!.Constant), precision: 3);

            MethodDefinition? syncDecor = skyArenaType.Methods.FirstOrDefault(m => m.Name == "SyncGreatHallCustomDecorVisual" && m.HasBody);
            MethodDefinition? clearDecor = skyArenaType.Methods.FirstOrDefault(m => m.Name == "ClearGreatHallCustomDecorVisual" && m.HasBody);
            Assert.NotNull(syncDecor);
            Assert.NotNull(clearDecor);
            Assert.True(CallsMethod(syncDecor!, "GUIManager", "IsHeadless"), "SyncGreatHallCustomDecorVisual must gate on GUIManager.IsHeadless().");
            Assert.True(CallsMethod(syncDecor!, "PropHuntCustomModelBuilder", "CreateModelInstance"), "SyncGreatHallCustomDecorVisual must instantiate custom 3D models.");

            var decorStrings = CollectStringLiterals(syncDecor!);
            Assert.Contains("ph_iron_chandelier", decorStrings);
            Assert.Contains("ph_feast_table_set", decorStrings);
            Assert.Contains("ph_mead_barrel_rack", decorStrings);

            // 4. ArenaDamagePatches suppresses vanilla "New item" & biome unlock popups during active matches
            TypeDefinition? damageType = modAssembly.MainModule.GetType("ValheimPropHunt.Combat.ArenaDamagePatches");
            Assert.NotNull(damageType);

            MethodDefinition? knownItemPrefix = damageType!.Methods.FirstOrDefault(m => m.Name == "Player_AddKnownItem_Prefix" && m.HasBody);
            MethodDefinition? unlockMsgPrefix = damageType.Methods.FirstOrDefault(m => m.Name == "MessageHud_QueueUnlockMsg_Prefix" && m.HasBody);
            MethodDefinition? biomeFoundPrefix = damageType.Methods.FirstOrDefault(m => m.Name == "MessageHud_ShowBiomeFoundMsg_Prefix" && m.HasBody);
            Assert.NotNull(knownItemPrefix);
            Assert.NotNull(unlockMsgPrefix);
            Assert.NotNull(biomeFoundPrefix);
            Assert.True(CallsMethod(knownItemPrefix!, "PropHuntState", "get_IsMatchActive"));
            Assert.True(CallsMethod(unlockMsgPrefix!, "PropHuntState", "get_IsMatchActive"));
            Assert.True(CallsMethod(biomeFoundPrefix!, "PropHuntState", "get_IsMatchActive"));

            // 5. Catalog count guardrails remain untouched
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.Equal(14, PropCatalog.NaturalOpenWorldProps.Count);
        }

        [Fact]
        public void VikingGreatHall_FullRoofEnclosure_CorrectSlopeRotationsRidgeCapsAndGableWalls()
        {
            string bpPath = Path.Combine(
                FindRepoRoot(),
                "src",
                "ValheimPropHunt",
                "Arena",
                "DefaultArenas",
                "VikingGreatHall.blueprint");
            BlueprintDefinition def = BlueprintParser.ParseFile(bpPath);

            var roofTiles = def.Pieces
                .Where(p => string.Equals(p.Prefab, "darkwood_roof", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var ridgeCaps = def.Pieces
                .Where(p => string.Equals(p.Prefab, "darkwood_roof_top", StringComparison.OrdinalIgnoreCase))
                .ToList();

            // 15 X-columns (-14..14 step 2) x 10 sloped Z-rows (-10..-2 and +2..+10) = 150 roof tiles + 15 ridge caps
            Assert.Equal(150, roofTiles.Count);
            Assert.Equal(15, ridgeCaps.Count);

            for (int x = -14; x <= 14; x += 2)
            {
                // Ridge peak cap at Z = 0
                Assert.Contains(ridgeCaps, r =>
                    Math.Abs(r.Position.X - x) < 0.1f &&
                    Math.Abs(r.Position.Z) < 0.1f &&
                    r.Position.Y >= 12.5f && r.Position.Y <= 13.5f);

                // South slope (Z < 0) must use 180-deg Y rotation (RotY ~ 1, RotW ~ 0) so tiles slope UP toward +Z ridge
                foreach (int z in new[] { -10, -8, -6, -4, -2 })
                {
                    BlueprintPiece? tile = roofTiles.FirstOrDefault(r =>
                        Math.Abs(r.Position.X - x) < 0.1f && Math.Abs(r.Position.Z - z) < 0.1f);
                    Assert.NotNull(tile);
                    Assert.True(
                        Math.Abs(tile!.Rotation.Y) > 0.99f && Math.Abs(tile.Rotation.W) < 0.05f,
                        $"South roof tile at ({x}, {z}) must use 180-deg rotation (0,1,0,0) to slope UP toward ridge; got ({tile.Rotation.X},{tile.Rotation.Y},{tile.Rotation.Z},{tile.Rotation.W}).");
                }

                // North slope (Z > 0) must use 0-deg Y rotation (RotY ~ 0, RotW ~ 1) so tiles slope UP toward -Z ridge
                foreach (int z in new[] { 2, 4, 6, 8, 10 })
                {
                    BlueprintPiece? tile = roofTiles.FirstOrDefault(r =>
                        Math.Abs(r.Position.X - x) < 0.1f && Math.Abs(r.Position.Z - z) < 0.1f);
                    Assert.NotNull(tile);
                    Assert.True(
                        Math.Abs(tile!.Rotation.Y) < 0.05f && Math.Abs(tile.Rotation.W) > 0.99f,
                        $"North roof tile at ({x}, {z}) must use 0-deg rotation (0,0,0,1) to slope UP toward ridge; got ({tile.Rotation.X},{tile.Rotation.Y},{tile.Rotation.Z},{tile.Rotation.W}).");
                }
            }

            // Lowest eave roof rows (Z = +/-10) tuck cleanly at/below Y=8.0 wall top so zero eave gap leaks sky
            Assert.All(
                roofTiles.Where(r => Math.Abs(Math.Abs(r.Position.Z) - 10f) < 0.1f),
                eave => Assert.True(eave.Position.Y <= 8.0f, $"Eave roof tile at Y={eave.Position.Y} leaves a gap above 8m walls."));

            // Both East (+15) and West (-15) gable walls fully enclosed from Y=8 up to wood_wall_roof_top at Z=0
            foreach (float gableX in new[] { -15f, 15f })
            {
                var gablePieces = def.Pieces.Where(p => Math.Abs(p.Position.X - gableX) < 0.1f && p.Position.Y >= 8.0f).ToList();
                Assert.True(gablePieces.Count >= 24, $"Expected >= 24 gable enclosure pieces at X={gableX}, found {gablePieces.Count}.");
                Assert.Contains(gablePieces, p => string.Equals(p.Prefab, "wood_wall_roof_top", StringComparison.OrdinalIgnoreCase));
                Assert.Equal(10, gablePieces.Count(p => string.Equals(p.Prefab, "wood_wall_roof", StringComparison.OrdinalIgnoreCase)));
            }
        }

        [Fact]
        public void CecilAudit_GreatHallLightingPreFuelAuthenticCapesHearthExclusionAndHudSpacing()
        {
            using var modAssembly = LoadModAssembly();

            // 1. DEF-04B: Hearth/brazier pre-fueling to 20f & warm amber hearth lighting in SkyArenaManager
            TypeDefinition? skyArenaType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.SkyArenaManager");
            Assert.NotNull(skyArenaType);

            FieldDefinition? preFuelField = skyArenaType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "PreFueledArenaFireplaceFuel", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(preFuelField);
            Assert.Equal(20f, Convert.ToSingle(preFuelField!.Constant), precision: 2);

            FieldDefinition? hearthIntensityField = skyArenaType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "GreatHallHearthLightIntensity", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(hearthIntensityField);
            Assert.Equal(1.35f, Convert.ToSingle(hearthIntensityField!.Constant), precision: 2);

            FieldDefinition? hearthRangeField = skyArenaType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "GreatHallHearthLightRange", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(hearthRangeField);
            Assert.Equal(10.5f, Convert.ToSingle(hearthRangeField!.Constant), precision: 2);

            FieldDefinition? greatHallChandIntensityField = skyArenaType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "GreatHallChandelierLightIntensity", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(greatHallChandIntensityField);
            Assert.Equal(1.65f, Convert.ToSingle(greatHallChandIntensityField!.Constant), precision: 2);

            FieldDefinition? greatHallChandRangeField = skyArenaType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "GreatHallChandelierLightRange", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(greatHallChandRangeField);
            Assert.Equal(12.5f, Convert.ToSingle(greatHallChandRangeField!.Constant), precision: 2);

            MethodDefinition? tuneChandelierMethod = skyArenaType.Methods.FirstOrDefault(m => m.Name == "TuneGreatHallChandelierLighting" && m.HasBody);
            Assert.NotNull(tuneChandelierMethod);
            Assert.True(CallsMethod(tuneChandelierMethod!, "ParticleSystem", "Simulate"), "TuneGreatHallChandelierLighting must pre-warm flames with ParticleSystem.Simulate().");
            Assert.True(CallsMethod(tuneChandelierMethod!, "ParticleSystem", "Play"), "TuneGreatHallChandelierLighting must start flames with ParticleSystem.Play().");
            Assert.Contains("PH_ChandelierWarmSmoke", CollectStringLiterals(tuneChandelierMethod!));

            FieldDefinition? naveBounceIntensityField = skyArenaType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "GreatHallNaveBounceLightIntensity", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(naveBounceIntensityField);
            Assert.Equal(0.28f, Convert.ToSingle(naveBounceIntensityField!.Constant), precision: 2);

            MethodDefinition? spawnPieceMethod = skyArenaType.Methods.FirstOrDefault(m => m.Name == "SpawnSingleArenaPiece" && m.HasBody);
            MethodDefinition? preFuelMethod = skyArenaType.Methods.FirstOrDefault(m => m.Name == "PreFuelArenaFireplace" && m.HasBody);
            MethodDefinition? isFireplacePrefabMethod = skyArenaType.Methods.FirstOrDefault(m => m.Name == "IsPreFueledArenaFireplacePrefab" && m.HasBody);
            Assert.NotNull(spawnPieceMethod);
            Assert.NotNull(preFuelMethod);
            Assert.NotNull(isFireplacePrefabMethod);

            Assert.True(CallsMethod(spawnPieceMethod!, "SkyArenaManager", "PreFuelArenaFireplace"));
            Assert.True(ReferencesField(preFuelMethod!, "ZDOVars", "s_fuel"), "PreFuelArenaFireplace must set ZDOVars.s_fuel.");
            Assert.True(ReferencesField(preFuelMethod!, "Fireplace", "m_startFuel"), "PreFuelArenaFireplace must set Fireplace.m_startFuel.");
            Assert.True(CallsMethod(preFuelMethod!, "Fireplace", "UpdateFireplace"), "PreFuelArenaFireplace must invoke Fireplace.UpdateFireplace().");

            var fireplacePrefabStrings = CollectStringLiterals(isFireplacePrefabMethod!);
            Assert.Contains("hearth", fireplacePrefabStrings);
            Assert.Contains("fire_pit", fireplacePrefabStrings);
            Assert.Contains("piece_brazierceiling01", fireplacePrefabStrings);
            Assert.Contains("piece_brazierfloor01", fireplacePrefabStrings);

            // 2. DEF-04B: PropHuntCustomModelBuilder mounts 8 candle flames + 2.4f/13f warm amber light on ph_iron_chandelier
            TypeDefinition? builderType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.PropHuntCustomModelBuilder");
            Assert.NotNull(builderType);

            FieldDefinition? candleCountField = builderType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "IronChandelierCandleCount", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(candleCountField);
            Assert.Equal(8, Convert.ToInt32(candleCountField!.Constant));

            FieldDefinition? chandIntensityField = builderType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "IronChandelierLightIntensity", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(chandIntensityField);
            Assert.Equal(2.4f, Convert.ToSingle(chandIntensityField!.Constant), precision: 2);

            FieldDefinition? chandRangeField = builderType.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "IronChandelierLightRange", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(chandRangeField);
            Assert.Equal(13f, Convert.ToSingle(chandRangeField!.Constant), precision: 2);

            MethodDefinition? createInstanceMethod = builderType.Methods.FirstOrDefault(m => m.Name == "CreateModelInstance" && m.HasBody);
            MethodDefinition? attachLightsMethod = builderType.Methods.FirstOrDefault(m => m.Name == "AttachIronChandelierCandleFlamesAndLight" && m.HasBody);
            Assert.NotNull(createInstanceMethod);
            Assert.NotNull(attachLightsMethod);
            Assert.True(CallsMethod(createInstanceMethod!, "PropHuntCustomModelBuilder", "AttachIronChandelierCandleFlamesAndLight"));
            Assert.True(CallsMethod(attachLightsMethod!, "GUIManager", "IsHeadless"));

            // 3. DEF-04C: ZERO neon CapeLinen variants (1/cyan-blue, 2/canary-yellow, 3/lime-green) in VikingVisualCloneFactory presets
            TypeDefinition? cloneFactoryType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.VikingVisualCloneFactory");
            Assert.NotNull(cloneFactoryType);

            MethodDefinition? cctor = cloneFactoryType!.Methods.FirstOrDefault(m => m.Name == ".cctor" && m.HasBody);
            Assert.NotNull(cctor);

            var cctorInstrs = cctor!.Body.Instructions;
            int linenCount = 0;
            for (int i = 0; i < cctorInstrs.Count - 1; i++)
            {
                if (cctorInstrs[i].OpCode == OpCodes.Ldstr &&
                    string.Equals(cctorInstrs[i].Operand as string, "CapeLinen", StringComparison.Ordinal))
                {
                    linenCount++;
                    Assert.True(
                        TryReadIntConstant(cctorInstrs[i + 1], out int variant),
                        $"Expected integer variant constant immediately following 'CapeLinen' in VikingVisualCloneFactory..cctor (index {i}).");
                    Assert.True(
                        variant == 0 || variant == 4,
                        $"Banned neon CapeLinen variant '{variant}' found in VikingVisualCloneFactory presets! Only authentic variant 0 (oxblood) and 4 (charcoal) are allowed.");
                }
            }
            Assert.True(linenCount > 0, "Expected at least one authentic CapeLinen preset (variant 0 or 4) in VikingVisualCloneFactory.");

            var cctorStrings = CollectStringLiterals(cctor);
            Assert.Contains("CapeDeerHide", cctorStrings);
            Assert.Contains("CapeWolf", cctorStrings);
            Assert.Contains("CapeTrollHide", cctorStrings);
            Assert.Contains("CapeLox", cctorStrings);

            // 4. DEF-04C: GuessWhoNpcController excludes central hearth (|Z| <= 2.4f) and banquet tables from spawns & wandering
            TypeDefinition? npcType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            Assert.NotNull(npcType);

            FieldDefinition? hearthHalfZField = npcType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "GreatHallHearthExclusionHalfZ", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(hearthHalfZField);
            Assert.Equal(2.4f, Convert.ToSingle(hearthHalfZField!.Constant), precision: 2);

            MethodDefinition? startRoundMethod = npcType.Methods.FirstOrDefault(m => m.Name == "StartRoundServer" && m.HasBody);
            MethodDefinition? navMethod = npcType.Methods.FirstOrDefault(m => m.Name == "ApplyGroundedNpcNavigation" && m.HasBody);
            MethodDefinition? skySnapMethod = npcType.Methods.FirstOrDefault(m => m.Name == "SnapSkyHallNpcsToFloor" && m.HasBody);
            Assert.NotNull(startRoundMethod);
            Assert.NotNull(navMethod);
            Assert.NotNull(skySnapMethod);
            Assert.True(CallsMethod(startRoundMethod!, "GuessWhoNpcController", "IsGreatHallBlockedFootprint"));
            Assert.True(CallsMethod(navMethod!, "GuessWhoNpcController", "PushOutOfGreatHallBlockedFootprint"));
            Assert.True(CallsMethod(skySnapMethod!, "GuessWhoNpcController", "PushOutOfGreatHallBlockedFootprint"));

            // 5. DEF-04D: Radar legend vertical gap >= 6px below circular minimap frame & dynamic sync wired
            TypeDefinition? hudType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntHud");
            Assert.NotNull(hudType);

            FieldDefinition? legendGapField = hudType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "RadarLegendVerticalGapPx", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(legendGapField);
            Assert.True(Convert.ToSingle(legendGapField!.Constant) >= 6f, "RadarLegendVerticalGapPx must be >= 6px.");

            MethodDefinition? hudUpdateMethod = hudType.Methods.FirstOrDefault(m => m.Name == "UpdateHud" && m.HasBody);
            Assert.NotNull(hudUpdateMethod);
            Assert.True(CallsMethod(hudUpdateMethod!, "PropHuntHud", "SyncRadarLegendBelowMinimap"));
            Assert.True(CallsMethod(hudUpdateMethod!, "PropHuntHud", "UpdateDisguiseStatePill"));

            MethodDefinition? syncLegendMethod = hudType.Methods.FirstOrDefault(m => m.Name == "SyncRadarLegendBelowMinimap" && m.HasBody);
            Assert.NotNull(syncLegendMethod);
            Assert.True(CallsMethod(syncLegendMethod!, "PropHuntTacticalRadar", "TryComputeSmallMinimapHudBounds"));

            // 6. R7/R9: Hider Practice cue eliminates duplicate [E] & redundant prefix, Disguised As pill, TopBar charred-oak frame & HotkeyBar prop-morph suppression
            MethodDefinition? formatHudCueMethod = hudType.Methods.FirstOrDefault(m => m.Name == "FormatRoleObjectiveCueForHud" && m.HasBody);
            Assert.NotNull(formatHudCueMethod);
            var formatCueStrings = CollectStringLiterals(formatHudCueMethod!);
            Assert.Contains("press [G] to disguise", formatCueStrings);
            Assert.Contains("HIDER PRACTICE — ", formatCueStrings);

            Assert.True(CallsMethod(hudUpdateMethod!, "PropHuntHud", "UpdateVanillaHotkeyBarVisibility"));

            MethodDefinition? hudDisposeMethod = hudType.Methods.FirstOrDefault(m => m.Name == "Dispose" && m.HasBody);
            Assert.NotNull(hudDisposeMethod);
            Assert.True(CallsMethod(hudDisposeMethod!, "PropHuntHud", "RestoreVanillaHotkeyBar"));

            MethodDefinition? hideAllMethod = hudType.Methods.FirstOrDefault(m => m.Name == "HideAllPanels" && m.HasBody);
            Assert.NotNull(hideAllMethod);
            Assert.True(CallsMethod(hideAllMethod!, "PropHuntHud", "RestoreVanillaHotkeyBar"));

            MethodDefinition? buildGuiMethod = hudType.Methods.FirstOrDefault(m => m.Name == "BuildGui" && m.HasBody);
            Assert.NotNull(buildGuiMethod);
            Assert.True(ReferencesField(buildGuiMethod!, "PropHuntHud", "TopBarCharredOakBgColor"), "PropHuntTopBar must be framed with TopBarCharredOakBgColor.");
            Assert.True(ReferencesField(buildGuiMethod!, "PropHuntHud", "TopBarWarmBronzeBorderColor"), "PropHuntTopBar must be outlined with TopBarWarmBronzeBorderColor.");

            MethodDefinition? formatDisguiseMethod = hudType.Methods.FirstOrDefault(m => m.Name == "FormatDisguisePillLabel" && m.HasBody);
            Assert.NotNull(formatDisguiseMethod);
            var disguisePillStrings = CollectStringLiterals(formatDisguiseMethod!);
            Assert.Contains("Disguised: ", disguisePillStrings);
            Assert.Contains(" (Locked)", disguisePillStrings);
            Assert.True(CallsMethod(formatDisguiseMethod!, "PropHuntHud", "MapPropDisplayNameToEnglish"), "FormatDisguisePillLabel must map internal/Norwegian prefab names to English.");

            MethodDefinition? hudCctor = hudType.Methods.FirstOrDefault(m => m.Name == ".cctor" && m.HasBody);
            Assert.NotNull(hudCctor);
            var hudCctorStrings = CollectStringLiterals(hudCctor!);
            Assert.Contains("stubbe", hudCctorStrings);
            Assert.Contains("Tree Stump", hudCctorStrings);
            Assert.Contains("Beehive", hudCctorStrings);
            Assert.Contains("Wood Chest", hudCctorStrings);
            Assert.Contains("Mead Barrel", hudCctorStrings);
            Assert.Contains("Workbench", hudCctorStrings);

            // 7. R9 Circular Norse Hammered-Bronze Tactical Radar (Bilinear, m_windMarker hide/restore, m_mapSmall backdrop Image disable/restore, hall footprint)
            TypeDefinition? radarType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntTacticalRadar");
            Assert.NotNull(radarType);
            Assert.NotNull(radarType!.Methods.FirstOrDefault(m => m.Name == "ComputeClampedLegendHorizontalOffsets" && m.HasBody));
            Assert.NotNull(radarType.Methods.FirstOrDefault(m => m.Name == "TryComputeSmallMinimapHudBounds" && m.HasBody));

            MethodDefinition? ensureSwapMethod = radarType.Methods.FirstOrDefault(m => m.Name == "EnsureRadarTextureAndSwap" && m.HasBody);
            Assert.NotNull(ensureSwapMethod);
            bool setsBilinear = false;
            var swapInstrs = ensureSwapMethod!.Body.Instructions;
            for (int i = 1; i < swapInstrs.Count; i++)
            {
                if (swapInstrs[i].Operand is MethodReference mr &&
                    string.Equals(mr.Name, "set_filterMode", StringComparison.Ordinal) &&
                    TryReadIntConstant(swapInstrs[i - 1], out int fm) &&
                    fm == 1) // FilterMode.Bilinear == 1
                {
                    setsBilinear = true;
                    break;
                }
            }
            Assert.True(setsBilinear, "PropHuntTacticalRadar must set _radarTex.filterMode = FilterMode.Bilinear (1).");

            MethodDefinition? suppressWindMethod = radarType.Methods.FirstOrDefault(m => m.Name == "SuppressVanillaWindMarker" && m.HasBody);
            MethodDefinition? restoreMapMethod = radarType.Methods.FirstOrDefault(m => m.Name == "RestoreOriginalMap" && m.HasBody);
            MethodDefinition? suppressBackdropMethod = radarType.Methods.FirstOrDefault(m => m.Name == "SuppressVanillaSmallMapBackdropImages" && m.HasBody);
            Assert.NotNull(suppressWindMethod);
            Assert.NotNull(restoreMapMethod);
            Assert.NotNull(suppressBackdropMethod);
            Assert.True(ReferencesField(suppressWindMethod!, "Minimap", "m_windMarker"), "SuppressVanillaWindMarker must hide Minimap.m_windMarker.");
            Assert.True(ReferencesField(restoreMapMethod!, "Minimap", "m_windMarker"), "RestoreOriginalMap must restore Minimap.m_windMarker.");
            Assert.True(ReferencesField(suppressBackdropMethod!, "Minimap", "m_mapSmall"), "SuppressVanillaSmallMapBackdropImages must scan Minimap.m_mapSmall.");
        }

        [Fact]
        public void VikingGreatHall_R7SealedEavesAndGables_DoubleEaveCourseAndZeroCoLocation()
        {
            string bpPath = Path.Combine(
                FindRepoRoot(),
                "src",
                "ValheimPropHunt",
                "Arena",
                "DefaultArenas",
                "VikingGreatHall.blueprint");
            BlueprintDefinition def = BlueprintParser.ParseFile(bpPath);

            // Both North (+11) and South (-11) side walls have sealed wood_wall_half courses at Y=8, Y=9, and Y=9.75 across X=-14..14
            for (int x = -14; x <= 14; x += 2)
            {
                foreach (float z in new[] { -11f, 11f })
                {
                    Assert.Contains(def.Pieces, p =>
                        string.Equals(p.Prefab, "wood_wall_half", StringComparison.OrdinalIgnoreCase) &&
                        Math.Abs(p.Position.X - x) < 0.05f &&
                        Math.Abs(p.Position.Y - 8f) < 0.05f &&
                        Math.Abs(p.Position.Z - z) < 0.05f);
                    Assert.Contains(def.Pieces, p =>
                        string.Equals(p.Prefab, "wood_wall_half", StringComparison.OrdinalIgnoreCase) &&
                        Math.Abs(p.Position.X - x) < 0.05f &&
                        Math.Abs(p.Position.Y - 9f) < 0.05f &&
                        Math.Abs(p.Position.Z - z) < 0.05f);
                    Assert.Contains(def.Pieces, p =>
                        string.Equals(p.Prefab, "wood_wall_half", StringComparison.OrdinalIgnoreCase) &&
                        Math.Abs(p.Position.X - x) < 0.05f &&
                        Math.Abs(p.Position.Y - 9.75f) < 0.05f &&
                        Math.Abs(p.Position.Z - z) < 0.05f);
                }
            }

            // R8 outer-offset backup seal curtain at Z=+/-11.14 and X=+/-15.14 seals every seam from Y=7.5 to Y=10.25+ without co-location
            Assert.True(
                def.Pieces.Count(p =>
                    string.Equals(p.Prefab, "wood_wall_half", StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs(Math.Abs(p.Position.Z) - 11.14f) < 0.02f) >= 120,
                "Expected >= 120 outer-offset eave backup curtain pieces at Z=+/-11.14.");
            Assert.True(
                def.Pieces.Count(p =>
                    string.Equals(p.Prefab, "wood_wall_half", StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs(Math.Abs(p.Position.X) - 15.14f) < 0.02f) >= 100,
                "Expected >= 100 outer-offset gable backup curtain pieces at X=+/-15.14.");

            // Both East (+15) and West (-15) gables have full 1m wood_wall_half coverage across every Z bay
            foreach (float gableX in new[] { -15f, 15f })
            {
                var gableHalfWalls = def.Pieces
                    .Where(p => string.Equals(p.Prefab, "wood_wall_half", StringComparison.OrdinalIgnoreCase) &&
                                Math.Abs(p.Position.X - gableX) < 0.05f &&
                                p.Position.Y >= 8f)
                    .ToList();
                Assert.True(gableHalfWalls.Count >= 40, $"Expected >= 40 gable wood_wall_half pieces at X={gableX}, found {gableHalfWalls.Count}.");
            }
        }

        [Fact]
        public void Round11VanillaAssetsInteractionsVillagerParityAndSmartAiTests()
        {
            // 1. Catalog pins preserved + BiomeAndFeastHallVanillaProps populated + wall/ceiling prefabs blocked
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.Equal(14, PropCatalog.NaturalOpenWorldProps.Count);
            Assert.True(PropCatalog.BiomeAndFeastHallVanillaProps.Count >= 30, "Expected >= 30 authentic Valheim 1.0 biome/feast-hall vanilla props.");

            string[] requiredVanillaAssets =
            {
                "piece_throne01", "piece_throne02", "armor_stand", "piece_cauldron", "piece_cookingstation",
                "rug_deer", "rug_wolf", "rug_lox", "treasure_chest_stone", "piece_jackoturnip",
                "Beech_small2", "Birch1", "Bush01", "Bush02_en", "Pickable_Flint", "Beech_log", "Birch_log",
                "dvergrprops_crate", "dvergrprops_barrel", "dvergrprops_stool", "dvergrprops_chair",
                "dvergrprops_table", "dvergrprops_lantern_standing", "piece_blackmarble_bench",
                "piece_blackmarble_throne", "piece_wisplight", "piece_magetable",
                "goblin_totemholder", "goblin_bed", "piece_pot1", "piece_pot2", "piece_pot3"
            };
            foreach (string asset in requiredVanillaAssets)
            {
                Assert.Contains(PropCatalog.BiomeAndFeastHallVanillaProps, p =>
                    string.Equals(p.PrefabName, asset, StringComparison.Ordinal));
            }

            Assert.False(PropCatalog.IsSafeDynamicVillagePropNameAndBounds("piece_banner01", 2.0f, 0.15f, false, false));
            Assert.False(PropCatalog.IsSafeDynamicVillagePropNameAndBounds("piece_walltorch", 0.9f, 0.25f, false, false));
            Assert.False(PropCatalog.IsSafeDynamicVillagePropNameAndBounds("piece_brazierceiling01", 1.1f, 0.45f, false, false));
            Assert.False(PropCatalog.IsSafeDynamicVillagePropNameAndBounds("Sign", 0.8f, 0.15f, false, false));

            // Biome-specific open-world camp prop pools
            string[] meadowsPool = GroundedArenaLocator.GetOpenWorldCampPropPrefabsForArena("OpenWorldMeadows", GroundedBiomeKind.Meadows);
            string[] blackForestPool = GroundedArenaLocator.GetOpenWorldCampPropPrefabsForArena("OpenWorldBlackForest", GroundedBiomeKind.BlackForest);
            string[] plainsPool = GroundedArenaLocator.GetOpenWorldCampPropPrefabsForArena("OpenWorldPlains", GroundedBiomeKind.Plains);
            Assert.Contains("Cart", meadowsPool);
            Assert.Contains("fermenter", meadowsPool);
            Assert.Contains("BlueberryBush", blackForestPool);
            Assert.Contains("smelter", blackForestPool);
            Assert.Contains("goblin_totemholder", plainsPool);
            Assert.Contains("CloudberryBush", plainsPool);

            // 2. Static Mono.Cecil audit of compiled ValheimPropHunt.dll
            using var modAssembly = LoadModAssembly();

            // 2a. PropWhitelist merges BiomeAndFeastHallVanillaProps
            TypeDefinition? whitelistType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropWhitelist");
            Assert.NotNull(whitelistType);
            MethodDefinition? whitelistInit = whitelistType!.Methods.FirstOrDefault(m => m.Name == "Initialize" && m.HasBody);
            Assert.NotNull(whitelistInit);
            Assert.True(
                ReferencesField(whitelistInit!, "PropCatalog", "BiomeAndFeastHallVanillaProps"),
                "PropWhitelist.Initialize must merge PropCatalog.BiomeAndFeastHallVanillaProps.");

            // 2b. DvergrWardBellInteractable allowed in InteractPatch.Prefix AND preserved in HoverSpoofPatches
            TypeDefinition? orbitCamType = modAssembly.MainModule.GetType("ValheimPropHunt.Camera.PropOrbitCameraPatches");
            Assert.NotNull(orbitCamType);
            TypeDefinition? interactPatchType = orbitCamType!.NestedTypes.FirstOrDefault(t => t.Name == "InteractPatch");
            Assert.NotNull(interactPatchType);
            MethodDefinition? interactPrefix = interactPatchType!.Methods.FirstOrDefault(m => m.Name == "Prefix" && m.HasBody);
            Assert.NotNull(interactPrefix);
            bool allowsWardBell = interactPrefix!.Body.Instructions.Any(i =>
                i.Operand is MethodReference mr &&
                mr.Name == "GetComponentInParent" &&
                mr is GenericInstanceMethod gim &&
                gim.GenericArguments.Any(a => a.Name == "DvergrWardBellInteractable"));
            Assert.True(allowsWardBell, "PropOrbitCameraPatches.InteractPatch.Prefix must allow DvergrWardBellInteractable.");

            // 2c. 3D Reticle Prop Highlight & cleanup in PropSampler + HoverSpoofPatches
            TypeDefinition? samplerType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.PropSampler");
            Assert.NotNull(samplerType);
            MethodDefinition? updateHighlight = samplerType!.Methods.FirstOrDefault(m => m.Name == "UpdateReticlePropHighlight" && m.HasBody);
            MethodDefinition? clearHighlight = samplerType.Methods.FirstOrDefault(m => m.Name == "ClearReticlePropHighlight" && m.HasBody);
            MethodDefinition? resetCooldown = samplerType.Methods.FirstOrDefault(m => m.Name == "ResetCooldown" && m.HasBody);
            Assert.NotNull(updateHighlight);
            Assert.NotNull(clearHighlight);
            Assert.NotNull(resetCooldown);
            Assert.True(CallsMethod(updateHighlight!, "GUIManager", "IsHeadless"), "UpdateReticlePropHighlight must gate on GUIManager.IsHeadless().");
            Assert.True(CallsMethod(resetCooldown!, "PropSampler", "ClearReticlePropHighlight"), "PropSampler.ResetCooldown must clear 3D reticle highlight.");

            TypeDefinition? hoverSpoofType = modAssembly.MainModule.GetType("ValheimPropHunt.Stealth.HoverSpoofPatches");
            Assert.NotNull(hoverSpoofType);
            MethodDefinition? crosshairPostfix = hoverSpoofType!.Methods.FirstOrDefault(m => m.Name == "Hud_UpdateCrosshair_Postfix" && m.HasBody);
            MethodDefinition? clearAllSpoofs = hoverSpoofType.Methods.FirstOrDefault(m => m.Name == "ClearAllSpoofProxies" && m.HasBody);
            Assert.NotNull(crosshairPostfix);
            Assert.NotNull(clearAllSpoofs);
            Assert.True(CallsMethod(crosshairPostfix!, "PropSampler", "UpdateReticlePropHighlight"));
            Assert.True(CallsMethod(crosshairPostfix!, "PropSampler", "ClearReticlePropHighlight"));
            Assert.True(CallsMethod(clearAllSpoofs!, "PropSampler", "ClearReticlePropHighlight"));

            // 2d. Guess Who footstep/breath suppression in StealthLeakPatches.ShouldSuppressWorldLeaks
            TypeDefinition? stealthType = modAssembly.MainModule.GetType("ValheimPropHunt.Stealth.StealthLeakPatches");
            Assert.NotNull(stealthType);
            MethodDefinition? suppressLeaks = stealthType!.Methods.FirstOrDefault(m => m.Name == "ShouldSuppressWorldLeaks" && m.HasBody);
            Assert.NotNull(suppressLeaks);
            Assert.True(
                CallsMethod(suppressLeaks!, "PropHuntState", "TryGetGuessWhoVariant"),
                "StealthLeakPatches.ShouldSuppressWorldLeaks must suppress Guess Who Hider footsteps/breath.");

            // 2e. Cape parity across Human Hiders (DisguiseVisualController), AI Hider Bots (PropHuntBotController), and Crowd NPCs (GuessWhoNpcController)
            TypeDefinition? disguiseVisType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.DisguiseVisualController");
            TypeDefinition? botCtrlType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.PropHuntBotController");
            TypeDefinition? gwNpcType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            Assert.NotNull(disguiseVisType);
            Assert.NotNull(botCtrlType);
            Assert.NotNull(gwNpcType);

            MethodDefinition? applyGwHuman = disguiseVisType!.Methods.FirstOrDefault(m => m.Name == "ApplyGuessWhoVariantVisual" && m.HasBody);
            MethodDefinition? createBotHider = botCtrlType!.Methods.FirstOrDefault(m => m.Name == "CreateClientHiderBotVisual" && m.HasBody);
            MethodDefinition? syncGwNpc = gwNpcType!.Methods.FirstOrDefault(m => m.Name == "ApplyNpcSyncClient" && m.HasBody);
            Assert.NotNull(applyGwHuman);
            Assert.NotNull(createBotHider);
            Assert.NotNull(syncGwNpc);
            Assert.True(CallsMethod(applyGwHuman!, "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"), "Human Guess Who Hiders must use ApplyGuessWhoNpcCapeOverride for cape parity.");
            Assert.True(CallsMethod(createBotHider!, "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"), "AI Guess Who Hider Bots must use ApplyGuessWhoNpcCapeOverride for cape parity.");
            Assert.True(CallsMethod(syncGwNpc!, "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"), "Guess Who Crowd NPCs must use ApplyGuessWhoNpcCapeOverride for cape parity.");

            // 2f. SpoofedPropHoverable attached to client AI Hider Bot prop visuals
            MethodDefinition? attachBotHover = botCtrlType.Methods.FirstOrDefault(m => m.Name == "AttachBotPropHoverCollider" && m.HasBody);
            Assert.NotNull(attachBotHover);
            Assert.True(CallsMethod(createBotHider!, "PropHuntBotController", "AttachBotPropHoverCollider"));
            bool attachesSpoofHover = attachBotHover!.Body.Instructions.Any(i =>
                i.Operand is MethodReference mr &&
                mr.Name == "AddComponent" &&
                mr is GenericInstanceMethod gim &&
                gim.GenericArguments.Any(a => a.Name == "SpoofedPropHoverable"));
            Assert.True(attachesSpoofHover, "AI Hider Bot prop visuals must attach SpoofedPropHoverable.");

            // 2g. Great Hall CustomArenaPropProxy implements all 3 Valheim 1.0 Hoverable methods
            TypeDefinition? skyArenaType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.SkyArenaManager");
            Assert.NotNull(skyArenaType);
            TypeDefinition? customProxyType = skyArenaType!.NestedTypes.FirstOrDefault(t => t.Name == "CustomArenaPropProxy");
            Assert.NotNull(customProxyType);
            Assert.Contains(customProxyType!.Methods, m => m.Name == "GetHoverText");
            Assert.Contains(customProxyType.Methods, m => m.Name == "GetHoverName");
            Assert.Contains(customProxyType.Methods, m => m.Name == "GetHoverOffset");

            MethodDefinition? mirageMatMethod = skyArenaType.Methods.FirstOrDefault(m => m.Name == "GetOrCreateMirageGhostMaterial" && m.HasBody);
            Assert.NotNull(mirageMatMethod);
            Assert.Contains("Particles/Standard Unlit", CollectStringLiterals(mirageMatMethod!));
        }

        private static bool ReferencesField(MethodDefinition method, string declaringTypeName, string fieldName)
        {
            if (!method.HasBody)
            {
                return false;
            }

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

        private static bool TryReadIntConstant(Instruction instr, out int value)
        {
            switch (instr.OpCode.Code)
            {
                case Code.Ldc_I4_0: value = 0; return true;
                case Code.Ldc_I4_1: value = 1; return true;
                case Code.Ldc_I4_2: value = 2; return true;
                case Code.Ldc_I4_3: value = 3; return true;
                case Code.Ldc_I4_4: value = 4; return true;
                case Code.Ldc_I4_5: value = 5; return true;
                case Code.Ldc_I4_6: value = 6; return true;
                case Code.Ldc_I4_7: value = 7; return true;
                case Code.Ldc_I4_8: value = 8; return true;
                case Code.Ldc_I4_M1: value = -1; return true;
                case Code.Ldc_I4_S: value = Convert.ToInt32(instr.Operand); return true;
                case Code.Ldc_I4: value = Convert.ToInt32(instr.Operand); return true;
                default: value = 0; return false;
            }
        }

        private static bool CallsMethod(MethodDefinition method, string declaringTypeName, string methodName)
        {
            if (!method.HasBody)
            {
                return false;
            }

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
            if (!method.HasBody)
            {
                return result;
            }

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
    }
}
