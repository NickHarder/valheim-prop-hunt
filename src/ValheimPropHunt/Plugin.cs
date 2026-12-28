using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Match;
using ValheimPropHunt.Stealth;
using ValheimPropHunt.UI;

namespace ValheimPropHunt
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.nharder.valheimprophunt";
        public const string PluginName = "ValheimPropHunt";
        public const string PluginVersion = "1.0.0";

        public static Plugin Instance { get; private set; }

        private Harmony _harmony;
        private bool _isHeadless;

        private void Awake()
        {
            Instance = this;
            _isHeadless = GUIManager.IsHeadless();

            PropHuntConfig.Bind(Config);
            PropWhitelist.Initialize();
            MatchStateMachine.InitializeRpcs();

            CommandManager.Instance.AddConsoleCommand(new PropHuntConsoleCommand());

            if (!_isHeadless)
            {
                PropHuntHud.Initialize();
            }

            _harmony = Harmony.CreateAndPatchAll(typeof(Plugin).Assembly, PluginGuid);
            Jotunn.Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                MatchStateMachine.TickServer(Time.deltaTime);
            }

            if (!_isHeadless)
            {
                PropSampler.Update();
                PropOrbitCameraPatches.UpdateLocalPropControls();
                SpectatorDeathPatches.SyncAllSpectators();
                SkyArenaManager.CheckLocalOutOfBounds();
                TauntAudioManager.UpdateInput();
                PropHuntHud.UpdateHud();
            }
        }

        private void OnDestroy()
        {
            if (Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
            {
                CharacterSnapshotService.RestoreLocalSnapshot(Player.m_localPlayer);
            }

            MatchStateMachine.Shutdown();

            if (!_isHeadless)
            {
                PropHuntHud.ResetHudState();
                PropHuntHud.Dispose();
            }

            CleanupRuntimeState(resetWorldSession: true);

            _harmony?.UnpatchSelf();
            _harmony = null;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private static void CleanupRuntimeState(bool resetWorldSession)
        {
            DisguiseVisualController.ClearAllDisguises();
            PropColliderController.RestoreAllColliders();
            SpectatorDeathPatches.ExitAllSpectators();
            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();
            HoverSpoofPatches.ClearAllSpoofProxies();
            ForcedPvpPatches.ResetPvpLock();
            SkyArenaManager.ResetDaylightOverride();
            TauntAudioManager.ResetTimers();
            PropSampler.ResetCooldown();
            PropHuntHud.ResetHudState();
            SwingWrongHitDebouncer.Reset();
            PropHuntConfig.ClearSyncedOverrides();
            PropWhitelist.Initialize();

            if (resetWorldSession)
            {
                PropHuntState.ResetWorldSession();
            }
            else
            {
                PropHuntState.ResetAllState();
            }
        }

        internal static void ExecuteCommand(string[] args, Action<string> reply)
        {
            Action<string> respond = reply ?? (msg => Jotunn.Logger.LogInfo(msg));

            if (args == null || args.Length == 0)
            {
                respond("Usage: /ph <start [arena|random] | practice [hider|seeker] [arena] | stop | arenas | status | taunt | audit>");
                return;
            }

            string subcommand = args[0].Trim().ToLowerInvariant();
            switch (subcommand)
            {
                case "start":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to start a Prop Hunt match.");
                        return;
                    }

                    if (!ZNet.instance.IsServer())
                    {
                        MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                        respond("Sent /ph start request to dedicated server.");
                        return;
                    }

                    string arenaName = args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1).Trim() : null;
                    if (MatchStateMachine.StartMatch(arenaName))
                    {
                        respond($"Starting Prop Hunt match (arena: {(string.IsNullOrEmpty(arenaName) ? "auto-rotation" : arenaName)})...");
                    }
                    else
                    {
                        respond("Could not start match (a round is already active or starting).");
                    }
                    return;
                }

                case "practice":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to start practice mode.");
                        return;
                    }

                    if (!ZNet.instance.IsServer())
                    {
                        MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                        respond("Sent /ph practice request to dedicated server.");
                        return;
                    }

                    MatchMode mode = MatchMode.PracticeHider;
                    string arenaName = null;
                    if (args.Length > 1)
                    {
                        string roleArg = args[1].Trim().ToLowerInvariant();
                        if (roleArg == "seeker" || roleArg == "decoy" || roleArg == "decoys")
                        {
                            mode = MatchMode.PracticeSeeker;
                            if (args.Length > 2)
                            {
                                arenaName = string.Join(" ", args, 2, args.Length - 2).Trim();
                            }
                        }
                        else if (roleArg == "hider")
                        {
                            mode = MatchMode.PracticeHider;
                            if (args.Length > 2)
                            {
                                arenaName = string.Join(" ", args, 2, args.Length - 2).Trim();
                            }
                        }
                        else
                        {
                            arenaName = string.Join(" ", args, 1, args.Length - 1).Trim();
                        }
                    }

                    if (MatchStateMachine.StartPracticeMatch(mode, arenaName))
                    {
                        respond($"Starting {mode} practice (arena: {(string.IsNullOrEmpty(arenaName) ? "auto-rotation" : arenaName)})...");
                    }
                    else
                    {
                        respond("Could not start practice match (a round is already active or starting).");
                    }
                    return;
                }

                case "stop":
                {
                    if (ZNet.instance == null)
                    {
                        respond("No active world.");
                        return;
                    }

                    if (!ZNet.instance.IsServer())
                    {
                        MatchStateMachine.RequestAdminCommand("stop");
                        respond("Sent /ph stop request to dedicated server.");
                        return;
                    }

                    MatchStateMachine.StopMatch();
                    respond("Stopped Prop Hunt match and restored player/arena state.");
                    return;
                }

                case "arenas":
                {
                    List<string> arenas = MatchStateMachine.GetAvailableArenas();
                    respond("Available arenas: " + (arenas.Count > 0 ? string.Join(", ", arenas) : "(none)"));
                    return;
                }

                case "status":
                {
                    Player local = Player.m_localPlayer;
                    PlayerRole role = local != null ? PropHuntState.GetRole(local) : PlayerRole.None;
                    string arenaLabel = string.IsNullOrEmpty(PropHuntState.ActiveArenaName) ? "None" : PropHuntState.ActiveArenaName;
                    string decoyInfo = PropHuntState.CurrentMode == MatchMode.PracticeSeeker
                        ? $" Decoys={PropHuntState.DecoysRemaining}/{PropHuntState.DecoysTotal}"
                        : string.Empty;
                    respond(
                        $"Prop Hunt | Mode={PropHuntState.CurrentMode} Arena={arenaLabel} Phase={PropHuntState.CurrentPhase} " +
                        $"Round={PropHuntState.RoundNumber} Time={PropHuntState.PhaseRemainingSec:0.0}s " +
                        $"Hiders={PropHuntState.HidersAlive} Seekers={PropHuntState.SeekersCount}{decoyInfo} Role={role}");
                    return;
                }

                case "taunt":
                {
                    Player local = Player.m_localPlayer;
                    if (local == null || !PropHuntState.IsRoundActive || PropHuntState.GetRole(local) != PlayerRole.Hider || !PropHuntState.IsAlive(local))
                    {
                        respond("Only alive Hiders in an active round can taunt.");
                        return;
                    }

                    if (!TauntAudioManager.TryTriggerLocalTaunt(grantReward: true))
                    {
                        respond($"Taunt on cooldown ({TauntAudioManager.CooldownRemaining:0.0}s remaining).");
                    }
                    return;
                }

                case "audit":
                {
                    respond(SkyArenaManager.RunLivePrefabAudit());
                    return;
                }

                default:
                    respond("Unknown subcommand. Usage: /ph <start [arena|random] | practice [hider|seeker] [arena] | stop | arenas | status | taunt | audit>");
                    return;
            }
        }

        private sealed class PropHuntConsoleCommand : ConsoleCommand
        {
            public override string Name => "ph";
            public override string Help => "Valheim Prop Hunt commands: ph <start [arena|random] | practice [hider|seeker] [arena] | stop | arenas | status | taunt | audit>";
            public override bool IsCheat => false;

            public override void Run(string[] args)
            {
                ExecuteCommand(args, msg => global::Console.instance?.Print(msg));
            }

            public override List<string> CommandOptionList()
            {
                var options = new List<string> { "start", "start random", "practice hider", "practice seeker", "stop", "arenas", "status", "taunt", "audit" };
                List<string> arenas = MatchStateMachine.GetAvailableArenas();
                for (int i = 0; i < arenas.Count; i++)
                {
                    options.Add($"start {arenas[i]}");
                    options.Add($"practice hider {arenas[i]}");
                    options.Add($"practice seeker {arenas[i]}");
                }
                return options;
            }
        }

        [HarmonyPatch]
        private static class LifecycleAndChatPatches
        {
            [HarmonyPatch(typeof(Chat), nameof(Chat.SendText), new[] { typeof(Talker.Type), typeof(string) })]
            [HarmonyPrefix]
            private static bool Chat_SendText_Prefix(Chat __instance, string text)
            {
                if (string.IsNullOrWhiteSpace(text))
                {
                    return true;
                }

                string trimmed = text.Trim();
                if (!trimmed.Equals("/ph", StringComparison.OrdinalIgnoreCase) &&
                    !trimmed.StartsWith("/ph ", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string remainder = trimmed.Length > 3 ? trimmed.Substring(3).Trim() : string.Empty;
                string[] args = string.IsNullOrEmpty(remainder)
                    ? Array.Empty<string>()
                    : remainder.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                ExecuteCommand(args, msg =>
                {
                    if (__instance != null)
                    {
                        __instance.AddString(msg);
                    }
                    else
                    {
                        Jotunn.Logger.LogInfo(msg);
                    }
                });

                return false;
            }

            [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.Awake))]
            [HarmonyPostfix]
            private static void ZNetScene_Awake_Postfix()
            {
                PropWhitelist.Initialize();
            }

            [HarmonyPatch(typeof(ZNet), nameof(ZNet.Start))]
            [HarmonyPostfix]
            private static void ZNet_Start_Postfix(ZNet __instance)
            {
                MatchStateMachine.ResetClientSessionState();
                CleanupRuntimeState(resetWorldSession: true);

                if (__instance != null && __instance.IsServer())
                {
                    ZdoArenaCleaner.CleanupOrphanedSkyZdos();
                }
            }

            [HarmonyPatch(typeof(ZNet), nameof(ZNet.Shutdown))]
            [HarmonyPrefix]
            private static void ZNet_Shutdown_Prefix(ZNet __instance)
            {
                if (Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.RestoreLocalSnapshot(Player.m_localPlayer);
                }

                if (__instance != null && __instance.IsServer())
                {
                    MatchStateMachine.StopMatch();
                }

                MatchStateMachine.ResetClientSessionState();
                CleanupRuntimeState(resetWorldSession: true);
            }
        }
    }
}
