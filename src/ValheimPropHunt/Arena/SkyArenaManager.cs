using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.Arena
{
    public static class SkyArenaManager
    {
        public const string DefaultArenaName = "TavernCourtyard";
        private const string EmbeddedPrefix = "ValheimPropHunt.Arena.DefaultArenas.";
        private const float ArenaCleanupRadius = 120f;
        private const float OutOfBoundsRadius = 85f;
        private const float OutOfBoundsDropY = 10f;
        private const int DefaultBuildPiecesPerFrame = 96;
        private const int OdinStormBeaconCount = 16;
        private const float OdinStormPulseIntervalSeconds = 2.4f;
        private const string OdinStormPrimaryVfxPrefab = "vfx_odin_despawn";
        private const string OdinStormFallbackVfxPrefab = "fx_Lightning";
        private const float WisplightClearRadius = 8.5f;
        private const float WisplightShroudOuterRadius = 15.5f;
        private const float WisplightClearDensity = 0.032f;
        private const float WisplightShroudDensity = 0.095f;
        private const float WisplightOrbOrbitRadius = 0.65f;
        private const float WisplightOrbHeightOffset = 2.15f;
        private const float WisplightLightRange = 9.5f;
        private const float WisplightLightIntensity = 1.8f;
        private const float OdinRavenCircleRadius = 2.2f;
        private const float OdinRavenHeightOffset = 3.2f;
        private const float OdinRavenDefaultDuration = 4.5f;
        private const float PortalMinSeparationMeters = 18f;
        private const float FermenterMinSpacingMeters = 10f;
        private const int MaxFermenterTaps = 2;
        private const int MirageGhostEchoCount = 3;
        private const int MaxActiveMirageGhostVisuals = 24;
        private const float MirageGhostDurationSeconds = 0.35f;
        private const float MirageGhostStaggerSeconds = 0.03f;
        private const float MirageGhostUpwardDissolveMeters = 0.85f;
        public const float IndoorHallExtraGroundClearanceY = 0.45f;
        public const float GreatHallExteriorTreeClearRadiusMeters = 24f;
        public const float PreFueledArenaFireplaceFuel = 20f;
        public const float GreatHallHearthLightIntensity = 1.35f;
        public const float GreatHallHearthLightRange = 10.5f;
        public static readonly Color GreatHallHearthLightColor = new Color(0.98f, 0.49f, 0.16f, 1f); // #FA7D29
        public const float GreatHallChandelierLightIntensity = 1.65f;
        public const float GreatHallChandelierLightRange = 12.5f;
        public static readonly Color GreatHallChandelierLightColor = new Color(1.0f, 0.68f, 0.26f, 1f); // #FFAD42 warm orange-gold
        public const float GreatHallNaveBounceLightIntensity = 0.28f;
        public const float GreatHallNaveBounceLightRange = 8.5f;
        public static readonly Color GreatHallNaveBounceLightColor = new Color(0.92f, 0.75f, 0.54f, 1f); // #EBBF8A warm torchlit parchment-amber fill
        public const float GreatHallVanillaFireplaceLightIntensityScale = 0.42f;
        public const float GreatHallVanillaFireplaceLightRangeScale = 0.80f;

        public sealed class ArenaBuildResult
        {
            public bool Success;
            public Vector3 Origin;
            public Vector3 HiderSpawn;
            public Vector3 SeekerSpawn;
            public BlueprintDefinition Definition;
            public int SpawnedCount;
        }

        private sealed class CachedFileBlueprint
        {
            public DateTime LastWriteUtc;
            public BlueprintDefinition Definition;
        }

        private static readonly string[] BuiltInArenaNames =
        {
            "TavernCourtyard",
            "BlackForestOutpost",
            "VikingMeadhall",
            "VikingGreatHall",
            "MountainKeep",
            "DvergrDockyard",
            "AshlandsCitadel",
            "MistlandsLibrary",
            "SunkenCryptCourtyard",
            "DeepNorthMeadhall"
        };

        private static readonly string[] PreferredDecoyPrefabs =
        {
            "piece_chest_barrel",
            "piece_chair",
            "piece_chair02",
            "piece_chest_wood",
            "piece_chest_private",
            "piece_workbench_ext1",
            "piece_beehive",
            "Rock_3",
            "piece_chest",
            "piece_table_round",
            "piece_bench01",
            "piece_logbench01",
            "wood_stack",
            "stone_pile",
            "fermenter"
        };

        private static readonly string[] TwistAndExpansionAuditPrefabs =
        {
            "vfx_GP_Eikthyr",
            "vfx_GP_Bonemass",
            "sfx_GP_Activation",
            "sfx_power_eikthyr",
            "sfx_potion_health_medium",
            "vfx_portal",
            "sfx_portal_pass",
            "Hugin",
            "Munin",
            "portal_wood",
            "vfx_ice_hit",
            "Dverger"
        };

        private static readonly List<ZDOID> ActiveDecoyZdoIds = new List<ZDOID>();
        private static readonly List<ZDOID> ActiveMimicZdoIds = new List<ZDOID>();
        private static readonly List<ZDOID> ActiveServerArenaZdoIds = new List<ZDOID>();
        private static readonly List<ZDO> PinnedArenaZdos = new List<ZDO>();
        private static readonly HashSet<ZDO> PinnedArenaZdoSet = new HashSet<ZDO>();
        private static readonly List<GameObject> HiddenWorldFoliage = new List<GameObject>();
        private static FootprintBounds _activeGroundedFootprint;
        private static Vector3 _activeGroundedOrigin;
        private static float _nextGroundedFoliageSweepTime;
        private static Vector3? _pendingOpenWorldHereAnchor;
        private static readonly List<Rigidbody> SharedRigidbodies = new List<Rigidbody>(8);
        private static readonly List<CinderSpawner> SharedCinderSpawners = new List<CinderSpawner>(4);
        private static readonly List<Component> SharedVisualComponents = new List<Component>(64);
        private static readonly List<Component> StripStage1 = new List<Component>(24);
        private static readonly List<Component> StripStage1b = new List<Component>(16);
        private static readonly List<Component> StripStage2 = new List<Component>(4);
        private static readonly List<Component> StripStage3a = new List<Component>(4);
        private static readonly List<Component> StripStage3b = new List<Component>(16);
        private static readonly List<Component> StripStage3c = new List<Component>(8);
        private static readonly List<Component> StripStage4 = new List<Component>(8);
        private static readonly List<Renderer> SharedVisualRenderers = new List<Renderer>(16);
        private static ZNetScene _cachedPrefabNetScene;
        private static readonly Dictionary<string, GameObject> PrefabLookupCache =
            new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static Dictionary<string, string> _embeddedResourceNameLookup;
        private static readonly Dictionary<string, BlueprintDefinition> EmbeddedBlueprintCache =
            new Dictionary<string, BlueprintDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, CachedFileBlueprint> CustomBlueprintCache =
            new Dictionary<string, CachedFileBlueprint>(StringComparer.OrdinalIgnoreCase);

        private static int _nextArenaInstanceId = 1;
        private static int _activeArenaInstanceId;
        private static volatile bool _isBuildingArena;
        private static Vector3 _activeBuildOrigin;
        private static BlueprintDefinition _activeBlueprintDefinition;
        private static int _arrivedArenaRound = -1;
        private static bool _forceDaylightOverride;
        private static bool _savedEnvState;
        private static string _prevDebugEnv = string.Empty;
        private static bool _prevDebugTimeOfDay;
        private static float _prevDebugTime;

        private static GameObject _stormRingRoot;
        private static readonly GameObject[] StormRingBeacons = new GameObject[OdinStormBeaconCount];
        private static readonly Light[] StormRingLights = new Light[OdinStormBeaconCount];
        private static float _nextStormPulseTime;
        private static int _stormPulseIndex;

        private static bool _wisplightFogSaved;
        private static bool _prevFogEnabled;
        private static FogMode _prevFogMode;
        private static Color _prevFogColor;
        private static float _prevFogDensity;
        private static float _currentWisplightFogDensity = WisplightShroudDensity;
        private static bool _wisplightEnvSaved;
        private static string _prevWisplightForceEnv = string.Empty;
        private static GameObject _wisplightOrbsRoot;
        private static readonly List<GameObject> WisplightOrbPool = new List<GameObject>();

        private static readonly List<GameObject> ActiveRavenVisuals = new List<GameObject>();
        private static Material _glowParticleMaterial;
        private static Material _chandelierFlameMaterial;
        private static Texture2D _chandelierFlameTexture;

        private static readonly float[] MirageGhostFractions = { 0.25f, 0.55f, 0.85f };
        private static readonly Color[] MirageGhostColors =
        {
            new Color(0.28f, 0.90f, 1.00f, 0.62f),
            new Color(0.54f, 0.62f, 1.00f, 0.58f),
            new Color(0.76f, 0.36f, 1.00f, 0.54f)
        };
        private static readonly List<GameObject> ActiveMirageGhostVisuals = new List<GameObject>();
        private static Material _mirageGhostMaterial;
        private static bool _mirageGhostPropIdsInitialized;
        private static int _mirageGhostColorPropId;
        private static int _mirageGhostEmissionPropId;

        private static GameObject _gadgetVisualsRoot;
        private static GameObject _wardBellVisualRoot;
        private static GameObject _greatHallDecorRoot;
        private static Vector3 _greatHallDecorOrigin;
        private static bool _greatHallDecorActive;
        private static float _nextGreatHallHearthIgniteTime;

        private const float RunicBoundaryLightRange = 7f;
        private const float RunicBoundaryLightIntensity = 1.4f;
        private const float RunicBoundaryResnapIntervalSeconds = 1.25f;
        private static readonly Color RunicBoundaryGlowColor = new Color(0.55f, 0.90f, 0.82f, 1f);
        private static GameObject _runicBoundaryRoot;
        private static readonly GameObject[] RunicBoundaryStones = new GameObject[GroundedArenaLocator.RunicBoundaryStoneCount];
        private static readonly bool[] RunicBoundaryStoneSnapped = new bool[GroundedArenaLocator.RunicBoundaryStoneCount];
        private static Vector3 _runicBoundaryOrigin;
        private static float _runicBoundaryRadius;
        private static bool _runicBoundaryActive;
        private static float _runicBoundaryNextResnapTime;

        public static event Action OnLocalRingWardBell;

        public static int ActiveArenaInstanceId => _activeArenaInstanceId;

        internal static bool IsBuildingArena => _isBuildingArena;

        public static Vector3 ArenaOrigin =>
            PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                ? PropHuntState.ArenaOrigin
                : GetConfiguredArenaOrigin();

        public static bool IsOpenWorldArenaName(string arenaName) =>
            GroundedArenaLocator.IsOpenWorldArenaName(arenaName);

        public static bool IsIndoorHallArenaName(string arenaName) =>
            GroundedArenaLocator.IsIndoorHallArenaName(arenaName);

        public static void SetPendingOpenWorldHereAnchor(Vector3? anchor)
        {
            _pendingOpenWorldHereAnchor = anchor;
        }

        public static bool IsWithinActiveArena(Vector3 pos, float extraRadius = 0f)
        {
            if (!PropHuntState.IsInMatch)
            {
                return false;
            }

            Vector3 origin = ArenaOrigin;
            if (origin.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                if (pos.y < PropHuntState.SkyArenaMinAltitudeY)
                {
                    return false;
                }
            }
            else if (Mathf.Abs(pos.y - origin.y) > 45f)
            {
                return false;
            }

            float radius = Mathf.Max(32f, PropHuntState.ActiveArenaRadius) + Mathf.Max(0f, extraRadius);
            float dx = pos.x - origin.x;
            float dz = pos.z - origin.z;
            return (dx * dx + dz * dz) <= (radius * radius);
        }

        private static bool HasArenaTag(Component comp)
        {
            if (comp == null)
            {
                return false;
            }

            ZNetView nview = comp.GetComponentInParent<ZNetView>();
            if (nview == null || !nview.IsValid())
            {
                return false;
            }

            ZDO zdo = nview.GetZDO();
            return zdo != null && zdo.GetInt(PropHuntState.HashArenaTag, 0) != 0;
        }

        private static bool ShouldProtectArenaStructure(WearNTear wnt)
        {
            if (wnt == null)
            {
                return false;
            }

            if (HasArenaTag(wnt))
            {
                return true;
            }

            if (PropHuntState.IsInMatch && IsWithinActiveArena(wnt.transform.position, 8f))
            {
                return true;
            }

            if (_isBuildingArena && _activeBuildOrigin.sqrMagnitude > 1f)
            {
                Vector3 pos = wnt.transform.position;
                float dx = pos.x - _activeBuildOrigin.x;
                float dz = pos.z - _activeBuildOrigin.z;
                if ((dx * dx + dz * dz) <= (64f * 64f) && Mathf.Abs(pos.y - _activeBuildOrigin.y) <= 45f)
                {
                    return true;
                }
            }

            return false;
        }

        private static void PreWarpLocalHostForBuild(Vector3 targetOrigin)
        {
            if (GUIManager.IsHeadless() || Player.m_localPlayer == null)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            float safeY = targetOrigin.y;
            if (targetOrigin.y < PropHuntState.SkyArenaMinAltitudeY &&
                GroundedArenaLocator.TrySampleGroundHeight(targetOrigin, out float groundY))
            {
                safeY = Mathf.Max(safeY, groundY);
            }

            Vector3 warpPos = new Vector3(targetOrigin.x, safeY + 2.0f, targetOrigin.z);
            local.transform.position = warpPos;
            if (local.m_body != null)
            {
                local.m_body.position = warpPos;
                if (!local.m_body.isKinematic)
                {
                    local.m_body.linearVelocity = Vector3.zero;
                    local.m_body.angularVelocity = Vector3.zero;
                }
            }

            Physics.SyncTransforms();

            ZDO playerZdo = local.m_nview != null ? local.m_nview.GetZDO() : null;
            if (playerZdo != null && playerZdo.IsValid())
            {
                playerZdo.SetPosition(warpPos);
            }

            if (ZNet.instance != null)
            {
                ZNet.instance.SetReferencePosition(warpPos);
            }
        }

        internal static void RaiseLocalRingWardBell()
        {
            OnLocalRingWardBell?.Invoke();
        }

        internal static string LocalizeHoverText(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            return Localization.instance != null
                ? Localization.instance.Localize(raw)
                : raw.Replace("$KEY_Use", "E");
        }

        public sealed class CustomArenaPropProxy : MonoBehaviour, Hoverable
        {
            public string MappedVanillaPrefabName = string.Empty;
            public string DisplayName = string.Empty;

            public string GetHoverText()
            {
                string raw = string.IsNullOrEmpty(DisplayName) ? "Arena Prop" : DisplayName;
                return LocalizeHoverText(raw);
            }

            public string GetHoverName()
            {
                return GetHoverText();
            }

            public float GetHoverOffset() => 0.45f;
        }

        private sealed class WardBellProximityGlow : MonoBehaviour
        {
            public Light GlowLight;
            public float BaseIntensity = 1.9f;
            public float BaseRange = 7.0f;
            public float ProximityRadius = 3.8f;

            private void Update()
            {
                if (GlowLight == null)
                {
                    return;
                }

                Player local = Player.m_localPlayer;
                bool isNear = false;
                if (local != null && !local.IsDead() && PropHuntState.IsActiveHunt)
                {
                    Vector3 delta = local.transform.position - transform.position;
                    delta.y *= 0.5f;
                    isNear = delta.sqrMagnitude <= (ProximityRadius * ProximityRadius);
                }

                if (isNear)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
                    GlowLight.intensity = BaseIntensity + 1.15f + pulse * 0.55f;
                    GlowLight.range = BaseRange + 1.8f;
                }
                else
                {
                    GlowLight.intensity = BaseIntensity;
                    GlowLight.range = BaseRange;
                }
            }
        }

        private static bool _hasClientPortalA;
        private static bool _hasClientPortalB;
        private static Vector3 _clientPortalAPos;
        private static Vector3 _clientPortalBPos;
        private static readonly List<Vector3> ClientFermenterPositions = new List<Vector3>(4);

        public static bool TryGetClientWardBellPosition(out Vector3 pos)
        {
            if (_wardBellVisualRoot != null && _wardBellVisualRoot.activeInHierarchy)
            {
                pos = _wardBellVisualRoot.transform.position;
                return true;
            }

            pos = Vector3.zero;
            return false;
        }

        public static bool TryGetClientPortalPositions(out bool hasA, out Vector3 portalA, out bool hasB, out Vector3 portalB)
        {
            hasA = _hasClientPortalA && _gadgetVisualsRoot != null;
            hasB = _hasClientPortalB && _gadgetVisualsRoot != null;
            portalA = _clientPortalAPos;
            portalB = _clientPortalBPos;
            return hasA || hasB;
        }

        public static IReadOnlyList<Vector3> GetClientFermenterPositions()
        {
            return _gadgetVisualsRoot != null ? ClientFermenterPositions : (IReadOnlyList<Vector3>)Array.Empty<Vector3>();
        }

        public sealed class DvergrWardBellInteractable : MonoBehaviour, Hoverable, Interactable
        {
            public string GetHoverText()
            {
                if (!PropHuntState.IsActiveHunt || !PropHuntConfig.EffectiveWardBellEnabled)
                {
                    return "Dvergr Ward Bell";
                }

                Player local = Player.m_localPlayer;
                if (local == null || PropHuntState.GetRole(local) != PlayerRole.Seeker || !PropHuntState.IsAlive(local))
                {
                    return "Dvergr Ward Bell\n<color=yellow>Seekers can ring to rattle nearby props (+35% Surge to hit Hiders)</color>";
                }

                float cd = PropHuntState.LocalWardBellCooldownRemaining;
                if (cd > 0.1f)
                {
                    return $"Dvergr Ward Bell\n<color=orange>Recharging ({cd:0}s)</color>";
                }

                string raw = "Dvergr Ward Bell\n[<color=yellow><b>$KEY_Use</b></color>] Ring Ward Bell (shivers props within 11m)";
                return LocalizeHoverText(raw);
            }

            public string GetHoverName()
            {
                return "Dvergr Ward Bell";
            }

            public float GetHoverOffset() => 0.7f;

            public bool Interact(Humanoid user, bool hold, bool alt)
            {
                if (hold || alt)
                {
                    return false;
                }

                if (!PropHuntState.IsActiveHunt || !PropHuntConfig.EffectiveWardBellEnabled)
                {
                    return false;
                }

                Player player = user as Player ?? Player.m_localPlayer;
                if (player == null ||
                    player != Player.m_localPlayer ||
                    player.IsDead() ||
                    PropHuntState.GetRole(player) != PlayerRole.Seeker ||
                    !PropHuntState.IsAlive(player))
                {
                    return false;
                }

                if (PropHuntState.LocalWardBellCooldownRemaining > 0.1f)
                {
                    player.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Dvergr Ward Bell recharging ({PropHuntState.LocalWardBellCooldownRemaining:0}s)...",
                        0,
                        null,
                        false);
                    return true;
                }

                RaiseLocalRingWardBell();
                return true;
            }

            public bool UseItem(Humanoid user, ItemDrop.ItemData item)
            {
                return false;
            }
        }

        public static string CustomArenasDirectory =>
            Path.Combine(BepInEx.Paths.ConfigPath, "ValheimPropHunt", "Arenas");

        public static void InvalidateCustomBlueprintCache(string arenaName = null)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                CustomBlueprintCache.Clear();
                return;
            }

            string trimmed = arenaName.Trim();
            string normalizedKey = MatchSessionEngine.NormalizeArenaKey(trimmed);
            var keysToRemove = new List<string>();

            foreach (string pathKey in CustomBlueprintCache.Keys)
            {
                string fileStem = Path.GetFileNameWithoutExtension(pathKey);
                if (string.Equals(pathKey, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fileStem, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(normalizedKey) &&
                     string.Equals(MatchSessionEngine.NormalizeArenaKey(fileStem), normalizedKey, StringComparison.Ordinal)))
                {
                    keysToRemove.Add(pathKey);
                }
            }

            for (int i = 0; i < keysToRemove.Count; i++)
            {
                CustomBlueprintCache.Remove(keysToRemove[i]);
            }
        }

        public static List<string> GetAvailableArenas()
        {
            var arenas = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < BuiltInArenaNames.Length; i++)
            {
                if (seen.Add(BuiltInArenaNames[i]))
                {
                    arenas.Add(BuiltInArenaNames[i]);
                }
            }

            for (int i = 0; i < GroundedArenaLocator.OpenWorldArenaNames.Length; i++)
            {
                if (seen.Add(GroundedArenaLocator.OpenWorldArenaNames[i]))
                {
                    arenas.Add(GroundedArenaLocator.OpenWorldArenaNames[i]);
                }
            }

            try
            {
                Assembly asm = typeof(SkyArenaManager).Assembly;
                string[] resources = asm.GetManifestResourceNames();
                for (int i = 0; i < resources.Length; i++)
                {
                    string res = resources[i];
                    if (res.StartsWith(EmbeddedPrefix, StringComparison.OrdinalIgnoreCase) &&
                        res.EndsWith(".blueprint", StringComparison.OrdinalIgnoreCase))
                    {
                        string name = res.Substring(
                            EmbeddedPrefix.Length,
                            res.Length - EmbeddedPrefix.Length - ".blueprint".Length);
                        if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                        {
                            arenas.Add(name);
                        }
                    }
                }

                if (Directory.Exists(CustomArenasDirectory))
                {
                    string[] files = Directory.GetFiles(CustomArenasDirectory, "*.blueprint", SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string name = Path.GetFileNameWithoutExtension(files[i]);
                        if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                        {
                            arenas.Add(name);
                        }
                    }
                }

                List<string> pluginFiles = EnumeratePluginArenaBlueprintFiles();
                for (int i = 0; i < pluginFiles.Count; i++)
                {
                    string name = Path.GetFileNameWithoutExtension(pluginFiles[i]);
                    if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                    {
                        arenas.Add(name);
                    }
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Error enumerating arenas: {ex.Message}");
            }

            return arenas;
        }

        public static Vector3 GetConfiguredArenaOrigin()
        {
            float x = PropHuntConfig.ArenaCenterX != null ? PropHuntConfig.ArenaCenterX.Value : 4096f;
            float y = PropHuntConfig.ArenaAltitudeY != null ? Mathf.Max(5500f, PropHuntConfig.ArenaAltitudeY.Value) : 5600f;
            float z = PropHuntConfig.ArenaCenterZ != null ? PropHuntConfig.ArenaCenterZ.Value : 4096f;
            return new Vector3(x, y, z);
        }

        public static void PokeArenaZones(Vector3 origin)
        {
            if (ZoneSystem.instance == null)
            {
                return;
            }

            Vector2s centerZone = ZoneSystem.GetZone(origin);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var zone = new Vector2s((short)(centerZone.x + dx), (short)(centerZone.y + dz));
                    ZoneSystem.instance.PokeLocalZone(zone);
                }
            }
        }

        public static bool IsArenaAreaReady(Vector3 origin)
        {
            if (ZNetScene.instance != null && !ZNetScene.instance.IsAreaReady(origin))
            {
                return false;
            }

            if (ZoneSystem.instance != null)
            {
                Vector2s centerZone = ZoneSystem.GetZone(origin);
                return ZoneSystem.instance.IsZoneLoaded(centerZone);
            }

            return true;
        }

        public static bool BuildArenaServer(
            string arenaName,
            out Vector3 origin,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn)
        {
            return BuildArenaServer(arenaName, out origin, out hiderSpawn, out seekerSpawn, out _);
        }

        public static bool BuildArenaServer(
            string arenaName,
            out Vector3 origin,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn,
            out BlueprintDefinition builtDefinition)
        {
            origin = GetConfiguredArenaOrigin();
            hiderSpawn = origin + new Vector3(6f, 0.5f, -2f);
            seekerSpawn = origin + new Vector3(-7f, 0.5f, 0f);
            builtDefinition = null;

            bool openWorld = ShouldUseOpenWorldMode(arenaName);
            if (openWorld)
            {
                return BuildOpenWorldArenaServer(arenaName, out origin, out hiderSpawn, out seekerSpawn);
            }

            _isBuildingArena = true;
            _activeBuildOrigin = origin;
            try
            {
                bool grounded = ShouldUseGroundedMode(arenaName);
                if (grounded)
                {
                    BlueprintDefinition previewDef = LoadBlueprint(arenaName);
                    FootprintBounds scoutFootprint = previewDef != null
                        ? GroundedArenaLocator.ComputeBlueprintFootprint(previewDef)
                        : default;
                    if (GroundedArenaLocator.TryScoutBiomeSite(arenaName, scoutFootprint, out Vector3 scoutedSite))
                    {
                        origin = scoutedSite;
                        _activeBuildOrigin = origin;
                        PreWarpLocalHostForBuild(origin);
                        if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                        {
                            ZNet.instance.SetReferencePosition(origin);
                        }

                        PokeArenaZones(origin);
                    }
                }

                if (!PrepareArenaBuild(arenaName, origin, out BlueprintDefinition definition, out List<BlueprintPiece> pieces))
                {
                    return false;
                }

                FootprintBounds footprint = GroundedArenaLocator.ComputeBlueprintFootprint(definition);
                float minGroundY = origin.y;
                float maxGroundY = origin.y;
                bool builtOnGround = grounded && origin.y < PropHuntState.SkyArenaMinAltitudeY;
                if (builtOnGround)
                {
                    GroundedArenaLocator.SampleFootprintGroundHeights(origin, footprint, out minGroundY, out maxGroundY);
                    bool isIndoorHall = GroundedArenaLocator.IsIndoorHallArenaName(arenaName) ||
                                        GroundedArenaLocator.IsIndoorHallArenaName(definition.Name);
                    float groundedY = GroundedArenaLocator.ComputeGroundedOriginY(maxGroundY) +
                                      (isIndoorHall ? IndoorHallExtraGroundClearanceY : 0f);
                    origin = new Vector3(origin.x, groundedY, origin.z);
                    _activeBuildOrigin = origin;
                    _activeGroundedFootprint = footprint;
                    _activeGroundedOrigin = origin;
                    _nextGroundedFoliageSweepTime = Time.unscaledTime + 1.5f;
                    HideGroundedArenaFoliage(origin, footprint, arenaName, definition.Name);
                }

                List<Vector2> floorTileXZ = builtOnGround ? CollectFloorTileXZ(pieces) : null;
                int spawnedCount = 0;
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (SpawnSingleArenaPiece(pieces[i], origin, _activeArenaInstanceId, builtOnGround, floorTileXZ))
                    {
                        spawnedCount++;
                    }
                }

                if (builtOnGround)
                {
                    ArenaBiomeProfile profile = GroundedArenaLocator.GetBiomeProfileForArena(arenaName);
                    List<SkirtPiecePlacement> skirtPieces = GroundedArenaLocator.ComputeFoundationSkirtPieces(
                        footprint,
                        origin.y,
                        minGroundY,
                        profile.UseBlackMarbleSkirt);
                    for (int i = 0; i < skirtPieces.Count; i++)
                    {
                        if (SpawnSkirtPiece(skirtPieces[i], origin, _activeArenaInstanceId))
                        {
                            spawnedCount++;
                        }
                    }

                    float stepSampleY = origin.y;
                    float stepFallbackY = minGroundY;
                    List<SkirtPiecePlacement> entranceSteps = GroundedArenaLocator.ComputeExteriorEntranceSteps(
                        footprint,
                        origin.x,
                        stepSampleY,
                        origin.z,
                        (wx, wz) => GroundedArenaLocator.TrySampleGroundHeight(new Vector3(wx, stepSampleY, wz), out float gy) ? gy : stepFallbackY);
                    for (int i = 0; i < entranceSteps.Count; i++)
                    {
                        if (SpawnSkirtPiece(entranceSteps[i], origin, _activeArenaInstanceId))
                        {
                            spawnedCount++;
                        }
                    }

                    HideGroundedArenaFoliage(origin, footprint, arenaName, definition.Name);
                }

                PropHuntState.IsOpenWorldMatch = false;
                PropHuntState.ActiveArenaRadius = Mathf.Max(28f, footprint.HalfExtentMax + 6f);
                FinalizeArenaBuild(arenaName, definition, origin, spawnedCount, ref hiderSpawn, ref seekerSpawn);
                builtDefinition = definition;
                return spawnedCount > 0;
            }
            finally
            {
                _isBuildingArena = false;
                _activeBuildOrigin = Vector3.zero;
            }
        }

        public static IEnumerator BuildArenaServerRoutine(
            string arenaName,
            ArenaBuildResult result,
            int piecesPerFrame = DefaultBuildPiecesPerFrame)
        {
            if (result == null)
            {
                yield break;
            }

            Vector3 origin = GetConfiguredArenaOrigin();
            Vector3 hiderSpawn = origin + new Vector3(6f, 0.5f, -2f);
            Vector3 seekerSpawn = origin + new Vector3(-7f, 0.5f, 0f);

            result.Success = false;
            result.Origin = origin;
            result.HiderSpawn = hiderSpawn;
            result.SeekerSpawn = seekerSpawn;
            result.Definition = null;
            result.SpawnedCount = 0;

            bool openWorld = ShouldUseOpenWorldMode(arenaName);
            if (openWorld)
            {
                yield return BuildOpenWorldArenaRoutine(arenaName, result);
                yield break;
            }

            _isBuildingArena = true;
            _activeBuildOrigin = origin;
            try
            {
                bool grounded = ShouldUseGroundedMode(arenaName);
                if (grounded)
                {
                    BlueprintDefinition previewDef = LoadBlueprint(arenaName);
                    FootprintBounds scoutFootprint = previewDef != null
                        ? GroundedArenaLocator.ComputeBlueprintFootprint(previewDef)
                        : default;
                    if (GroundedArenaLocator.TryScoutBiomeSite(arenaName, scoutFootprint, out Vector3 scoutedSite))
                    {
                        origin = scoutedSite;
                        _activeBuildOrigin = origin;

                        // Pre-warp listen-server host to the grounded arena site BEFORE spawning pieces
                        // so the target terrain/zone loads and ZNetScene keeps all spawned pieces active.
                        PreWarpLocalHostForBuild(origin);

                        if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                        {
                            ZNet.instance.SetReferencePosition(origin);
                        }

                        PokeArenaZones(origin);

                        float waited = 0f;
                        Vector2s targetZone = ZoneSystem.GetZone(origin);
                        while (ZoneSystem.instance != null && !ZoneSystem.instance.IsZoneLoaded(targetZone) && waited < 3.0f)
                        {
                            if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                            {
                                ZNet.instance.SetReferencePosition(origin);
                            }

                            PokeArenaZones(origin);
                            waited += Time.deltaTime;
                            yield return null;
                        }
                    }
                }

                if (!PrepareArenaBuild(arenaName, origin, out BlueprintDefinition definition, out List<BlueprintPiece> pieces))
                {
                    yield break;
                }

                FootprintBounds footprint = GroundedArenaLocator.ComputeBlueprintFootprint(definition);
                float minGroundY = origin.y;
                float maxGroundY = origin.y;
                bool builtOnGround = grounded && origin.y < PropHuntState.SkyArenaMinAltitudeY;
                if (builtOnGround)
                {
                    GroundedArenaLocator.SampleFootprintGroundHeights(origin, footprint, out minGroundY, out maxGroundY);
                    bool isIndoorHall = GroundedArenaLocator.IsIndoorHallArenaName(arenaName) ||
                                        GroundedArenaLocator.IsIndoorHallArenaName(definition.Name);
                    float groundedY = GroundedArenaLocator.ComputeGroundedOriginY(maxGroundY) +
                                      (isIndoorHall ? IndoorHallExtraGroundClearanceY : 0f);
                    origin = new Vector3(origin.x, groundedY, origin.z);
                    _activeBuildOrigin = origin;
                    PreWarpLocalHostForBuild(origin);
                    _activeGroundedFootprint = footprint;
                    _activeGroundedOrigin = origin;
                    _nextGroundedFoliageSweepTime = Time.unscaledTime + 1.5f;
                    HideGroundedArenaFoliage(origin, footprint, arenaName, definition.Name);
                }

                List<Vector2> floorTileXZ = builtOnGround ? CollectFloorTileXZ(pieces) : null;
                int batchSize = Math.Max(1, piecesPerFrame);
                int spawnedCount = 0;

                for (int i = 0; i < pieces.Count; i++)
                {
                    if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null)
                    {
                        yield break;
                    }

                    if (SpawnSingleArenaPiece(pieces[i], origin, _activeArenaInstanceId, builtOnGround, floorTileXZ))
                    {
                        spawnedCount++;
                    }

                    if (((i + 1) % batchSize) == 0 && (i + 1) < pieces.Count)
                    {
                        yield return null;
                    }
                }

                if (builtOnGround)
                {
                    ArenaBiomeProfile profile = GroundedArenaLocator.GetBiomeProfileForArena(arenaName);
                    List<SkirtPiecePlacement> skirtPieces = GroundedArenaLocator.ComputeFoundationSkirtPieces(
                        footprint,
                        origin.y,
                        minGroundY,
                        profile.UseBlackMarbleSkirt);
                    for (int i = 0; i < skirtPieces.Count; i++)
                    {
                        if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null)
                        {
                            yield break;
                        }

                        if (SpawnSkirtPiece(skirtPieces[i], origin, _activeArenaInstanceId))
                        {
                            spawnedCount++;
                        }

                        if (((i + 1) % batchSize) == 0 && (i + 1) < skirtPieces.Count)
                        {
                            yield return null;
                        }
                    }

                    List<SkirtPiecePlacement> entranceSteps = GroundedArenaLocator.ComputeExteriorEntranceSteps(
                        footprint,
                        origin.x,
                        origin.y,
                        origin.z,
                        (wx, wz) => GroundedArenaLocator.TrySampleGroundHeight(new Vector3(wx, origin.y, wz), out float gy) ? gy : minGroundY);
                    for (int i = 0; i < entranceSteps.Count; i++)
                    {
                        if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null)
                        {
                            yield break;
                        }

                        if (SpawnSkirtPiece(entranceSteps[i], origin, _activeArenaInstanceId))
                        {
                            spawnedCount++;
                        }
                    }

                    HideGroundedArenaFoliage(origin, footprint, arenaName, definition.Name);
                }

                PropHuntState.IsOpenWorldMatch = false;
                PropHuntState.ActiveArenaRadius = Mathf.Max(28f, footprint.HalfExtentMax + 6f);
                FinalizeArenaBuild(arenaName, definition, origin, spawnedCount, ref hiderSpawn, ref seekerSpawn);

                result.Origin = origin;
                result.HiderSpawn = hiderSpawn;
                result.SeekerSpawn = seekerSpawn;
                result.Definition = definition;
                result.SpawnedCount = spawnedCount;
                result.Success = spawnedCount > 0;
            }
            finally
            {
                _isBuildingArena = false;
                _activeBuildOrigin = Vector3.zero;
            }
        }

        private static bool ShouldUseOpenWorldMode(string arenaName)
        {
            if (GroundedArenaLocator.IsOpenWorldArenaName(arenaName))
            {
                return true;
            }

            return PropHuntConfig.IsOpenWorldPlacementMode && WorldGenerator.instance != null;
        }

        private static bool ShouldUseGroundedMode(string arenaName)
        {
            if (GroundedArenaLocator.IsOpenWorldArenaName(arenaName))
            {
                return false;
            }

            return PropHuntConfig.IsGroundedPlacementMode && WorldGenerator.instance != null;
        }

        private static bool BuildOpenWorldArenaServer(
            string arenaName,
            out Vector3 origin,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn)
        {
            origin = ResolveOpenWorldOrigin(arenaName);
            hiderSpawn = origin + new Vector3(8f, 0.35f, 0f);
            seekerSpawn = origin + new Vector3(-8f, 0.35f, 0f);

            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null)
            {
                return false;
            }

            _isBuildingArena = true;
            _activeBuildOrigin = origin;
            try
            {
                CleanupCurrentArena(origin);
                PreWarpLocalHostForBuild(origin);
                if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                {
                    ZNet.instance.SetReferencePosition(origin);
                }

                PokeArenaZones(origin);
                if (GroundedArenaLocator.TrySampleGroundHeight(origin, out float groundY) &&
                    groundY >= GroundedArenaLocator.WaterAvoidanceY)
                {
                    origin = new Vector3(origin.x, groundY, origin.z);
                    _activeBuildOrigin = origin;
                }

                int spawned = PopulateOpenWorldCampAndSpawns(arenaName, origin, out hiderSpawn, out seekerSpawn);
                return spawned >= 0;
            }
            finally
            {
                _isBuildingArena = false;
                _activeBuildOrigin = Vector3.zero;
            }
        }

        private static IEnumerator BuildOpenWorldArenaRoutine(string arenaName, ArenaBuildResult result)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null)
            {
                yield break;
            }

            _isBuildingArena = true;
            try
            {
                Vector3 origin = ResolveOpenWorldOrigin(arenaName);
                _activeBuildOrigin = origin;
                CleanupCurrentArena(origin);
                PreWarpLocalHostForBuild(origin);
                if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                {
                    ZNet.instance.SetReferencePosition(origin);
                }

                PokeArenaZones(origin);

                float waited = 0f;
                Vector2s zone = ZoneSystem.GetZone(origin);
                while (ZoneSystem.instance != null && !ZoneSystem.instance.IsZoneLoaded(zone) && waited < 3.0f)
                {
                    if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                    {
                        ZNet.instance.SetReferencePosition(origin);
                    }

                    PokeArenaZones(origin);
                    waited += Time.deltaTime;
                    yield return null;
                }

                if (GroundedArenaLocator.TrySampleGroundHeight(origin, out float groundY) &&
                    groundY >= GroundedArenaLocator.WaterAvoidanceY)
                {
                    origin = new Vector3(origin.x, groundY, origin.z);
                    _activeBuildOrigin = origin;
                }

                int spawned = PopulateOpenWorldCampAndSpawns(arenaName, origin, out Vector3 hiderSpawn, out Vector3 seekerSpawn);
                result.Origin = origin;
                result.HiderSpawn = hiderSpawn;
                result.SeekerSpawn = seekerSpawn;
                result.Definition = null;
                result.SpawnedCount = spawned;
                result.Success = true;
            }
            finally
            {
                _isBuildingArena = false;
                _activeBuildOrigin = Vector3.zero;
            }
        }

        private static Vector3 ResolveOpenWorldOrigin(string arenaName)
        {
            Vector3? explicitAnchor = _pendingOpenWorldHereAnchor;
            _pendingOpenWorldHereAnchor = null;

            string trimmed = arenaName?.Trim();
            if (string.Equals(trimmed, GroundedArenaLocator.OpenWorldHereName, StringComparison.OrdinalIgnoreCase))
            {
                if (GroundedArenaLocator.ResolveOpenWorldHereOrigin(explicitAnchor, out Vector3 hereOrigin))
                {
                    return hereOrigin;
                }
            }
            else if (string.Equals(trimmed, GroundedArenaLocator.OpenWorldRealVillageName, StringComparison.OrdinalIgnoreCase))
            {
                Vector3 nearPos = Vector3.zero;
                if (explicitAnchor.HasValue && explicitAnchor.Value.y < PropHuntState.SkyArenaMinAltitudeY)
                {
                    nearPos = explicitAnchor.Value;
                }
                else if (!GUIManager.IsHeadless() &&
                         Player.m_localPlayer != null &&
                         Player.m_localPlayer.transform.position.y < PropHuntState.SkyArenaMinAltitudeY)
                {
                    nearPos = Player.m_localPlayer.transform.position;
                }

                if (GroundedArenaLocator.TryLocateRealValheimVillage(nearPos, out Vector3 villageCenter, out string locName))
                {
                    Jotunn.Logger.LogInfo(
                        $"[SkyArenaManager] Selected real Valheim village '{locName}' at {villageCenter} for '{GroundedArenaLocator.OpenWorldRealVillageName}'.");
                    return villageCenter;
                }

                Jotunn.Logger.LogInfo(
                    $"[SkyArenaManager] No unwarded vanilla village available; falling back to '{GroundedArenaLocator.OpenWorldMeadowsName}'.");
                if (GroundedArenaLocator.TryScoutBiomeSite(GroundedArenaLocator.OpenWorldMeadowsName, out Vector3 meadowsFallback))
                {
                    return meadowsFallback;
                }
            }
            else if (GroundedArenaLocator.TryScoutBiomeSite(arenaName, out Vector3 scouted))
            {
                return scouted;
            }

            return GetConfiguredArenaOrigin();
        }

        private static int PopulateOpenWorldCampAndSpawns(
            string arenaName,
            Vector3 origin,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn)
        {
            _activeBlueprintDefinition = null;
            _activeArenaInstanceId = ++_nextArenaInstanceId;
            if (_activeArenaInstanceId == 0)
            {
                _activeArenaInstanceId = ++_nextArenaInstanceId;
            }

            float openRadius = PropHuntConfig.EffectiveOpenWorldRadius;
            var rng = new System.Random(Environment.TickCount ^ (_activeArenaInstanceId * 733));
            GroundedBiomeKind detectedBiome = WorldGenerator.instance != null
                ? GroundedArenaLocator.MapValheimBiome(WorldGenerator.instance.GetBiome(origin.x, origin.z))
                : GroundedBiomeKind.Meadows;
            string[] campPrefabs = GroundedArenaLocator.GetOpenWorldCampPropPrefabsForArena(arenaName, detectedBiome);

            const int targetCampProps = 14;
            int spawnedCount = 0;
            float maxCampRadius = Mathf.Min(openRadius * 0.65f, 24f);

            for (int attempt = 0; attempt < targetCampProps * 3 && spawnedCount < targetCampProps; attempt++)
            {
                string prefabName = campPrefabs[spawnedCount < campPrefabs.Length
                    ? spawnedCount
                    : rng.Next(0, campPrefabs.Length)];
                GameObject prefab = GetCachedPrefab(prefabName);
                if (prefab == null)
                {
                    continue;
                }

                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = spawnedCount == 0
                    ? 2.2f
                    : (3.0f + (float)rng.NextDouble() * Mathf.Max(4f, maxCampRadius - 3.0f));
                Vector3 candidate = new Vector3(
                    origin.x + Mathf.Cos(angle) * dist,
                    origin.y,
                    origin.z + Mathf.Sin(angle) * dist);

                if (GroundedArenaLocator.TrySampleGroundHeight(candidate, out float y))
                {
                    if (y < GroundedArenaLocator.WaterAvoidanceY)
                    {
                        continue;
                    }

                    candidate.y = y;
                }
                else if (origin.y < GroundedArenaLocator.WaterAvoidanceY)
                {
                    continue;
                }

                Quaternion yawRot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                Quaternion rot = ApplyOpenWorldTerrainSlopeTilt(candidate, yawRot, maxTiltDegrees: 12f);
                GameObject inst = InstantiateNonPersistentArenaPiece(prefab, candidate, rot);
                if (inst != null)
                {
                    ZDO zdo = ConfigureSpawnedArenaInstance(inst, _activeArenaInstanceId, isDecoy: false, hasNonUnitScale: false, Vector3.one);
                    PreFuelArenaFireplace(inst, zdo, prefabName);
                    spawnedCount++;
                }
            }

            PickOpenWorldSpawns(origin, openRadius, rng, out hiderSpawn, out seekerSpawn);

            string canonicalName = string.IsNullOrWhiteSpace(arenaName)
                ? GroundedArenaLocator.OpenWorldMeadowsName
                : arenaName.Trim();

            PropHuntState.ArenaOrigin = origin;
            PropHuntState.ActiveArenaName = canonicalName;
            PropHuntState.HiderSpawnPos = hiderSpawn;
            PropHuntState.SeekerSpawnPos = seekerSpawn;
            PropHuntState.IsOpenWorldMatch = true;
            PropHuntState.ActiveArenaRadius = openRadius;
            PropWhitelist.Initialize();
            SyncOpenWorldRunicBoundaryVisual(true, origin, openRadius);

            Jotunn.Logger.LogInfo(
                $"[SkyArenaManager] Prepared Open-World arena '{canonicalName}' (tag={_activeArenaInstanceId}, campProps={spawnedCount}, radius={openRadius:0}m) at {origin}.");
            return spawnedCount;
        }

        private static void PickOpenWorldSpawns(
            Vector3 origin,
            float openRadius,
            System.Random rng,
            out Vector3 hiderSpawn,
            out Vector3 seekerSpawn)
        {
            float spawnDist = Mathf.Clamp(openRadius * 0.34f, 8.5f, 18f);
            hiderSpawn = new Vector3(origin.x + spawnDist, origin.y + 0.35f, origin.z);
            seekerSpawn = new Vector3(origin.x - spawnDist, origin.y + 0.35f, origin.z);

            float bestDistSq = 0f;
            float minSepSq = 14f * 14f;

            for (int i = 0; i < 16; i++)
            {
                float angle = (float)((i * (Math.PI / 8.0)) + rng.NextDouble() * 0.25);
                Vector3 a = new Vector3(
                    origin.x + Mathf.Cos(angle) * spawnDist,
                    origin.y,
                    origin.z + Mathf.Sin(angle) * spawnDist);
                Vector3 b = new Vector3(
                    origin.x - Mathf.Cos(angle) * spawnDist,
                    origin.y,
                    origin.z - Mathf.Sin(angle) * spawnDist);

                if (!GroundedArenaLocator.TrySampleGroundHeight(a, out float ya) || ya < GroundedArenaLocator.WaterAvoidanceY)
                {
                    continue;
                }

                if (!GroundedArenaLocator.TrySampleGroundHeight(b, out float yb) || yb < GroundedArenaLocator.WaterAvoidanceY)
                {
                    continue;
                }

                float dx = a.x - b.x;
                float dz = a.z - b.z;
                float dSq = dx * dx + dz * dz;
                if (dSq >= minSepSq && dSq > bestDistSq)
                {
                    bestDistSq = dSq;
                    hiderSpawn = new Vector3(a.x, ya + 0.35f, a.z);
                    seekerSpawn = new Vector3(b.x, yb + 0.35f, b.z);
                }
            }
        }

        private static GameObject GetCachedPrefab(string prefabName)
        {
            ZNetScene netScene = ZNetScene.instance;
            if (netScene == null || string.IsNullOrWhiteSpace(prefabName))
            {
                return null;
            }

            if (_cachedPrefabNetScene != netScene)
            {
                _cachedPrefabNetScene = netScene;
                PrefabLookupCache.Clear();
            }

            if (PrefabLookupCache.TryGetValue(prefabName, out GameObject cached))
            {
                if (cached != null || ReferenceEquals(cached, null))
                {
                    return cached;
                }
            }

            GameObject resolved = netScene.GetPrefab(prefabName);
            PrefabLookupCache[prefabName] = resolved;
            return resolved;
        }

        private static bool SpawnSkirtPiece(SkirtPiecePlacement skirt, Vector3 origin, int arenaInstanceId)
        {
            GameObject prefab = GetCachedPrefab(skirt.Prefab);
            if (prefab == null)
            {
                return false;
            }

            Vector3 worldPos = new Vector3(origin.x + skirt.X, skirt.Y, origin.z + skirt.Z);
            Quaternion worldRot = Quaternion.Euler(0f, skirt.RotYawDeg, 0f);
            GameObject instance = InstantiateNonPersistentArenaPiece(prefab, worldPos, worldRot);
            if (instance == null)
            {
                return false;
            }

            ConfigureSpawnedArenaInstance(instance, arenaInstanceId, isDecoy: false, hasNonUnitScale: false, Vector3.one);
            return true;
        }

        private static bool PrepareArenaBuild(
            string arenaName,
            Vector3 origin,
            out BlueprintDefinition definition,
            out List<BlueprintPiece> pieces)
        {
            definition = null;
            pieces = null;

            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return false;
            }

            if (ZNetScene.instance == null)
            {
                Jotunn.Logger.LogError("[SkyArenaManager] ZNetScene.instance is null; cannot build arena.");
                return false;
            }

            CleanupCurrentArena(origin);
            PokeArenaZones(origin);

            definition = LoadBlueprint(arenaName);
            if (definition == null)
            {
                Jotunn.Logger.LogError($"[SkyArenaManager] Failed to load blueprint '{arenaName ?? DefaultArenaName}'.");
                return false;
            }

            _activeBlueprintDefinition = definition;

            _activeArenaInstanceId = ++_nextArenaInstanceId;
            if (_activeArenaInstanceId == 0)
            {
                _activeArenaInstanceId = ++_nextArenaInstanceId;
            }

            int seed = Environment.TickCount ^ (_activeArenaInstanceId * 397);
            pieces = BlueprintParser.ResolvePieces(definition, new System.Random(seed));

            bool isIndoorHall = GroundedArenaLocator.IsIndoorHallArenaName(arenaName) ||
                                GroundedArenaLocator.IsIndoorHallArenaName(definition.Name);
            if (isIndoorHall && pieces != null && pieces.Count > 0)
            {
                string[] indoorFallbacks = GroundedArenaLocator.IndoorHallPreferredPropPrefabs;
                int subIdx = Math.Abs(seed) % indoorFallbacks.Length;
                for (int i = 0; i < pieces.Count; i++)
                {
                    BlueprintPiece piece = pieces[i];
                    if (piece != null && GroundedArenaLocator.IsOutdoorNaturePropName(piece.Prefab))
                    {
                        piece.Prefab = indoorFallbacks[subIdx % indoorFallbacks.Length];
                        piece.Category = "Furniture";
                        subIdx++;
                    }
                }
            }

            return true;
        }

        private static List<Vector2> CollectFloorTileXZ(IReadOnlyList<BlueprintPiece> pieces)
        {
            var floorTileXZ = new List<Vector2>();
            if (pieces == null)
            {
                return floorTileXZ;
            }

            for (int i = 0; i < pieces.Count; i++)
            {
                BlueprintPiece p = pieces[i];
                if (p == null || string.IsNullOrWhiteSpace(p.Prefab))
                {
                    continue;
                }

                if (BlueprintParser.IsFloorLikePrefab(p.Prefab) ||
                    p.Prefab.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.Prefab.IndexOf("foundation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.Prefab.IndexOf("stair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.Prefab.IndexOf("roof", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    floorTileXZ.Add(new Vector2(p.Position.X, p.Position.Z));
                }
            }

            return floorTileXZ;
        }

        private static bool SpawnSingleArenaPiece(
            BlueprintPiece piece,
            Vector3 origin,
            int arenaInstanceId,
            bool builtOnGround = false,
            IReadOnlyList<Vector2> floorTileXZ = null)
        {
            GameObject prefab = GetCachedPrefab(piece.Prefab);
            if (prefab == null)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Prefab '{piece.Prefab}' missing in ZNetScene; skipping.");
                return false;
            }

            float worldX = origin.x + piece.Position.X;
            float worldZ = origin.z + piece.Position.Z;
            float bottomPivotYOffset = GroundedArenaLocator.ComputeBottomPivotWallYOffset(piece.Prefab, piece.Position.Y);
            float worldY = origin.y + piece.Position.Y + bottomPivotYOffset;
            if (builtOnGround &&
                GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                    piece.Prefab,
                    piece.Position.Y,
                    piece.Position.X,
                    piece.Position.Z,
                    floorTileXZ) &&
                GroundedArenaLocator.TrySampleGroundHeight(new Vector3(worldX, origin.y, worldZ), out float localGroundY))
            {
                worldY = localGroundY + Mathf.Max(0f, piece.Position.Y) + bottomPivotYOffset;
            }

            Vector3 worldPos = new Vector3(worldX, worldY, worldZ);
            Quaternion worldRot = new Quaternion(piece.Rotation.X, piece.Rotation.Y, piece.Rotation.Z, piece.Rotation.W);
            if (worldRot.x == 0f && worldRot.y == 0f && worldRot.z == 0f && worldRot.w == 0f)
            {
                worldRot = Quaternion.identity;
            }

            GameObject instance = InstantiateNonPersistentArenaPiece(prefab, worldPos, worldRot);
            if (instance == null)
            {
                return false;
            }

            bool hasNonUnitScale =
                Mathf.Abs(piece.Scale.X - 1f) > 0.001f ||
                Mathf.Abs(piece.Scale.Y - 1f) > 0.001f ||
                Mathf.Abs(piece.Scale.Z - 1f) > 0.001f;
            Vector3 scale = hasNonUnitScale
                ? new Vector3(piece.Scale.X, piece.Scale.Y, piece.Scale.Z)
                : Vector3.one;

            if (hasNonUnitScale)
            {
                instance.transform.localScale = scale;
            }

            ZDO zdo = ConfigureSpawnedArenaInstance(instance, arenaInstanceId, isDecoy: false, hasNonUnitScale, scale);
            PreFuelArenaFireplace(instance, zdo, piece.Prefab);
            return true;
        }

        public static bool IsPreFueledArenaFireplacePrefab(string prefabName)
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

            return string.Equals(trimmed, "hearth", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(trimmed, "fire_pit", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(trimmed, "bonfire", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(trimmed, "piece_brazierceiling01", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(trimmed, "piece_brazierfloor01", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(trimmed, "piece_groundtorch_wood", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(trimmed, "piece_groundtorch_blue", StringComparison.OrdinalIgnoreCase);
        }

        private static void PreFuelArenaFireplace(GameObject instance, ZDO zdo, string prefabName)
        {
            if (instance == null || !IsPreFueledArenaFireplacePrefab(prefabName))
            {
                return;
            }

            if (zdo != null && zdo.IsValid())
            {
                zdo.Set(ZDOVars.s_fuel, PreFueledArenaFireplaceFuel);
                if (ZNet.instance != null)
                {
                    zdo.Set(ZDOVars.s_lastTime, ZNet.instance.GetTime().Ticks);
                }
            }

            Fireplace[] fireplaces = instance.GetComponentsInChildren<Fireplace>(true);
            for (int i = 0; i < fireplaces.Length; i++)
            {
                Fireplace fp = fireplaces[i];
                if (fp == null)
                {
                    continue;
                }

                fp.m_startFuel = PreFueledArenaFireplaceFuel;
                if (fp.m_maxFuel < PreFueledArenaFireplaceFuel)
                {
                    fp.m_maxFuel = PreFueledArenaFireplaceFuel;
                }

                fp.m_infiniteFuel = true;
                fp.m_disableCoverCheck = true;
                fp.m_blocked = false;
                fp.m_wet = false;

                try
                {
                    fp.UpdateFireplace();
                }
                catch
                {
                    // Safe fallback on headless or partial init; ZDO fuel + active flame objects remain set.
                }

                // Force roaring flames & embers active immediately AFTER UpdateFireplace() so both
                // central stone hearths visibly roar on frame 1 (no Pre-Hide warm-up delay).
                fp.m_enabledObject?.SetActive(true);
                fp.m_enabledObjectHigh?.SetActive(true);
                fp.m_enabledObjectLow?.SetActive(false);
                fp.m_fullObject?.SetActive(true);
                fp.m_emptyObject?.SetActive(false);

                WarmupFireplaceParticles(fp.m_enabledObject);
                WarmupFireplaceParticles(fp.m_enabledObjectHigh);

                if (IsVikingGreatHallArenaName(PropHuntState.ActiveArenaName))
                {
                    ToneDownGreatHallFireplaceVisuals(fp);
                }
            }
        }

        private static void WarmupFireplaceParticles(GameObject flameRoot)
        {
            if (flameRoot == null || GUIManager.IsHeadless())
            {
                return;
            }

            ParticleSystem[] systems = flameRoot.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null)
                {
                    continue;
                }

                if (!ps.gameObject.activeSelf)
                {
                    ps.gameObject.SetActive(true);
                }

                if (!ps.isPlaying || ps.particleCount == 0)
                {
                    ps.Simulate(0.45f, withChildren: false, restart: false);
                    ps.Play(withChildren: false);
                }
            }
        }

        private static FootprintBounds ExpandFoliageClearanceFootprint(
            FootprintBounds footprint,
            string arenaName,
            string definitionName = null)
        {
            if (!footprint.Valid)
            {
                return footprint;
            }

            bool isGreatHall = IsVikingGreatHallArenaName(arenaName) ||
                               IsVikingGreatHallArenaName(definitionName);
            if (!isGreatHall)
            {
                return footprint;
            }

            float radius = GreatHallExteriorTreeClearRadiusMeters;
            return new FootprintBounds(
                Mathf.Min(footprint.MinX, -radius),
                Mathf.Max(footprint.MaxX, radius),
                Mathf.Min(footprint.MinZ, -radius),
                Mathf.Max(footprint.MaxZ, radius),
                valid: true);
        }

        private static int HideGroundedArenaFoliage(
            Vector3 origin,
            FootprintBounds footprint,
            string arenaName,
            string definitionName = null)
        {
            FootprintBounds clearBounds = ExpandFoliageClearanceFootprint(footprint, arenaName, definitionName);
            return GroundedArenaLocator.HideOverlappingWorldFoliage(origin, clearBounds, HiddenWorldFoliage);
        }

        private static void FinalizeArenaBuild(
            string arenaName,
            BlueprintDefinition definition,
            Vector3 origin,
            int spawnedCount,
            ref Vector3 hiderSpawn,
            ref Vector3 seekerSpawn)
        {
            if (definition.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hiderSnap))
            {
                hiderSpawn = origin + new Vector3(hiderSnap.Position.X, Mathf.Max(0.45f, hiderSnap.Position.Y), hiderSnap.Position.Z);
            }
            else
            {
                hiderSpawn = origin + new Vector3(6f, 0.50f, -2f);
            }

            if (definition.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seekerSnap))
            {
                seekerSpawn = origin + new Vector3(seekerSnap.Position.X, Mathf.Max(0.45f, seekerSnap.Position.Y), seekerSnap.Position.Z);
            }
            else
            {
                seekerSpawn = origin + new Vector3(-7f, 0.50f, 0f);
            }

            // Guarantee both spawns sit strictly ON the built floor (>= origin.y + 0.35f) rather than beneath it.
            hiderSpawn.y = Mathf.Max(hiderSpawn.y, origin.y + 0.35f);
            seekerSpawn.y = Mathf.Max(seekerSpawn.y, origin.y + 0.35f);

            PropHuntState.ArenaOrigin = origin;
            PropHuntState.ActiveArenaName = !string.IsNullOrWhiteSpace(definition.Name)
                ? definition.Name
                : (string.IsNullOrWhiteSpace(arenaName) ? DefaultArenaName : arenaName.Trim());
            PropHuntState.HiderSpawnPos = hiderSpawn;
            PropHuntState.SeekerSpawnPos = seekerSpawn;
            PropWhitelist.Initialize();
            SyncGreatHallCustomDecorVisual(true, origin, PropHuntState.ActiveArenaName);
            if (IsVikingGreatHallArenaName(PropHuntState.ActiveArenaName))
            {
                IgniteExistingGreatHallFireplaces(origin);
            }

            // Trigger Valheim 1.0 Recast NavMesh tile baking at Y = 5600m (unlocked by SkyArenaPathfindingPatches).
            if (Pathfinding.instance != null)
            {
                Vector3 navOrigin = ArenaOrigin;
                Pathfinding.instance.PokeArea(navOrigin, Pathfinding.AgentType.Humanoid);
                Pathfinding.instance.PokeArea(navOrigin + new Vector3(24f, 0f, 24f), Pathfinding.AgentType.Humanoid);
                Pathfinding.instance.PokeArea(navOrigin + new Vector3(-24f, 0f, 24f), Pathfinding.AgentType.Humanoid);
                Pathfinding.instance.PokeArea(navOrigin + new Vector3(24f, 0f, -24f), Pathfinding.AgentType.Humanoid);
                Pathfinding.instance.PokeArea(navOrigin + new Vector3(-24f, 0f, -24f), Pathfinding.AgentType.Humanoid);
            }

            Jotunn.Logger.LogInfo(
                $"[SkyArenaManager] Built arena '{PropHuntState.ActiveArenaName}' (tag={_activeArenaInstanceId}, pieces={spawnedCount}) at {origin}.");
        }

        public static int SpawnPracticeDecoysServer(Vector3 origin, BlueprintDefinition def, int count = 6)
        {
            ActiveDecoyZdoIds.Clear();
            PropHuntState.DecoysTotal = 0;
            PropHuntState.DecoysRemaining = 0;

            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || count <= 0)
            {
                return 0;
            }

            List<Vector3> candidatePositions = CollectOpenFloorPositions(origin, def);
            var rng = new System.Random(Environment.TickCount ^ (_activeArenaInstanceId * 919));
            ShuffleList(candidatePositions, rng);

            List<GameObject> validPrefabs = CollectThemedPropPrefabs(def);

            if (validPrefabs.Count == 0 || candidatePositions.Count == 0)
            {
                return 0;
            }

            int target = Math.Min(count, candidatePositions.Count);
            for (int i = 0; i < target; i++)
            {
                GameObject prefab = validPrefabs[rng.Next(0, validPrefabs.Count)];
                Vector3 basePos = candidatePositions[i];
                float jitterX = (float)(rng.NextDouble() * 0.9 - 0.45);
                float jitterZ = (float)(rng.NextDouble() * 0.9 - 0.45);
                Vector3 pos = basePos + new Vector3(jitterX, 0f, jitterZ);
                Quaternion rot = Quaternion.Euler(0f, rng.Next(0, 24) * 15f, 0f);

                GameObject instance = InstantiateNonPersistentArenaPiece(prefab, pos, rot);
                if (instance == null)
                {
                    continue;
                }

                ZDO zdo = ConfigureSpawnedArenaInstance(instance, _activeArenaInstanceId, isDecoy: true, hasNonUnitScale: false, Vector3.one);
                if (zdo != null && !zdo.m_uid.IsNone())
                {
                    ActiveDecoyZdoIds.Add(zdo.m_uid);
                }
            }

            PropHuntState.DecoysTotal = ActiveDecoyZdoIds.Count;
            PropHuntState.DecoysRemaining = ActiveDecoyZdoIds.Count;
            Jotunn.Logger.LogInfo($"[SkyArenaManager] Spawned {ActiveDecoyZdoIds.Count} practice decoy prop(s).");
            return ActiveDecoyZdoIds.Count;
        }

        public static int SpawnDoppelgangerMimicsServer(Vector3 origin, BlueprintDefinition def, int count)
        {
            ActiveMimicZdoIds.Clear();

            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || count <= 0)
            {
                return 0;
            }

            List<Vector3> candidatePositions = CollectOpenFloorPositions(origin, def, Math.Max(12, count));
            var rng = new System.Random(Environment.TickCount ^ (_activeArenaInstanceId * 1307));
            ShuffleList(candidatePositions, rng);

            List<GameObject> validPrefabs = CollectThemedPropPrefabs(def);
            if (validPrefabs.Count == 0 || candidatePositions.Count == 0)
            {
                return 0;
            }

            int target = Math.Min(count, candidatePositions.Count);
            for (int i = 0; i < target; i++)
            {
                GameObject prefab = validPrefabs[rng.Next(0, validPrefabs.Count)];
                Vector3 basePos = candidatePositions[i];
                float jitterX = (float)(rng.NextDouble() * 0.9 - 0.45);
                float jitterZ = (float)(rng.NextDouble() * 0.9 - 0.45);
                Vector3 pos = basePos + new Vector3(jitterX, 0f, jitterZ);
                Quaternion rot = Quaternion.Euler(0f, rng.Next(0, 24) * 15f, 0f);

                GameObject instance = InstantiateNonPersistentArenaPiece(prefab, pos, rot);
                if (instance == null)
                {
                    continue;
                }

                ZDO zdo = ConfigureSpawnedArenaInstance(instance, _activeArenaInstanceId, isDecoy: false, hasNonUnitScale: false, Vector3.one);
                if (zdo != null && zdo.IsValid() && !zdo.m_uid.IsNone())
                {
                    zdo.Set(PropHuntState.HashDecoyTag, PropHuntState.DecoyTagHiderClone);
                    zdo.Set(PropHuntState.HashDecoyOwner, 0L);
                    ActiveMimicZdoIds.Add(zdo.m_uid);
                }
            }

            Jotunn.Logger.LogInfo($"[SkyArenaManager] Spawned {ActiveMimicZdoIds.Count} Doppelganger mimic prop(s).");
            return ActiveMimicZdoIds.Count;
        }

        public static bool TryGetRandomMimicPosition(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (ZDOMan.instance == null)
            {
                return false;
            }

            PruneInvalidMimics();
            if (ActiveMimicZdoIds.Count == 0)
            {
                return false;
            }

            int idx = UnityEngine.Random.Range(0, ActiveMimicZdoIds.Count);
            ZDO zdo = ZDOMan.instance.GetZDO(ActiveMimicZdoIds[idx]);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            pos = zdo.GetPosition();
            return true;
        }

        public static bool TryDestroyDecoyServer(ZDOID zdoId, out int remaining)
        {
            remaining = ActiveDecoyZdoIds.Count;
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null || zdoId.IsNone())
            {
                return false;
            }

            bool tracked = ActiveDecoyZdoIds.Remove(zdoId);
            ZDO zdo = ZDOMan.instance.GetZDO(zdoId);
            bool isTaggedDecoy = zdo != null && zdo.IsValid() && zdo.GetInt(PropHuntState.HashDecoyTag, 0) == PropHuntState.DecoyTagPractice;

            if (!tracked && !isTaggedDecoy)
            {
                return false;
            }

            if (zdo != null && zdo.IsValid())
            {
                ZdoArenaCleaner.DestroyZdo(zdo);
            }

            PruneInvalidDecoys();
            remaining = ActiveDecoyZdoIds.Count;
            PropHuntState.DecoysRemaining = remaining;
            return true;
        }

        public static ZDOID SpawnHiderCloneDecoyServer(
            int prefabHash,
            Vector3 worldPos,
            float yawDegrees,
            float scaleHint,
            long ownerPlayerId)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || prefabHash == 0)
            {
                return ZDOID.None;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Cannot spawn Hider clone decoy: prefab hash {prefabHash} not found.");
                return ZDOID.None;
            }

            GameObject instance = InstantiateNonPersistentArenaPiece(prefab, worldPos, Quaternion.Euler(0f, yawDegrees, 0f));
            if (instance == null)
            {
                return ZDOID.None;
            }

            float clampedScale = (!float.IsNaN(scaleHint) && !float.IsInfinity(scaleHint) && scaleHint > 0.01f)
                ? Mathf.Clamp(scaleHint, 0.25f, 3f)
                : 1f;
            bool hasNonUnitScale = Mathf.Abs(clampedScale - 1f) > 0.001f;
            Vector3 scaleVec = hasNonUnitScale
                ? new Vector3(clampedScale, clampedScale, clampedScale)
                : Vector3.one;

            if (hasNonUnitScale)
            {
                instance.transform.localScale = scaleVec;
            }

            ZDO zdo = ConfigureSpawnedArenaInstance(instance, _activeArenaInstanceId, isDecoy: false, hasNonUnitScale, scaleVec);
            if (zdo == null || !zdo.IsValid() || zdo.m_uid.IsNone())
            {
                return ZDOID.None;
            }

            zdo.Set(PropHuntState.HashDecoyTag, PropHuntState.DecoyTagHiderClone);
            zdo.Set(PropHuntState.HashDecoyOwner, ownerPlayerId);
            return zdo.m_uid;
        }

        public static bool TryDestroyHiderCloneDecoyServer(ZDOID zdoId, out long ownerPlayerId)
        {
            ownerPlayerId = 0L;
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null || zdoId.IsNone())
            {
                return false;
            }

            ZDO zdo = ZDOMan.instance.GetZDO(zdoId);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            if (zdo.GetInt(PropHuntState.HashDecoyTag, 0) != PropHuntState.DecoyTagHiderClone)
            {
                return false;
            }

            ownerPlayerId = zdo.GetLong(PropHuntState.HashDecoyOwner, 0L);

            ZdoArenaCleaner.DestroyZdo(zdo);
            ActiveServerArenaZdoIds.Remove(zdoId);
            ActiveMimicZdoIds.Remove(zdoId);
            return true;
        }

        public static bool TryGetRandomDecoyPosition(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (ZDOMan.instance == null)
            {
                return false;
            }

            PruneInvalidDecoys();
            if (ActiveDecoyZdoIds.Count == 0)
            {
                return false;
            }

            int idx = UnityEngine.Random.Range(0, ActiveDecoyZdoIds.Count);
            ZDO zdo = ZDOMan.instance.GetZDO(ActiveDecoyZdoIds[idx]);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            pos = zdo.GetPosition();
            return true;
        }

        public static bool TryGetPracticeDecoyInstance(int index, out ZDOID zdoId, out GameObject instance)
        {
            zdoId = ZDOID.None;
            instance = null;

            if (ZNetScene.instance == null || ZDOMan.instance == null || ActiveDecoyZdoIds.Count == 0)
            {
                return false;
            }

            if (index < 0 || index >= ActiveDecoyZdoIds.Count)
            {
                return false;
            }

            ZDOID candidateId = ActiveDecoyZdoIds[index];
            if (candidateId.IsNone())
            {
                return false;
            }

            ZDO zdo = ZDOMan.instance.GetZDO(candidateId);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            GameObject found = ZNetScene.instance.FindInstance(candidateId);
            if (found == null)
            {
                return false;
            }

            zdoId = candidateId;
            instance = found;
            return true;
        }

        public static void CleanupCurrentArena(Vector3 center)
        {
            ActiveDecoyZdoIds.Clear();
            ActiveMimicZdoIds.Clear();
            PropHuntState.DecoysRemaining = 0;
            PropHuntState.DecoysTotal = 0;
            ClearOdinStormRingVisual();
            ClearWisplightShroudVisual();
            ClearOdinRavenVisuals();
            ClearMirageGhostVisuals();
            ClearArenaGadgetVisuals();
            ClearGreatHallCustomDecorVisual();
            ClearOpenWorldRunicBoundaryVisual();
            PinnedArenaZdos.Clear();
            PinnedArenaZdoSet.Clear();
            GroundedArenaLocator.RestoreHiddenWorldFoliage(HiddenWorldFoliage);
            _activeGroundedFootprint = default;
            _activeGroundedOrigin = Vector3.zero;
            _nextGroundedFoliageSweepTime = 0f;
            _activeBlueprintDefinition = null;

            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            if (ActiveServerArenaZdoIds.Count > 0)
            {
                ZdoArenaCleaner.DestroyTrackedZdos(ActiveServerArenaZdoIds);
                ActiveServerArenaZdoIds.Clear();
            }

            if (_activeArenaInstanceId != 0)
            {
                ZdoArenaCleaner.CleanupArena(_activeArenaInstanceId, center, ArenaCleanupRadius);
            }

            _activeArenaInstanceId = 0;
        }

        public static void ResetDaylightOverride()
        {
            _forceDaylightOverride = false;
            _arrivedArenaRound = -1;
            ClearOdinStormRingVisual();
            ClearWisplightShroudVisual();
            ClearOdinRavenVisuals();
            ClearMirageGhostVisuals();
            ClearArenaGadgetVisuals();
            ClearGreatHallCustomDecorVisual();
            ClearOpenWorldRunicBoundaryVisual();
            if (_glowParticleMaterial != null)
            {
                UnityEngine.Object.Destroy(_glowParticleMaterial);
                _glowParticleMaterial = null;
            }
            if (_chandelierFlameMaterial != null)
            {
                UnityEngine.Object.Destroy(_chandelierFlameMaterial);
                _chandelierFlameMaterial = null;
            }
            if (_chandelierFlameTexture != null)
            {
                UnityEngine.Object.Destroy(_chandelierFlameTexture);
                _chandelierFlameTexture = null;
            }

            GroundedArenaLocator.RestoreHiddenWorldFoliage(HiddenWorldFoliage);
            _activeGroundedFootprint = default;
            _activeGroundedOrigin = Vector3.zero;
            _nextGroundedFoliageSweepTime = 0f;
            RestoreEnvManOverride();
        }

        public static void UpdateOdinStormRingVisual(bool active, Vector3 center, float radius)
        {
            if (!active ||
                radius <= 0.5f ||
                GUIManager.IsHeadless() ||
                float.IsNaN(radius) ||
                float.IsInfinity(radius) ||
                float.IsNaN(center.x) ||
                float.IsNaN(center.y) ||
                float.IsNaN(center.z))
            {
                ClearOdinStormRingVisual();
                return;
            }

            EnsureOdinStormRingVisuals();
            if (_stormRingRoot == null)
            {
                return;
            }

            float time = Time.time;
            float angleOffset = time * 0.12f;

            for (int i = 0; i < OdinStormBeaconCount; i++)
            {
                GameObject beacon = StormRingBeacons[i];
                if (beacon == null)
                {
                    continue;
                }

                float angle = angleOffset + (i * (Mathf.PI * 2f / OdinStormBeaconCount));
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.z + Mathf.Sin(angle) * radius;
                float baseY = center.y;
                if (center.y < PropHuntState.SkyArenaMinAltitudeY &&
                    GroundedArenaLocator.TrySampleGroundHeight(new Vector3(x, center.y, z), out float terrainY))
                {
                    baseY = Mathf.Max(terrainY, GroundedArenaLocator.WaterAvoidanceY);
                }

                Vector3 beaconPos = new Vector3(x, baseY, z);
                beacon.transform.position = beaconPos;
                beacon.transform.rotation = HorizontalLookRotation(beaconPos, center);
                beacon.transform.localScale = Vector3.one;

                Light beaconLight = StormRingLights[i];
                if (beaconLight != null)
                {
                    float pulse = 0.78f + 0.22f * Mathf.Sin(time * 3.4f + i * 0.65f);
                    beaconLight.intensity = 1.85f * pulse;
                }

                if (!beacon.activeSelf)
                {
                    beacon.SetActive(true);
                }
            }

            if (time >= _nextStormPulseTime && ZNetScene.instance != null)
            {
                _nextStormPulseTime = time + OdinStormPulseIntervalSeconds;
                int idx = _stormPulseIndex % OdinStormBeaconCount;
                _stormPulseIndex = (_stormPulseIndex + 1) % OdinStormBeaconCount;
                GameObject beacon = StormRingBeacons[idx];
                if (beacon != null)
                {
                    Vector3 pulsePos = new Vector3(beacon.transform.position.x, beacon.transform.position.y + 0.45f, beacon.transform.position.z);
                    SpawnOdinStormRingVfxPulse(pulsePos);
                }
            }
        }

        public static void ClearOdinStormRingVisual()
        {
            for (int i = 0; i < StormRingBeacons.Length; i++)
            {
                if (StormRingBeacons[i] != null)
                {
                    UnityEngine.Object.Destroy(StormRingBeacons[i]);
                    StormRingBeacons[i] = null;
                }

                StormRingLights[i] = null;
            }

            if (_stormRingRoot != null)
            {
                UnityEngine.Object.Destroy(_stormRingRoot);
                _stormRingRoot = null;
            }

            _nextStormPulseTime = 0f;
            _stormPulseIndex = 0;
        }

        private static void EnsureOdinStormRingVisuals()
        {
            if (_stormRingRoot == null)
            {
                _stormRingRoot = new GameObject("PH_OdinStormRing");
                _stormRingRoot.hideFlags = HideFlags.HideAndDontSave;
            }

            for (int i = 0; i < OdinStormBeaconCount; i++)
            {
                if (StormRingBeacons[i] != null)
                {
                    continue;
                }

                var beacon = new GameObject($"PH_OdinStormBeacon_{i}");
                beacon.hideFlags = HideFlags.HideAndDontSave;
                beacon.SetActive(false);
                beacon.transform.SetParent(_stormRingRoot.transform, false);

                bool hasGuardStone = TryAttachZeroZdoVisualPrefab(beacon.transform, "guard_stone");
                bool hasBlueTorch = false;
                if (ZNetScene.instance != null)
                {
                    GameObject torchPrefab = GetCachedPrefab("piece_groundtorch_blue");
                    if (torchPrefab != null && TryAttachZeroZdoVisualPrefab(beacon.transform, torchPrefab, out GameObject torchHolder))
                    {
                        if (hasGuardStone && torchHolder != null)
                        {
                            torchHolder.transform.localPosition = new Vector3(0.42f, 0f, 0f);
                        }

                        hasBlueTorch = true;
                    }
                }

                if (!hasGuardStone && !hasBlueTorch)
                {
                    AttachGlowParticles(
                        beacon.transform,
                        "OdinStormWispParticles",
                        new Color(0.24f, 0.84f, 1.00f, 0.85f),
                        0.28f,
                        14f,
                        0.32f);
                    AttachRuneBeamLine(
                        beacon.transform,
                        "OdinStormRuneBeam",
                        4.5f,
                        0.14f,
                        new Color(0.20f, 0.82f, 1.00f, 0.82f),
                        new Color(0.20f, 0.82f, 1.00f, 0.0f));
                }
                else
                {
                    ParticleSystem wispCrown = AttachGlowParticles(
                        beacon.transform,
                        "OdinStormWispCrown",
                        new Color(0.26f, 0.84f, 1.00f, 0.78f),
                        0.20f,
                        8f,
                        0.24f);
                    if (wispCrown != null)
                    {
                        wispCrown.transform.localPosition = new Vector3(0f, 1.75f, 0f);
                    }
                }

                var lightObj = new GameObject("OdinStormBeaconLight");
                lightObj.hideFlags = HideFlags.HideAndDontSave;
                lightObj.transform.SetParent(beacon.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 1.65f, 0f);

                Light light = lightObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.22f, 0.82f, 1.00f, 1f);
                light.range = 7.5f;
                light.intensity = 1.85f;
                light.shadows = LightShadows.None;

                beacon.SetActive(true);
                StormRingBeacons[i] = beacon;
                StormRingLights[i] = light;
            }
        }

        private static void SpawnOdinStormRingVfxPulse(Vector3 position)
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = GetCachedPrefab(OdinStormPrimaryVfxPrefab)
                                ?? GetCachedPrefab(OdinStormFallbackVfxPrefab);
            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance, 2.5f);
            }
        }

        public static void UpdateWisplightShroudVisual(bool active, Player localPlayer, IReadOnlyList<Vector3> seekerPositions)
        {
            if (!active || GUIManager.IsHeadless() || localPlayer == null)
            {
                ClearWisplightShroudVisual();
                return;
            }

            Vector3 localPos = localPlayer.transform.position;
            if (!IsFiniteVector(localPos))
            {
                return;
            }

            if (!_wisplightFogSaved)
            {
                _prevFogEnabled = RenderSettings.fog;
                _prevFogMode = RenderSettings.fogMode;
                _prevFogColor = RenderSettings.fogColor;
                _prevFogDensity = RenderSettings.fogDensity;
                _currentWisplightFogDensity = RenderSettings.fog
                    ? Mathf.Clamp(RenderSettings.fogDensity, WisplightClearDensity, WisplightShroudDensity)
                    : WisplightShroudDensity;
                _wisplightFogSaved = true;
            }

            float nearestDist = float.MaxValue;
            if (PropHuntState.GetRole(localPlayer) == PlayerRole.Seeker)
            {
                nearestDist = 0f;
            }
            else if (seekerPositions != null)
            {
                for (int i = 0; i < seekerPositions.Count; i++)
                {
                    Vector3 seekerPos = seekerPositions[i];
                    if (!IsFiniteVector(seekerPos))
                    {
                        continue;
                    }

                    float dist = Vector3.Distance(localPos, seekerPos);
                    if (dist < nearestDist)
                    {
                        nearestDist = dist;
                    }
                }
            }

            float t = Mathf.InverseLerp(WisplightClearRadius, WisplightShroudOuterRadius, nearestDist);
            float smoothT = t * t * (3f - 2f * t);
            float targetDensity = Mathf.Lerp(WisplightClearDensity, WisplightShroudDensity, smoothT);
            float blend = Time.deltaTime > 0f ? Mathf.Clamp01(Time.deltaTime * 5.0f) : 1f;
            _currentWisplightFogDensity = Mathf.Lerp(_currentWisplightFogDensity, targetDensity, blend);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.16f, 0.24f, 0.38f, 1f);
            RenderSettings.fogDensity = _currentWisplightFogDensity;

            // Twilight Lantern Hunt Atmosphere: gently engage Valheim's native Misty environment
            // on grounded/open-world matches without fighting the sky daylight override.
            bool skyDaylightInCharge = _savedEnvState ||
                                       (ArenaOrigin.y >= PropHuntState.SkyArenaMinAltitudeY &&
                                        (_forceDaylightOverride || localPos.y >= PropHuntState.SkyArenaMinAltitudeY));
            if (!skyDaylightInCharge && EnvMan.instance != null)
            {
                if (!_wisplightEnvSaved)
                {
                    _prevWisplightForceEnv = EnvMan.instance.m_forceEnv ?? string.Empty;
                    _wisplightEnvSaved = true;
                }

                if (!string.Equals(EnvMan.instance.m_forceEnv, "Misty", StringComparison.OrdinalIgnoreCase))
                {
                    EnvMan.instance.SetForceEnvironment("Misty");
                }
            }

            int desiredCount = seekerPositions != null ? seekerPositions.Count : 0;
            if (desiredCount > 0)
            {
                EnsureWisplightOrbResources();
            }

            while (WisplightOrbPool.Count > desiredCount)
            {
                int lastIdx = WisplightOrbPool.Count - 1;
                GameObject excess = WisplightOrbPool[lastIdx];
                WisplightOrbPool.RemoveAt(lastIdx);
                if (excess != null)
                {
                    UnityEngine.Object.Destroy(excess);
                }
            }

            while (WisplightOrbPool.Count < desiredCount)
            {
                WisplightOrbPool.Add(CreateWisplightOrb(WisplightOrbPool.Count));
            }

            float time = Time.time;
            for (int i = 0; i < desiredCount; i++)
            {
                GameObject orb = WisplightOrbPool[i];
                if (orb == null)
                {
                    orb = CreateWisplightOrb(i);
                    WisplightOrbPool[i] = orb;
                }

                Vector3 seekerPos = seekerPositions[i];
                if (!IsFiniteVector(seekerPos))
                {
                    if (orb.activeSelf)
                    {
                        orb.SetActive(false);
                    }

                    continue;
                }

                float angle = time * 2.4f + i * 2.0943951f;
                float bob = Mathf.Sin(time * 3.6f + i * 1.3f) * 0.14f;
                Vector3 orbitOffset = new Vector3(
                    Mathf.Cos(angle) * WisplightOrbOrbitRadius,
                    WisplightOrbHeightOffset + bob,
                    Mathf.Sin(angle) * WisplightOrbOrbitRadius);
                orb.transform.position = seekerPos + orbitOffset;
                if (!orb.activeSelf)
                {
                    orb.SetActive(true);
                }
            }
        }

        public static void ClearWisplightShroudVisual()
        {
            if (_wisplightFogSaved)
            {
                RenderSettings.fog = _prevFogEnabled;
                RenderSettings.fogMode = _prevFogMode;
                RenderSettings.fogColor = _prevFogColor;
                RenderSettings.fogDensity = _prevFogDensity;
                _wisplightFogSaved = false;
            }

            if (_wisplightEnvSaved)
            {
                if (EnvMan.instance != null)
                {
                    EnvMan.instance.SetForceEnvironment(_prevWisplightForceEnv ?? string.Empty);
                }

                _prevWisplightForceEnv = string.Empty;
                _wisplightEnvSaved = false;
            }

            _currentWisplightFogDensity = WisplightShroudDensity;

            for (int i = 0; i < WisplightOrbPool.Count; i++)
            {
                if (WisplightOrbPool[i] != null)
                {
                    UnityEngine.Object.Destroy(WisplightOrbPool[i]);
                }
            }

            WisplightOrbPool.Clear();

            if (_wisplightOrbsRoot != null)
            {
                UnityEngine.Object.Destroy(_wisplightOrbsRoot);
                _wisplightOrbsRoot = null;
            }
        }

        private static void EnsureWisplightOrbResources()
        {
            if (_wisplightOrbsRoot == null)
            {
                _wisplightOrbsRoot = new GameObject("PH_WisplightOrbs");
                _wisplightOrbsRoot.hideFlags = HideFlags.HideAndDontSave;
            }
        }

        private static GameObject ResolveWisplightBallPrefab()
        {
            if (ObjectDB.instance != null && ObjectDB.instance.m_StatusEffects != null)
            {
                List<StatusEffect> effects = ObjectDB.instance.m_StatusEffects;
                for (int i = 0; i < effects.Count; i++)
                {
                    if (effects[i] is SE_Demister demister && demister.m_ballPrefab != null)
                    {
                        return demister.m_ballPrefab;
                    }
                }
            }

            if (ZNetScene.instance != null)
            {
                return GetCachedPrefab("LuredWisp")
                       ?? GetCachedPrefab("demister_ball")
                       ?? GetCachedPrefab("SurtlingCore");
            }

            return null;
        }

        private static GameObject CreateWisplightOrb(int index)
        {
            EnsureWisplightOrbResources();

            var orb = new GameObject($"PH_WisplightOrb_{index}");
            orb.hideFlags = HideFlags.HideAndDontSave;
            orb.SetActive(false);
            if (_wisplightOrbsRoot != null)
            {
                orb.transform.SetParent(_wisplightOrbsRoot.transform, false);
            }

            GameObject wispPrefab = ResolveWisplightBallPrefab();
            if (wispPrefab != null)
            {
                TryAttachZeroZdoVisualPrefab(orb.transform, wispPrefab, out _);
            }

            AttachGlowParticles(
                orb.transform,
                "WisplightOrbitAura",
                new Color(0.56f, 0.90f, 1.00f, 0.85f),
                0.18f,
                14f,
                0.22f);

            // Warm Dvergr lantern point light (primary illumination for Twilight Lantern Hunt)
            Light lanternLight = orb.AddComponent<Light>();
            lanternLight.type = LightType.Point;
            lanternLight.color = new Color(1.00f, 0.78f, 0.42f, 1.0f);
            lanternLight.range = WisplightLightRange;
            lanternLight.intensity = WisplightLightIntensity;
            lanternLight.shadows = LightShadows.None;

            // Secondary soft cyan wisp accent light blended with the Dvergr lantern glow
            var wispLightObj = new GameObject("WisplightCyanAccent");
            wispLightObj.hideFlags = HideFlags.HideAndDontSave;
            wispLightObj.transform.SetParent(orb.transform, false);
            wispLightObj.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            Light wispLight = wispLightObj.AddComponent<Light>();
            wispLight.type = LightType.Point;
            wispLight.color = new Color(0.40f, 0.92f, 1.00f, 1.0f);
            wispLight.range = 4.5f;
            wispLight.intensity = 0.75f;
            wispLight.shadows = LightShadows.None;

            orb.SetActive(true);
            return orb;
        }

        public static void SpawnOdinRavenVisitVisual(bool isHugin, Vector3 targetPos, float durationSeconds)
        {
            if (GUIManager.IsHeadless() || !IsFiniteVector(targetPos))
            {
                return;
            }

            PruneDestroyedRavenVisuals();

            float duration = Mathf.Clamp(
                (!float.IsNaN(durationSeconds) && !float.IsInfinity(durationSeconds) && durationSeconds > 0f)
                    ? durationSeconds
                    : OdinRavenDefaultDuration,
                0.5f,
                30f);

            Vector3 circleCenter = targetPos + Vector3.up * OdinRavenHeightOffset;
            var root = new GameObject(isHugin ? "PH_OdinRaven_Hugin" : "PH_OdinRaven_Munin");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.transform.position = circleCenter + new Vector3(OdinRavenCircleRadius, 0f, 0f);

            bool spawnedPrefabClone = TryAttachZeroZdoVisualPrefab(
                root.transform,
                isHugin ? "Hugin" : "Munin",
                "Seagal",
                "Crow");

            if (!spawnedPrefabClone)
            {
                BuildFallbackFlappingRaven(root.transform, isHugin);
            }

            Light accentLight = root.AddComponent<Light>();
            accentLight.type = LightType.Point;
            accentLight.color = isHugin
                ? new Color(0.35f, 0.85f, 1.00f, 1f)
                : new Color(0.85f, 0.55f, 1.00f, 1f);
            accentLight.range = 4.5f;
            accentLight.intensity = 1.1f;
            accentLight.shadows = LightShadows.None;

            OdinRavenCircleVisual driver = root.AddComponent<OdinRavenCircleVisual>();
            driver.Center = circleCenter;
            driver.Radius = OdinRavenCircleRadius;
            driver.Duration = duration;
            driver.OrbitSpeed = isHugin ? 2.35f : -2.35f;

            ActiveRavenVisuals.Add(root);

            Vector3 fxPos = targetPos + Vector3.up * 2.5f;
            SpawnOneShotVisualPrefab("vfx_odin_despawn", null, null, fxPos, 3f);
            SpawnOneShotVisualPrefab("sfx_crow_alert", "sfx_raven_caw", "sfx_odin_despawn", fxPos, 3.5f);
        }

        public static void ClearOdinRavenVisuals()
        {
            for (int i = 0; i < ActiveRavenVisuals.Count; i++)
            {
                if (ActiveRavenVisuals[i] != null)
                {
                    UnityEngine.Object.Destroy(ActiveRavenVisuals[i]);
                }
            }

            ActiveRavenVisuals.Clear();
        }

        private static void PruneDestroyedRavenVisuals()
        {
            for (int i = ActiveRavenVisuals.Count - 1; i >= 0; i--)
            {
                if (ActiveRavenVisuals[i] == null)
                {
                    ActiveRavenVisuals.RemoveAt(i);
                }
            }
        }

        private static void BuildFallbackFlappingRaven(Transform parent, bool isHugin)
        {
            Color wispColor = isHugin
                ? new Color(0.35f, 0.85f, 1.00f, 0.90f)
                : new Color(0.85f, 0.55f, 1.00f, 0.90f);
            AttachGlowParticles(parent, "RavenWispTrail", wispColor, 0.24f, 18f, 0.28f);

            var coreLightObj = new GameObject("RavenFallbackLight");
            coreLightObj.hideFlags = HideFlags.HideAndDontSave;
            coreLightObj.transform.SetParent(parent, false);
            Light coreLight = coreLightObj.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.color = wispColor;
            coreLight.range = 3.2f;
            coreLight.intensity = 1.4f;
            coreLight.shadows = LightShadows.None;
        }

        private sealed class OdinRavenCircleVisual : MonoBehaviour
        {
            public Vector3 Center;
            public float Radius = OdinRavenCircleRadius;
            public float Duration = OdinRavenDefaultDuration;
            public float OrbitSpeed = 2.35f;

            private float _elapsed;
            private float _angle;

            private void Update()
            {
                float dt = Time.deltaTime;
                _elapsed += dt;
                if (_elapsed >= Duration)
                {
                    Destroy(gameObject);
                    return;
                }

                _angle += OrbitSpeed * dt;
                float bob = Mathf.Sin(_elapsed * 4.5f) * 0.22f;
                Vector3 offset = new Vector3(Mathf.Cos(_angle) * Radius, bob, Mathf.Sin(_angle) * Radius);
                transform.position = Center + offset;

                float dirSign = OrbitSpeed >= 0f ? 1f : -1f;
                Vector3 tangent = new Vector3(-Mathf.Sin(_angle) * dirSign, 0f, Mathf.Cos(_angle) * dirSign);
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                }
            }

            private void OnDestroy()
            {
                ActiveRavenVisuals.Remove(gameObject);
            }
        }

        public static bool SelectArenaGadgetPositions(
            out Vector3 portalA,
            out Vector3 portalB,
            out List<Vector3> fermenters)
        {
            portalA = Vector3.zero;
            portalB = Vector3.zero;
            fermenters = new List<Vector3>();

            List<Vector3> candidates = CollectOpenFloorPositions();
            if (candidates == null || candidates.Count < 2)
            {
                return false;
            }

            var rng = new System.Random(Environment.TickCount ^ (_activeArenaInstanceId * 1543));
            ShuffleList(candidates, rng);

            int scanLimit = Math.Min(candidates.Count, 160);
            float minPortalDistSq = PortalMinSeparationMeters * PortalMinSeparationMeters;
            bool foundFarPair = false;
            int chosenA = -1;
            int chosenB = -1;
            float farthestDistSq = -1f;
            int farthestA = -1;
            int farthestB = -1;

            for (int i = 0; i < scanLimit; i++)
            {
                Vector3 a = candidates[i];
                for (int j = i + 1; j < scanLimit; j++)
                {
                    Vector3 b = candidates[j];
                    float distSq = (a - b).sqrMagnitude;
                    if (distSq > farthestDistSq)
                    {
                        farthestDistSq = distSq;
                        farthestA = i;
                        farthestB = j;
                    }

                    if (!foundFarPair && distSq >= minPortalDistSq)
                    {
                        foundFarPair = true;
                        chosenA = i;
                        chosenB = j;
                    }
                }
            }

            if (!foundFarPair)
            {
                if (farthestA < 0 || farthestB < 0 || farthestDistSq < 0.01f)
                {
                    return false;
                }

                chosenA = farthestA;
                chosenB = farthestB;
            }

            portalA = candidates[chosenA];
            portalB = candidates[chosenB];

            float minFermenterDistSq = FermenterMinSpacingMeters * FermenterMinSpacingMeters;
            for (int i = 0; i < candidates.Count && fermenters.Count < MaxFermenterTaps; i++)
            {
                if (i == chosenA || i == chosenB)
                {
                    continue;
                }

                Vector3 candidate = candidates[i];
                if ((candidate - portalA).sqrMagnitude < minFermenterDistSq ||
                    (candidate - portalB).sqrMagnitude < minFermenterDistSq)
                {
                    continue;
                }

                bool tooCloseToOther = false;
                for (int f = 0; f < fermenters.Count; f++)
                {
                    if ((candidate - fermenters[f]).sqrMagnitude < minFermenterDistSq)
                    {
                        tooCloseToOther = true;
                        break;
                    }
                }

                if (!tooCloseToOther)
                {
                    fermenters.Add(candidate);
                }
            }

            return true;
        }

        public static void SyncArenaGadgetVisuals(
            bool active,
            Vector3 portalA,
            Vector3 portalB,
            IReadOnlyList<Vector3> fermenters)
        {
            ClearArenaGadgetVisuals();

            if (!active || GUIManager.IsHeadless())
            {
                return;
            }

            _gadgetVisualsRoot = new GameObject("PH_ArenaGadgetVisuals");
            _gadgetVisualsRoot.hideFlags = HideFlags.HideAndDontSave;

            bool hasPortalA = IsFiniteVector(portalA) && portalA.sqrMagnitude > 1f;
            bool hasPortalB = IsFiniteVector(portalB) && portalB.sqrMagnitude > 1f;

            GameObject portalPrefab = GetCachedPrefab("portal_wood");

            if (hasPortalA)
            {
                _hasClientPortalA = true;
                _clientPortalAPos = portalA;
                Quaternion rotA = hasPortalB ? HorizontalLookRotation(portalA, portalB) : Quaternion.identity;
                SpawnArenaGadgetVisual(portalPrefab, "PH_BifrostPortal_A", portalA, rotA, isPortal: true);
            }

            if (hasPortalB)
            {
                _hasClientPortalB = true;
                _clientPortalBPos = portalB;
                Quaternion rotB = hasPortalA ? HorizontalLookRotation(portalB, portalA) : Quaternion.identity;
                SpawnArenaGadgetVisual(portalPrefab, "PH_BifrostPortal_B", portalB, rotB, isPortal: true);
            }

            if (fermenters != null && fermenters.Count > 0)
            {
                GameObject fermenterPrefab = GetCachedPrefab("fermenter");

                for (int i = 0; i < fermenters.Count; i++)
                {
                    Vector3 pos = fermenters[i];
                    if (!IsFiniteVector(pos) || pos.sqrMagnitude <= 1f)
                    {
                        continue;
                    }

                    ClientFermenterPositions.Add(pos);
                    Quaternion rot = Quaternion.Euler(0f, (i * 135f) % 360f, 0f);
                    SpawnArenaGadgetVisual(fermenterPrefab, $"PH_MeadFermenter_{i}", pos, rot, isPortal: false);
                }
            }
        }

        public static void SyncWardBellVisual(bool active, Vector3 arenaOrigin)
        {
            ClearWardBellVisualOnly();

            if (!active || !PropHuntConfig.EffectiveWardBellEnabled || GUIManager.IsHeadless())
            {
                return;
            }

            Vector3 bellPos = IsFiniteVector(arenaOrigin) && arenaOrigin.sqrMagnitude > 1f
                ? arenaOrigin
                : ArenaOrigin;
            bellPos = SnapWardBellToFloor(bellPos);

            int pieceLayer = LayerMask.NameToLayer("piece");
            if (pieceLayer < 0)
            {
                pieceLayer = 10;
            }

            var root = new GameObject("PH_DvergrWardBell");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.layer = pieceLayer;
            root.SetActive(false);
            root.transform.position = bellPos;
            root.transform.rotation = Quaternion.identity;

            bool spawnedClone = TryAttachZeroZdoVisualPrefab(
                root.transform,
                "piece_dvergr_lantern",
                "piece_brazierfloor01",
                "guard_stone",
                "piece_brazier_ceiling01",
                "DragonEgg");

            if (!spawnedClone)
            {
                BuildFallbackWardBellVisual(root.transform);
            }

            var lightObj = new GameObject("WardBellGlowLight");
            lightObj.hideFlags = HideFlags.HideAndDontSave;
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            Light glow = lightObj.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1.0f, 0.84f, 0.32f, 1f);
            glow.range = 7.0f;
            glow.intensity = 1.9f;
            glow.shadows = LightShadows.None;

            // Non-trigger raycastable interact collider on "piece" layer (10) so Valheim crosshair raycast hits DvergrWardBellInteractable.
            SphereCollider interactCol = root.AddComponent<SphereCollider>();
            interactCol.center = new Vector3(0f, 0.85f, 0f);
            interactCol.radius = 0.85f;
            interactCol.isTrigger = false;

            SetLayerRecursive(root.transform, pieceLayer);

            WardBellProximityGlow proxGlow = root.AddComponent<WardBellProximityGlow>();
            proxGlow.GlowLight = glow;
            proxGlow.BaseIntensity = 1.9f;
            proxGlow.BaseRange = 7.0f;
            proxGlow.ProximityRadius = 3.8f;

            root.AddComponent<DvergrWardBellInteractable>();
            root.SetActive(true);
            _wardBellVisualRoot = root;
        }

        private static void ClearWardBellVisualOnly()
        {
            if (_wardBellVisualRoot != null)
            {
                UnityEngine.Object.Destroy(_wardBellVisualRoot);
                _wardBellVisualRoot = null;
            }
        }

        private static Vector3 SnapWardBellToFloor(Vector3 pos)
        {
            int mask = ~((1 << 9) | (1 << 26));
            if (Physics.Raycast(pos + Vector3.up * 3.0f, Vector3.down, out RaycastHit hit, 8.0f, mask))
            {
                if (hit.point.y >= pos.y - 3.0f)
                {
                    return new Vector3(pos.x, hit.point.y, pos.z);
                }
            }

            return pos;
        }

        private static void BuildFallbackWardBellVisual(Transform parent)
        {
            ParticleSystem aura = AttachGlowParticles(
                parent,
                "WardBellAuraParticles",
                new Color(1.00f, 0.84f, 0.28f, 0.90f),
                0.26f,
                18f,
                0.34f);
            if (aura != null)
            {
                aura.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            }

            var beaconLightObj = new GameObject("WardBellFallbackLight");
            beaconLightObj.hideFlags = HideFlags.HideAndDontSave;
            beaconLightObj.transform.SetParent(parent, false);
            beaconLightObj.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            Light goldenLight = beaconLightObj.AddComponent<Light>();
            goldenLight.type = LightType.Point;
            goldenLight.color = new Color(1.00f, 0.82f, 0.28f, 1.0f);
            goldenLight.range = 4.5f;
            goldenLight.intensity = 1.6f;
            goldenLight.shadows = LightShadows.None;
        }

        public static void PlayWardBellGongEffect(Vector3 pos)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null || !IsFiniteVector(pos))
            {
                return;
            }

            SpawnOneShotVisualPrefab("sfx_dvergr_horn", "sfx_GP_Activation", "sfx_raid_start", pos, 4.0f);
            SpawnOneShotVisualPrefab("vfx_odin_despawn", "vfx_SawDust", null, pos + Vector3.up * 0.9f, 3.0f);
        }

        public static void PlayWardBellShiverEffect(Vector3 pos)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null || !IsFiniteVector(pos))
            {
                return;
            }

            SpawnOneShotVisualPrefab("vfx_SawDust", "vfx_odin_despawn", null, pos + Vector3.up * 0.45f, 2.5f);
        }

        public static void PlayMirageSwapEffect(Vector3 posA, Vector3 posB)
        {
            PlayMirageSwapEffect(posA, posB, null);
        }

        public static void PlayMirageSwapEffect(Vector3 posA, Vector3 posB, string propPrefabName = null)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null)
            {
                return;
            }

            bool validA = IsFiniteVector(posA);
            bool validB = IsFiniteVector(posB);

            if (validA)
            {
                SpawnOneShotVisualPrefab("vfx_odin_despawn", "vfx_SawDust", null, posA + Vector3.up * 0.4f, 2.5f);
                SpawnOneShotVisualPrefab("sfx_portal_pass", "sfx_GP_Activation", null, posA, 3.0f);
            }

            if (validB)
            {
                SpawnOneShotVisualPrefab("vfx_odin_despawn", "vfx_SawDust", null, posB + Vector3.up * 0.4f, 2.5f);
            }

            if (!validA || !validB)
            {
                return;
            }

            SpawnMirageGhostAfterimageTrail(posA, posB, propPrefabName);
        }

        public static void ClearMirageGhostVisuals()
        {
            for (int i = 0; i < ActiveMirageGhostVisuals.Count; i++)
            {
                if (ActiveMirageGhostVisuals[i] != null)
                {
                    UnityEngine.Object.Destroy(ActiveMirageGhostVisuals[i]);
                }
            }

            ActiveMirageGhostVisuals.Clear();

            if (_mirageGhostMaterial != null)
            {
                UnityEngine.Object.Destroy(_mirageGhostMaterial);
                _mirageGhostMaterial = null;
            }
        }

        private static void SpawnMirageGhostAfterimageTrail(Vector3 posA, Vector3 posB, string propPrefabName)
        {
            PruneMirageGhostVisuals();

            Material ghostMaterial = GetOrCreateMirageGhostMaterial();
            EnsureMirageGhostPropertyIds();
            GameObject propPrefab = !string.IsNullOrWhiteSpace(propPrefabName)
                ? GetCachedPrefab(propPrefabName)
                : null;

            Vector3 delta = posB - posA;
            float distance = delta.magnitude;
            Vector3 travelDir = distance > 0.001f ? (delta / distance) : Vector3.forward;
            Quaternion trailRot = HorizontalLookRotation(posA, posB);
            float stretchZ = Mathf.Clamp(1f + distance * 0.04f, 1.05f, 1.38f);
            Vector3 baseScale = new Vector3(1f, 1f, stretchZ);

            for (int i = 0; i < MirageGhostEchoCount; i++)
            {
                while (ActiveMirageGhostVisuals.Count >= MaxActiveMirageGhostVisuals)
                {
                    GameObject oldest = ActiveMirageGhostVisuals[0];
                    ActiveMirageGhostVisuals.RemoveAt(0);
                    if (oldest != null)
                    {
                        UnityEngine.Object.Destroy(oldest);
                    }
                }

                float frac = MirageGhostFractions[i];
                Color echoColor = MirageGhostColors[i];
                Vector3 echoPos = Vector3.Lerp(posA, posB, frac);

                var echoRoot = new GameObject($"PH_MirageGhostEcho_{i}");
                echoRoot.hideFlags = HideFlags.HideAndDontSave;
                echoRoot.SetActive(false);
                echoRoot.transform.position = echoPos;
                echoRoot.transform.rotation = trailRot;
                echoRoot.transform.localScale = baseScale;

                bool hasClonedMesh = false;
                if (propPrefab != null)
                {
                    GameObject clone = SpawnZeroZdoVisualClone(propPrefab, echoRoot.transform);
                    if (clone != null)
                    {
                        clone.transform.localPosition = Vector3.zero;
                        clone.transform.localRotation = Quaternion.identity;
                        StripVisualCloneComponents(clone);
                        DisableClonedAnimators(clone);
                        hasClonedMesh = ApplyMirageGhostMaterial(clone, ghostMaterial);
                    }
                }

                if (!hasClonedMesh)
                {
                    BuildFallbackMirageGhostSilhouette(echoRoot.transform, ghostMaterial);
                }

                Light echoLight = null;
                if (i == 1)
                {
                    var lightObj = new GameObject("MirageGhostGlow");
                    lightObj.hideFlags = HideFlags.HideAndDontSave;
                    lightObj.transform.SetParent(echoRoot.transform, false);
                    lightObj.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                    echoLight = lightObj.AddComponent<Light>();
                    echoLight.type = LightType.Point;
                    echoLight.color = new Color(echoColor.r, echoColor.g, echoColor.b, 1f);
                    echoLight.range = 4.2f;
                    echoLight.intensity = 1.6f;
                    echoLight.shadows = LightShadows.None;
                }

                Renderer[] renderers = echoRoot.GetComponentsInChildren<Renderer>(true);
                MirageGhostEchoVisual driver = echoRoot.AddComponent<MirageGhostEchoVisual>();
                driver.BasePosition = echoPos;
                driver.TravelDirection = travelDir;
                driver.BaseScale = baseScale;
                driver.BaseColor = echoColor;
                driver.Duration = MirageGhostDurationSeconds;
                driver.StartDelay = i * MirageGhostStaggerSeconds;
                driver.UpwardDissolveMeters = MirageGhostUpwardDissolveMeters;
                driver.Renderers = renderers;
                driver.GlowLight = echoLight;
                driver.InitialLightIntensity = echoLight != null ? echoLight.intensity : 0f;
                driver.InitializeVisualState();

                echoRoot.SetActive(true);
                ActiveMirageGhostVisuals.Add(echoRoot);
            }
        }

        private static void PruneMirageGhostVisuals()
        {
            for (int i = ActiveMirageGhostVisuals.Count - 1; i >= 0; i--)
            {
                if (ActiveMirageGhostVisuals[i] == null)
                {
                    ActiveMirageGhostVisuals.RemoveAt(i);
                }
            }
        }

        private static void EnsureMirageGhostPropertyIds()
        {
            if (_mirageGhostPropIdsInitialized)
            {
                return;
            }

            _mirageGhostColorPropId = Shader.PropertyToID("_Color");
            _mirageGhostEmissionPropId = Shader.PropertyToID("_EmissionColor");
            _mirageGhostPropIdsInitialized = true;
        }

        private static Material GetOrCreateMirageGhostMaterial()
        {
            if (_mirageGhostMaterial != null)
            {
                return _mirageGhostMaterial;
            }

            Shader shader = Shader.Find("Particles/Standard Unlit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default")
                            ?? Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader);
            mat.hideFlags = HideFlags.HideAndDontSave;
            mat.color = MirageGhostColors[0];

            if (string.Equals(shader.name, "Standard", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(shader.name, "Particles/Standard Unlit", StringComparison.OrdinalIgnoreCase))
            {
                mat.SetFloat("_Mode", 2f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
            }

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.45f, 0.72f, 1.00f, 1f) * 1.4f);
            }

            _mirageGhostMaterial = mat;
            return _mirageGhostMaterial;
        }

        private static void DisableClonedAnimators(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                {
                    animators[i].fireEvents = false;
                    animators[i].enabled = false;
                }
            }
        }

        private static bool ApplyMirageGhostMaterial(GameObject root, Material ghostMaterial)
        {
            if (root == null)
            {
                return false;
            }

            int meshRendererCount = 0;
            try
            {
                SharedVisualRenderers.Clear();
                root.GetComponentsInChildren(true, SharedVisualRenderers);
                for (int i = 0; i < SharedVisualRenderers.Count; i++)
                {
                    Renderer rend = SharedVisualRenderers[i];
                    if (rend == null)
                    {
                        continue;
                    }

                    if (rend is MeshRenderer || rend is SkinnedMeshRenderer)
                    {
                        if (ghostMaterial != null)
                        {
                            Material[] mats = rend.sharedMaterials;
                            if (mats != null && mats.Length > 1)
                            {
                                var replaced = new Material[mats.Length];
                                for (int m = 0; m < replaced.Length; m++)
                                {
                                    replaced[m] = ghostMaterial;
                                }

                                rend.sharedMaterials = replaced;
                            }
                            else
                            {
                                rend.sharedMaterial = ghostMaterial;
                            }
                        }

                        rend.shadowCastingMode = ShadowCastingMode.Off;
                        rend.receiveShadows = false;
                        rend.enabled = true;
                        meshRendererCount++;
                    }
                    else
                    {
                        rend.enabled = false;
                    }
                }
            }
            finally
            {
                SharedVisualRenderers.Clear();
            }

            return meshRendererCount > 0;
        }

        private static void BuildFallbackMirageGhostSilhouette(Transform parent, Material ghostMaterial)
        {
            GameObject fallbackPrefab = ResolveWisplightBallPrefab();
            if (fallbackPrefab != null)
            {
                var holder = new GameObject("MirageGhostFallbackHolder");
                holder.hideFlags = HideFlags.HideAndDontSave;
                holder.SetActive(false);
                holder.transform.SetParent(parent, false);
                holder.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                holder.transform.localRotation = Quaternion.identity;

                GameObject clone = SpawnZeroZdoVisualClone(fallbackPrefab, holder.transform);
                if (clone != null)
                {
                    clone.hideFlags = HideFlags.HideAndDontSave;
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;
                    StripVisualCloneComponents(clone);
                    DisableClonedAnimators(clone);
                    if (ApplyMirageGhostMaterial(clone, ghostMaterial))
                    {
                        holder.SetActive(true);
                        return;
                    }
                }

                UnityEngine.Object.Destroy(holder);
            }

            ParticleSystem wispPs = AttachGlowParticles(
                parent,
                "MirageGhostWispParticles",
                new Color(0.36f, 0.86f, 1.00f, 0.88f),
                0.28f,
                22f,
                0.35f);
            if (wispPs != null)
            {
                wispPs.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            }
        }

        private sealed class MirageGhostEchoVisual : MonoBehaviour
        {
            public Vector3 BasePosition;
            public Vector3 TravelDirection = Vector3.forward;
            public Vector3 BaseScale = Vector3.one;
            public Color BaseColor = new Color(0.28f, 0.90f, 1.00f, 0.60f);
            public float Duration = MirageGhostDurationSeconds;
            public float StartDelay;
            public float UpwardDissolveMeters = MirageGhostUpwardDissolveMeters;
            public Renderer[] Renderers;
            public Light GlowLight;
            public float InitialLightIntensity;

            private float _elapsed;
            private MaterialPropertyBlock _propertyBlock;

            internal void InitializeVisualState()
            {
                _propertyBlock = new MaterialPropertyBlock();
                ApplyFadeVisual(StartDelay > 0.0001f ? 0f : 1f, 0f);
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                if (_elapsed < StartDelay)
                {
                    return;
                }

                float activeElapsed = _elapsed - StartDelay;
                float safeDuration = Mathf.Max(0.05f, Duration);
                float u = Mathf.Clamp01(activeElapsed / safeDuration);
                if (u >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }

                float fade = (1f - u) * (1f - u);
                ApplyFadeVisual(fade, u);
            }

            private void ApplyFadeVisual(float fade, float progress)
            {
                transform.position = BasePosition
                    + Vector3.up * (progress * UpwardDissolveMeters)
                    + TravelDirection * (progress * 0.25f);

                float lateralScale = Mathf.Lerp(1.0f, 0.58f, progress);
                float verticalScale = Mathf.Lerp(1.0f, 1.32f, progress);
                transform.localScale = new Vector3(
                    BaseScale.x * lateralScale,
                    BaseScale.y * verticalScale,
                    BaseScale.z * lateralScale);

                if (GlowLight != null)
                {
                    GlowLight.intensity = InitialLightIntensity * fade;
                }

                if (Renderers == null || Renderers.Length == 0)
                {
                    return;
                }

                if (_propertyBlock == null)
                {
                    _propertyBlock = new MaterialPropertyBlock();
                }

                EnsureMirageGhostPropertyIds();
                Color tinted = new Color(BaseColor.r, BaseColor.g, BaseColor.b, BaseColor.a * fade);
                Color emission = new Color(BaseColor.r, BaseColor.g, BaseColor.b, 1f) * (1.45f * fade);
                _propertyBlock.SetColor(_mirageGhostColorPropId, tinted);
                _propertyBlock.SetColor(_mirageGhostEmissionPropId, emission);

                for (int i = 0; i < Renderers.Length; i++)
                {
                    Renderer rend = Renderers[i];
                    if (rend != null && rend.enabled)
                    {
                        rend.SetPropertyBlock(_propertyBlock);
                    }
                }
            }

            private void OnDestroy()
            {
                ActiveMirageGhostVisuals.Remove(gameObject);
            }
        }

        public static void ClearArenaGadgetVisuals()
        {
            if (_gadgetVisualsRoot != null)
            {
                UnityEngine.Object.Destroy(_gadgetVisualsRoot);
                _gadgetVisualsRoot = null;
            }

            _hasClientPortalA = false;
            _hasClientPortalB = false;
            _clientPortalAPos = Vector3.zero;
            _clientPortalBPos = Vector3.zero;
            ClientFermenterPositions.Clear();

            ClearWardBellVisualOnly();
            ClearOpenWorldRunicBoundaryVisual();
        }

        private static readonly Vector3[] GreatHallChandelierLocalPositions =
        {
            new Vector3(-9f, 7.65f, 0f),
            new Vector3(-3f, 7.65f, 0f),
            new Vector3(3f, 7.65f, 0f),
            new Vector3(9f, 7.65f, 0f)
        };

        private static readonly Vector3[] GreatHallHearthLightLocalPositions =
        {
            new Vector3(-2f, 1.35f, 0f),
            new Vector3(4f, 1.35f, 0f)
        };

        private static readonly Vector3[] GreatHallNaveBounceLightLocalPositions =
        {
            new Vector3(-7.5f, 9.6f, 0f),
            new Vector3(0f, 9.6f, 0f),
            new Vector3(7.5f, 9.6f, 0f)
        };

        private static readonly (Vector3 LocalPos, float YawDeg, string PrefabName)[] GreatHallWallShieldPlacements =
        {
            // North upper timber wall (between banners at X=-10, -2, 6; facing -Z into nave)
            (new Vector3(-6f, 5.3f, 10.68f), 180f, "ShieldBanded"),
            (new Vector3(2f, 5.3f, 10.68f), 180f, "ShieldWood"),
            (new Vector3(10f, 5.3f, 10.68f), 180f, "ShieldIronBuckler"),
            // South upper timber wall (between banners at X=-10, -2, 6; facing +Z into nave)
            (new Vector3(-6f, 5.3f, -10.68f), 0f, "ShieldWood"),
            (new Vector3(2f, 5.3f, -10.68f), 0f, "ShieldBanded"),
            (new Vector3(10f, 5.3f, -10.68f), 0f, "ShieldIronBuckler"),
            // West upper gable wall (flanking nave entry; facing +X into nave)
            (new Vector3(-14.68f, 5.3f, -3f), 90f, "ShieldBanded"),
            (new Vector3(-14.68f, 5.3f, 3f), 90f, "ShieldWood")
        };

        private static readonly float[] GreatHallFeastTableLocalXs = { -7f, 0f, 7f };
        private static readonly float[] GreatHallFeastTableLocalZs = { -3.8f, 3.8f };
        private static readonly float[] GreatHallBarrelRackLocalXs = { -11f, -5f, 5f, 11f };
        private static readonly float[] GreatHallBarrelRackLocalZs = { -9.6f, 9.6f };

        private sealed class GreatHallChandelierFlicker : MonoBehaviour
        {
            public Light TargetLight;
            public float BaseIntensity = GreatHallHearthLightIntensity;
            public float PhaseOffset;

            private void Update()
            {
                if (TargetLight == null)
                {
                    return;
                }

                float t = Time.time;
                float amp1 = BaseIntensity * 0.07f;
                float amp2 = BaseIntensity * 0.035f;
                float wave = Mathf.Sin(t * 6.4f + PhaseOffset) * amp1
                           + Mathf.Sin(t * 13.1f + PhaseOffset * 1.7f) * amp2;
                TargetLight.intensity = Mathf.Max(BaseIntensity * 0.86f, BaseIntensity + wave);
            }
        }

        private sealed class GreatHallLightAttenuator : MonoBehaviour
        {
            public Light TargetLight;
            public float OriginalBaseIntensity;
            public float IntensityScale = GreatHallVanillaFireplaceLightIntensityScale;
            public float TargetRange;
            public Color TargetColor;

            private void LateUpdate()
            {
                if (TargetLight == null)
                {
                    return;
                }

                if (TargetRange > 0.1f && TargetLight.range > TargetRange)
                {
                    TargetLight.range = TargetRange;
                }

                // If Valheim's LightFlicker overwrote intensity near OriginalBaseIntensity in Update(),
                // scale it cleanly without compounding across frames.
                if (OriginalBaseIntensity > 0.01f &&
                    TargetLight.intensity > OriginalBaseIntensity * (IntensityScale + 0.15f))
                {
                    TargetLight.intensity *= IntensityScale;
                }

                TargetLight.color = TargetColor;
            }
        }

        private sealed class GreatHallParticleTonedMarker : MonoBehaviour
        {
        }

        private static bool IsVikingGreatHallArenaName(string arenaName)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                return false;
            }

            string normalized = arenaName.Trim()
                .Replace(" ", string.Empty)
                .Replace("_", string.Empty)
                .Replace("-", string.Empty);
            return string.Equals(normalized, "VikingGreatHall", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Mounts zero-ZDO custom 3D Grand Nave centerpieces inside <c>VikingGreatHall</c> on client/host:
        /// 4 vaulted wrought-iron ring chandeliers (with warm flickering point lights), 6 laden oak feast
        /// tables flanking the central hearth aisle, and 8 stacked oak mead barrel racks flush against the
        /// North and South stone perimeter walls. Headless-gated and cleaned up cleanly on match end.
        /// </summary>
        public static void SyncGreatHallCustomDecorVisual(bool active, Vector3 origin, string arenaName)
        {
            if (!active ||
                GUIManager.IsHeadless() ||
                !IsVikingGreatHallArenaName(arenaName) ||
                !IsFiniteVector(origin) ||
                origin.sqrMagnitude <= 1f)
            {
                ClearGreatHallCustomDecorVisual();
                return;
            }

            if (_greatHallDecorActive &&
                _greatHallDecorRoot != null &&
                (_greatHallDecorOrigin - origin).sqrMagnitude <= 0.04f)
            {
                if (Time.unscaledTime >= _nextGreatHallHearthIgniteTime)
                {
                    _nextGreatHallHearthIgniteTime = Time.unscaledTime + 1.0f;
                    IgniteExistingGreatHallFireplaces(origin);
                }
                return;
            }

            ClearGreatHallCustomDecorVisual();

            var root = new GameObject("PH_GreatHallCustomDecor");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.transform.position = origin;
            root.transform.rotation = Quaternion.identity;

            // 1. Four vaulted wrought-iron ring chandeliers along central nave beams (Y = 7.65m)
            //    Tune chandelier downward point lights & candle particles inside GreatHall so they provide
            //    warm pools without additive white-peach bloom washout.
            for (int i = 0; i < GreatHallChandelierLocalPositions.Length; i++)
            {
                Vector3 worldPos = origin + GreatHallChandelierLocalPositions[i];
                GameObject chandelier = PropHuntCustomModelBuilder.CreateModelInstance(
                    PropHuntCustomModelBuilder.IronChandelierModelId,
                    $"PH_GreatHall_Chandelier_{i}",
                    worldPos,
                    Quaternion.identity,
                    root.transform,
                    addBoxCollider: false);
                TuneGreatHallChandelierLighting(chandelier, i);
            }

            // 1b. Twin roaring central hearth warm flickering ember firelights (intensity 1.35f, range 10.5f, #FA7D29)
            for (int hi = 0; hi < GreatHallHearthLightLocalPositions.Length; hi++)
            {
                var hearthLightObj = new GameObject($"PH_GreatHall_HearthLight_{hi}");
                hearthLightObj.hideFlags = HideFlags.HideAndDontSave;
                hearthLightObj.transform.SetParent(root.transform, worldPositionStays: false);
                hearthLightObj.transform.position = origin + GreatHallHearthLightLocalPositions[hi];
                hearthLightObj.transform.rotation = Quaternion.identity;

                Light hearthLight = hearthLightObj.AddComponent<Light>();
                hearthLight.type = LightType.Point;
                hearthLight.color = GreatHallHearthLightColor;
                hearthLight.range = GreatHallHearthLightRange;
                hearthLight.intensity = GreatHallHearthLightIntensity;
                hearthLight.shadows = LightShadows.None;

                GreatHallChandelierFlicker hearthFlicker = hearthLightObj.AddComponent<GreatHallChandelierFlicker>();
                hearthFlicker.TargetLight = hearthLight;
                hearthFlicker.BaseIntensity = GreatHallHearthLightIntensity;
                hearthFlicker.PhaseOffset = hi * 2.13f;
            }

            // Ensure any already-spawned hearths/braziers inside VikingGreatHall roar cleanly without whiteout haze.
            IgniteExistingGreatHallFireplaces(origin);
            _nextGreatHallHearthIgniteTime = Time.unscaledTime + 0.5f;

            // 1c. Subtle cool Nordic slate bounce fill lights along the nave ridge (#ADBACC, intensity 0.20f, range 8.5f)
            //     for moody dark walnut timber + cool grey stone chiaroscuro against localized warm firelight pools.
            for (int bi = 0; bi < GreatHallNaveBounceLightLocalPositions.Length; bi++)
            {
                var bounceObj = new GameObject($"PH_GreatHall_NaveBounceLight_{bi}");
                bounceObj.hideFlags = HideFlags.HideAndDontSave;
                bounceObj.transform.SetParent(root.transform, worldPositionStays: false);
                bounceObj.transform.position = origin + GreatHallNaveBounceLightLocalPositions[bi];
                bounceObj.transform.rotation = Quaternion.identity;

                Light bounceLight = bounceObj.AddComponent<Light>();
                bounceLight.type = LightType.Point;
                bounceLight.color = GreatHallNaveBounceLightColor;
                bounceLight.range = GreatHallNaveBounceLightRange;
                bounceLight.intensity = GreatHallNaveBounceLightIntensity;
                bounceLight.shadows = LightShadows.None;
            }

            int pieceLayer = LayerMask.NameToLayer("piece");
            if (pieceLayer < 0)
            {
                pieceLayer = 10;
            }

            // 2. Six laden oak feast tables symmetrically flanking the central Z=0 hearth aisle (oriented along X)
            //    Grounded onto stone_floor_2x2 via raycast, on "piece" layer (10), with CustomArenaPropProxy -> piece_table_oak
            Quaternion feastTableRot = Quaternion.Euler(0f, 90f, 0f);
            int tableIdx = 0;
            for (int zi = 0; zi < GreatHallFeastTableLocalZs.Length; zi++)
            {
                float lz = GreatHallFeastTableLocalZs[zi];
                for (int xi = 0; xi < GreatHallFeastTableLocalXs.Length; xi++)
                {
                    Vector3 worldPos = GroundGreatHallDecorOnFloor(origin + new Vector3(GreatHallFeastTableLocalXs[xi], 0f, lz), origin.y);
                    GameObject table = PropHuntCustomModelBuilder.CreateModelInstance(
                        PropHuntCustomModelBuilder.FeastTableSetModelId,
                        $"PH_GreatHall_FeastTable_{tableIdx++}",
                        worldPos,
                        feastTableRot,
                        root.transform,
                        addBoxCollider: true);
                    if (table != null)
                    {
                        SetLayerRecursive(table.transform, pieceLayer);
                        CustomArenaPropProxy proxy = table.AddComponent<CustomArenaPropProxy>();
                        proxy.MappedVanillaPrefabName = "piece_table_oak";
                        proxy.DisplayName = "Oak Feast Table";
                    }
                }
            }

            // 3. Eight stacked oak mead barrel racks flush against North & South walls, facing inward toward the nave
            //    Grounded onto stone_floor_2x2 via raycast, on "piece" layer (10), with CustomArenaPropProxy -> piece_chest_barrel
            int rackIdx = 0;
            for (int zi = 0; zi < GreatHallBarrelRackLocalZs.Length; zi++)
            {
                float lz = GreatHallBarrelRackLocalZs[zi];
                Quaternion rackRot = lz > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                for (int xi = 0; xi < GreatHallBarrelRackLocalXs.Length; xi++)
                {
                    Vector3 worldPos = GroundGreatHallDecorOnFloor(origin + new Vector3(GreatHallBarrelRackLocalXs[xi], 0f, lz), origin.y);
                    GameObject rack = PropHuntCustomModelBuilder.CreateModelInstance(
                        PropHuntCustomModelBuilder.MeadBarrelRackModelId,
                        $"PH_GreatHall_MeadBarrelRack_{rackIdx++}",
                        worldPos,
                        rackRot,
                        root.transform,
                        addBoxCollider: true);
                    if (rack != null)
                    {
                        SetLayerRecursive(rack.transform, pieceLayer);
                        CustomArenaPropProxy proxy = rack.AddComponent<CustomArenaPropProxy>();
                        proxy.MappedVanillaPrefabName = "piece_chest_barrel";
                        proxy.DisplayName = "Mead Barrel Rack";
                    }
                }
            }

            // 4. Eight zero-ZDO round Viking wall shields mounted cleanly between banners on the upper timber walls
            for (int si = 0; si < GreatHallWallShieldPlacements.Length; si++)
            {
                var placement = GreatHallWallShieldPlacements[si];
                MountGreatHallWallShield(
                    root.transform,
                    $"PH_GreatHall_WallShield_{si}",
                    origin + placement.LocalPos,
                    placement.YawDeg,
                    placement.PrefabName);
            }

            _greatHallDecorRoot = root;
            _greatHallDecorOrigin = origin;
            _greatHallDecorActive = true;
        }

        private static Vector3 GroundGreatHallDecorOnFloor(Vector3 candidate, float fallbackY)
        {
            int floorMask = (1 << 10) | (1 << 15) | (1 << 20);
            if (Physics.Raycast(
                    new Vector3(candidate.x, fallbackY + 1.6f, candidate.z),
                    Vector3.down,
                    out RaycastHit hit,
                    3.2f,
                    floorMask,
                    QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y >= fallbackY - 0.8f && hit.point.y <= fallbackY + 0.8f)
                {
                    return new Vector3(candidate.x, hit.point.y, candidate.z);
                }
            }

            return new Vector3(candidate.x, fallbackY, candidate.z);
        }

        private static Quaternion ApplyOpenWorldTerrainSlopeTilt(Vector3 worldPos, Quaternion baseYawRot, float maxTiltDegrees)
        {
            int terrainMask = 1 << 11;
            if (Physics.Raycast(
                    worldPos + Vector3.up * 2.5f,
                    Vector3.down,
                    out RaycastHit hit,
                    6.0f,
                    terrainMask,
                    QueryTriggerInteraction.Ignore) &&
                hit.normal.y > 0.5f)
            {
                Quaternion fullTilt = Quaternion.FromToRotation(Vector3.up, hit.normal);
                Quaternion clampedTilt = Quaternion.RotateTowards(Quaternion.identity, fullTilt, Mathf.Max(0f, maxTiltDegrees));
                return clampedTilt * baseYawRot;
            }

            return baseYawRot;
        }

        private static void SetLayerRecursive(Transform root, int layer)
        {
            if (root == null)
            {
                return;
            }

            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursive(root.GetChild(i), layer);
            }
        }

        private static void MountGreatHallWallShield(
            Transform parent,
            string instanceName,
            Vector3 worldPos,
            float yawDeg,
            string primaryPrefabName)
        {
            if (parent == null || ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = GetCachedPrefab(primaryPrefabName)
                ?? GetCachedPrefab("ShieldBanded")
                ?? GetCachedPrefab("ShieldWood");
            if (prefab == null)
            {
                return;
            }

            var mount = new GameObject(instanceName);
            mount.hideFlags = HideFlags.HideAndDontSave;
            mount.SetActive(false);
            mount.transform.SetParent(parent, worldPositionStays: false);
            mount.transform.position = worldPos;
            mount.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            mount.transform.localScale = Vector3.one * 1.25f;

            GameObject clone = SpawnZeroZdoVisualClone(prefab, mount.transform);
            if (clone == null)
            {
                UnityEngine.Object.Destroy(mount);
                return;
            }

            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            StripVisualCloneComponents(clone);

            // Prefer the clean flat round shield 'attach' mesh if present; deactivate duplicate drop 'model' child.
            Transform attach = clone.transform.Find("attach");
            if (attach != null)
            {
                for (int c = 0; c < clone.transform.childCount; c++)
                {
                    Transform child = clone.transform.GetChild(c);
                    child.gameObject.SetActive(child == attach);
                }

                attach.localPosition = Vector3.zero;
                attach.localRotation = Quaternion.Euler(0f, 90f, 90f);
            }

            EnableVisualRenderers(clone);
            mount.SetActive(true);
        }

        public static void ClearGreatHallCustomDecorVisual()
        {
            if (_greatHallDecorRoot != null)
            {
                UnityEngine.Object.Destroy(_greatHallDecorRoot);
                _greatHallDecorRoot = null;
            }

            _greatHallDecorOrigin = Vector3.zero;
            _greatHallDecorActive = false;
            _nextGreatHallHearthIgniteTime = 0f;
        }

        private static void IgniteExistingGreatHallFireplaces(Vector3 origin)
        {
            try
            {
                Fireplace[] fireplaces = UnityEngine.Object.FindObjectsByType<Fireplace>(FindObjectsSortMode.None);
                if (fireplaces == null)
                {
                    return;
                }

                for (int i = 0; i < fireplaces.Length; i++)
                {
                    Fireplace fp = fireplaces[i];
                    if (fp == null || !fp.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Vector3 delta = fp.transform.position - origin;
                    if (Mathf.Abs(delta.x) > 18f || Mathf.Abs(delta.z) > 14f || Mathf.Abs(delta.y) > 8f)
                    {
                        continue;
                    }

                    if (!IsPreFueledArenaFireplacePrefab(fp.gameObject.name))
                    {
                        continue;
                    }

                    ZDO zdo = fp.m_nview != null && fp.m_nview.IsValid() ? fp.m_nview.GetZDO() : null;
                    PreFuelArenaFireplace(fp.gameObject, zdo, fp.gameObject.name);
                    ToneDownGreatHallFireplaceVisuals(fp);
                }
            }
            catch
            {
                // Ignore if scene fireplaces are mid-teardown.
            }
        }

        private static Material GetOrCreateChandelierFlameMaterial()
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            if (_chandelierFlameMaterial != null && _chandelierFlameTexture != null)
            {
                return _chandelierFlameMaterial;
            }

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PH_GreatHallChandelierFlameTex",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - dist);
                    float alpha = falloff * falloff;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _chandelierFlameTexture = tex;

            Shader shader =
                Shader.Find("Sprites/Default") ??
                Shader.Find("Legacy Shaders/Particles/Additive") ??
                Shader.Find("Particles/Standard Unlit");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader)
            {
                name = "PH_GreatHallChandelierFlameMat",
                hideFlags = HideFlags.HideAndDontSave,
                mainTexture = _chandelierFlameTexture
            };
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", Color.white);
            }

            _chandelierFlameMaterial = mat;
            return _chandelierFlameMaterial;
        }

        private static void TuneGreatHallChandelierLighting(GameObject chandelier, int index)
        {
            if (chandelier == null || GUIManager.IsHeadless())
            {
                return;
            }

            Light[] lights = chandelier.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light warmLight = lights[i];
                if (warmLight == null)
                {
                    continue;
                }

                // Replace PropHuntCustomModelBuilder's private flicker script so Great Hall chandelier
                // intensity stays pinned to GreatHallChandelierLightIntensity (1.65f, range 12.5f).
                MonoBehaviour[] behaviours = warmLight.gameObject.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviours.Length; b++)
                {
                    if (behaviours[b] != null && !(behaviours[b] is GreatHallChandelierFlicker))
                    {
                        UnityEngine.Object.Destroy(behaviours[b]);
                    }
                }

                // Position right inside the wrought-iron flame ring so upper timber nave & rafters glow warmly.
                warmLight.transform.localPosition = new Vector3(0f, -1.10f, 0f);
                warmLight.color = GreatHallChandelierLightColor;
                warmLight.range = GreatHallChandelierLightRange;
                warmLight.intensity = GreatHallChandelierLightIntensity;
                warmLight.shadows = LightShadows.None;

                GreatHallChandelierFlicker flicker = warmLight.gameObject.GetComponent<GreatHallChandelierFlicker>()
                    ?? warmLight.gameObject.AddComponent<GreatHallChandelierFlicker>();
                flicker.TargetLight = warmLight;
                flicker.BaseIntensity = GreatHallChandelierLightIntensity;
                flicker.PhaseOffset = index * 1.63f + 0.4f;
            }

            Material flameMat = GetOrCreateChandelierFlameMaterial();
            ParticleSystem[] candleSystems = chandelier.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < candleSystems.Length; i++)
            {
                ParticleSystem ps = candleSystems[i];
                if (ps == null || ps.GetComponent<GreatHallParticleTonedMarker>() != null)
                {
                    continue;
                }

                ps.gameObject.AddComponent<GreatHallParticleTonedMarker>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.prewarm = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.25f, 0.95f));
                main.maxParticles = 160;
                main.gravityModifier = -0.14f;

                ParticleSystem.EmissionModule emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 96f;

                ParticleSystem.ShapeModule shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.74f;
                shape.radiusThickness = 0.04f;
                shape.arc = 360f;
                shape.arcMode = ParticleSystemShapeMultiModeValue.Loop;
                shape.arcSpread = 1f / PropHuntCustomModelBuilder.IronChandelierCandleCount;
                shape.rotation = new Vector3(90f, 0f, 0f);

                ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

                ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
                col.enabled = true;
                var flameGrad = new Gradient();
                flameGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.0f, 0.88f, 0.45f), 0f),
                        new GradientColorKey(new Color(1.0f, 0.56f, 0.14f), 0.52f),
                        new GradientColorKey(new Color(0.92f, 0.26f, 0.04f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.98f, 0f),
                        new GradientAlphaKey(0.86f, 0.55f),
                        new GradientAlphaKey(0.0f, 1f)
                    });
                col.color = new ParticleSystem.MinMaxGradient(flameGrad);

                ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
                sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(
                    1f,
                    new AnimationCurve(
                        new Keyframe(0f, 0.85f),
                        new Keyframe(0.25f, 1.0f),
                        new Keyframe(1f, 0.22f)));

                ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                {
                    psr.renderMode = ParticleSystemRenderMode.Billboard;
                    psr.shadowCastingMode = ShadowCastingMode.Off;
                    psr.receiveShadows = false;
                    if (flameMat != null)
                    {
                        psr.sharedMaterial = flameMat;
                    }
                }

                ps.Simulate(0.6f, true, true);
                ps.Play(true);
            }

            // Attach subtle rising warm smoke wisps above the ignited brazier ring.
            if (chandelier.transform.Find("PH_ChandelierWarmSmoke") == null)
            {
                var smokeObj = new GameObject("PH_ChandelierWarmSmoke");
                smokeObj.hideFlags = HideFlags.HideAndDontSave;
                smokeObj.transform.SetParent(chandelier.transform, worldPositionStays: false);
                smokeObj.transform.localPosition = new Vector3(0f, -1.08f, 0f);
                smokeObj.transform.localRotation = Quaternion.identity;
                smokeObj.AddComponent<GreatHallParticleTonedMarker>();

                ParticleSystem smokePs = smokeObj.AddComponent<ParticleSystem>();
                smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule sMain = smokePs.main;
                sMain.loop = true;
                sMain.playOnAwake = true;
                sMain.prewarm = true;
                sMain.simulationSpace = ParticleSystemSimulationSpace.Local;
                sMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
                sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                sMain.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
                sMain.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.56f, 0.42f, 0.28f, 0.22f),
                    new Color(0.36f, 0.28f, 0.22f, 0.14f));
                sMain.maxParticles = 32;
                sMain.gravityModifier = -0.04f;

                ParticleSystem.EmissionModule sEmit = smokePs.emission;
                sEmit.enabled = true;
                sEmit.rateOverTime = 10f;

                ParticleSystem.ShapeModule sShape = smokePs.shape;
                sShape.enabled = true;
                sShape.shapeType = ParticleSystemShapeType.Circle;
                sShape.radius = 0.72f;
                sShape.radiusThickness = 0.12f;
                sShape.rotation = new Vector3(90f, 0f, 0f);

                ParticleSystem.VelocityOverLifetimeModule sVel = smokePs.velocityOverLifetime;
                sVel.enabled = true;
                sVel.space = ParticleSystemSimulationSpace.Local;
                sVel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                sVel.y = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
                sVel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

                ParticleSystem.ColorOverLifetimeModule sCol = smokePs.colorOverLifetime;
                sCol.enabled = true;
                var smokeGrad = new Gradient();
                smokeGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.62f, 0.45f, 0.28f), 0f),
                        new GradientColorKey(new Color(0.36f, 0.30f, 0.26f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.0f, 0f),
                        new GradientAlphaKey(0.22f, 0.25f),
                        new GradientAlphaKey(0.0f, 1f)
                    });
                sCol.color = new ParticleSystem.MinMaxGradient(smokeGrad);

                ParticleSystem.SizeOverLifetimeModule sSz = smokePs.sizeOverLifetime;
                sSz.enabled = true;
                sSz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));

                ParticleSystemRenderer sPsr = smokeObj.GetComponent<ParticleSystemRenderer>();
                if (sPsr != null)
                {
                    sPsr.renderMode = ParticleSystemRenderMode.Billboard;
                    sPsr.shadowCastingMode = ShadowCastingMode.Off;
                    sPsr.receiveShadows = false;
                    if (flameMat != null)
                    {
                        sPsr.sharedMaterial = flameMat;
                    }
                }

                smokePs.Simulate(0.6f, true, true);
                smokePs.Play(true);
            }
        }

        private static void ToneDownGreatHallFireplaceVisuals(Fireplace fp)
        {
            if (fp == null || GUIManager.IsHeadless())
            {
                return;
            }

            Light[] lights = fp.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light == null || light.GetComponent<GreatHallLightAttenuator>() != null)
                {
                    continue;
                }

                float origIntensity = Mathf.Max(0.1f, light.intensity);
                float targetRange = Mathf.Max(3.5f, light.range * GreatHallVanillaFireplaceLightRangeScale);
                Color origColor = light.color;
                Color emberColor = new Color(
                    Mathf.Min(origColor.r, 0.98f),
                    Mathf.Min(origColor.g, origColor.r * 0.54f),
                    Mathf.Min(origColor.b, origColor.r * 0.20f),
                    1f);

                light.intensity = origIntensity * GreatHallVanillaFireplaceLightIntensityScale;
                light.range = targetRange;
                light.color = emberColor;

                GreatHallLightAttenuator attenuator = light.gameObject.AddComponent<GreatHallLightAttenuator>();
                attenuator.TargetLight = light;
                attenuator.OriginalBaseIntensity = origIntensity;
                attenuator.IntensityScale = GreatHallVanillaFireplaceLightIntensityScale;
                attenuator.TargetRange = targetRange;
                attenuator.TargetColor = emberColor;
            }

            ParticleSystem[] systems = fp.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null || ps.GetComponent<GreatHallParticleTonedMarker>() != null)
                {
                    continue;
                }

                ps.gameObject.AddComponent<GreatHallParticleTonedMarker>();
                string psName = ps.gameObject.name ?? string.Empty;
                bool isGlowOrHalo =
                    psName.IndexOf("glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    psName.IndexOf("flare", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    psName.IndexOf("halo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    psName.IndexOf("bloom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    psName.IndexOf("light", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isSmoke =
                    psName.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0;

                ParticleSystem.MainModule main = ps.main;
                ParticleSystem.EmissionModule emission = ps.emission;

                if (isGlowOrHalo)
                {
                    main.startSizeMultiplier *= 0.55f;
                    emission.rateOverTimeMultiplier *= 0.72f;
                    ScaleParticleStartColorAlpha(ps, 0.36f);
                }
                else if (isSmoke)
                {
                    emission.rateOverTimeMultiplier *= 0.65f;
                    ScaleParticleStartColorAlpha(ps, 0.55f);
                }
                else
                {
                    main.startSizeMultiplier *= 0.88f;
                    ScaleParticleStartColorAlpha(ps, 0.78f);
                }
            }
        }

        private static void ScaleParticleStartColorAlpha(ParticleSystem ps, float alphaScale)
        {
            if (ps == null)
            {
                return;
            }

            ParticleSystem.MainModule main = ps.main;
            ParticleSystem.MinMaxGradient sc = main.startColor;
            switch (sc.mode)
            {
                case ParticleSystemGradientMode.Color:
                {
                    Color c = sc.color;
                    c.a *= alphaScale;
                    main.startColor = new ParticleSystem.MinMaxGradient(c);
                    break;
                }
                case ParticleSystemGradientMode.TwoColors:
                {
                    Color cMin = sc.colorMin;
                    Color cMax = sc.colorMax;
                    cMin.a *= alphaScale;
                    cMax.a *= alphaScale;
                    main.startColor = new ParticleSystem.MinMaxGradient(cMin, cMax);
                    break;
                }
                case ParticleSystemGradientMode.Gradient:
                {
                    if (sc.gradient != null)
                    {
                        main.startColor = new ParticleSystem.MinMaxGradient(ScaleGradientAlpha(sc.gradient, alphaScale));
                    }
                    break;
                }
                case ParticleSystemGradientMode.TwoGradients:
                {
                    if (sc.gradientMin != null && sc.gradientMax != null)
                    {
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            ScaleGradientAlpha(sc.gradientMin, alphaScale),
                            ScaleGradientAlpha(sc.gradientMax, alphaScale));
                    }
                    break;
                }
            }
        }

        private static Gradient ScaleGradientAlpha(Gradient src, float alphaScale)
        {
            var copy = new Gradient();
            GradientAlphaKey[] alphaKeys = src.alphaKeys;
            if (alphaKeys != null)
            {
                for (int i = 0; i < alphaKeys.Length; i++)
                {
                    alphaKeys[i].alpha *= alphaScale;
                }
            }

            copy.SetKeys(src.colorKeys, alphaKeys);
            copy.mode = src.mode;
            return copy;
        }

        /// <summary>
        /// Spawns 16 zero-ZDO diegetic Runic Boundary Wisp Stones evenly spaced around an Open-World
        /// arena perimeter, snapped cleanly to ZoneSystem.GetGroundHeight (falling back to origin.y).
        /// Headless-gated and destroyed 100% cleanly on arena cleanup, match end, or shutdown.
        /// </summary>
        public static void SyncOpenWorldRunicBoundaryVisual(bool active, Vector3 origin, float radius)
        {
            if (!active ||
                GUIManager.IsHeadless() ||
                radius <= 0.5f ||
                !IsFiniteVector(origin) ||
                origin.sqrMagnitude <= 1f ||
                origin.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                ClearOpenWorldRunicBoundaryVisual();
                return;
            }

            if (_runicBoundaryActive &&
                _runicBoundaryRoot != null &&
                (_runicBoundaryOrigin - origin).sqrMagnitude <= 0.25f &&
                Mathf.Abs(_runicBoundaryRadius - radius) <= 0.25f)
            {
                TryResnapPendingRunicBoundaryStones();
                return;
            }

            ClearOpenWorldRunicBoundaryVisual();

            List<RunicBoundaryStonePlacement> placements = GroundedArenaLocator.ComputeRunicBoundaryStoneRing(
                origin.x,
                origin.y,
                origin.z,
                radius,
                GroundedArenaLocator.RunicBoundaryStoneCount,
                (x, z) => SampleZoneGroundHeightNullable(x, origin.y, z));

            if (placements.Count == 0)
            {
                return;
            }

            var root = new GameObject("PH_OpenWorldRunicBoundary");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.SetActive(false);

            GameObject stonePrefab = GetCachedPrefab("guard_stone")
                ?? GetCachedPrefab("stone_pillar")
                ?? GetCachedPrefab("piece_groundtorch_blue");

            for (int i = 0; i < placements.Count && i < RunicBoundaryStones.Length; i++)
            {
                RunicBoundaryStonePlacement p = placements[i];
                var holder = new GameObject($"PH_RunicBoundaryWispStone_{p.Index}");
                holder.hideFlags = HideFlags.HideAndDontSave;
                holder.SetActive(false);
                holder.transform.SetParent(root.transform, false);
                holder.transform.position = new Vector3(p.X, p.Y, p.Z);
                holder.transform.rotation = Quaternion.Euler(0f, p.YawDeg, 0f);

                bool spawnedClone = false;
                if (stonePrefab != null)
                {
                    GameObject clone = SpawnZeroZdoVisualClone(stonePrefab, holder.transform);
                    if (clone != null)
                    {
                        clone.hideFlags = HideFlags.HideAndDontSave;
                        clone.transform.localPosition = Vector3.zero;
                        clone.transform.localRotation = Quaternion.identity;
                        StripVisualCloneComponents(clone);
                        EnableVisualRenderers(clone);
                        spawnedClone = true;
                    }
                }

                if (spawnedClone)
                {
                    ParticleSystem crown = AttachGlowParticles(
                        holder.transform,
                        "RunicWispCrown",
                        RunicBoundaryGlowColor,
                        0.18f,
                        8f,
                        0.20f);
                    if (crown != null)
                    {
                        crown.transform.localPosition = new Vector3(0f, 1.45f, 0f);
                    }
                }
                else
                {
                    BuildFallbackRunicBoundaryCairn(holder.transform);
                }

                var lightObj = new GameObject("RunicBoundaryWispLight");
                lightObj.hideFlags = HideFlags.HideAndDontSave;
                lightObj.transform.SetParent(holder.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);

                Light glow = lightObj.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = RunicBoundaryGlowColor;
                glow.range = RunicBoundaryLightRange;
                glow.intensity = RunicBoundaryLightIntensity;
                glow.shadows = LightShadows.None;

                holder.SetActive(true);
                RunicBoundaryStones[i] = holder;
                RunicBoundaryStoneSnapped[i] = ZoneSystem.instance != null &&
                                               ZoneSystem.instance.GetGroundHeight(new Vector3(p.X, origin.y, p.Z), out _);
            }

            root.SetActive(true);
            _runicBoundaryRoot = root;
            _runicBoundaryOrigin = origin;
            _runicBoundaryRadius = radius;
            _runicBoundaryActive = true;
            _runicBoundaryNextResnapTime = Time.unscaledTime + RunicBoundaryResnapIntervalSeconds;
        }

        public static void ClearOpenWorldRunicBoundaryVisual()
        {
            for (int i = 0; i < RunicBoundaryStones.Length; i++)
            {
                if (RunicBoundaryStones[i] != null)
                {
                    UnityEngine.Object.Destroy(RunicBoundaryStones[i]);
                    RunicBoundaryStones[i] = null;
                }

                RunicBoundaryStoneSnapped[i] = false;
            }

            if (_runicBoundaryRoot != null)
            {
                UnityEngine.Object.Destroy(_runicBoundaryRoot);
                _runicBoundaryRoot = null;
            }

            _runicBoundaryActive = false;
            _runicBoundaryOrigin = Vector3.zero;
            _runicBoundaryRadius = 0f;
            _runicBoundaryNextResnapTime = 0f;
        }

        private static float? SampleZoneGroundHeightNullable(float x, float fallbackY, float z)
        {
            if (ZoneSystem.instance != null &&
                ZoneSystem.instance.GetGroundHeight(new Vector3(x, fallbackY, z), out float zoneY) &&
                !float.IsNaN(zoneY) &&
                !float.IsInfinity(zoneY) &&
                zoneY > -500f)
            {
                return zoneY;
            }

            return null;
        }

        private static void TryResnapPendingRunicBoundaryStones()
        {
            if (ZoneSystem.instance == null || Time.unscaledTime < _runicBoundaryNextResnapTime)
            {
                return;
            }

            _runicBoundaryNextResnapTime = Time.unscaledTime + RunicBoundaryResnapIntervalSeconds;
            for (int i = 0; i < RunicBoundaryStones.Length; i++)
            {
                if (RunicBoundaryStoneSnapped[i])
                {
                    continue;
                }

                GameObject stone = RunicBoundaryStones[i];
                if (stone == null)
                {
                    continue;
                }

                Vector3 pos = stone.transform.position;
                if (ZoneSystem.instance.GetGroundHeight(pos, out float groundY) &&
                    !float.IsNaN(groundY) &&
                    !float.IsInfinity(groundY) &&
                    groundY > -500f)
                {
                    stone.transform.position = new Vector3(pos.x, groundY, pos.z);
                    RunicBoundaryStoneSnapped[i] = true;
                }
            }
        }

        private static void BuildFallbackRunicBoundaryCairn(Transform parent)
        {
            ParticleSystem wispPs = AttachGlowParticles(
                parent,
                "RunicCairnWispParticles",
                RunicBoundaryGlowColor,
                0.24f,
                14f,
                0.28f);
            if (wispPs != null)
            {
                wispPs.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            }

            AttachRuneBeamLine(
                parent,
                "RunicCairnShimmerBeam",
                2.4f,
                0.12f,
                new Color(RunicBoundaryGlowColor.r, RunicBoundaryGlowColor.g, RunicBoundaryGlowColor.b, 0.80f),
                new Color(RunicBoundaryGlowColor.r, RunicBoundaryGlowColor.g, RunicBoundaryGlowColor.b, 0.0f));
        }

        public static void PlayPortalWarpEffect(Vector3 pos)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null || !IsFiniteVector(pos))
            {
                return;
            }

            SpawnOneShotVisualPrefab("vfx_portal", null, null, pos, 3.5f);
            SpawnOneShotVisualPrefab("sfx_portal_pass", null, null, pos, 3.5f);
        }

        private static void SpawnArenaGadgetVisual(
            GameObject prefab,
            string name,
            Vector3 worldPos,
            Quaternion worldRot,
            bool isPortal)
        {
            if (_gadgetVisualsRoot == null)
            {
                return;
            }

            var holder = new GameObject(name);
            holder.hideFlags = HideFlags.HideAndDontSave;
            holder.SetActive(false);
            holder.transform.SetParent(_gadgetVisualsRoot.transform, false);
            holder.transform.position = worldPos;
            holder.transform.rotation = worldRot;

            bool spawnedClone = false;
            if (prefab != null)
            {
                spawnedClone = TryAttachZeroZdoVisualPrefab(holder.transform, prefab, out _);
            }

            if (!spawnedClone)
            {
                spawnedClone = isPortal
                    ? TryAttachZeroZdoVisualPrefab(holder.transform, "portal_wood", "SurtlingCore")
                    : TryAttachZeroZdoVisualPrefab(holder.transform, "fermenter", "piece_chest_barrel");
            }

            if (isPortal)
            {
                ParticleSystem swirl = AttachGlowParticles(
                    holder.transform,
                    "PortalSwirlParticles",
                    new Color(0.24f, 0.88f, 1.00f, 0.88f),
                    0.24f,
                    18f,
                    0.65f);
                if (swirl != null)
                {
                    swirl.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                }
            }
            else
            {
                ParticleSystem bubbles = AttachGlowParticles(
                    holder.transform,
                    "FermenterBubbleParticles",
                    new Color(1.00f, 0.80f, 0.24f, 0.86f),
                    0.16f,
                    12f,
                    0.42f);
                if (bubbles != null)
                {
                    bubbles.transform.localPosition = new Vector3(0f, 1.10f, 0f);
                }
            }

            if (!spawnedClone)
            {
                BuildFallbackGadgetVisual(holder.transform, isPortal);
            }

            var lightObj = new GameObject(isPortal ? "PortalGlowLight" : "FermenterGlowLight");
            lightObj.hideFlags = HideFlags.HideAndDontSave;
            lightObj.transform.SetParent(holder.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, isPortal ? 1.45f : 1.25f, 0f);

            Light glow = lightObj.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = isPortal
                ? new Color(0.22f, 0.86f, 1.00f, 1f)
                : new Color(1.00f, 0.78f, 0.24f, 1f);
            glow.range = isPortal ? 8.0f : 6.5f;
            glow.intensity = isPortal ? 2.2f : 1.9f;
            glow.shadows = LightShadows.None;

            holder.SetActive(true);
        }

        private static void BuildFallbackGadgetVisual(Transform parent, bool isPortal)
        {
            if (isPortal)
            {
                AttachRuneBeamLine(
                    parent,
                    "FallbackPortalBeam",
                    2.6f,
                    0.22f,
                    new Color(0.22f, 0.86f, 1.00f, 0.88f),
                    new Color(0.22f, 0.86f, 1.00f, 0.0f));
            }
            else
            {
                ParticleSystem mist = AttachGlowParticles(
                    parent,
                    "FallbackFermenterMist",
                    new Color(1.00f, 0.76f, 0.20f, 0.90f),
                    0.26f,
                    16f,
                    0.38f);
                if (mist != null)
                {
                    mist.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                }
            }
        }

        private static bool TryAttachZeroZdoVisualPrefab(Transform parent, params string[] prefabNames)
        {
            if (parent == null || prefabNames == null || ZNetScene.instance == null)
            {
                return false;
            }

            for (int i = 0; i < prefabNames.Length; i++)
            {
                string name = prefabNames[i];
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                GameObject prefab = GetCachedPrefab(name);
                if (prefab != null && TryAttachZeroZdoVisualPrefab(parent, prefab, out _))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryAttachZeroZdoVisualPrefab(Transform parent, GameObject prefab, out GameObject visualHolder)
        {
            visualHolder = null;
            if (parent == null || prefab == null)
            {
                return false;
            }

            var holder = new GameObject($"PH_Visual_{prefab.name}");
            holder.hideFlags = HideFlags.HideAndDontSave;
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;

            GameObject clone = SpawnZeroZdoVisualClone(prefab, holder.transform);
            if (clone == null)
            {
                UnityEngine.Object.Destroy(holder);
                return false;
            }

            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            StripVisualCloneComponents(clone);
            EnableVisualRenderers(clone);
            holder.SetActive(true);
            visualHolder = holder;
            return true;
        }

        private static Material GetOrCreateGlowParticleMaterial()
        {
            if (_glowParticleMaterial != null)
            {
                return _glowParticleMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default")
                            ?? Shader.Find("Legacy Shaders/Particles/Additive")
                            ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            _glowParticleMaterial = new Material(shader);
            _glowParticleMaterial.hideFlags = HideFlags.HideAndDontSave;
            _glowParticleMaterial.color = Color.white;
            return _glowParticleMaterial;
        }

        private static ParticleSystem AttachGlowParticles(
            Transform parent,
            string name,
            Color startColor,
            float startSize,
            float emissionRate,
            float radius)
        {
            if (parent == null)
            {
                return null;
            }

            var psObj = new GameObject(string.IsNullOrWhiteSpace(name) ? "PH_GlowParticles" : name);
            psObj.hideFlags = HideFlags.HideAndDontSave;
            psObj.transform.SetParent(parent, false);
            psObj.transform.localPosition = Vector3.zero;
            psObj.transform.localRotation = Quaternion.identity;

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.04f, startSize * 0.65f), Mathf.Max(0.06f, startSize));
            main.startColor = startColor;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 48;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Max(1f, emissionRate);

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.05f, radius);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(Color.white, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(1.0f, 0.25f),
                    new GradientAlphaKey(0.85f, 0.70f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Material mat = GetOrCreateGlowParticleMaterial();
                if (mat != null)
                {
                    psr.sharedMaterial = mat;
                }

                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            ps.Play();
            return ps;
        }

        private static LineRenderer AttachRuneBeamLine(
            Transform parent,
            string name,
            float height,
            float width,
            Color bottomColor,
            Color topColor)
        {
            if (parent == null)
            {
                return null;
            }

            var beamObj = new GameObject(string.IsNullOrWhiteSpace(name) ? "PH_RuneBeam" : name);
            beamObj.hideFlags = HideFlags.HideAndDontSave;
            beamObj.transform.SetParent(parent, false);
            beamObj.transform.localPosition = Vector3.zero;
            beamObj.transform.localRotation = Quaternion.identity;

            LineRenderer lr = beamObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, Vector3.zero);
            lr.SetPosition(1, new Vector3(0f, Mathf.Max(0.5f, height), 0f));
            lr.startWidth = Mathf.Max(0.04f, width);
            lr.endWidth = Mathf.Max(0.02f, width * 0.35f);
            lr.startColor = bottomColor;
            lr.endColor = topColor;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Material mat = GetOrCreateGlowParticleMaterial();
            if (mat != null)
            {
                lr.sharedMaterial = mat;
            }

            return lr;
        }

        private static GameObject SpawnZeroZdoVisualClone(GameObject prefab, Transform parent)
        {
            if (prefab == null || parent == null)
            {
                return null;
            }

            GameObject clone = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                clone = UnityEngine.Object.Instantiate(prefab, parent, false);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            return clone;
        }

        private static void SpawnOneShotVisualPrefab(
            string primaryPrefabName,
            string fallback1Name,
            string fallback2Name,
            Vector3 position,
            float destroyAfterSeconds)
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = !string.IsNullOrEmpty(primaryPrefabName)
                ? GetCachedPrefab(primaryPrefabName)
                : null;
            if (prefab == null && !string.IsNullOrEmpty(fallback1Name))
            {
                prefab = GetCachedPrefab(fallback1Name);
            }

            if (prefab == null && !string.IsNullOrEmpty(fallback2Name))
            {
                prefab = GetCachedPrefab(fallback2Name);
            }

            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance, Mathf.Max(0.5f, destroyAfterSeconds));
            }
        }

        private static void StripVisualCloneComponents(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                SharedVisualComponents.Clear();
                StripStage1.Clear();
                StripStage1b.Clear();
                StripStage2.Clear();
                StripStage3a.Clear();
                StripStage3b.Clear();
                StripStage3c.Clear();
                StripStage4.Clear();

                root.GetComponentsInChildren(true, SharedVisualComponents);
                for (int i = 0; i < SharedVisualComponents.Count; i++)
                {
                    Component comp = SharedVisualComponents[i];
                    if (comp == null)
                    {
                        continue;
                    }

                    if (comp is Raven ||
                        comp is Humanoid ||
                        comp is Character ||
                        comp is BaseAI ||
                        comp is TeleportWorld ||
                        comp is Fermenter ||
                        comp is PrivateArea ||
                        comp is Piece ||
                        comp is WearNTear ||
                        comp is Fireplace ||
                        comp is Destructible ||
                        comp is ZSyncTransform ||
                        comp is ZSyncAnimation ||
                        comp is TimedDestruction ||
                        comp is EffectArea ||
                        comp is GuidePoint ||
                        comp is FootStep ||
                        comp is VisEquipment ||
                        comp is MaterialVariation ||
                        comp is RandomMaterialValues ||
                        comp is StaticPhysics ||
                        comp is CinderSpawner ||
                        comp is SmokeSpawner)
                    {
                        StripStage1.Add(comp);
                    }
                    else if (comp is ZNetView)
                    {
                        StripStage2.Add(comp);
                    }
                    else if (comp is Joint)
                    {
                        StripStage3a.Add(comp);
                    }
                    else if (comp is Collider)
                    {
                        StripStage3b.Add(comp);
                    }
                    else if (comp is Rigidbody)
                    {
                        StripStage3c.Add(comp);
                    }
                    else if (comp is ZSFX || comp is AudioSource)
                    {
                        StripStage4.Add(comp);
                    }
                    else if (comp is MonoBehaviour)
                    {
                        StripStage1b.Add(comp);
                    }
                }

                DestroyComponentBucket(StripStage1);
                DestroyComponentBucket(StripStage1b);
                DestroyComponentBucket(StripStage2);
                DestroyComponentBucket(StripStage3a);
                DestroyComponentBucket(StripStage3b);
                DestroyComponentBucket(StripStage3c);
                DestroyComponentBucket(StripStage4);
            }
            finally
            {
                SharedVisualComponents.Clear();
                StripStage1.Clear();
                StripStage1b.Clear();
                StripStage2.Clear();
                StripStage3a.Clear();
                StripStage3b.Clear();
                StripStage3c.Clear();
                StripStage4.Clear();
            }
        }

        private static void DestroyComponentBucket(List<Component> bucket)
        {
            for (int i = 0; i < bucket.Count; i++)
            {
                Component comp = bucket[i];
                if (comp != null)
                {
                    UnityEngine.Object.DestroyImmediate(comp, false);
                }
            }
        }

        private static void EnableVisualRenderers(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                SharedVisualRenderers.Clear();
                root.GetComponentsInChildren(true, SharedVisualRenderers);
                for (int i = 0; i < SharedVisualRenderers.Count; i++)
                {
                    Renderer rend = SharedVisualRenderers[i];
                    if (rend != null)
                    {
                        rend.enabled = true;
                    }
                }
            }
            finally
            {
                SharedVisualRenderers.Clear();
            }
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
                   !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
                   !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        private static Quaternion HorizontalLookRotation(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(dir.normalized, Vector3.up)
                : Quaternion.identity;
        }

        public static void HandleArenaWarpClient(
            Vector3 targetPos,
            Quaternion targetRot,
            bool forceDaylight,
            bool returnToSnapshot)
        {
            _forceDaylightOverride = forceDaylight;
            if (!forceDaylight)
            {
                RestoreEnvManOverride();
            }

            if (returnToSnapshot)
            {
                _arrivedArenaRound = -1;
                ClearOdinStormRingVisual();
                ClearWisplightShroudVisual();
                ClearOdinRavenVisuals();
                ClearMirageGhostVisuals();
                ClearArenaGadgetVisuals();
                ClearGreatHallCustomDecorVisual();
                ClearOpenWorldRunicBoundaryVisual();
                GroundedArenaLocator.RestoreHiddenWorldFoliage(HiddenWorldFoliage);
                _activeGroundedFootprint = default;
                _activeGroundedOrigin = Vector3.zero;
                _nextGroundedFoliageSweepTime = 0f;
            }
            else
            {
                _arrivedArenaRound = PropHuntState.RoundNumber;
                EnsureGroundedFoliageHidden(ArenaOrigin, PropHuntState.ActiveArenaName, forceImmediate: true);
                SyncGreatHallCustomDecorVisual(true, ArenaOrigin, PropHuntState.ActiveArenaName);
                if (PropHuntState.IsOpenWorldMatch)
                {
                    float boundaryRadius = Mathf.Max(PropHuntState.ActiveArenaRadius, PropHuntConfig.EffectiveOpenWorldRadius);
                    SyncOpenWorldRunicBoundaryVisual(true, ArenaOrigin, boundaryRadius);
                }
                else
                {
                    ClearOpenWorldRunicBoundaryVisual();
                }
            }

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            if (returnToSnapshot)
            {
                if (CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.RestoreLocalSnapshot(local);
                }

                return;
            }

            CharacterSnapshotService.WarpPlayerImmediate(local, targetPos, targetRot);
        }

        public static void CheckLocalOutOfBounds()
        {
            if (!PropHuntState.IsRoundActive || !PropHuntState.IsLocalParticipant)
            {
                return;
            }

            if (_arrivedArenaRound != PropHuntState.RoundNumber)
            {
                return;
            }

            Vector3 origin = PropHuntState.ArenaOrigin;
            if (origin.sqrMagnitude <= 1f)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead())
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(local);
            if (role == PlayerRole.None || role == PlayerRole.Spectator)
            {
                return;
            }

            Vector3 pos = local.transform.position;
            float dx = pos.x - origin.x;
            float dz = pos.z - origin.z;
            bool isSkyArena = origin.y >= PropHuntState.SkyArenaMinAltitudeY;
            float effectiveOobRadius = PropHuntState.IsOpenWorldMatch
                ? Mathf.Max(OutOfBoundsRadius, PropHuntState.ActiveArenaRadius + 22f)
                : OutOfBoundsRadius;
            bool outOfBounds = (isSkyArena && pos.y < (origin.y - OutOfBoundsDropY)) ||
                               (dx * dx + dz * dz) > (effectiveOobRadius * effectiveOobRadius);

            if (!outOfBounds)
            {
                return;
            }

            if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt &&
                PropHuntState.CurrentMode.IsCompetitive() &&
                PropHuntState.CurrentMode != MatchMode.TagSwap &&
                PropHuntState.CurrentMode != MatchMode.FreezeTag &&
                role == PlayerRole.Hider &&
                PropHuntState.IsAlive(local))
            {
                local.SetHealth(0f);
                local.OnDeath();
                return;
            }

            Vector3 returnPos = role == PlayerRole.Seeker
                ? (PropHuntState.SeekerSpawnPos.sqrMagnitude > 1f ? PropHuntState.SeekerSpawnPos : origin + Vector3.up * 1.5f)
                : (PropHuntState.HiderSpawnPos.sqrMagnitude > 1f ? PropHuntState.HiderSpawnPos : origin + Vector3.up * 1.5f);

            CharacterSnapshotService.WarpPlayerImmediate(local, returnPos, local.transform.rotation);

            bool applyOobPenalty =
                PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt &&
                role == PlayerRole.Hider &&
                PropHuntState.IsAlive(local) &&
                (PropHuntState.CurrentMode == MatchMode.TagSwap || PropHuntState.CurrentMode == MatchMode.FreezeTag) &&
                !PropHuntState.IsPlayerPetrified(local);

            if (applyOobPenalty)
            {
                float currentHp = local.GetHealth();
                float penalizedHp = currentHp > 5f ? Mathf.Max(5f, currentHp - 15f) : currentHp;
                local.SetHealth(penalizedHp);
                local.Message(
                    MessageHud.MessageType.Center,
                    "Out of bounds! Returned to spawn (-15 HP penalty).",
                    0,
                    null,
                    false);
                return;
            }

            local.Message(MessageHud.MessageType.TopLeft, "Out of bounds! Returned to arena.", 0, null, false);
        }

        public static string RunLivePrefabAudit()
        {
            if (ZNetScene.instance == null)
            {
                return "Live Prefab Audit skipped: ZNetScene.instance is not loaded yet.";
            }

            var missingCatalog = new List<string>();
            for (int i = 0; i < PropCatalog.DefaultProps.Count; i++)
            {
                string prefabName = PropCatalog.DefaultProps[i].PrefabName;
                if (ZNetScene.instance.GetPrefab(prefabName) == null)
                {
                    missingCatalog.Add(prefabName);
                }
            }

            int structuralTotal = 0;
            var missingStructural = new List<string>();
            if (PropCatalog.AllowedStructuralPrefabs != null)
            {
                foreach (string prefabName in PropCatalog.AllowedStructuralPrefabs)
                {
                    structuralTotal++;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingStructural.Add(prefabName);
                    }
                }
            }

            int tauntTotal = 0;
            var missingTaunts = new List<string>();
            if (TauntAudioManager.RegisteredTauntPrefabs != null)
            {
                foreach (string prefabName in TauntAudioManager.RegisteredTauntPrefabs)
                {
                    tauntTotal++;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingTaunts.Add(prefabName);
                    }
                }
            }

            int vfxTotal = 0;
            var missingVfx = new List<string>();
            if (PropCatalog.VerifiedVfxPrefabs != null)
            {
                for (int i = 0; i < PropCatalog.VerifiedVfxPrefabs.Count; i++)
                {
                    string prefabName = PropCatalog.VerifiedVfxPrefabs[i];
                    vfxTotal++;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingVfx.Add(prefabName);
                    }
                }
            }

            int twistsTotal = TwistAndExpansionAuditPrefabs.Length;
            var missingTwists = new List<string>();
            for (int i = 0; i < TwistAndExpansionAuditPrefabs.Length; i++)
            {
                string prefabName = TwistAndExpansionAuditPrefabs[i];
                if (ZNetScene.instance.GetPrefab(prefabName) == null)
                {
                    missingTwists.Add(prefabName);
                }
            }

            int weaponTotal = 0;
            var missingWeapons = new List<string>();
            if (PropCatalog.VerifiedWeaponAndUtilityPrefabs != null)
            {
                for (int i = 0; i < PropCatalog.VerifiedWeaponAndUtilityPrefabs.Count; i++)
                {
                    string prefabName = PropCatalog.VerifiedWeaponAndUtilityPrefabs[i];
                    weaponTotal++;
                    bool found = (ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(prefabName) != null) ||
                                 ZNetScene.instance.GetPrefab(prefabName) != null;
                    if (!found)
                    {
                        missingWeapons.Add(prefabName);
                    }
                }
            }

            int blueprintsChecked = 0;
            var missingBlueprintPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var blueprintErrors = new List<string>();

            for (int i = 0; i < BuiltInArenaNames.Length; i++)
            {
                string arenaName = BuiltInArenaNames[i];
                BlueprintDefinition def = LoadEmbeddedBlueprintOnly(arenaName);
                if (def == null)
                {
                    blueprintErrors.Add($"{arenaName}(missing)");
                    continue;
                }

                blueprintsChecked++;
                for (int p = 0; p < def.Pieces.Count; p++)
                {
                    string prefabName = def.Pieces[p].Prefab;
                    if (ZNetScene.instance.GetPrefab(prefabName) == null)
                    {
                        missingBlueprintPrefabs.Add($"{arenaName}:{prefabName}");
                    }
                }
            }

            int customBlueprintsTotal = 0;
            int customBlueprintsChecked = 0;
            var missingCustomBlueprintPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var customBlueprintErrors = new List<string>();

            try
            {
                if (Directory.Exists(CustomArenasDirectory))
                {
                    string[] customFiles = Directory.GetFiles(CustomArenasDirectory, "*.blueprint", SearchOption.TopDirectoryOnly);
                    Array.Sort(customFiles, StringComparer.OrdinalIgnoreCase);
                    customBlueprintsTotal = customFiles.Length;

                    for (int i = 0; i < customFiles.Length; i++)
                    {
                        string filePath = customFiles[i];
                        string arenaName = Path.GetFileNameWithoutExtension(filePath);
                        try
                        {
                            BlueprintDefinition def = LoadCachedFileBlueprint(filePath);
                            if (def == null)
                            {
                                customBlueprintErrors.Add($"{arenaName}(null)");
                                continue;
                            }

                            customBlueprintsChecked++;
                            for (int p = 0; p < def.Pieces.Count; p++)
                            {
                                string prefabName = def.Pieces[p].Prefab;
                                if (ZNetScene.instance.GetPrefab(prefabName) == null)
                                {
                                    missingCustomBlueprintPrefabs.Add($"{arenaName}:{prefabName}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            customBlueprintErrors.Add($"{arenaName}({ex.GetType().Name})");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                customBlueprintErrors.Add($"CustomDir({ex.GetType().Name})");
            }

            var sb = new StringBuilder();
            sb.Append($"Prefab Audit: Catalog {PropCatalog.DefaultProps.Count - missingCatalog.Count}/{PropCatalog.DefaultProps.Count} OK, ");
            sb.Append($"Structural {structuralTotal - missingStructural.Count}/{structuralTotal} OK, ");
            sb.Append($"Taunts {tauntTotal - missingTaunts.Count}/{tauntTotal} OK, ");
            sb.Append($"VFX {vfxTotal - missingVfx.Count}/{vfxTotal} OK, ");
            sb.Append($"Twists {twistsTotal - missingTwists.Count}/{twistsTotal} OK, ");
            sb.Append($"Weapons {weaponTotal - missingWeapons.Count}/{weaponTotal} OK, ");
            sb.Append($"Blueprints {blueprintsChecked}/{BuiltInArenaNames.Length} checked, ");
            sb.Append($"CustomBlueprints {customBlueprintsChecked}/{customBlueprintsTotal} checked");

            if (missingCatalog.Count == 0 &&
                missingStructural.Count == 0 &&
                missingTaunts.Count == 0 &&
                missingVfx.Count == 0 &&
                missingTwists.Count == 0 &&
                missingWeapons.Count == 0 &&
                missingBlueprintPrefabs.Count == 0 &&
                blueprintErrors.Count == 0 &&
                missingCustomBlueprintPrefabs.Count == 0 &&
                customBlueprintErrors.Count == 0)
            {
                sb.Append(" — PASS (0 missing prefabs).");
            }
            else
            {
                sb.Append(" — MISSING:");
                if (missingCatalog.Count > 0)
                {
                    sb.Append(" Catalog=[");
                    sb.Append(string.Join(", ", missingCatalog));
                    sb.Append(']');
                }

                if (missingStructural.Count > 0)
                {
                    sb.Append(" Structural=[");
                    sb.Append(string.Join(", ", missingStructural));
                    sb.Append(']');
                }

                if (missingTaunts.Count > 0)
                {
                    sb.Append(" Taunts=[");
                    sb.Append(string.Join(", ", missingTaunts));
                    sb.Append(']');
                }

                if (missingVfx.Count > 0)
                {
                    sb.Append(" VFX=[");
                    sb.Append(string.Join(", ", missingVfx));
                    sb.Append(']');
                }

                if (missingTwists.Count > 0)
                {
                    sb.Append(" Twists=[");
                    sb.Append(string.Join(", ", missingTwists));
                    sb.Append(']');
                }

                if (missingWeapons.Count > 0)
                {
                    sb.Append(" Weapons=[");
                    sb.Append(string.Join(", ", missingWeapons));
                    sb.Append(']');
                }

                if (missingBlueprintPrefabs.Count > 0)
                {
                    sb.Append(" Blueprints=[");
                    sb.Append(string.Join(", ", missingBlueprintPrefabs));
                    sb.Append(']');
                }

                if (blueprintErrors.Count > 0)
                {
                    sb.Append(" LoadErrors=[");
                    sb.Append(string.Join(", ", blueprintErrors));
                    sb.Append(']');
                }

                if (missingCustomBlueprintPrefabs.Count > 0)
                {
                    sb.Append(" CustomBlueprints=[");
                    sb.Append(string.Join(", ", missingCustomBlueprintPrefabs));
                    sb.Append(']');
                }

                if (customBlueprintErrors.Count > 0)
                {
                    sb.Append(" CustomErrors=[");
                    sb.Append(string.Join(", ", customBlueprintErrors));
                    sb.Append(']');
                }
            }

            return sb.ToString();
        }

        private static GameObject InstantiateNonPersistentArenaPiece(GameObject prefab, Vector3 worldPos, Quaternion worldRot)
        {
            ZNetView prefabNview = prefab.GetComponent<ZNetView>();
            bool prevPrefabPersistent = prefabNview != null && prefabNview.m_persistent;
            if (prefabNview != null)
            {
                prefabNview.m_persistent = false;
            }

            try
            {
                return UnityEngine.Object.Instantiate(prefab, worldPos, worldRot);
            }
            finally
            {
                if (prefabNview != null)
                {
                    prefabNview.m_persistent = prevPrefabPersistent;
                }
            }
        }

        private static ZDO ConfigureSpawnedArenaInstance(
            GameObject instance,
            int arenaInstanceId,
            bool isDecoy,
            bool hasNonUnitScale,
            Vector3 scale)
        {
            SharedRigidbodies.Clear();
            instance.GetComponentsInChildren(true, SharedRigidbodies);
            for (int i = 0; i < SharedRigidbodies.Count; i++)
            {
                if (SharedRigidbodies[i] != null)
                {
                    SharedRigidbodies[i].isKinematic = true;
                }
            }
            SharedRigidbodies.Clear();

            SharedCinderSpawners.Clear();
            instance.GetComponentsInChildren(true, SharedCinderSpawners);
            for (int i = 0; i < SharedCinderSpawners.Count; i++)
            {
                CinderSpawner cs = SharedCinderSpawners[i];
                if (cs != null)
                {
                    UnityEngine.Object.Destroy(cs);
                }
            }
            SharedCinderSpawners.Clear();

            WearNTear wnt = instance.GetComponent<WearNTear>();
            if (wnt != null)
            {
                wnt.m_noSupportWear = true;
                wnt.m_noRoofWear = true;
            }

            ZNetView nview = instance.GetComponent<ZNetView>();
            if (nview != null)
            {
                nview.m_persistent = false;
                if (hasNonUnitScale)
                {
                    nview.SetLocalScale(scale);
                }

                ZDO zdo = nview.GetZDO();
                if (zdo != null)
                {
                    zdo.Persistent = false;
                    zdo.Set(PropHuntState.HashArenaTag, arenaInstanceId);
                    if (isDecoy)
                    {
                        zdo.Set(PropHuntState.HashDecoyTag, PropHuntState.DecoyTagPractice);
                    }

                    TrackPinnedArenaZdo(zdo);
                    if (!zdo.m_uid.IsNone())
                    {
                        ActiveServerArenaZdoIds.Add(zdo.m_uid);
                    }

                    return zdo;
                }
            }

            return null;
        }

        private static void TrackPinnedArenaZdo(ZDO zdo)
        {
            if (zdo != null && zdo.IsValid() && PinnedArenaZdoSet.Add(zdo))
            {
                PinnedArenaZdos.Add(zdo);
            }
        }

        private static List<Vector3> CollectOpenFloorPositions()
        {
            Vector3 origin = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                ? PropHuntState.ArenaOrigin
                : GetConfiguredArenaOrigin();
            BlueprintDefinition def = _activeBlueprintDefinition;
            if (def == null && !string.IsNullOrWhiteSpace(PropHuntState.ActiveArenaName))
            {
                def = LoadBlueprint(PropHuntState.ActiveArenaName);
            }

            return CollectOpenFloorPositions(origin, def, minFallbackPositions: 16);
        }

        private static List<Vector3> CollectOpenFloorPositions(Vector3 origin, BlueprintDefinition def, int minFallbackPositions = 12)
        {
            var results = new List<Vector3>();
            Vector2 seekerXz = Vector2.zero;
            BlueprintSnapPoint seekerSnap = default;
            bool hasSeeker = def != null && def.TryGetSnapPoint("SeekerSpawn", out seekerSnap);
            if (hasSeeker)
            {
                seekerXz = new Vector2(seekerSnap.Position.X, seekerSnap.Position.Z);
            }

            if (def != null)
            {
                var floors = new List<BlueprintPiece>();
                var obstacles = new List<Vector3>();

                for (int i = 0; i < def.Pieces.Count; i++)
                {
                    BlueprintPiece p = def.Pieces[i];
                    if (IsGroundFloorPrefab(p.Prefab) && p.Position.Y >= -0.5f && p.Position.Y <= 3.5f)
                    {
                        floors.Add(p);
                    }
                    else if (p.Position.Y >= -0.25f && p.Position.Y <= 5.5f)
                    {
                        obstacles.Add(new Vector3(p.Position.X, p.Position.Y, p.Position.Z));
                    }
                }

                for (int i = 0; i < floors.Count; i++)
                {
                    BlueprintPiece f = floors[i];
                    var fxz = new Vector2(f.Position.X, f.Position.Z);

                    if (hasSeeker && Vector2.Distance(fxz, seekerXz) < 3.5f)
                    {
                        continue;
                    }

                    bool blocked = false;
                    for (int j = 0; j < obstacles.Count; j++)
                    {
                        Vector3 obs = obstacles[j];
                        if (Mathf.Abs(obs.y - f.Position.Y) > 2.2f)
                        {
                            continue;
                        }

                        float dx = fxz.x - obs.x;
                        float dz = fxz.y - obs.z;
                        if ((dx * dx + dz * dz) < (1.35f * 1.35f))
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (!blocked)
                    {
                        results.Add(origin + new Vector3(f.Position.X, f.Position.Y, f.Position.Z));
                    }
                }

                if (results.Count < Math.Max(6, minFallbackPositions))
                {
                    int targetFallback = Math.Max(12, minFallbackPositions);
                    for (int i = 0; i < floors.Count && results.Count < targetFallback; i++)
                    {
                        BlueprintPiece f = floors[i];
                        var fxz = new Vector2(f.Position.X, f.Position.Z);
                        if (hasSeeker && Vector2.Distance(fxz, seekerXz) < 2.5f)
                        {
                            continue;
                        }

                        Vector3 worldPos = origin + new Vector3(f.Position.X, f.Position.Y, f.Position.Z);
                        if (!results.Contains(worldPos))
                        {
                            results.Add(worldPos);
                        }
                    }
                }
            }

            if (results.Count == 0)
            {
                bool isGrounded = origin.y < PropHuntState.SkyArenaMinAltitudeY;
                float sampleSpan = isGrounded
                    ? Mathf.Clamp(PropHuntState.ActiveArenaRadius * 0.65f, 10f, 32f)
                    : 6f;
                float step = isGrounded ? 4f : 3f;

                for (float x = -sampleSpan; x <= sampleSpan + 0.01f; x += step)
                {
                    for (float z = -sampleSpan; z <= sampleSpan + 0.01f; z += step)
                    {
                        if (Mathf.Abs(x) < 1.5f && Mathf.Abs(z) < 1.5f)
                        {
                            continue;
                        }

                        if ((x * x + z * z) > (sampleSpan * sampleSpan))
                        {
                            continue;
                        }

                        if (hasSeeker && Vector2.Distance(new Vector2(x, z), seekerXz) < 3.0f)
                        {
                            continue;
                        }

                        Vector3 candidate = origin + new Vector3(x, 0f, z);
                        if (isGrounded)
                        {
                            if (GroundedArenaLocator.TrySampleGroundHeight(candidate, out float gy))
                            {
                                if (gy < GroundedArenaLocator.WaterAvoidanceY)
                                {
                                    continue;
                                }

                                candidate.y = gy;
                            }
                        }

                        results.Add(candidate);
                    }
                }
            }

            return results;
        }

        private static bool IsGroundFloorPrefab(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
            {
                return false;
            }

            return string.Equals(prefab, "stone_floor_2x2", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "wood_floor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "wood_floor_1x1", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "blackmarble_floor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(prefab, "blackmarble_floor_large", StringComparison.OrdinalIgnoreCase) ||
                   prefab.IndexOf("_floor", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void PruneInvalidDecoys()
        {
            if (ZDOMan.instance == null)
            {
                return;
            }

            for (int i = ActiveDecoyZdoIds.Count - 1; i >= 0; i--)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(ActiveDecoyZdoIds[i]);
                if (zdo == null || !zdo.IsValid())
                {
                    ActiveDecoyZdoIds.RemoveAt(i);
                }
            }

            PropHuntState.DecoysRemaining = ActiveDecoyZdoIds.Count;
        }

        private static void PruneInvalidMimics()
        {
            if (ZDOMan.instance == null)
            {
                return;
            }

            for (int i = ActiveMimicZdoIds.Count - 1; i >= 0; i--)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(ActiveMimicZdoIds[i]);
                if (zdo == null || !zdo.IsValid())
                {
                    ActiveMimicZdoIds.RemoveAt(i);
                }
            }
        }

        private static List<GameObject> CollectThemedPropPrefabs(BlueprintDefinition def)
        {
            var validPrefabs = new List<GameObject>();
            if (def == null && GroundedArenaLocator.IsWildernessOpenWorldArenaName(PropHuntState.ActiveArenaName))
            {
                string[] wildernessPrefabs = GroundedArenaLocator.WildernessOpenWorldPropPrefabs;
                for (int i = 0; i < wildernessPrefabs.Length; i++)
                {
                    GameObject pf = GetCachedPrefab(wildernessPrefabs[i]);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }

                if (validPrefabs.Count > 0)
                {
                    return validPrefabs;
                }
            }

            bool isIndoorHall = GroundedArenaLocator.IsIndoorHallArenaName(PropHuntState.ActiveArenaName) ||
                                (def != null && GroundedArenaLocator.IsIndoorHallArenaName(def.Name));

            HashSet<string> blueprintPrefabs = null;
            if (def != null && def.Pieces.Count > 0)
            {
                blueprintPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < def.Pieces.Count; i++)
                {
                    string prefabName = def.Pieces[i].Prefab;
                    if (!string.IsNullOrWhiteSpace(prefabName) &&
                        (!isIndoorHall || !GroundedArenaLocator.IsOutdoorNaturePropName(prefabName)))
                    {
                        blueprintPrefabs.Add(prefabName);
                    }
                }
            }

            if (blueprintPrefabs != null && blueprintPrefabs.Count > 0)
            {
                for (int i = 0; i < PreferredDecoyPrefabs.Length; i++)
                {
                    if ((isIndoorHall && GroundedArenaLocator.IsOutdoorNaturePropName(PreferredDecoyPrefabs[i])) ||
                        !blueprintPrefabs.Contains(PreferredDecoyPrefabs[i]))
                    {
                        continue;
                    }

                    GameObject pf = GetCachedPrefab(PreferredDecoyPrefabs[i]);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }

                if (validPrefabs.Count == 0)
                {
                    for (int i = 0; i < PropCatalog.DefaultProps.Count; i++)
                    {
                        string prefabName = PropCatalog.DefaultProps[i].PrefabName;
                        if ((isIndoorHall && GroundedArenaLocator.IsOutdoorNaturePropName(prefabName)) ||
                            !blueprintPrefabs.Contains(prefabName))
                        {
                            continue;
                        }

                        GameObject pf = GetCachedPrefab(prefabName);
                        if (pf != null)
                        {
                            validPrefabs.Add(pf);
                        }
                    }
                }
            }

            if (validPrefabs.Count == 0 && isIndoorHall)
            {
                string[] indoorPrefabs = GroundedArenaLocator.IndoorHallPreferredPropPrefabs;
                for (int i = 0; i < indoorPrefabs.Length; i++)
                {
                    GameObject pf = GetCachedPrefab(indoorPrefabs[i]);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }
            }

            if (validPrefabs.Count == 0)
            {
                for (int i = 0; i < PreferredDecoyPrefabs.Length; i++)
                {
                    if (isIndoorHall && GroundedArenaLocator.IsOutdoorNaturePropName(PreferredDecoyPrefabs[i]))
                    {
                        continue;
                    }

                    GameObject pf = GetCachedPrefab(PreferredDecoyPrefabs[i]);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }
            }

            if (validPrefabs.Count == 0)
            {
                for (int i = 0; i < PropCatalog.DefaultProps.Count; i++)
                {
                    string prefabName = PropCatalog.DefaultProps[i].PrefabName;
                    if (isIndoorHall && GroundedArenaLocator.IsOutdoorNaturePropName(prefabName))
                    {
                        continue;
                    }

                    GameObject pf = GetCachedPrefab(prefabName);
                    if (pf != null)
                    {
                        validPrefabs.Add(pf);
                    }
                }
            }

            return validPrefabs;
        }

        private static List<string> EnumeratePluginArenaBlueprintFiles()
        {
            var results = new List<string>();
            try
            {
                string pluginRoot = BepInEx.Paths.PluginPath;
                if (string.IsNullOrWhiteSpace(pluginRoot) || !Directory.Exists(pluginRoot))
                {
                    return results;
                }

                string[] arenaDirs = Directory.GetDirectories(pluginRoot, "Arenas", SearchOption.AllDirectories);
                Array.Sort(arenaDirs, StringComparer.OrdinalIgnoreCase);

                for (int d = 0; d < arenaDirs.Length; d++)
                {
                    string[] files = Directory.GetFiles(arenaDirs[d], "*.blueprint", SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int f = 0; f < files.Length; f++)
                    {
                        results.Add(files[f]);
                    }
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[SkyArenaManager] Error scanning plugin Arenas directories: {ex.Message}");
            }

            return results;
        }

        private static BlueprintDefinition LoadCachedFileBlueprint(string path)
        {
            DateTime mtime = File.GetLastWriteTimeUtc(path);
            if (CustomBlueprintCache.TryGetValue(path, out CachedFileBlueprint cached) &&
                cached.LastWriteUtc == mtime &&
                cached.Definition != null)
            {
                return cached.Definition;
            }

            BlueprintDefinition parsed = BlueprintParser.ParseFile(path);
            CustomBlueprintCache[path] = new CachedFileBlueprint
            {
                LastWriteUtc = mtime,
                Definition = parsed
            };
            return parsed;
        }

        private static BlueprintDefinition LoadBlueprint(string arenaName)
        {
            string requested = string.IsNullOrWhiteSpace(arenaName) ? DefaultArenaName : arenaName.Trim();
            string normalizedKey = MatchSessionEngine.NormalizeArenaKey(requested);

            try
            {
                if (Directory.Exists(CustomArenasDirectory))
                {
                    string customPath = Path.Combine(CustomArenasDirectory, requested + ".blueprint");
                    if (!File.Exists(customPath) && !string.IsNullOrEmpty(normalizedKey))
                    {
                        string[] files = Directory.GetFiles(CustomArenasDirectory, "*.blueprint", SearchOption.TopDirectoryOnly);
                        for (int i = 0; i < files.Length; i++)
                        {
                            string baseName = Path.GetFileNameWithoutExtension(files[i]);
                            if (string.Equals(MatchSessionEngine.NormalizeArenaKey(baseName), normalizedKey, StringComparison.Ordinal))
                            {
                                customPath = files[i];
                                break;
                            }
                        }
                    }

                    if (File.Exists(customPath))
                    {
                        return LoadCachedFileBlueprint(customPath);
                    }
                }

                List<string> pluginFiles = EnumeratePluginArenaBlueprintFiles();
                string matchedPluginPath = null;
                for (int i = 0; i < pluginFiles.Count; i++)
                {
                    string baseName = Path.GetFileNameWithoutExtension(pluginFiles[i]);
                    if (string.Equals(baseName, requested, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedPluginPath = pluginFiles[i];
                        break;
                    }

                    if (matchedPluginPath == null &&
                        !string.IsNullOrEmpty(normalizedKey) &&
                        string.Equals(MatchSessionEngine.NormalizeArenaKey(baseName), normalizedKey, StringComparison.Ordinal))
                    {
                        matchedPluginPath = pluginFiles[i];
                    }
                }

                if (!string.IsNullOrEmpty(matchedPluginPath) && File.Exists(matchedPluginPath))
                {
                    return LoadCachedFileBlueprint(matchedPluginPath);
                }

                BlueprintDefinition embedded = LoadEmbeddedBlueprintOnly(requested);
                if (embedded != null)
                {
                    return embedded;
                }

                if (!string.IsNullOrEmpty(normalizedKey))
                {
                    for (int i = 0; i < BuiltInArenaNames.Length; i++)
                    {
                        if (string.Equals(MatchSessionEngine.NormalizeArenaKey(BuiltInArenaNames[i]), normalizedKey, StringComparison.Ordinal))
                        {
                            embedded = LoadEmbeddedBlueprintOnly(BuiltInArenaNames[i]);
                            if (embedded != null)
                            {
                                return embedded;
                            }
                        }
                    }
                }

                return LoadEmbeddedBlueprintOnly(DefaultArenaName);
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError($"[SkyArenaManager] Failed to parse blueprint '{requested}': {ex}");
            }

            return null;
        }

        private static BlueprintDefinition LoadEmbeddedBlueprintOnly(string arenaName)
        {
            if (string.IsNullOrWhiteSpace(arenaName))
            {
                return null;
            }

            string trimmed = arenaName.Trim();
            string expectedResourceName = EmbeddedPrefix + trimmed + ".blueprint";
            if (EmbeddedBlueprintCache.TryGetValue(expectedResourceName, out BlueprintDefinition cached) ||
                EmbeddedBlueprintCache.TryGetValue(trimmed, out cached))
            {
                return cached;
            }

            Assembly asm = typeof(SkyArenaManager).Assembly;
            string actualResourceName = ResolveEmbeddedResourceName(asm, trimmed, expectedResourceName);
            if (string.IsNullOrEmpty(actualResourceName))
            {
                return null;
            }

            if (EmbeddedBlueprintCache.TryGetValue(actualResourceName, out cached))
            {
                EmbeddedBlueprintCache[trimmed] = cached;
                return cached;
            }

            using (Stream stream = asm.GetManifestResourceStream(actualResourceName))
            {
                if (stream != null)
                {
                    using (var reader = new StreamReader(stream))
                    {
                        BlueprintDefinition parsed = BlueprintParser.Parse(reader.ReadToEnd());
                        EmbeddedBlueprintCache[actualResourceName] = parsed;
                        EmbeddedBlueprintCache[trimmed] = parsed;
                        return parsed;
                    }
                }
            }

            return null;
        }

        private static string ResolveEmbeddedResourceName(Assembly asm, string arenaName, string expectedResourceName)
        {
            if (_embeddedResourceNameLookup == null)
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] resources = asm.GetManifestResourceNames();
                for (int i = 0; i < resources.Length; i++)
                {
                    string res = resources[i];
                    if (res.StartsWith(EmbeddedPrefix, StringComparison.OrdinalIgnoreCase) &&
                        res.EndsWith(".blueprint", StringComparison.OrdinalIgnoreCase))
                    {
                        map[res] = res;
                        string stem = res.Substring(
                            EmbeddedPrefix.Length,
                            res.Length - EmbeddedPrefix.Length - ".blueprint".Length);
                        if (!string.IsNullOrWhiteSpace(stem))
                        {
                            map[stem] = res;
                        }
                    }
                }

                _embeddedResourceNameLookup = map;
            }

            if (_embeddedResourceNameLookup.TryGetValue(expectedResourceName, out string resolved) ||
                _embeddedResourceNameLookup.TryGetValue(arenaName, out resolved))
            {
                return resolved;
            }

            return null;
        }

        private static void EnsureGroundedFoliageHidden(Vector3 origin, string arenaName, bool forceImmediate)
        {
            if (!PropHuntState.IsInMatch ||
                PropHuntState.IsOpenWorldMatch ||
                origin.sqrMagnitude <= 1f ||
                origin.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                return;
            }

            if (!forceImmediate && Time.unscaledTime < _nextGroundedFoliageSweepTime)
            {
                return;
            }

            if (!_activeGroundedFootprint.Valid || (_activeGroundedOrigin - origin).sqrMagnitude > 1f)
            {
                BlueprintDefinition def = _activeBlueprintDefinition ?? LoadBlueprint(arenaName);
                if (def == null)
                {
                    return;
                }

                _activeGroundedFootprint = GroundedArenaLocator.ComputeBlueprintFootprint(def);
                _activeGroundedOrigin = origin;
            }

            _nextGroundedFoliageSweepTime = Time.unscaledTime + 1.5f;
            if (_activeGroundedFootprint.Valid)
            {
                HideGroundedArenaFoliage(
                    origin,
                    _activeGroundedFootprint,
                    arenaName,
                    _activeBlueprintDefinition != null ? _activeBlueprintDefinition.Name : null);
            }
        }

        private static void RestoreEnvManOverride()
        {
            EnvManDaylightPatch.InvalidateCache();
            if (!_savedEnvState || EnvMan.instance == null)
            {
                _savedEnvState = false;
                return;
            }

            EnvMan.instance.m_debugEnv = _prevDebugEnv ?? string.Empty;
            EnvMan.instance.m_debugTimeOfDay = _prevDebugTimeOfDay;
            EnvMan.instance.m_debugTime = _prevDebugTime;
            _savedEnvState = false;
        }

        private static void ShuffleList<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private static (string EnvName, float TimeOfDay) ResolveWeatherPreset(ArenaWeatherPreset preset)
        {
            switch (preset)
            {
                case ArenaWeatherPreset.GoldenSunset:
                    return ("Clear", 0.73f);
                case ArenaWeatherPreset.MidnightTorchlight:
                    return ("Clear", 0.00f);
                case ArenaWeatherPreset.MistyFog:
                    return ("Misty", 0.38f);
                case ArenaWeatherPreset.Thunderstorm:
                    return ("ThunderStorm", 0.22f);
                case ArenaWeatherPreset.Blizzard:
                    return ("SnowStorm", 0.45f);
                case ArenaWeatherPreset.ClearNoon:
                default:
                    return ("Clear", 0.50f);
            }
        }

        [HarmonyPatch(typeof(EnvMan), nameof(EnvMan.FixedUpdate))]
        private static class EnvManDaylightPatch
        {
            private static EnvMan _cachedEnvMan;
            private static ArenaWeatherPreset _cachedPreset = (ArenaWeatherPreset)(-1);
            private static EnvSetup _cachedEnv;
            private static string _cachedResolvedEnv = "Clear";
            private static float _cachedTargetTime = 0.50f;

            internal static void InvalidateCache()
            {
                _cachedEnvMan = null;
                _cachedPreset = (ArenaWeatherPreset)(-1);
                _cachedEnv = null;
                _cachedResolvedEnv = "Clear";
                _cachedTargetTime = 0.50f;
            }

            private static void Prefix(EnvMan __instance)
            {
                if (!PropHuntState.IsInMatch)
                {
                    if (_savedEnvState)
                    {
                        RestoreEnvManOverride();
                    }

                    if (_stormRingRoot != null)
                    {
                        ClearOdinStormRingVisual();
                    }

                    if (_wisplightFogSaved || _wisplightEnvSaved || WisplightOrbPool.Count > 0 || _wisplightOrbsRoot != null)
                    {
                        ClearWisplightShroudVisual();
                    }

                    if (ActiveRavenVisuals.Count > 0)
                    {
                        ClearOdinRavenVisuals();
                    }

                    if (ActiveMirageGhostVisuals.Count > 0 || _mirageGhostMaterial != null)
                    {
                        ClearMirageGhostVisuals();
                    }

                    if (_gadgetVisualsRoot != null || _wardBellVisualRoot != null || _runicBoundaryRoot != null || _runicBoundaryActive)
                    {
                        ClearArenaGadgetVisuals();
                    }

                    if (_greatHallDecorRoot != null || _greatHallDecorActive)
                    {
                        ClearGreatHallCustomDecorVisual();
                    }

                    if (HiddenWorldFoliage.Count > 0 || _activeGroundedFootprint.Valid)
                    {
                        GroundedArenaLocator.RestoreHiddenWorldFoliage(HiddenWorldFoliage);
                        _activeGroundedFootprint = default;
                        _activeGroundedOrigin = Vector3.zero;
                        _nextGroundedFoliageSweepTime = 0f;
                    }

                    return;
                }

                if (__instance == null)
                {
                    return;
                }

                Player local = Player.m_localPlayer;
                Vector3 origin = ArenaOrigin;
                if (PropHuntState.IsOpenWorldMatch &&
                    PropHuntState.CurrentPhase != PropHuntPhase.Lobby &&
                    PropHuntState.CurrentPhase != PropHuntPhase.Reset &&
                    origin.sqrMagnitude > 1f &&
                    origin.y < PropHuntState.SkyArenaMinAltitudeY)
                {
                    float boundaryRadius = Mathf.Max(PropHuntState.ActiveArenaRadius, PropHuntConfig.EffectiveOpenWorldRadius);
                    SyncOpenWorldRunicBoundaryVisual(true, origin, boundaryRadius);
                }
                else if (_runicBoundaryRoot != null || _runicBoundaryActive)
                {
                    ClearOpenWorldRunicBoundaryVisual();
                }

                if (!PropHuntState.IsOpenWorldMatch && origin.y < PropHuntState.SkyArenaMinAltitudeY)
                {
                    EnsureGroundedFoliageHidden(origin, PropHuntState.ActiveArenaName, forceImmediate: false);
                }

                if (!PropHuntState.IsOpenWorldMatch &&
                    PropHuntState.CurrentPhase != PropHuntPhase.Lobby &&
                    PropHuntState.CurrentPhase != PropHuntPhase.Reset &&
                    origin.sqrMagnitude > 1f)
                {
                    SyncGreatHallCustomDecorVisual(true, origin, PropHuntState.ActiveArenaName);
                }
                else if (_greatHallDecorRoot != null || _greatHallDecorActive)
                {
                    ClearGreatHallCustomDecorVisual();
                }
                bool inSkyMatch = origin.y >= PropHuntState.SkyArenaMinAltitudeY &&
                                  (_forceDaylightOverride ||
                                   (local != null && local.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY));

                if (inSkyMatch)
                {
                    if (_wisplightEnvSaved)
                    {
                        __instance.SetForceEnvironment(_prevWisplightForceEnv ?? string.Empty);
                        _prevWisplightForceEnv = string.Empty;
                        _wisplightEnvSaved = false;
                    }

                    if (!_savedEnvState)
                    {
                        _prevDebugEnv = __instance.m_debugEnv;
                        _prevDebugTimeOfDay = __instance.m_debugTimeOfDay;
                        _prevDebugTime = __instance.m_debugTime;
                        _savedEnvState = true;
                    }

                    ArenaWeatherPreset preset = PropHuntConfig.EffectiveWeatherPreset;
                    if (_cachedEnvMan != __instance || _cachedPreset != preset || _cachedEnv == null)
                    {
                        (string targetEnv, float targetTime) = ResolveWeatherPreset(preset);
                        EnvSetup resolvedSetup = __instance.GetEnv(targetEnv);
                        string resolvedEnvName;
                        if (resolvedSetup != null)
                        {
                            resolvedEnvName = targetEnv;
                        }
                        else
                        {
                            resolvedEnvName = "Clear";
                            resolvedSetup = __instance.GetEnv("Clear");
                        }

                        _cachedEnvMan = __instance;
                        _cachedPreset = preset;
                        _cachedEnv = resolvedSetup;
                        _cachedResolvedEnv = resolvedEnvName;
                        _cachedTargetTime = targetTime;
                    }

                    __instance.m_debugEnv = _cachedResolvedEnv;
                    __instance.m_debugTimeOfDay = true;
                    __instance.m_debugTime = _cachedTargetTime;
                }
                else if (_savedEnvState)
                {
                    RestoreEnvManOverride();
                }
            }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.UpdateWear), new[] { typeof(float) })]
        private static class SkyArenaSupportPatch
        {
            private static bool Prefix(WearNTear __instance)
            {
                return !ShouldProtectArenaStructure(__instance);
            }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.HaveSupport), new Type[0])]
        private static class SkyArenaHaveSupportPatch
        {
            private static bool Prefix(WearNTear __instance, ref bool __result)
            {
                if (ShouldProtectArenaStructure(__instance))
                {
                    __result = true;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.UpdateSupport), new Type[0])]
        private static class SkyArenaUpdateSupportPatch
        {
            private static bool Prefix(WearNTear __instance)
            {
                return !ShouldProtectArenaStructure(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNetView), nameof(ZNetView.Awake), new Type[0])]
        private static class SkyArenaClientZNetViewPinPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ZNetView __instance)
            {
                if (__instance == null)
                {
                    return;
                }

                ZDO zdo = __instance.GetZDO();
                if (zdo != null && zdo.GetInt(PropHuntState.HashArenaTag, 0) != 0)
                {
                    TrackPinnedArenaZdo(zdo);
                }
            }
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.RemoveObjects), new[] { typeof(List<ZDO>), typeof(List<ZDO>) })]
        private static class SkyArenaZNetScenePinPatch
        {
            private static readonly List<ZDO> StaleInstanceKeys = new List<ZDO>(16);

            private static void Prefix(ZNetScene __instance)
            {
                bool shouldPin = _isBuildingArena || PropHuntState.IsInMatch || PinnedArenaZdoSet.Count > 0;
                byte earmark = (byte)(Time.frameCount & 255);

                if (__instance != null && __instance.m_instances != null)
                {
                    StaleInstanceKeys.Clear();
                    foreach (KeyValuePair<ZDO, ZNetView> kv in __instance.m_instances)
                    {
                        if (kv.Value == null)
                        {
                            StaleInstanceKeys.Add(kv.Key);
                        }
                        else if (kv.Key != null &&
                                 kv.Key.IsValid() &&
                                 kv.Key.GetInt(PropHuntState.HashArenaTag, 0) != 0)
                        {
                            kv.Key.TempRemoveEarmark = earmark;
                            TrackPinnedArenaZdo(kv.Key);
                        }
                    }

                    for (int i = 0; i < StaleInstanceKeys.Count; i++)
                    {
                        __instance.m_instances.Remove(StaleInstanceKeys[i]);
                    }

                    StaleInstanceKeys.Clear();
                }

                if (!shouldPin || PinnedArenaZdoSet.Count == 0)
                {
                    return;
                }

                for (int i = PinnedArenaZdos.Count - 1; i >= 0; i--)
                {
                    ZDO zdo = PinnedArenaZdos[i];
                    if (zdo == null || !zdo.IsValid())
                    {
                        PinnedArenaZdos.RemoveAt(i);
                        if (zdo != null)
                        {
                            PinnedArenaZdoSet.Remove(zdo);
                        }

                        continue;
                    }

                    zdo.TempRemoveEarmark = earmark;
                }
            }
        }

        [HarmonyPatch(typeof(StaticPhysics), nameof(StaticPhysics.SUpdate), new[] { typeof(float), typeof(Vector2s) })]
        private static class SkyArenaStaticPhysicsPatch
        {
            private static bool Prefix(StaticPhysics __instance)
            {
                return !((_isBuildingArena || PropHuntState.IsInMatch) &&
                         __instance != null &&
                         (HasArenaTag(__instance) || IsWithinActiveArena(__instance.transform.position)));
            }
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.SUpdate), new[] { typeof(float), typeof(Vector2s) })]
        private static class SkyArenaPlantPatch
        {
            private static bool Prefix(Plant __instance)
            {
                return !((_isBuildingArena || PropHuntState.IsInMatch) &&
                         __instance != null &&
                         (HasArenaTag(__instance) || IsWithinActiveArena(__instance.transform.position)));
            }
        }

        [HarmonyPatch(typeof(SmokeSpawner), nameof(SmokeSpawner.CustomUpdate), new[] { typeof(float), typeof(float) })]
        private static class SkyArenaSmokeSpawnerPatch
        {
            private static bool Prefix(SmokeSpawner __instance)
            {
                return !((_isBuildingArena || PropHuntState.IsInMatch) &&
                         __instance != null &&
                         (HasArenaTag(__instance) || IsWithinActiveArena(__instance.transform.position)));
            }
        }
    }
}
