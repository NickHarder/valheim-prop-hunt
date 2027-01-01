#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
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
