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
    [SynchronizationMode(AdminOnlyStrictness.IfOnServer)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.nharder.valheimprophunt";
        public const string PluginName = "ValheimPropHunt";
        public const string PluginVersion = "1.7.0";

        public static Plugin Instance { get; private set; }

        private Harmony _harmony;
        private bool _isHeadless;

        private void Awake()
        {
            Instance = this;
            _isHeadless = GUIManager.IsHeadless();

            PropHuntConfig.Bind(Config);
            PropHuntConfig.EnableFileWatcher(Config);
            PropHuntConfig.OnServerConfigMutated += HandleServerConfigMutated;
            PropHuntBalanceConfig.Initialize();
            PropHuntBalanceConfig.OnBalanceChanged += HandleServerBalanceChanged;
            PropWhitelist.Initialize();
            MatchStateMachine.InitializeRpcs();
            PartyHubBridge.Register(
                "Prop Hunt",
                PluginVersion,
                PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value.ToString() : "F4",
                MatchModeExtensions.GetPartyHubSubModes(),
                () => MatchStateMachine.GetAvailableArenas().ToArray(),
                MatchStateMachine.StartLegFromPartyHub,
                MatchStateMachine.StopLegFromPartyHub,
                () => PropHuntState.IsInMatch || MatchStateMachine.IsPartyHubLegOrStartActive);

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
                PropHuntConfig.PollPendingDiskReload();
                PropHuntBalanceConfig.PollPendingReload();
                MatchStateMachine.TickServer(Time.deltaTime);
            }
            else if (ZNet.instance != null)
            {
                MatchStateMachine.TickClient(Time.deltaTime);
            }

            if (!_isHeadless)
            {
                PropSampler.Update();
                PropOrbitCameraPatches.UpdateLocalPropControls();
                DisguiseVisualController.TickDisguiseVisuals(Time.deltaTime);
                SpectatorDeathPatches.SyncAllSpectators();
                SkyArenaManager.CheckLocalOutOfBounds();
                TauntAudioManager.UpdateInput();
                HiderAbilityController.UpdateInput();
                ForcedPvpPatches.UpdateSeekerEchoRecon();
                PropHuntMusicController.UpdateMusic(Time.deltaTime);
                PropHuntTacticalRadar.UpdateRadar(Time.deltaTime);
                PropHuntHud.UpdateHud();
            }
        }

        private void OnDestroy()
        {
            PropHuntConfig.OnServerConfigMutated -= HandleServerConfigMutated;
            PropHuntConfig.DisposeFileWatcher();
            PropHuntBalanceConfig.OnBalanceChanged -= HandleServerBalanceChanged;
            PropHuntBalanceConfig.DisposeWatcher();

            if (Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
            {
                CharacterSnapshotService.RestoreAndSaveOnDisconnect(Player.m_localPlayer);
            }

            PropHuntState.SetCrossModActiveFlag(false);
            PartyHubBridge.Unregister();
            MatchStateMachine.Shutdown();
            PropHuntBotController.DestroyMaterials();
            GuessWhoNpcController.DestroyMaterials();
            PropHuntCustomModelBuilder.DisposeAll();

            if (!_isHeadless)
            {
                PropHuntMusicController.Reset();
                PropHuntTacticalRadar.Dispose();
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

        private static void HandleServerConfigMutated()
        {
            PropWhitelist.Initialize();
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                MatchStateMachine.SyncServerConfigToAll();
            }
        }

        private static void HandleServerBalanceChanged(PropHuntBalanceData _)
        {
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                MatchStateMachine.BroadcastServerBalanceToAll();
            }
        }

        private static void CleanupRuntimeState(bool resetWorldSession)
        {
            DisguiseVisualController.ClearAllDisguises();
            DisguiseVisualController.ClearAllFootprints();
            PropColliderController.RestoreAllColliders();
            SpectatorDeathPatches.ExitAllSpectators();
            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();
            HoverSpoofPatches.ClearAllSpoofProxies();
            SeekerLoadoutService.StripTemporaryKitItems(Player.m_localPlayer);
            ForcedPvpPatches.ResetFrostSlow();
            ForcedPvpPatches.ResetEchoAndTrapTimers();
            ForcedPvpPatches.ResetPvpLock();
            PropHuntBotController.ClearClientBots();
            GuessWhoNpcController.ClearClientVisuals();
            SkyArenaManager.ClearOdinStormRingVisual();
            SkyArenaManager.ClearWisplightShroudVisual();
            SkyArenaManager.ClearOdinRavenVisuals();
            SkyArenaManager.ClearArenaGadgetVisuals();
            SkyArenaManager.ClearGreatHallCustomDecorVisual();
            SkyArenaManager.ResetDaylightOverride();
            TauntAudioManager.ResetTimers();
            HiderAbilityController.ResetAll();
            PropSampler.ResetCooldown();
            PropHuntHud.ResetHudState();
            PropHuntMenuPanel.ResetState();
            PropHuntMusicController.Reset();
            PropHuntTacticalRadar.ClearRoundMarkers();
            PropHuntTacticalRadar.RestoreOriginalMap();
            SwingWrongHitDebouncer.Reset();

            if (resetWorldSession)
            {
                PropHuntConfig.ClearSyncedOverrides();
                PropWhitelist.Initialize();
                PropHuntState.ResetWorldSession();
            }
            else
            {
                PropWhitelist.Initialize();
                PropHuntState.ResetAllState();
            }
        }

        internal static void ExecuteCommand(string[] args, Action<string> reply)
        {
            Action<string> respond = reply ?? (msg => Jotunn.Logger.LogInfo(msg));

            if (args == null || args.Length == 0)
            {
                respond("Usage: /ph <start [arena|random] | practice [hider|seeker] [arena] | spectate | bots <0-4> | hiderbots <0-6> | stop | menu | mode <name> | preset <name> | profile <save|load|list|reset> [name] | kit <1-4|name> | vote <1-4> | set <key> <value> | reload | capture [radius] <name> [--save-only] | arenas | status | taunt | audit>");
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

                    if (PropHuntState.IsOtherPartyModActive(out string otherMod))
                    {
                        respond($"Cannot start Prop Hunt while {otherMod} is active. Disable {otherMod} first (e.g. press [F6] or run /ttt disable).");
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

                case "spectate":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to spectate a Prop Hunt match.");
                        return;
                    }

                    if (!PropHuntState.IsInMatch)
                    {
                        respond("No Prop Hunt match is currently in progress.");
                        return;
                    }

                    if (PropHuntState.IsLocalParticipant)
                    {
                        respond("You are already participating in the active Prop Hunt match.");
                        return;
                    }

                    MatchStateMachine.RequestJoinSpectatorClient();
                    respond("Requested Spectator join for the active Prop Hunt round.");
                    return;
                }

                case "bots":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to configure AI Seeker bots.");
                        return;
                    }

                    if (args.Length < 2)
                    {
                        respond($"Current AI Seeker Bots: {PropHuntConfig.EffectiveBotSeekerCount}. Usage: /ph bots <0-4>");
                        return;
                    }

                    if (!ZNet.instance.IsServer())
                    {
                        MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                        respond("Sent /ph bots request to server.");
                        return;
                    }

                    respond(MatchStateMachine.HandleBotCountCommand(args[1]));
                    return;
                }

                case "hiderbots":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to configure AI Hider bots.");
                        return;
                    }

                    if (args.Length < 2)
                    {
                        respond($"Current AI Hider Bots: {PropHuntConfig.EffectiveBotHiderCount}. Usage: /ph hiderbots <0-6>");
                        return;
                    }

                    if (!ZNet.instance.IsServer())
                    {
                        MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                        respond("Sent /ph hiderbots request to server.");
                        return;
                    }

                    respond(MatchStateMachine.HandleHiderBotCountCommand(args[1]));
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
                    if (ZNet.instance != null && !ZNet.instance.IsServer())
                    {
                        IReadOnlyList<string> synced = PropHuntState.ServerAvailableArenas;
                        if (synced != null && synced.Count > 0)
                        {
                            respond("Server arenas: " + string.Join(", ", synced));
                        }
                        else
                        {
                            respond("Requesting arena list from dedicated server...");
                        }

                        MatchStateMachine.RequestAdminCommand("arenas");
                        return;
                    }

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

                case "menu":
                {
                    if (GUIManager.IsHeadless())
                    {
                        respond("Prop Hunt menu UI is unavailable on headless servers.");
                        return;
                    }

                    PropHuntMenuPanel.ToggleMenu();
                    return;
                }

                case "vote":
                {
                    if (ZNet.instance == null || PropHuntState.CurrentPhase != PropHuntPhase.RoundEnd)
                    {
                        respond("Map voting is only active during the Round End screen.");
                        return;
                    }

                    if (args.Length < 2 || !int.TryParse(args[1].Trim(), out int voteSlot) || voteSlot < 1 || voteSlot > 4)
                    {
                        respond("Usage: /ph vote <1-4>");
                        return;
                    }

                    MatchStateMachine.SendMapVoteSelection(voteSlot - 1);
                    respond($"Voted for map option #{voteSlot}.");
                    return;
                }

                case "mode":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to change the match mode.");
                        return;
                    }

                    if (args.Length < 2)
                    {
                        respond($"Current mode: {PropHuntConfig.EffectiveSelectedMatchMode.ToDisplayName()}. Usage: /ph mode <standard|infected|proproulette|doppelganger|tagswap|freezetag|hunterrevenge|stormroyale|wisphunt|guesswho>");
                        return;
                    }

                    MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                    if (!ZNet.instance.IsServer())
                    {
                        respond("Sent /ph mode request to server.");
                    }
                    return;
                }

                case "preset":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to apply a rule preset.");
                        return;
                    }

                    if (args.Length < 2)
                    {
                        respond("Usage: /ph preset <classic|partychaos|hardcore|nighthunt|tinyterror>");
                        return;
                    }

                    MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                    if (!ZNet.instance.IsServer())
                    {
                        respond("Sent /ph preset request to server.");
                    }
                    return;
                }

                case "profile":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to manage saved profiles.");
                        return;
                    }

                    if (args.Length < 2)
                    {
                        respond("Usage: /ph profile <save|load|list|reset> [name]");
                        return;
                    }

                    MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                    if (!ZNet.instance.IsServer())
                    {
                        respond("Sent /ph profile request to server.");
                    }
                    return;
                }

                case "kit":
                {
                    if (args.Length < 2)
                    {
                        SeekerWeaponStats cur = SeekerWeaponCatalog.GetStats(PropHuntState.LocalSeekerLoadout);
                        string utilName = SeekerWeaponCatalog.GetUtilityDisplayName(PropHuntState.LocalSeekerUtility);
                        respond($"Current Seeker Kit: {cur.DisplayName} | Utility: {utilName}. Usage: /ph kit <1-4|scout|warden|breaker|sweeper|frost|harpoon>");
                        return;
                    }

                    string token = args[1].Trim().ToLowerInvariant();
                    switch (token)
                    {
                        case "1":
                        case "scout":
                        case "scoutblade":
                        case "knife":
                            SeekerLoadoutService.SelectLoadout(Player.m_localPlayer, SeekerLoadoutClass.ScoutBlade);
                            respond("Selected Seeker kit: Scout Blade.");
                            return;
                        case "2":
                        case "warden":
                        case "wardensword":
                        case "sword":
                            SeekerLoadoutService.SelectLoadout(Player.m_localPlayer, SeekerLoadoutClass.WardenSword);
                            respond("Selected Seeker kit: Warden Sword.");
                            return;
                        case "3":
                        case "breaker":
                        case "breakermace":
                        case "mace":
                            SeekerLoadoutService.SelectLoadout(Player.m_localPlayer, SeekerLoadoutClass.BreakerMace);
                            respond("Selected Seeker kit: Breaker Mace.");
                            return;
                        case "4":
                        case "sweeper":
                        case "sweeperpolearm":
                        case "polearm":
                        case "atgeir":
                            SeekerLoadoutService.SelectLoadout(Player.m_localPlayer, SeekerLoadoutClass.SweeperPolearm);
                            respond("Selected Seeker kit: Sweeper Polearm.");
                            return;
                        case "frost":
                        case "bow":
                        case "frosttagbow":
                            SeekerLoadoutService.SelectUtility(Player.m_localPlayer, SeekerUtilityType.FrostTagBow);
                            respond("Selected Seeker utility: Frost Tag Bow.");
                            return;
                        case "harpoon":
                        case "spear":
                        case "harpoontether":
                            SeekerLoadoutService.SelectUtility(Player.m_localPlayer, SeekerUtilityType.HarpoonTether);
                            respond("Selected Seeker utility: Harpoon Tether.");
                            return;
                        default:
                            respond($"Unknown kit '{args[1]}'. Usage: /ph kit <1-4|scout|warden|breaker|sweeper|frost|harpoon>");
                            return;
                    }
                }

                case "reload":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to reload server config.");
                        return;
                    }

                    MatchStateMachine.RequestAdminCommand("reload");
                    if (!ZNet.instance.IsServer())
                    {
                        respond("Sent /ph reload request to server.");
                    }
                    return;
                }

                case "set":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to change match rules.");
                        return;
                    }

                    if (args.Length < 2)
                    {
                        respond("Usage: /ph set <mode|weather|seekers|tierfilter|maxswaps|hiderjump|hidersprint|loadoutmode|roulettesec|mimics|infected|huntsec|prehidesec|autotaunt|forceautotaunt|whiff|airwhiff|autochain|anklebiter|stormring|wisphunt|ravens|forsaken|portals|mead|guesswhonpcs|maxspeed> [value]");
                        return;
                    }

                    MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                    if (!ZNet.instance.IsServer())
                    {
                        respond("Sent /ph set request to server.");
                    }
                    return;
                }

                case "capture":
                {
                    if (ZNet.instance == null)
                    {
                        respond("Must be in a loaded world to capture a base arena.");
                        return;
                    }

                    MatchStateMachine.RequestAdminCommand(string.Join(" ", args));
                    if (!ZNet.instance.IsServer())
                    {
                        respond("Sent /ph capture request to server.");
                    }
                    return;
                }

                case "audit":
                {
                    if (ZNet.instance != null && !ZNet.instance.IsServer())
                    {
                        MatchStateMachine.RequestAdminCommand("audit");
                        respond("Sent /ph audit request to server.");
                        return;
                    }

                    respond(SkyArenaManager.RunLivePrefabAudit());
                    return;
                }

                default:
                    respond("Unknown subcommand. Usage: /ph <start [arena|random] | practice [hider|seeker] [arena] | stop | menu | mode <name> | preset <name> | kit <1-4|name> | vote <1-4> | set <key> <value> | reload | capture [radius] <name> [--save-only] | arenas | status | taunt | audit>");
                    return;
            }
        }

        private sealed class PropHuntConsoleCommand : ConsoleCommand
        {
            public override string Name => "ph";
            public override string Help => "Valheim Prop Hunt commands: ph <start [arena|random] | practice [hider|seeker] [arena] | stop | menu | mode <name> | preset <name> | kit <1-4|name> | vote <1-4> | set <key> <value> | reload | capture [radius] <name> [--save-only] | arenas | status | taunt | audit>";
            public override bool IsCheat => false;

            public override void Run(string[] args)
            {
                ExecuteCommand(args, msg => global::Console.instance?.Print(msg));
            }

            public override List<string> CommandOptionList()
            {
                var options = new List<string>
                {
                    "start",
                    "start random",
                    "practice hider",
                    "practice seeker",
                    "spectate",
                    "bots 0",
                    "bots 1",
                    "bots 2",
                    "hiderbots 0",
                    "hiderbots 2",
                    "hiderbots 4",
                    "stop",
                    "menu",
                    "mode standard",
                    "mode infected",
                    "mode proproulette",
                    "mode doppelganger",
                    "mode tagswap",
                    "mode freezetag",
                    "mode hunterrevenge",
                    "mode stormroyale",
                    "mode wisphunt",
                    "mode guesswho",
                    "preset classic",
                    "preset partychaos",
                    "preset hardcore",
                    "preset nighthunt",
                    "preset tinyterror",
                    "profile list",
                    "profile save default",
                    "profile load default",
                    "profile reset",
                    "kit scout",
                    "kit warden",
                    "kit breaker",
                    "kit sweeper",
                    "kit frost",
                    "kit harpoon",
                    "reload",
                    "vote 1",
                    "vote 2",
                    "vote 3",
                    "vote 4",
                    "set weather clearnoon",
                    "set weather midnighttorchlight",
                    "set tierfilter all",
                    "set tierfilter smallonly",
                    "set maxswaps -1",
                    "set seekers 0",
                    "set loadoutmode matchkits",
                    "set hiderjump toggle",
                    "set hidersprint toggle",
                    "set infected toggle",
                    "set huntsec 180",
                    "set autotaunt 45",
                    "set whiff 5",
                    "set autochain toggle",
                    "set anklebiter toggle",
                    "set stormring toggle",
                    "set wisphunt toggle",
                    "set ravens toggle",
                    "set forsaken toggle",
                    "set portals toggle",
                    "set mead toggle",
                    "set guesswhonpcs 30",
                    "set maxspeed 1.55",
                    "set weatherfootprints toggle",
                    "set mirageswap toggle",
                    "set beehivedecoys toggle",
                    "set wardbell toggle",
                    "set tacticalradar toggle",
                    "set musicstingers toggle",
                    "capture 28 CapturedBase",
                    "arenas",
                    "status",
                    "taunt",
                    "audit"
                };
                IReadOnlyList<string> arenas = (ZNet.instance != null && !ZNet.instance.IsServer() && PropHuntState.ServerAvailableArenas.Count > 0)
                    ? PropHuntState.ServerAvailableArenas
                    : MatchStateMachine.GetAvailableArenas();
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
                    CharacterSnapshotService.RestoreAndSaveOnDisconnect(Player.m_localPlayer);
                }

                if (__instance != null && __instance.IsServer())
                {
                    MatchStateMachine.StopMatch();
                }

                PropHuntState.SetCrossModActiveFlag(false);
                MatchStateMachine.ResetClientSessionState();
                CleanupRuntimeState(resetWorldSession: true);
            }
        }
    }
}
