#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    /// <summary>
    /// Phase-3 v1.7.0 Mono.Cecil 0.11.6 static audits covering:
    /// - VikingVisualCloneFactory Valheim 1.0 Animator hashes ("onGround", "swing_longsword0", zero "onground")
    /// - PropHuntIconAtlas headless gating (GUIManager.IsHeadless), safe texture/sprite flags,
    ///   34-icon catalog coverage, Dispose teardown, and HUD/Menu wiring
    /// - Zero writes to ItemDrop.ItemData.SharedData.m_icons across ValheimPropHunt.dll
    /// - Zero "clap" / "emote_clap" strings and exact 12-hotkey ConfigEntry&lt;KeyCode&gt; count
    /// </summary>
    public class ExpansionsV17Tests
    {
        [Fact]
        public void CecilAudit_VikingVisualCloneFactory_HashesExactValheim10OnGroundAndSwingLongsword0()
        {
            using var modAssembly = LoadModAssembly();

            // 1. Entire compiled assembly MUST have ZERO lowercase "onground" typos.
            var typoLocations = new List<string>();
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.OpCode == OpCodes.Ldstr &&
                            instr.Operand is string s &&
                            string.Equals(s, "onground", StringComparison.Ordinal))
                        {
                            typoLocations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4}");
                        }
                    }
                }
            }

            Assert.True(
                typoLocations.Count == 0,
                "Found buggy lowercase \"onground\" Animator string literal(s) in ValheimPropHunt.dll:\n" +
                string.Join("\n", typoLocations));

            // 2. VikingVisualCloneFactory must hash exact "onGround" and "swing_longsword0" (never bare "swing_longsword").
            TypeDefinition? factoryType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.VikingVisualCloneFactory");
            Assert.NotNull(factoryType);

            var factoryStrings = new HashSet<string>(StringComparer.Ordinal);
            foreach (MethodDefinition method in factoryType!.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                foreach (Instruction instr in method.Body.Instructions)
                {
                    if (instr.OpCode == OpCodes.Ldstr && instr.Operand is string literal)
                    {
                        factoryStrings.Add(literal);
                    }
                }
            }

            Assert.Contains("onGround", factoryStrings);
            Assert.Contains("swing_longsword0", factoryStrings);
            Assert.DoesNotContain("onground", factoryStrings);
            Assert.DoesNotContain("swing_longsword", factoryStrings);
        }

        [Fact]
        public void CecilAudit_CompiledAssembly_NeverReferencesInvalidClapEmote()
        {
            using var modAssembly = LoadModAssembly();

            var violations = new List<string>();
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.OpCode == OpCodes.Ldstr && instr.Operand is string literal)
                        {
                            if (string.Equals(literal, "clap", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(literal, "emote_clap", StringComparison.OrdinalIgnoreCase))
                            {
                                violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4}: \"{literal}\"");
                            }
                        }
                    }
                }
            }

            Assert.True(
                violations.Count == 0,
                "Valheim 1.0 does not have a \"clap\" emote. Forbidden literals found:\n" +
                string.Join("\n", violations));
        }

        [Fact]
        public void CecilAudit_PropHuntIconAtlas_GatesGpuAllocationsBehindIsHeadlessAndSetsSafeFlags()
        {
            using var modAssembly = LoadModAssembly();

            TypeDefinition? atlasType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntIconAtlas");
            Assert.NotNull(atlasType);

            int gpuAllocMethodCount = 0;
            bool setsHideAndDontSave = false;
            bool setsBilinearFilter = false;
            bool setsClampWrap = false;
            bool callsSpriteCreateFullRect = false;

            foreach (MethodDefinition method in atlasType!.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                var instrs = method.Body.Instructions;
                int firstHeadlessCheckIdx = -1;
                int firstGpuAllocIdx = -1;

                for (int i = 0; i < instrs.Count; i++)
                {
                    Instruction instr = instrs[i];
                    if (instr.Operand is not MethodReference mr)
                    {
                        continue;
                    }

                    if (string.Equals(mr.DeclaringType?.Name, "GUIManager", StringComparison.Ordinal) &&
                        string.Equals(mr.Name, "IsHeadless", StringComparison.Ordinal))
                    {
                        if (firstHeadlessCheckIdx < 0)
                        {
                            firstHeadlessCheckIdx = i;
                        }
                    }

                    bool isTexture2DCtor =
                        instr.OpCode == OpCodes.Newobj &&
                        string.Equals(mr.DeclaringType?.Name, "Texture2D", StringComparison.Ordinal) &&
                        string.Equals(mr.Name, ".ctor", StringComparison.Ordinal);

                    bool isSpriteCreate =
                        string.Equals(mr.DeclaringType?.Name, "Sprite", StringComparison.Ordinal) &&
                        string.Equals(mr.Name, "Create", StringComparison.Ordinal);

                    if (isTexture2DCtor || isSpriteCreate)
                    {
                        if (firstGpuAllocIdx < 0)
                        {
                            firstGpuAllocIdx = i;
                        }

                        if (isSpriteCreate && mr.Parameters.Count >= 6 &&
                            string.Equals(mr.Parameters[5].ParameterType.Name, "SpriteMeshType", StringComparison.Ordinal))
                        {
                            // SpriteMeshType.FullRect == 0
                            if (i > 0 && TryReadInt32Constant(instrs[i - 1], out int meshType) && meshType == 0)
                            {
                                callsSpriteCreateFullRect = true;
                            }
                        }
                    }

                    if (string.Equals(mr.Name, "set_hideFlags", StringComparison.Ordinal) &&
                        i > 0 && TryReadInt32Constant(instrs[i - 1], out int hideFlags) && hideFlags == 61) // HideFlags.HideAndDontSave == 61
                    {
                        setsHideAndDontSave = true;
                    }

                    if (string.Equals(mr.Name, "set_filterMode", StringComparison.Ordinal) &&
                        i > 0 && TryReadInt32Constant(instrs[i - 1], out int filterMode) && filterMode == 1) // FilterMode.Bilinear == 1
                    {
                        setsBilinearFilter = true;
                    }

                    if (string.Equals(mr.Name, "set_wrapMode", StringComparison.Ordinal) &&
                        i > 0 && TryReadInt32Constant(instrs[i - 1], out int wrapMode) && wrapMode == 1) // TextureWrapMode.Clamp == 1
                    {
                        setsClampWrap = true;
                    }
                }

                if (firstGpuAllocIdx >= 0)
                {
                    gpuAllocMethodCount++;
                    Assert.True(
                        firstHeadlessCheckIdx >= 0 && firstHeadlessCheckIdx < firstGpuAllocIdx,
                        $"{atlasType.FullName}.{method.Name} allocates Texture2D/Sprite at IL index {firstGpuAllocIdx} without an earlier GUIManager.IsHeadless() guard.");
                }
            }

            Assert.True(gpuAllocMethodCount > 0, "Expected PropHuntIconAtlas to contain Texture2D/Sprite.Create allocation method(s).");
            Assert.True(setsHideAndDontSave, "PropHuntIconAtlas must set HideFlags.HideAndDontSave (61) on Texture2D and Sprites.");
            Assert.True(setsBilinearFilter, "PropHuntIconAtlas must set FilterMode.Bilinear (1) on atlas Texture2D.");
            Assert.True(setsClampWrap, "PropHuntIconAtlas must set TextureWrapMode.Clamp (1) on atlas Texture2D.");
            Assert.True(callsSpriteCreateFullRect, "PropHuntIconAtlas must create Sprites with SpriteMeshType.FullRect (0).");

            // Ensure EnsureInitialized and GetSprite also guard with GUIManager.IsHeadless()
            foreach (string requiredGuardedMethod in new[] { "EnsureInitialized", "GetSprite", "BuildAtlas" })
            {
                MethodDefinition? m = atlasType.Methods.FirstOrDefault(x =>
                    string.Equals(x.Name, requiredGuardedMethod, StringComparison.Ordinal) && x.HasBody);
                Assert.NotNull(m);
                bool checksHeadless = m!.Body.Instructions.Any(instr =>
                    instr.Operand is MethodReference mr &&
                    string.Equals(mr.DeclaringType?.Name, "GUIManager", StringComparison.Ordinal) &&
                    string.Equals(mr.Name, "IsHeadless", StringComparison.Ordinal));
                Assert.True(checksHeadless, $"PropHuntIconAtlas.{requiredGuardedMethod} must check GUIManager.IsHeadless().");
            }

            // Ensure Dispose exists and destroys Unity objects
            MethodDefinition? disposeMethod = atlasType.Methods.FirstOrDefault(x =>
                string.Equals(x.Name, "Dispose", StringComparison.Ordinal) && x.IsStatic && x.HasBody);
            Assert.NotNull(disposeMethod);
            bool destroysObjects = disposeMethod!.Body.Instructions.Any(instr =>
                instr.Operand is MethodReference mr &&
                string.Equals(mr.DeclaringType?.FullName, "UnityEngine.Object", StringComparison.Ordinal) &&
                string.Equals(mr.Name, "Destroy", StringComparison.Ordinal));
            Assert.True(destroysObjects, "PropHuntIconAtlas.Dispose() must destroy allocated Texture2D and Sprite instances.");
        }

        [Fact]
        public void CecilAudit_CompiledAssembly_NeverMutatesItemDataSharedIcons()
        {
            using var modAssembly = LoadModAssembly();

            var violations = new List<string>();
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.Operand is not FieldReference fr)
                        {
                            continue;
                        }

                        if (!string.Equals(fr.Name, "m_icons", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        bool isSharedData = fr.DeclaringType != null &&
                                            fr.DeclaringType.FullName.Contains("SharedData", StringComparison.Ordinal);
                        if (!isSharedData)
                        {
                            continue;
                        }

                        // Writing to m_icons (stfld / ldflda) or storing into the m_icons array (stelem) mutates shared vanilla ObjectDB templates!
                        if (instr.OpCode == OpCodes.Stfld || instr.OpCode == OpCodes.Ldflda)
                        {
                            violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4} ({instr.OpCode} {fr.FullName})");
                        }
                        else if (instr.OpCode == OpCodes.Ldfld)
                        {
                            // Also guard against ldfld m_icons followed by stelem_ref array mutation
                            int idx = method.Body.Instructions.IndexOf(instr);
                            for (int j = idx + 1; j < Math.Min(method.Body.Instructions.Count, idx + 8); j++)
                            {
                                if (method.Body.Instructions[j].OpCode == OpCodes.Stelem_Ref)
                                {
                                    violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4} (mutates element of {fr.FullName})");
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            Assert.True(
                violations.Count == 0,
                "CRITICAL: Never mutate ItemData.m_shared.m_icons on cloned vanilla ObjectDB items! Violations:\n" +
                string.Join("\n", violations));
        }

        [Fact]
        public void CecilAudit_PropHuntIconAtlas_MetadataConstantsAndAll34UniqueIconKeysAreComplete()
        {
            using var modAssembly = LoadModAssembly();

            TypeDefinition? atlasType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntIconAtlas");
            Assert.NotNull(atlasType);

            Assert.Equal(64, ReadIntConstant(atlasType!, "IconSizePx"));
            Assert.Equal(4, ReadIntConstant(atlasType!, "SsaaFactor"));
            Assert.Equal(9, ReadIntConstant(atlasType!, "AbilityIconCount"));
            Assert.Equal(12, ReadIntConstant(atlasType!, "MatchModeIconCount"));
            Assert.Equal(4, ReadIntConstant(atlasType!, "SeekerKitIconCount"));
            Assert.Equal(2, ReadIntConstant(atlasType!, "SeekerUtilityIconCount"));
            Assert.Equal(7, ReadIntConstant(atlasType!, "RadarLegendIconCount"));
            Assert.Equal(34, ReadIntConstant(atlasType!, "TotalIconCount"));
            Assert.Equal(Enum.GetValues(typeof(MatchMode)).Length, ReadIntConstant(atlasType!, "MatchModeIconCount"));
            Assert.Equal(Enum.GetValues(typeof(SeekerLoadoutClass)).Length, ReadIntConstant(atlasType!, "SeekerKitIconCount"));
            Assert.Equal(Enum.GetValues(typeof(SeekerUtilityType)).Length, ReadIntConstant(atlasType!, "SeekerUtilityIconCount"));

            // Verify GetIconKeyCount() method signature
            MethodDefinition? countMethod = atlasType!.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, "GetIconKeyCount", StringComparison.Ordinal) &&
                m.IsPublic &&
                m.IsStatic &&
                m.Parameters.Count == 0 &&
                string.Equals(m.ReturnType.FullName, "System.Int32", StringComparison.Ordinal));
            Assert.NotNull(countMethod);

            // Verify all 34 Key* string constants are non-empty, unique, and match category counts
            var keyFields = atlasType.Fields
                .Where(f => f.HasConstant && f.Name.StartsWith("Key", StringComparison.Ordinal) && f.Constant is string)
                .ToList();

            Assert.Equal(34, keyFields.Count);

            var uniqueKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (FieldDefinition f in keyFields)
            {
                string key = (string)f.Constant;
                Assert.False(string.IsNullOrWhiteSpace(key), $"Empty icon key on field {f.Name}.");
                Assert.True(uniqueKeys.Add(key), $"Duplicate icon key '{key}' on field {f.Name}.");
            }

            Assert.Equal(9, uniqueKeys.Count(k => k.StartsWith("ability_", StringComparison.Ordinal)));
            Assert.Equal(12, uniqueKeys.Count(k => k.StartsWith("mode_", StringComparison.Ordinal)));
            Assert.Equal(4, uniqueKeys.Count(k => k.StartsWith("kit_", StringComparison.Ordinal)));
            Assert.Equal(2, uniqueKeys.Count(k => k.StartsWith("util_", StringComparison.Ordinal)));
            Assert.Equal(7, uniqueKeys.Count(k => k.StartsWith("radar_", StringComparison.Ordinal)));
        }

        [Fact]
        public void CecilAudit_PropHuntHudAndMenuPanel_WirePropHuntIconAtlasAndDisposeCleanly()
        {
            using var modAssembly = LoadModAssembly();

            TypeDefinition? hudType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntHud");
            TypeDefinition? menuType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntMenuPanel");
            Assert.NotNull(hudType);
            Assert.NotNull(menuType);

            MethodDefinition? hudDispose = hudType!.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, "Dispose", StringComparison.Ordinal) && m.HasBody);
            Assert.NotNull(hudDispose);

            bool hudCallsAtlasDispose = hudDispose!.Body.Instructions.Any(instr =>
                instr.Operand is MethodReference mr &&
                string.Equals(mr.DeclaringType?.Name, "PropHuntIconAtlas", StringComparison.Ordinal) &&
                string.Equals(mr.Name, "Dispose", StringComparison.Ordinal));
            Assert.True(hudCallsAtlasDispose, "PropHuntHud.Dispose() must invoke PropHuntIconAtlas.Dispose().");

            var hudAtlasCalls = CollectCalledMethodNames(hudType, "PropHuntIconAtlas");
            Assert.Contains("GetModeSprite", hudAtlasCalls);
            Assert.Contains("GetRadarLegendSprite", hudAtlasCalls);
            Assert.Contains("GetSprite", hudAtlasCalls);

            var menuAtlasCalls = CollectCalledMethodNames(menuType!, "PropHuntIconAtlas");
            Assert.Contains("GetModeSprite", menuAtlasCalls);
            Assert.Contains("GetKitSprite", menuAtlasCalls);
            Assert.Contains("GetUtilitySprite", menuAtlasCalls);
        }

        [Fact]
        public void CecilAudit_OverhaulPhInvariants_PartyHubToastSuppressionVillagerEmoteHygieneAndRadarPinHiding()
        {
            using var modAssembly = LoadModAssembly();

            // 1. PropHuntHud.UpdateLobbyOnboardingToast suppresses standalone toast when PartyHub is installed
            TypeDefinition? hudType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntHud");
            Assert.NotNull(hudType);
            MethodDefinition? toastMethod = hudType!.Methods.FirstOrDefault(m => m.Name == "UpdateLobbyOnboardingToast" && m.HasBody);
            Assert.NotNull(toastMethod);
            bool checksPartyHubGuid = toastMethod!.Body.Instructions.Any(i =>
                i.OpCode == OpCodes.Ldstr &&
                i.Operand is string s &&
                string.Equals(s, "com.nharder.valheimpartyhub", StringComparison.Ordinal));
            Assert.True(checksPartyHubGuid, "PropHuntHud.UpdateLobbyOnboardingToast must check Chainloader.PluginInfos for 'com.nharder.valheimpartyhub'.");

            // 2. GuessWhoNpcController never triggers floor-lying emote_relax or emote_rest
            TypeDefinition? npcType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            Assert.NotNull(npcType);
            var npcStrings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MethodDefinition method in npcType!.Methods)
            {
                if (!method.HasBody) continue;
                foreach (Instruction instr in method.Body.Instructions)
                {
                    if (instr.OpCode == OpCodes.Ldstr && instr.Operand is string s)
                    {
                        npcStrings.Add(s);
                    }
                }
            }

            Assert.DoesNotContain("emote_relax", npcStrings);
            Assert.DoesNotContain("emote_rest", npcStrings);
            Assert.Contains("emote_cheer", npcStrings);
            Assert.Contains("emote_wave", npcStrings);
            Assert.Contains("emote_toast", npcStrings);
            Assert.Contains("emote_point", npcStrings);
            Assert.Contains("emote_thumbsup", npcStrings);
            Assert.Contains("emote_challenge", npcStrings);

            // 3. PropHuntTacticalRadar hides and restores Minimap.m_pinRootSmall & m_pinNameRootSmall
            TypeDefinition? radarType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntTacticalRadar");
            Assert.NotNull(radarType);
            var referencedMinimapFields = new HashSet<string>(StringComparer.Ordinal);
            foreach (TypeDefinition t in WalkType(radarType!))
            {
                foreach (MethodDefinition method in t.Methods)
                {
                    if (!method.HasBody) continue;
                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.Operand is FieldReference fr &&
                            string.Equals(fr.DeclaringType?.Name, "Minimap", StringComparison.Ordinal))
                        {
                            referencedMinimapFields.Add(fr.Name);
                        }
                    }
                }
            }

            Assert.Contains("m_pinRootSmall", referencedMinimapFields);
            Assert.Contains("m_pinNameRootSmall", referencedMinimapFields);
        }

        [Fact]
        public void CecilAudit_ZeroNewHotkeys_Exactly12ConfigKeyCodeBindings()
        {
            using var modAssembly = LoadModAssembly();

            int keyCodeConfigPropCount = 0;
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (PropertyDefinition prop in type.Properties)
                {
                    if (prop.PropertyType is GenericInstanceType git &&
                        string.Equals(git.ElementType.Name, "ConfigEntry`1", StringComparison.Ordinal) &&
                        git.GenericArguments.Count == 1 &&
                        string.Equals(git.GenericArguments[0].Name, "KeyCode", StringComparison.Ordinal))
                    {
                        keyCodeConfigPropCount++;
                    }
                }
            }

            Assert.Equal(12, keyCodeConfigPropCount);
        }

        private static HashSet<string> CollectCalledMethodNames(TypeDefinition type, string targetDeclaringTypeName)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (MethodDefinition method in type.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                foreach (Instruction instr in method.Body.Instructions)
                {
                    if (instr.Operand is MethodReference mr &&
                        string.Equals(mr.DeclaringType?.Name, targetDeclaringTypeName, StringComparison.Ordinal))
                    {
                        names.Add(mr.Name);
                    }
                }
            }

            return names;
        }

        private static int ReadIntConstant(TypeDefinition type, string fieldName)
        {
            FieldDefinition? field = type.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, fieldName, StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(field);
            return Convert.ToInt32(field!.Constant);
        }

        private static bool TryReadInt32Constant(Instruction instr, out int value)
        {
            value = 0;
            if (instr.OpCode == OpCodes.Ldc_I4_M1) { value = -1; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_0) { value = 0; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_1) { value = 1; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_2) { value = 2; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_3) { value = 3; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_4) { value = 4; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_5) { value = 5; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_6) { value = 6; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_7) { value = 7; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_8) { value = 8; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4_S && instr.Operand is sbyte sb) { value = sb; return true; }
            if (instr.OpCode == OpCodes.Ldc_I4 && instr.Operand is int i) { value = i; return true; }
            return false;
        }

        private static IEnumerable<TypeDefinition> CollectAllTypes(ModuleDefinition module)
        {
            foreach (TypeDefinition t in module.Types)
            {
                foreach (TypeDefinition nested in WalkType(t))
                {
                    yield return nested;
                }
            }
        }

        private static IEnumerable<TypeDefinition> WalkType(TypeDefinition type)
        {
            yield return type;
            foreach (TypeDefinition nested in type.NestedTypes)
            {
                foreach (TypeDefinition child in WalkType(nested))
                {
                    yield return child;
                }
            }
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

            throw new DirectoryNotFoundException("Could not locate ValheimPropHunt.sln walking up from test directory.");
        }
    }
}
