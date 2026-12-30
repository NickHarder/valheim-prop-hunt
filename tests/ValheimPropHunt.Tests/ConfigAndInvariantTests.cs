#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class ConfigAndInvariantTests
    {
        [Fact]
        public void PropHuntConfig_DefaultArenaCoordinates_AreInsideWorldRadiusAndAboveDungeonAltitude()
        {
            using var modAssembly = LoadModAssembly();
            TypeDefinition? configType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(configType);

            MethodDefinition? bindMethod = configType!.Methods.FirstOrDefault(m => m.Name == "Bind" && m.HasBody);
            Assert.NotNull(bindMethod);

            bool foundX = TryExtractConfigFloatDefault(bindMethod!, "ArenaCenterX", out float defaultX);
            bool foundZ = TryExtractConfigFloatDefault(bindMethod!, "ArenaCenterZ", out float defaultZ);
            bool foundY = TryExtractConfigFloatDefault(bindMethod!, "ArenaAltitudeY", out float defaultY);

            Assert.True(foundX, "Could not locate default float literal for ArenaCenterX in PropHuntConfig.Bind.");
            Assert.True(foundZ, "Could not locate default float literal for ArenaCenterZ in PropHuntConfig.Bind.");
            Assert.True(foundY, "Could not locate default float literal for ArenaAltitudeY in PropHuntConfig.Bind.");

            float radialSq = defaultX * defaultX + defaultZ * defaultZ;
            Assert.True(
                radialSq < 9500f * 9500f,
                $"Default arena center ({defaultX}, {defaultZ}) lies outside safe world radius 9500m (dist={Math.Sqrt(radialSq):F1}m).");
            Assert.True(
                defaultY >= 5500f,
                $"Default ArenaAltitudeY ({defaultY}) must be >= 5500m to stay safely above vanilla Y=5000m dungeons.");

            // Also verify PropHuntState.SkyArenaMinAltitudeY >= 5400f
            TypeDefinition? stateType = modAssembly.MainModule.GetType("ValheimPropHunt.Core.PropHuntState");
            Assert.NotNull(stateType);

            bool foundMinAlt = TryExtractStaticFloatFieldValue(stateType!, "SkyArenaMinAltitudeY", out float skyArenaMinAlt);
            Assert.True(foundMinAlt, "Could not locate float field/constant PropHuntState.SkyArenaMinAltitudeY.");
            Assert.True(
                skyArenaMinAlt >= 5400f,
                $"PropHuntState.SkyArenaMinAltitudeY ({skyArenaMinAlt}) must be >= 5400m to protect vanilla Y=5000m dungeons.");
        }

        [Fact]
        public void PropHuntConfig_DefaultArenaOrigin_IsSafelyOffsetFromWorldOriginAndInsideWorldRadius()
        {
            using var modAssembly = LoadModAssembly();
            TypeDefinition? configType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(configType);

            MethodDefinition? bindMethod = configType!.Methods.FirstOrDefault(m => m.Name == "Bind" && m.HasBody);
            Assert.NotNull(bindMethod);

            bool foundX = TryExtractConfigFloatDefault(bindMethod!, "ArenaCenterX", out float defaultX);
            bool foundZ = TryExtractConfigFloatDefault(bindMethod!, "ArenaCenterZ", out float defaultZ);

            Assert.True(foundX, "Could not locate default float literal for ArenaCenterX in PropHuntConfig.Bind.");
            Assert.True(foundZ, "Could not locate default float literal for ArenaCenterZ in PropHuntConfig.Bind.");

            Assert.True(
                Math.Abs(defaultX) >= 1000f && Math.Abs(defaultZ) >= 1000f,
                $"Default arena origin ({defaultX}, {defaultZ}) must be safely away from world spawn (0, 0) with |X| >= 1000m and |Z| >= 1000m (ZoneSystem.GetZone is strictly 2D XZ).");

            float radialDist = (float)Math.Sqrt(defaultX * defaultX + defaultZ * defaultZ);
            Assert.True(
                radialDist < 9500f,
                $"Default arena origin ({defaultX}, {defaultZ}) must remain strictly inside < 9500m world radius (actual={radialDist:F1}m).");
        }

        [Fact]
        public void AllNamespaces_InstantiateCalls_GuardWithForceDisableInitInFinally()
        {
            using var modAssembly = LoadModAssembly();

            int guardedInstantiateCount = 0;
            var violations = new List<string>();

            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    // Only SkyArenaManager.InstantiateNonPersistentArenaPiece intentionally creates real arena ZDOs.
                    if (string.Equals(type.Name, "SkyArenaManager", StringComparison.Ordinal) &&
                        string.Equals(method.Name, "InstantiateNonPersistentArenaPiece", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var instrs = method.Body.Instructions;
                    for (int i = 0; i < instrs.Count; i++)
                    {
                        Instruction instr = instrs[i];
                        if ((instr.OpCode != OpCodes.Call && instr.OpCode != OpCodes.Callvirt) ||
                            instr.Operand is not MethodReference mr)
                        {
                            continue;
                        }

                        if (!string.Equals(mr.DeclaringType.FullName, "UnityEngine.Object", StringComparison.Ordinal) ||
                            !string.Equals(mr.Name, "Instantiate", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        guardedInstantiateCount++;
                        string ctx = $"{type.FullName}.{method.Name} IL_{instr.Offset:X4}";

                        // Walk backward from the Instantiate call to verify ZNetView.m_forceDisableInit = true
                        // with NO intervening ZNetView.m_forceDisableInit = false store before Instantiate.
                        bool setsTrueBefore = false;
                        bool interveningFalse = false;
                        for (int j = i - 1; j >= 0; j--)
                        {
                            if (IsStoreToForceDisableInit(instrs, j, expectedBoolValue: 0))
                            {
                                interveningFalse = true;
                                break;
                            }

                            if (IsStoreToForceDisableInit(instrs, j, expectedBoolValue: 1))
                            {
                                setsTrueBefore = true;
                                break;
                            }
                        }

                        if (interveningFalse)
                        {
                            violations.Add($"{ctx}: Found intervening 'ZNetView.m_forceDisableInit = false' store before Object.Instantiate.");
                        }
                        else if (!setsTrueBefore)
                        {
                            violations.Add($"{ctx}: Missing 'ZNetView.m_forceDisableInit = true' before Object.Instantiate.");
                        }

                        // Check that the Instantiate call is enclosed in a try block whose finally resets m_forceDisableInit = false
                        bool hasGuardingFinally = false;
                        foreach (ExceptionHandler eh in method.Body.ExceptionHandlers)
                        {
                            if (eh.HandlerType != ExceptionHandlerType.Finally)
                            {
                                continue;
                            }

                            if (eh.TryStart == null || eh.TryEnd == null || eh.HandlerStart == null || eh.HandlerEnd == null)
                            {
                                continue;
                            }

                            if (instr.Offset < eh.TryStart.Offset || instr.Offset >= eh.TryEnd.Offset)
                            {
                                continue;
                            }

                            int startIdx = instrs.IndexOf(eh.HandlerStart);
                            int endIdx = instrs.IndexOf(eh.HandlerEnd);
                            if (startIdx < 0)
                            {
                                continue;
                            }

                            if (endIdx < 0)
                            {
                                endIdx = instrs.Count;
                            }

                            for (int k = startIdx; k < endIdx; k++)
                            {
                                if (IsStoreToForceDisableInit(instrs, k, expectedBoolValue: 0))
                                {
                                    hasGuardingFinally = true;
                                    break;
                                }
                            }

                            if (hasGuardingFinally)
                            {
                                break;
                            }
                        }

                        if (!hasGuardingFinally)
                        {
                            violations.Add($"{ctx}: Object.Instantiate is not protected by a finally block resetting 'ZNetView.m_forceDisableInit = false'.");
                        }
                    }
                }
            }

            Assert.True(guardedInstantiateCount > 0, "Expected at least one guarded Object.Instantiate call across ValheimPropHunt.dll.");
            Assert.True(violations.Count == 0, "Zero-ZDO-leak Instantiate invariant violated:\n" + string.Join("\n", violations));
        }

        [Fact]
        public void PropHuntConfig_ConfigSyncProtocolVersion_IsExpectedV160Protocol()
        {
            using var modAssembly = LoadModAssembly();
            TypeDefinition? configType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(configType);

            FieldDefinition? versionField = configType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "ConfigSyncProtocolVersion", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(versionField);
            Assert.Equal((byte)10, Convert.ToByte(versionField!.Constant));
        }

        [Fact]
        public void PropHuntConfig_WriteAndApplySyncedConfig_HaveSymmetricZPackageSequences()
        {
            using var modAssembly = LoadModAssembly();
            TypeDefinition? configType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(configType);

            MethodDefinition? writeMethod = configType!.Methods.FirstOrDefault(m => m.Name == "WriteSyncedConfig" && m.HasBody);
            MethodDefinition? applyMethod = configType.Methods.FirstOrDefault(m => m.Name == "ApplySyncedConfig" && m.HasBody);
            Assert.NotNull(writeMethod);
            Assert.NotNull(applyMethod);

            List<string> writes = ExtractZPackageWrites(writeMethod!);
            List<string> reads = ExtractZPackageReads(applyMethod!);

            Assert.NotEmpty(writes);
            Assert.Equal(writes, reads);
        }

        [Fact]
        public void VersionMetadata_FourWaySync_AcrossPluginCsprojManifestAndThunderstoreToml()
        {
            string repoRoot = FindRepoRoot();

            string pluginPath = Path.Combine(repoRoot, "src", "ValheimPropHunt", "Plugin.cs");
            string csprojPath = Path.Combine(repoRoot, "src", "ValheimPropHunt", "ValheimPropHunt.csproj");
            string manifestPath = Path.Combine(repoRoot, "packaging", "manifest.json");
            string tomlPath = Path.Combine(repoRoot, "packaging", "thunderstore.toml");

            Assert.True(File.Exists(pluginPath), $"Missing {pluginPath}");
            Assert.True(File.Exists(csprojPath), $"Missing {csprojPath}");
            Assert.True(File.Exists(manifestPath), $"Missing {manifestPath}");
            Assert.True(File.Exists(tomlPath), $"Missing {tomlPath}");

            string pluginSrc = File.ReadAllText(pluginPath);
            var mPlugin = Regex.Match(pluginSrc, @"(?:PluginVersion|Version)\s*=\s*""([^""]+)""");
            Assert.True(mPlugin.Success, "Could not locate PluginVersion/Version constant in Plugin.cs.");
            string pluginVer = mPlugin.Groups[1].Value;

            string csprojSrc = File.ReadAllText(csprojPath);
            var mCsproj = Regex.Match(csprojSrc, @"<Version>([^<]+)</Version>");
            Assert.True(mCsproj.Success, "Could not locate <Version> in ValheimPropHunt.csproj.");
            string csprojVer = mCsproj.Groups[1].Value.Trim();

            byte[] manifestBytes = File.ReadAllBytes(manifestPath);
            Assert.False(
                manifestBytes.Length >= 3 && manifestBytes[0] == 0xEF && manifestBytes[1] == 0xBB && manifestBytes[2] == 0xBF,
                "packaging/manifest.json must NOT start with a UTF-8 BOM.");

            using JsonDocument manifestDoc = JsonDocument.Parse(Encoding.UTF8.GetString(manifestBytes));
            string? manifestVer = manifestDoc.RootElement.GetProperty("version_number").GetString();
            string? manifestDesc = manifestDoc.RootElement.GetProperty("description").GetString();
            Assert.False(string.IsNullOrWhiteSpace(manifestVer));
            Assert.False(string.IsNullOrWhiteSpace(manifestDesc));
            Assert.True(
                manifestDesc!.Length <= 250,
                $"packaging/manifest.json description exceeds Thunderstore 250-char limit ({manifestDesc.Length} chars).");

            string tomlSrc = File.ReadAllText(tomlPath);
            var mToml = Regex.Match(tomlSrc, @"versionNumber\s*=\s*""([^""]+)""");
            Assert.True(mToml.Success, "Could not locate versionNumber in packaging/thunderstore.toml.");
            string tomlVer = mToml.Groups[1].Value;

            using var modAssembly = LoadModAssembly();
            TypeDefinition? pluginType = modAssembly.MainModule.GetType("ValheimPropHunt.Plugin");
            Assert.NotNull(pluginType);
            FieldDefinition? verField = pluginType!.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, "PluginVersion", StringComparison.Ordinal) && f.HasConstant);
            Assert.NotNull(verField);
            string? compiledPluginVer = verField!.Constant as string;

            const string ExpectedVersion = "1.6.1";
            Assert.Equal(ExpectedVersion, pluginVer);
            Assert.Equal(ExpectedVersion, compiledPluginVer);
            Assert.Equal(ExpectedVersion, csprojVer);
            Assert.Equal(ExpectedVersion, manifestVer);
            Assert.Equal(ExpectedVersion, tomlVer);
        }

        private static bool TryExtractStaticFloatFieldValue(TypeDefinition type, string fieldName, out float value)
        {
            value = 0f;
            FieldDefinition? field = type.Fields.FirstOrDefault(f => string.Equals(f.Name, fieldName, StringComparison.Ordinal));
            if (field == null)
            {
                return false;
            }

            if (field.HasConstant && field.Constant is float constVal)
            {
                value = constVal;
                return true;
            }

            MethodDefinition? cctor = type.Methods.FirstOrDefault(m => m.Name == ".cctor" && m.HasBody);
            if (cctor != null)
            {
                var instrs = cctor.Body.Instructions;
                for (int i = 1; i < instrs.Count; i++)
                {
                    if (instrs[i].OpCode == OpCodes.Stsfld &&
                        instrs[i].Operand is FieldReference fr &&
                        string.Equals(fr.Name, fieldName, StringComparison.Ordinal) &&
                        instrs[i - 1].OpCode == OpCodes.Ldc_R4 &&
                        instrs[i - 1].Operand is float fVal)
                    {
                        value = fVal;
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<string> ExtractZPackageWrites(MethodDefinition method)
        {
            var seq = new List<string>();
            foreach (Instruction instr in method.Body.Instructions)
            {
                if ((instr.OpCode == OpCodes.Call || instr.OpCode == OpCodes.Callvirt) &&
                    instr.Operand is MethodReference mr &&
                    string.Equals(mr.DeclaringType.Name, "ZPackage", StringComparison.Ordinal) &&
                    string.Equals(mr.Name, "Write", StringComparison.Ordinal) &&
                    mr.Parameters.Count == 1)
                {
                    seq.Add(CanonicalizeTypeName(mr.Parameters[0].ParameterType.FullName));
                }
            }

            return seq;
        }

        private static List<string> ExtractZPackageReads(MethodDefinition method)
        {
            var seq = new List<string>();
            foreach (Instruction instr in method.Body.Instructions)
            {
                if ((instr.OpCode == OpCodes.Call || instr.OpCode == OpCodes.Callvirt) &&
                    instr.Operand is MethodReference mr &&
                    string.Equals(mr.DeclaringType.Name, "ZPackage", StringComparison.Ordinal) &&
                    mr.Name.StartsWith("Read", StringComparison.Ordinal) &&
                    mr.Parameters.Count == 0)
                {
                    seq.Add(CanonicalizeReadMethod(mr.Name));
                }
            }

            return seq;
        }

        private static string CanonicalizeTypeName(string fullName) => fullName switch
        {
            "System.Byte" => "Byte",
            "System.Byte[]" => "ByteArray",
            "System.Single" => "Single",
            "System.Boolean" => "Boolean",
            "System.String" => "String",
            "System.Int32" => "Int32",
            "System.Int64" => "Int64",
            "System.Double" => "Double",
            _ => fullName
        };

        private static string CanonicalizeReadMethod(string methodName) => methodName switch
        {
            "ReadByte" => "Byte",
            "ReadByteArray" => "ByteArray",
            "ReadSingle" => "Single",
            "ReadBool" => "Boolean",
            "ReadString" => "String",
            "ReadInt" => "Int32",
            "ReadLong" => "Int64",
            "ReadDouble" => "Double",
            _ => methodName
        };

        private static bool TryExtractConfigFloatDefault(MethodDefinition method, string keyName, out float value)
        {
            value = 0f;
            var instrs = method.Body.Instructions;
            for (int i = 0; i < instrs.Count; i++)
            {
                if (instrs[i].OpCode == OpCodes.Ldstr &&
                    string.Equals(instrs[i].Operand as string, keyName, StringComparison.Ordinal))
                {
                    for (int j = i + 1; j < Math.Min(instrs.Count, i + 8); j++)
                    {
                        if (instrs[j].OpCode == OpCodes.Ldc_R4 && instrs[j].Operand is float f)
                        {
                            value = f;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool IsStoreToForceDisableInit(Mono.Collections.Generic.Collection<Instruction> instrs, int index, int expectedBoolValue)
        {
            Instruction instr = instrs[index];
            if (instr.OpCode != OpCodes.Stsfld || instr.Operand is not FieldReference fr)
            {
                return false;
            }

            if (!string.Equals(fr.DeclaringType.Name, "ZNetView", StringComparison.Ordinal) ||
                !string.Equals(fr.Name, "m_forceDisableInit", StringComparison.Ordinal))
            {
                return false;
            }

            if (index <= 0)
            {
                return false;
            }

            Instruction prev = instrs[index - 1];
            if (expectedBoolValue == 1)
            {
                return prev.OpCode == OpCodes.Ldc_I4_1 ||
                       (prev.OpCode == OpCodes.Ldc_I4 && prev.Operand is int v1 && v1 == 1) ||
                       (prev.OpCode == OpCodes.Ldc_I4_S && prev.Operand is sbyte sb1 && sb1 == 1);
            }

            return prev.OpCode == OpCodes.Ldc_I4_0 ||
                   (prev.OpCode == OpCodes.Ldc_I4 && prev.Operand is int v0 && v0 == 0) ||
                   (prev.OpCode == OpCodes.Ldc_I4_S && prev.Operand is sbyte sb0 && sb0 == 0);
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
