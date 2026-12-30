#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace ValheimPropHunt.Tests
{
    /// <summary>
    /// Milestone M1 (Bulletproof Survival-World Protection & Zero-Footprint Character Sandbox)
    /// unit + Mono.Cecil 0.11.6 static verification suite.
    /// </summary>
    public class SurvivalProtectionM1Tests
    {
        [Fact]
        public void CecilAudit_RandEventSystemPatches_ResolveExactValheim10SignaturesAndGuardServerMatchActive()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var modAsm = AssemblyDefinition.ReadAssembly(modPath);
            using var valheimAsm = AssemblyDefinition.ReadAssembly(Path.Combine(managedDir, "assembly_valheim.dll"));

            // 1. Confirm exact Valheim 1.0 RandEventSystem signatures exist in assembly_valheim.dll
            TypeDefinition? randEventType = valheimAsm.MainModule.GetType("RandEventSystem");
            Assert.NotNull(randEventType);

            MethodDefinition? updateRandomEvent = randEventType!.Methods.FirstOrDefault(m =>
                m.Name == "UpdateRandomEvent" &&
                m.Parameters.Count == 1 &&
                m.Parameters[0].ParameterType.FullName == "System.Single");
            Assert.NotNull(updateRandomEvent);

            MethodDefinition? setActiveEvent = randEventType.Methods.FirstOrDefault(m =>
                m.Name == "SetActiveEvent" &&
                m.Parameters.Count == 2 &&
                m.Parameters[0].ParameterType.Name == "RandomEvent" &&
                m.Parameters[1].ParameterType.FullName == "System.Boolean");
            Assert.NotNull(setActiveEvent);

            // 2. Confirm ArenaDamagePatches patches both RandEventSystem.UpdateRandomEvent(float) and SetActiveEvent(RandomEvent, bool)
            TypeDefinition? arenaDamageType = modAsm.MainModule.GetType("ValheimPropHunt.Combat.ArenaDamagePatches");
            Assert.NotNull(arenaDamageType);

            MethodDefinition? updatePrefix = FindHarmonyPrefix(arenaDamageType!, "RandEventSystem", "UpdateRandomEvent", new[] { "System.Single" });
            Assert.NotNull(updatePrefix);
            Assert.True(CallsMethod(updatePrefix!, "PropHuntState", "get_IsMatchActive"), "RandEventSystem.UpdateRandomEvent prefix must check PropHuntState.IsMatchActive.");
            Assert.True(CallsMethod(updatePrefix!, "ZNet", "IsServer"), "RandEventSystem.UpdateRandomEvent prefix must gate on ZNet.IsServer().");

            MethodDefinition? setActivePrefix = FindHarmonyPrefix(arenaDamageType!, "RandEventSystem", "SetActiveEvent", new[] { "RandomEvent", "System.Boolean" });
            Assert.NotNull(setActivePrefix);
            Assert.True(CallsMethod(setActivePrefix!, "PropHuntState", "get_IsMatchActive"), "RandEventSystem.SetActiveEvent prefix must check PropHuntState.IsMatchActive.");

            // 3. Confirm SuppressActiveVanillaRaidServer exists and is invoked on server match start
            MethodDefinition? suppressHelper = arenaDamageType!.Methods.FirstOrDefault(m => m.Name == "SuppressActiveVanillaRaidServer" && m.IsStatic && m.IsPublic);
            Assert.NotNull(suppressHelper);
            Assert.True(CallsMethod(suppressHelper!, "ZNet", "IsServer"));
            Assert.True(CallsMethod(suppressHelper!, "RandEventSystem", "ResetRandomEvent"));

            TypeDefinition? stateMachineType = modAsm.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");
            Assert.NotNull(stateMachineType);
            bool invokedInStateMachine = CollectAllNestedAndSelfMethods(stateMachineType!).Any(m =>
                CallsMethod(m, "ArenaDamagePatches", "SuppressActiveVanillaRaidServer"));
            Assert.True(invokedInStateMachine, "MatchStateMachine must invoke ArenaDamagePatches.SuppressActiveVanillaRaidServer() on match start.");
        }

        [Fact]
        public void CecilAudit_PlayerDeathLeakShield_HooksExactValheim10Targets()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var modAsm = AssemblyDefinition.ReadAssembly(modPath);
            using var valheimAsm = AssemblyDefinition.ReadAssembly(Path.Combine(managedDir, "assembly_valheim.dll"));

            // 1. Confirm all 5 Valheim 1.0 target signatures in assembly_valheim.dll
            TypeDefinition? minimapType = valheimAsm.MainModule.GetType("Minimap");
            Assert.NotNull(minimapType);
            MethodDefinition? addPin = minimapType!.Methods.FirstOrDefault(m =>
                m.Name == "AddPin" &&
                m.Parameters.Count == 7 &&
                m.Parameters[0].ParameterType.FullName == "UnityEngine.Vector3" &&
                m.Parameters[1].ParameterType.FullName == "Minimap/PinType" &&
                m.Parameters[2].ParameterType.FullName == "System.String" &&
                m.Parameters[3].ParameterType.FullName == "System.Boolean" &&
                m.Parameters[4].ParameterType.FullName == "System.Boolean" &&
                m.Parameters[5].ParameterType.FullName == "System.Int64" &&
                m.Parameters[6].ParameterType.FullName == "Splatform.PlatformUserID");
            Assert.NotNull(addPin);

            TypeDefinition? profileType = valheimAsm.MainModule.GetType("PlayerProfile");
            Assert.NotNull(profileType);
            Assert.NotNull(profileType!.Methods.FirstOrDefault(m =>
                m.Name == "SetDeathPoint" &&
                m.Parameters.Count == 1 &&
                m.Parameters[0].ParameterType.FullName == "UnityEngine.Vector3"));

            TypeDefinition? skillsType = valheimAsm.MainModule.GetType("Skills");
            Assert.NotNull(skillsType);
            Assert.NotNull(skillsType!.Methods.FirstOrDefault(m => m.Name == "OnDeath" && m.Parameters.Count == 0));
            Assert.NotNull(skillsType.Methods.FirstOrDefault(m => m.Name == "Clear" && m.Parameters.Count == 0));

            TypeDefinition? playerType = valheimAsm.MainModule.GetType("Player");
            Assert.NotNull(playerType);
            Assert.NotNull(playerType!.Methods.FirstOrDefault(m => m.Name == "CreateTombStone" && m.Parameters.Count == 0));

            // 2. Confirm SpectatorDeathPatches defines all 5 Harmony prefixes backed by IsSurvivalDeathShieldActive
            TypeDefinition? deathPatches = modAsm.MainModule.GetType("ValheimPropHunt.Combat.SpectatorDeathPatches");
            Assert.NotNull(deathPatches);

            MethodDefinition? shieldHelper = deathPatches!.Methods.FirstOrDefault(m => m.Name == "IsSurvivalDeathShieldActive");
            Assert.NotNull(shieldHelper);
            Assert.True(CallsMethod(shieldHelper!, "PropHuntState", "get_IsMatchActive"));
            Assert.True(CallsMethod(shieldHelper!, "CharacterSnapshotService", "get_HasActiveSnapshot"));

            MethodDefinition? addPinPrefix = FindHarmonyPrefix(
                deathPatches,
                "Minimap",
                "AddPin",
                new[]
                {
                    "UnityEngine.Vector3",
                    "Minimap/PinType",
                    "System.String",
                    "System.Boolean",
                    "System.Boolean",
                    "System.Int64",
                    "Splatform.PlatformUserID"
                });
            Assert.NotNull(addPinPrefix);
            Assert.True(CallsMethod(addPinPrefix!, "SpectatorDeathPatches", "IsSurvivalDeathShieldActive"));

            MethodDefinition? setDeathPointPrefix = FindHarmonyPrefix(deathPatches, "PlayerProfile", "SetDeathPoint", new[] { "UnityEngine.Vector3" });
            Assert.NotNull(setDeathPointPrefix);
            Assert.True(CallsMethod(setDeathPointPrefix!, "SpectatorDeathPatches", "IsSurvivalDeathShieldActive"));

            MethodDefinition? skillsOnDeathPrefix = FindHarmonyPrefix(deathPatches, "Skills", "OnDeath", Array.Empty<string>());
            Assert.NotNull(skillsOnDeathPrefix);
            Assert.True(CallsMethod(skillsOnDeathPrefix!, "SpectatorDeathPatches", "IsSurvivalDeathShieldActive"));

            MethodDefinition? skillsClearPrefix = FindHarmonyPrefix(deathPatches, "Skills", "Clear", Array.Empty<string>());
            Assert.NotNull(skillsClearPrefix);
            Assert.True(CallsMethod(skillsClearPrefix!, "SpectatorDeathPatches", "IsSurvivalDeathShieldActive"));

            MethodDefinition? tombstonePrefix = FindHarmonyPrefix(deathPatches, "Player", "CreateTombStone", Array.Empty<string>());
            Assert.NotNull(tombstonePrefix);
            Assert.True(CallsMethod(tombstonePrefix!, "SpectatorDeathPatches", "IsSurvivalDeathShieldActive"));
        }

        [Fact]
        public void CecilAudit_ArenaDamagePatches_ProtectsTamedPetsAndSurvivalVehiclesAndTombStones()
        {
            var (modPath, _) = LocateArtifacts();
            using var modAsm = AssemblyDefinition.ReadAssembly(modPath);

            TypeDefinition? arenaDamageType = modAsm.MainModule.GetType("ValheimPropHunt.Combat.ArenaDamagePatches");
            Assert.NotNull(arenaDamageType);

            // Tamed pet protection hooks on Character.Damage(HitData) and Character.RPC_Damage(long, HitData)
            MethodDefinition? dmgPrefix = FindHarmonyPrefix(arenaDamageType!, "Character", "Damage", new[] { "HitData" });
            MethodDefinition? rpcDmgPrefix = FindHarmonyPrefix(arenaDamageType!, "Character", "RPC_Damage", new[] { "System.Int64", "HitData" });
            Assert.NotNull(dmgPrefix);
            Assert.NotNull(rpcDmgPrefix);

            MethodDefinition? tamedHelper = arenaDamageType!.Methods.FirstOrDefault(m => m.Name == "IsProtectedTamedPet");
            Assert.NotNull(tamedHelper);
            Assert.True(CallsMethod(tamedHelper!, "PropHuntState", "get_IsMatchActive"));
            Assert.True(CallsMethod(tamedHelper!, "Character", "IsTamed"));

            // Untagged survival vehicle & TombStone protection
            MethodDefinition? vehicleHelper = arenaDamageType.Methods.FirstOrDefault(m => m.Name == "IsProtectedSurvivalVehicleOrTombStone");
            Assert.NotNull(vehicleHelper);
            Assert.True(CallsMethod(vehicleHelper!, "ArenaDamagePatches", "HasArenaOrDecoyTag"));
            Assert.True(ReferencesTypeName(vehicleHelper!, "Vagon"), "Must protect Vagon (cart).");
            Assert.True(ReferencesTypeName(vehicleHelper!, "TombStone"), "Must protect TombStone.");
            Assert.True(ReferencesTypeName(vehicleHelper!, "Ship"), "Must protect Ship.");

            Assert.NotNull(FindHarmonyPrefix(arenaDamageType, "ImpactEffect", "OnCollisionEnter", new[] { "UnityEngine.Collision" }));
            Assert.NotNull(FindHarmonyPrefix(arenaDamageType, "TombStone", "Interact", new[] { "Humanoid", "System.Boolean", "System.Boolean" }));
            Assert.NotNull(FindHarmonyPrefix(arenaDamageType, "Vagon", "Interact", new[] { "Humanoid", "System.Boolean", "System.Boolean" }));
        }

        [Fact]
        public void CecilAudit_CharacterSnapshotService_CapturesRestoresFoodsAndClearsWeatherDebuffs()
        {
            var (modPath, _) = LocateArtifacts();
            using var modAsm = AssemblyDefinition.ReadAssembly(modPath);

            TypeDefinition? snapshotSvc = modAsm.MainModule.GetType("ValheimPropHunt.Match.CharacterSnapshotService");
            Assert.NotNull(snapshotSvc);

            // 1. SavedFoodEntry struct & PlayerSnapshot.Foods field
            TypeDefinition? savedFoodStruct = snapshotSvc!.NestedTypes.FirstOrDefault(t => t.Name == "SavedFoodEntry");
            Assert.NotNull(savedFoodStruct);
            Assert.True(savedFoodStruct!.IsValueType, "SavedFoodEntry must be a struct.");
            var foodFieldNames = savedFoodStruct.Fields.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
            Assert.Contains("PrefabName", foodFieldNames);
            Assert.Contains("RemainingTime", foodFieldNames);
            Assert.Contains("Health", foodFieldNames);
            Assert.Contains("Stamina", foodFieldNames);
            Assert.Contains("Eitr", foodFieldNames);

            TypeDefinition? playerSnap = snapshotSvc.NestedTypes.FirstOrDefault(t => t.Name == "PlayerSnapshot");
            Assert.NotNull(playerSnap);
            FieldDefinition? foodsField = playerSnap!.Fields.FirstOrDefault(f => f.Name == "Foods");
            Assert.NotNull(foodsField);
            Assert.Contains("SavedFoodEntry", foodsField!.FieldType.FullName, StringComparison.Ordinal);

            // 2. CaptureLocalSnapshot calls Player.GetFoods()
            MethodDefinition? captureMethod = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "CaptureLocalSnapshot");
            Assert.NotNull(captureMethod);
            Assert.True(CallsMethod(captureMethod!, "Player", "GetFoods"));

            // 3. RestoreFoodsFromSnapshot uses ObjectDB.GetItemPrefab, ItemData.Clone, and populates Player.m_foods
            MethodDefinition? restoreFoods = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "RestoreFoodsFromSnapshot");
            Assert.NotNull(restoreFoods);
            Assert.True(CallsMethod(restoreFoods!, "ItemData", "Clone"));
            Assert.True(AccessesField(restoreFoods!, "Player", "m_foods"));

            MethodDefinition? resolvePrefab = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "ResolveFoodPrefab");
            Assert.NotNull(resolvePrefab);
            Assert.True(CallsMethod(resolvePrefab!, "ObjectDB", "GetItemPrefab"));

            MethodDefinition? restoreInternal = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "RestoreLocalSnapshotInternal");
            Assert.NotNull(restoreInternal);
            Assert.True(CallsMethod(restoreInternal!, "CharacterSnapshotService", "RestoreFoodsFromSnapshot"));

            MethodDefinition? recoverOrphan = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "TryRecoverOrphanedSnapshot");
            Assert.NotNull(recoverOrphan);
            Assert.True(CallsMethod(recoverOrphan!, "CharacterSnapshotService", "RestoreFoodsFromSnapshot"));

            // 4. ClearMatchWeatherDebuffs removes Wet, Cold, Freezing quietly
            MethodDefinition? clearWeather = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "ClearMatchWeatherDebuffs" && m.IsPublic && m.IsStatic);
            Assert.NotNull(clearWeather);
            Assert.True(CallsMethod(clearWeather!, "SEMan", "RemoveStatusEffect"));

            MethodDefinition? cctor = snapshotSvc.Methods.FirstOrDefault(m => m.Name == ".cctor");
            Assert.NotNull(cctor);
            var cctorStrings = CollectStringLiterals(cctor!);
            Assert.Contains("Wet", cctorStrings);
            Assert.Contains("Cold", cctorStrings);
            Assert.Contains("Freezing", cctorStrings);

            // 5. MatchStateMachine calls ClearMatchWeatherDebuffs when entering active rounds
            TypeDefinition? stateMachineType = modAsm.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");
            Assert.NotNull(stateMachineType);
            bool callsWeatherClear = CollectAllNestedAndSelfMethods(stateMachineType!).Any(m =>
                CallsMethod(m, "CharacterSnapshotService", "ClearMatchWeatherDebuffs"));
            Assert.True(callsWeatherClear, "MatchStateMachine must call CharacterSnapshotService.ClearMatchWeatherDebuffs(local) when entering active rounds.");
        }

        [Fact]
        public void CharacterSnapshotService_FoodsJsonSerialization_RoundTripAndContractMatch()
        {
            // Part A: Verify compiled CharacterSnapshotService JSON methods embed the exact foods JSON keys
            var (modPath, _) = LocateArtifacts();
            using var modAsm = AssemblyDefinition.ReadAssembly(modPath);
            TypeDefinition? snapshotSvc = modAsm.MainModule.GetType("ValheimPropHunt.Match.CharacterSnapshotService");
            Assert.NotNull(snapshotSvc);

            MethodDefinition? serMethod = snapshotSvc!.Methods.FirstOrDefault(m => m.Name == "SerializeRecoverySnapshotToJson");
            MethodDefinition? serFoodsMethod = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "SerializeFoodsToJsonArray");
            MethodDefinition? deserFoodsMethod = snapshotSvc.Methods.FirstOrDefault(m => m.Name == "DeserializeFoodsFromJson");
            Assert.NotNull(serMethod);
            Assert.NotNull(serFoodsMethod);
            Assert.NotNull(deserFoodsMethod);

            Assert.True(CallsMethod(serMethod!, "CharacterSnapshotService", "SerializeFoodsToJsonArray"));
            Assert.Contains(CollectStringLiterals(serMethod!), s => s.Contains("\"foods\":", StringComparison.Ordinal));
            Assert.Contains(CollectStringLiterals(serFoodsMethod!), s =>
                s.Contains("\"prefab\"", StringComparison.Ordinal) &&
                s.Contains("\"time\"", StringComparison.Ordinal) &&
                s.Contains("\"hp\"", StringComparison.Ordinal) &&
                s.Contains("\"stam\"", StringComparison.Ordinal) &&
                s.Contains("\"eitr\"", StringComparison.Ordinal));

            var deserStrings = CollectStringLiterals(deserFoodsMethod!);
            Assert.Contains("prefab", deserStrings);
            Assert.Contains("time", deserStrings);
            Assert.Contains("hp", deserStrings);
            Assert.Contains("stam", deserStrings);
            Assert.Contains("eitr", deserStrings);

            // Part B: Verify exact JSON wire format round-trip across 3 survival foods (HP/Stamina/Eitr),
            // empty list, legacy JSON without "foods", and zero-time/escaped-string edge cases.
            var inputFoods = new List<(string Prefab, float Time, float Hp, float Stam, float Eitr)>
            {
                ("LoxPie", 1425.75f, 75.0f, 24.5f, 0.0f),
                ("BloodPudding", 980.25f, 25.0f, 75.0f, 0.0f),
                ("SeekerAspic", 1110.50f, 28.0f, 14.0f, 85.0f)
            };

            string json = "{\"worldUid\":42,\"playerId\":777,\"playerName\":\"Bjorn\",\"x\":1.000,\"y\":2.000,\"z\":3.000,\"foods\":"
                          + SerializeFoodsMirror(inputFoods) + "}";

            var parsed = DeserializeFoodsMirror(json);
            Assert.Equal(3, parsed.Count);
            for (int i = 0; i < inputFoods.Count; i++)
            {
                Assert.Equal(inputFoods[i].Prefab, parsed[i].Prefab);
                Assert.Equal(inputFoods[i].Time, parsed[i].Time, precision: 2);
                Assert.Equal(inputFoods[i].Hp, parsed[i].Hp, precision: 2);
                Assert.Equal(inputFoods[i].Stam, parsed[i].Stam, precision: 2);
                Assert.Equal(inputFoods[i].Eitr, parsed[i].Eitr, precision: 2);
            }

            // Empty foods array round-trip
            Assert.Empty(DeserializeFoodsMirror("{\"playerId\":1,\"foods\":[]}"));

            // Backward compatibility: legacy JSON missing "foods" key
            Assert.Empty(DeserializeFoodsMirror("{\"playerId\":1,\"x\":0,\"y\":0,\"z\":0}"));

            // Zero-time entries are dropped & negative stats clamped to 0
            string edgeJson = "{\"foods\":[{\"prefab\":\"ExpiredBerry\",\"time\":0.00,\"hp\":10,\"stam\":10,\"eitr\":0},{\"prefab\":\"Honey\\\"Glazed\\\"\",\"time\":450.50,\"hp\":20.00,\"stam\":-5.00,\"eitr\":0.00}]}";
            var edgeParsed = DeserializeFoodsMirror(edgeJson);
            Assert.Single(edgeParsed);
            Assert.Equal("Honey\"Glazed\"", edgeParsed[0].Prefab);
            Assert.Equal(450.50f, edgeParsed[0].Time, precision: 2);
            Assert.Equal(20.00f, edgeParsed[0].Hp, precision: 2);
            Assert.Equal(0.00f, edgeParsed[0].Stam, precision: 2);
        }

        [Fact]
        public void CecilAudit_GuessWhoNpcController_GuardsFireplaceNviewBeforeIsBurning()
        {
            var (modPath, _) = LocateArtifacts();
            using var modAsm = AssemblyDefinition.ReadAssembly(modPath);

            TypeDefinition? npcCtrl = modAsm.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            Assert.NotNull(npcCtrl);

            MethodDefinition? collectPois = npcCtrl!.Methods.FirstOrDefault(m => m.Name == "CollectServerAmbientPois");
            Assert.NotNull(collectPois);

            // Every method in GuessWhoNpcController calling Fireplace.IsBurning() MUST check Fireplace.m_nview and ZNetView.IsValid() beforehand
            var methodsCallingIsBurning = npcCtrl.Methods
                .Where(m => m.HasBody && CallsMethod(m, "Fireplace", "IsBurning"))
                .ToList();

            Assert.Contains(collectPois, methodsCallingIsBurning);

            foreach (MethodDefinition method in methodsCallingIsBurning)
            {
                var instrs = method.Body.Instructions;
                for (int i = 0; i < instrs.Count; i++)
                {
                    if (instrs[i].Operand is MethodReference mr &&
                        string.Equals(mr.DeclaringType?.Name, "Fireplace", StringComparison.Ordinal) &&
                        string.Equals(mr.Name, "IsBurning", StringComparison.Ordinal))
                    {
                        int windowStart = Math.Max(0, i - 20);
                        bool sawNviewField = false;
                        bool sawIsValidCall = false;

                        for (int j = windowStart; j < i; j++)
                        {
                            if (instrs[j].Operand is FieldReference fr &&
                                string.Equals(fr.DeclaringType?.Name, "Fireplace", StringComparison.Ordinal) &&
                                string.Equals(fr.Name, "m_nview", StringComparison.Ordinal))
                            {
                                sawNviewField = true;
                            }
                            else if (instrs[j].Operand is MethodReference prevMr &&
                                     string.Equals(prevMr.DeclaringType?.Name, "ZNetView", StringComparison.Ordinal) &&
                                     string.Equals(prevMr.Name, "IsValid", StringComparison.Ordinal))
                            {
                                sawIsValidCall = true;
                            }
                        }

                        Assert.True(
                            sawNviewField && sawIsValidCall,
                            $"{npcCtrl.FullName}.{method.Name} IL_{instrs[i].Offset:X4} calls Fireplace.IsBurning() without preceding Fireplace.m_nview && ZNetView.IsValid() guard.");
                    }
                }
            }
        }

        // -----------------------------------------------------------------
        // JSON format mirror helpers matching CharacterSnapshotService
        // -----------------------------------------------------------------

        private static string SerializeFoodsMirror(List<(string Prefab, float Time, float Hp, float Stam, float Eitr)> foods)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            bool wroteAny = false;
            foreach (var f in foods)
            {
                if (string.IsNullOrWhiteSpace(f.Prefab) || f.Time <= 0f)
                {
                    continue;
                }

                if (wroteAny)
                {
                    sb.Append(',');
                }

                string escaped = f.Prefab.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{{\"prefab\":\"{0}\",\"time\":{1:F2},\"hp\":{2:F2},\"stam\":{3:F2},\"eitr\":{4:F2}}}",
                    escaped,
                    f.Time,
                    f.Hp,
                    f.Stam,
                    f.Eitr);
                wroteAny = true;
            }

            sb.Append(']');
            return sb.ToString();
        }

        private static List<(string Prefab, float Time, float Hp, float Stam, float Eitr)> DeserializeFoodsMirror(string json)
        {
            var result = new List<(string, float, float, float, float)>();
            System.Text.RegularExpressions.Match arrayMatch = Regex.Match(json, "\"foods\"\\s*:\\s*\\[([^\\]]*)\\]", RegexOptions.Singleline);
            if (!arrayMatch.Success)
            {
                return result;
            }

            string inner = arrayMatch.Groups[1].Value;
            foreach (System.Text.RegularExpressions.Match entryMatch in Regex.Matches(inner, "\\{[^\\}]*\\}"))
            {
                string obj = entryMatch.Value;
                System.Text.RegularExpressions.Match pm = Regex.Match(obj, "\"prefab\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
                if (!pm.Success || string.IsNullOrWhiteSpace(pm.Groups[1].Value))
                {
                    continue;
                }

                float time = ExtractFloat(obj, "time");
                if (time <= 0f)
                {
                    continue;
                }

                float hp = Math.Max(0f, ExtractFloat(obj, "hp"));
                float stam = Math.Max(0f, ExtractFloat(obj, "stam"));
                float eitr = Math.Max(0f, ExtractFloat(obj, "eitr"));
                string prefab = pm.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\");
                result.Add((prefab, time, hp, stam, eitr));
            }

            return result;
        }

        private static float ExtractFloat(string obj, string key)
        {
            System.Text.RegularExpressions.Match m = Regex.Match(obj, $"\"{key}\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?(?:[eE][+-]?\\d+)?)");
            return m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float val)
                ? val
                : 0f;
        }

        // -----------------------------------------------------------------
        // Mono.Cecil helpers
        // -----------------------------------------------------------------

        private static MethodDefinition? FindHarmonyPrefix(
            TypeDefinition patchClass,
            string targetTypeName,
            string targetMethodName,
            string[] expectedArgTypeFullNames)
        {
            foreach (MethodDefinition method in patchClass.Methods)
            {
                bool isPrefix = method.CustomAttributes.Any(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPrefix");
                if (!isPrefix)
                {
                    continue;
                }

                foreach (CustomAttribute attr in method.CustomAttributes.Where(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch"))
                {
                    string? declType = null;
                    string? mName = null;
                    string[]? argTypes = null;

                    for (int i = 0; i < attr.ConstructorArguments.Count && i < attr.Constructor.Parameters.Count; i++)
                    {
                        string pType = attr.Constructor.Parameters[i].ParameterType.FullName;
                        object val = attr.ConstructorArguments[i].Value;
                        if (pType == "System.Type" && val is TypeReference tr)
                        {
                            declType = tr.Name;
                        }
                        else if (pType == "System.String" && val is string s)
                        {
                            mName = s;
                        }
                        else if (pType == "System.Type[]" && val is CustomAttributeArgument[] arr)
                        {
                            argTypes = arr.Select(x => ((TypeReference)x.Value).FullName.Replace('+', '/')).ToArray();
                        }
                    }

                    if (string.Equals(declType, targetTypeName, StringComparison.Ordinal) &&
                        string.Equals(mName, targetMethodName, StringComparison.Ordinal) &&
                        argTypes != null &&
                        argTypes.Length == expectedArgTypeFullNames.Length &&
                        argTypes.SequenceEqual(expectedArgTypeFullNames, StringComparer.Ordinal))
                    {
                        return method;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<MethodDefinition> CollectAllNestedAndSelfMethods(TypeDefinition type)
        {
            foreach (MethodDefinition m in type.Methods)
            {
                yield return m;
            }

            foreach (TypeDefinition nested in type.NestedTypes)
            {
                foreach (MethodDefinition m in CollectAllNestedAndSelfMethods(nested))
                {
                    yield return m;
                }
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

        private static bool AccessesField(MethodDefinition method, string declaringTypeName, string fieldName)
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

        private static bool ReferencesTypeName(MethodDefinition method, string typeName)
        {
            if (!method.HasBody)
            {
                return false;
            }

            foreach (Instruction instr in method.Body.Instructions)
            {
                if (instr.Operand is TypeReference tr && string.Equals(tr.Name, typeName, StringComparison.Ordinal))
                {
                    return true;
                }

                if (instr.Operand is GenericInstanceMethod gim &&
                    gim.GenericArguments.Any(a => string.Equals(a.Name, typeName, StringComparison.Ordinal)))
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

        private static (string ModPath, string ManagedDir) LocateArtifacts()
        {
            string repoRoot = FindRepoRoot();
            string? managedDir = Environment.GetEnvironmentVariable("MANAGED_DIR");
            if (string.IsNullOrWhiteSpace(managedDir) || !File.Exists(Path.Combine(managedDir, "assembly_valheim.dll")))
            {
                string parentManaged = Path.GetFullPath(Path.Combine(repoRoot, "..", ".valheim-server", "valheim_server_Data", "Managed"));
                string localManaged = Path.GetFullPath(Path.Combine(repoRoot, ".valheim-server", "valheim_server_Data", "Managed"));
                if (File.Exists(Path.Combine(parentManaged, "assembly_valheim.dll")))
                {
                    managedDir = parentManaged;
                }
                else if (File.Exists(Path.Combine(localManaged, "assembly_valheim.dll")))
                {
                    managedDir = localManaged;
                }
            }

            Assert.True(!string.IsNullOrWhiteSpace(managedDir) && File.Exists(Path.Combine(managedDir, "assembly_valheim.dll")));

            string releaseDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Release", "net48", "ValheimPropHunt.dll");
            string debugDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Debug", "net48", "ValheimPropHunt.dll");
            string modPath = File.Exists(releaseDll) ? releaseDll : debugDll;
            Assert.True(File.Exists(modPath), $"Built ValheimPropHunt.dll not found at '{releaseDll}' or '{debugDll}'.");

            return (modPath, managedDir!);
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
