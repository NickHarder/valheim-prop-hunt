using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using ValheimPropHunt.Stealth;

namespace ValheimPropHunt.Disguise
{
    public static class DisguiseVisualController
    {
        private const float SuppressSweepIntervalSeconds = 0.25f;
        private const float LandingSquashDuration = 0.14f;
        internal const float TauntBounceDuration = 0.72f;
        internal const float TauntBouncePeakHeightMeters = 0.88f;
        internal const float TauntBounceApexNormalizedT = 0.42f;
        internal const float TauntBounceTakeoffEndT = 0.10f;
        internal const float TauntBounceLandingStartT = 0.74f;
        internal const float TauntBounceSquashXZ = 1.22f;
        internal const float TauntBounceSquashY = 0.78f;
        internal const float TauntBounceStretchXZ = 0.86f;
        internal const float TauntBounceStretchY = 1.24f;
        internal const float TauntBounceSpinDegrees = 360f;
        internal const float MorphPuffMaxStartSize = 0.42f;
        internal const float MorphPuffMaxRadius = 0.50f;
        internal const float MorphPuffLifetimeSeconds = 0.35f;
        private const float MorphPuffMaxScreenParticleSize = 0.20f;
        private const float MorphPopDuration = 0.24f;
        private const float MirageArrivalPopDuration = 0.28f;
        private const float OpenWorldPropMaxSlopeTiltDeg = 12f;
        private const int TerrainLayerMask = 1 << 11;
        private const float GuessWhoHammerSwingIntervalSec = 1.1f;
        private const float GuessWhoHiderHammerDurationSec = 2.6f;
        private const float GuessWhoStationaryAutoEmoteDelaySec = 2.0f;
        private const float WispSparkIntervalSeconds = 0.28f;
        private const float WispSparkLifetimeSeconds = 0.45f;
        private const float IceVfxLifetimeSeconds = 3.0f;
        private const int MaxPooledFootprints = 48;
        private const float DefaultFootprintLifetimeSec = 3.5f;
        private const float DefaultHearthDryRadiusMeters = 4.0f;
        private const float FootprintStrideDistanceMeters = 1.45f;
        private const float FireplaceCacheRefreshIntervalSec = 1.5f;

        private static readonly int HashVfxIceHit = "vfx_ice_hit".GetStableHashCode();
        private static readonly int HashSfxIceHit = "sfx_ice_hit".GetStableHashCode();
        private static readonly int HashVfxSawDust = "vfx_SawDust".GetStableHashCode();
        private static readonly int ShaderPropColor = Shader.PropertyToID("_Color");
        private static readonly int ShaderPropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color PetrifiedTintColor = new Color(0.55f, 0.88f, 1.0f, 1.0f);
        private static readonly Color PetrifiedEmissionColor = new Color(0.12f, 0.35f, 0.55f, 1.0f);
        private static readonly Color FootprintFrostBaseColor = new Color(0.76f, 0.92f, 1.0f, 0.72f);
        private static readonly Color FootprintMudBaseColor = new Color(0.24f, 0.17f, 0.11f, 0.72f);

        private sealed class DisguiseVisualState
        {
            public GameObject VisualHolder;
            public int PrefabHash;
            public int PropFlags;
            public float NextSuppressSweepTime;
            public bool IsDisguised;
            public bool IsGuessWhoVariant;
            public byte GuessWhoVariantId;
            public VikingVisualCloneFactory.ClonedVikingVisual GuessWhoVikingVisual;
            public GuessWhoNpcController.VillagerVisualRig GuessWhoRig;
            public bool HasCapturedAnimatorState;
            public AnimatorCullingMode OriginalCullingMode;

            public bool WasPetrified;
            public bool HasLastWorldPos;
            public Vector3 LastWorldPos;
            public bool HasLastYaw;
            public float LastYawDeg;
            public bool WasGrounded = true;
            public float MovePhase;
            public float LandingSquashTimer;
            public float TauntBounceTimer;
            public float TauntSpinDirection = 1f;
            public float MorphPopTimer;
            public float MiragePopTimer;
            public float GuessWhoStationaryTimer;
            public float GuessWhoHammerTimer;
            public float GuessWhoNextHammerSwingTime;
            public bool GuessWhoHasHammerEquipped;
            public bool GuessWhoAutoPoiEmoteActive;
            public int GuessWhoEmoteCycle;
            public float NextWispSparkTime;

            public bool HasLastFootprintPos;
            public Vector3 LastFootprintPos = Vector3.zero;
            public bool NextFootIsLeft = false;

            public readonly Dictionary<Renderer, RendererSnapshot> RendererSnapshots = new Dictionary<Renderer, RendererSnapshot>();
            public readonly Dictionary<GameObject, bool> EquipmentObjectStates = new Dictionary<GameObject, bool>();
            public readonly Dictionary<Light, bool> LightStates = new Dictionary<Light, bool>();
            public readonly Dictionary<ParticleSystem, ParticleSnapshot> ParticleStates = new Dictionary<ParticleSystem, ParticleSnapshot>();
        }

        private sealed class PooledFootprintDecal
        {
            public GameObject Root;
            public Renderer Renderer;
            public MaterialPropertyBlock PropBlock;
            public float SpawnTime;
            public float Lifetime;
            public bool IsFrost;
            public bool Active;
        }

        private sealed class FootprintPlayerTrack
        {
            public bool HasLastPos;
            public Vector3 LastPos;
            public bool NextFootIsLeft;
        }

        private sealed class WispSparkFader : MonoBehaviour
        {
            private float _elapsed;
            private Light _light;
            private float _initialIntensity;

            private void Awake()
            {
                _light = GetComponent<Light>();
                _initialIntensity = _light != null ? _light.intensity : 0f;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                transform.position += Vector3.up * (0.45f * Time.deltaTime);
                if (_light != null)
                {
                    float t = Mathf.Clamp01(_elapsed / WispSparkLifetimeSeconds);
                    _light.intensity = Mathf.Lerp(_initialIntensity, 0f, t);
                }
            }
        }

        private readonly struct RendererSnapshot
        {
            public readonly bool Enabled;
            public readonly ShadowCastingMode ShadowMode;

            public RendererSnapshot(bool enabled, ShadowCastingMode shadowMode)
            {
                Enabled = enabled;
                ShadowMode = shadowMode;
            }
        }

        private readonly struct ParticleSnapshot
        {
            public readonly bool EmissionEnabled;
            public readonly bool WasPlaying;

            public ParticleSnapshot(bool emissionEnabled, bool wasPlaying)
            {
                EmissionEnabled = emissionEnabled;
                WasPlaying = wasPlaying;
            }
        }

        private static readonly ConditionalWeakTable<Player, DisguiseVisualState> States =
            new ConditionalWeakTable<Player, DisguiseVisualState>();

        private static readonly List<WeakReference<Player>> TrackedPlayers = new List<WeakReference<Player>>();
        private static readonly object TrackLock = new object();
        private static volatile int _trackedDisguiseCount;

        private static readonly Func<VisEquipment, GameObject>[] VisSingleInstanceGetters;
        private static readonly Func<VisEquipment, List<GameObject>>[] VisListInstanceGetters;

        private static readonly List<Renderer> SharedRenderers = new List<Renderer>(64);
        private static readonly List<Renderer> SharedEquipRenderers = new List<Renderer>(16);
        private static readonly List<Renderer> SharedHolderRenderers = new List<Renderer>(32);
        private static readonly List<MeshFilter> SharedHolderMeshFilters = new List<MeshFilter>(32);
        private static readonly List<SkinnedMeshRenderer> SharedHolderSkinnedRenderers = new List<SkinnedMeshRenderer>(8);
        private static readonly List<Light> SharedLights = new List<Light>(8);
        private static readonly List<ParticleSystem> SharedParticles = new List<ParticleSystem>(16);
        private static readonly List<Player> SharedTickPlayers = new List<Player>(16);

        private static MaterialPropertyBlock _petrifiedPropertyBlock;
        private static Material _sharedWispSparkMaterial;
        private static Material _sharedFootprintMaterial;
        private static Mesh _sharedFootprintQuadMesh;
        private static readonly PooledFootprintDecal[] FootprintPool = new PooledFootprintDecal[MaxPooledFootprints];
        private static int _nextFootprintPoolIndex;
        private static int _activeFootprintCount;
        private static readonly Dictionary<long, FootprintPlayerTrack> FootprintTracksByPlayerId = new Dictionary<long, FootprintPlayerTrack>(16);
        private static readonly List<Fireplace> CachedFireplaces = new List<Fireplace>(32);
        private static float _nextFireplaceCacheRefreshTime;
        private static readonly List<(Collider A, Collider B)> IgnoredGuessWhoCollisionPairs = new List<(Collider, Collider)>(32);
        private static readonly HashSet<(int, int)> IgnoredGuessWhoCollisionKeys = new HashSet<(int, int)>();
        private static float _nextGuessWhoCollisionSyncTime;

        internal static bool HasActiveDisguises => _trackedDisguiseCount > 0;

        static DisguiseVisualController()
        {
            VisSingleInstanceGetters = CompileVisEquipmentGetters<GameObject>();
            VisListInstanceGetters = CompileVisEquipmentGetters<List<GameObject>>();
        }

        private static Func<VisEquipment, TField>[] CompileVisEquipmentGetters<TField>()
        {
            var getters = new List<Func<VisEquipment, TField>>();
            FieldInfo[] fields = typeof(VisEquipment).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            ParameterExpression param = Expression.Parameter(typeof(VisEquipment), "vis");

            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo fi = fields[i];
                if (fi.FieldType == typeof(TField) &&
                    fi.Name.IndexOf("Instance", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    MemberExpression fieldExpr = Expression.Field(param, fi);
                    var lambda = Expression.Lambda<Func<VisEquipment, TField>>(fieldExpr, param);
                    getters.Add(lambda.Compile());
                }
            }

            return getters.ToArray();
        }

        public static void ApplyPreparedDisguise(Player player, int prefabHash, int propFlags, GameObject preparedHolder)
        {
            if (player == null)
            {
                DestroyHolderImmediateDetach(preparedHolder);
                return;
            }

            if (prefabHash == 0 || preparedHolder == null)
            {
                DestroyHolderImmediateDetach(preparedHolder);
                ClearDisguise(player);
                return;
            }

            DisguiseVisualState state = GetOrCreateState(player);

            if (state.VisualHolder != null && state.VisualHolder != preparedHolder)
            {
                DestroyHolderImmediateDetach(state.VisualHolder);
                state.VisualHolder = null;
            }

            if (preparedHolder.transform.parent != player.transform)
            {
                preparedHolder.transform.SetParent(player.transform, false);
            }

            preparedHolder.transform.localPosition = Vector3.zero;
            preparedHolder.transform.localRotation = Quaternion.identity;
            preparedHolder.transform.localScale = Vector3.one;

            if (!preparedHolder.activeSelf)
            {
                preparedHolder.SetActive(true);
            }

            EnsureDisguiseHolderRenderersEnabled(preparedHolder);
            EnsureDisguiseHolderGrounded(preparedHolder, prefabHash);
            TrackPlayer(player);

            state.VisualHolder = preparedHolder;
            state.PrefabHash = prefabHash;
            state.PropFlags = propFlags;
            state.IsDisguised = true;
            state.HasLastWorldPos = true;
            state.LastWorldPos = player.transform.position;
            state.WasGrounded = player.IsOnGround();
            state.MovePhase = 0f;
            state.LandingSquashTimer = 0f;
            state.TauntBounceTimer = 0f;
            state.MorphPopTimer = MorphPopDuration;
            state.MiragePopTimer = 0f;

            if (!GUIManager.IsHeadless())
            {
                SpawnMorphPuffVfx(player.transform.position + Vector3.up * 0.22f);
            }

            ApplyPetrifiedVisualOnNewHolder(player, state);

            SuppressPlayerVisuals(player, state);
            state.NextSuppressSweepTime = Time.unscaledTime + SuppressSweepIntervalSeconds;
            float radiusHint = PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry)
                ? entry.ColliderRadiusHint
                : 0f;
            PropColliderController.ApplyPropCollider(player, preparedHolder, PropHuntState.GetScaleHint(player), radiusHint);
        }

        public static void ApplyDisguise(Player player, int prefabHash)
        {
            if (player == null)
            {
                return;
            }

            if (prefabHash == 0)
            {
                ClearDisguise(player);
                return;
            }

            DisguiseVisualState state = GetOrCreateState(player);
            int propFlags = PropHuntState.GetPropFlags(player);
            int visualCloneFlags = propFlags & ~PropHuntState.PropFlagPetrified;
            int currentCloneFlags = state.PropFlags & ~PropHuntState.PropFlagPetrified;

            if (state.IsDisguised && state.PrefabHash == prefabHash && currentCloneFlags == visualCloneFlags && state.VisualHolder != null)
            {
                state.PropFlags = propFlags;
                SyncPetrifiedVisualState(player, state);

                if (Time.unscaledTime >= state.NextSuppressSweepTime)
                {
                    SuppressPlayerVisuals(player, state);
                    state.NextSuppressSweepTime = Time.unscaledTime + SuppressSweepIntervalSeconds;
                }
                return;
            }

            if (state.VisualHolder != null)
            {
                DestroyHolderImmediateDetach(state.VisualHolder);
                state.VisualHolder = null;
            }

            GameObject holder = PropCloneFactory.CreateVisualPropClone(prefabHash, player.transform, propFlags);
            if (holder == null)
            {
                Jotunn.Logger.LogWarning($"[DisguiseVisualController] Failed to instantiate disguise clone for hash {prefabHash}.");
                ClearDisguise(player);
                return;
            }

            EnsureDisguiseHolderRenderersEnabled(holder);
            EnsureDisguiseHolderGrounded(holder, prefabHash);
            TrackPlayer(player);

            state.VisualHolder = holder;
            state.PrefabHash = prefabHash;
            state.PropFlags = propFlags;
            state.IsDisguised = true;
            state.HasLastWorldPos = true;
            state.LastWorldPos = player.transform.position;
            state.WasGrounded = player.IsOnGround();
            state.MovePhase = 0f;
            state.LandingSquashTimer = 0f;
            state.TauntBounceTimer = 0f;
            state.MorphPopTimer = MorphPopDuration;
            state.MiragePopTimer = 0f;

            if (!GUIManager.IsHeadless())
            {
                SpawnMorphPuffVfx(player.transform.position + Vector3.up * 0.22f);
            }

            ApplyPetrifiedVisualOnNewHolder(player, state);

            SuppressPlayerVisuals(player, state);
            state.NextSuppressSweepTime = Time.unscaledTime + SuppressSweepIntervalSeconds;
            float radiusHint = PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry)
                ? entry.ColliderRadiusHint
                : 0f;
            PropColliderController.ApplyPropCollider(player, holder, PropHuntState.GetScaleHint(player), radiusHint);
        }

        public static void ApplyGuessWhoVariantVisual(Player player, byte variantId)
        {
            if (player == null || GUIManager.IsHeadless())
            {
                return;
            }

            byte clampedVariant = (byte)(variantId % GuessWhoSimulation.VariantCount);
            DisguiseVisualState state = GetOrCreateState(player);

            if (state.IsDisguised)
            {
                if (state.VisualHolder != null)
                {
                    DestroyHolderImmediateDetach(state.VisualHolder);
                    state.VisualHolder = null;
                }

                state.IsDisguised = false;
                state.PrefabHash = 0;
                state.PropFlags = 0;
                state.WasPetrified = false;
                PropColliderController.RestoreOriginalCollider(player);
                PropOrbitCameraPatches.ApplyBodyLockConstraints(player, false);
                HoverSpoofPatches.ClearSpoofProxy(player);
            }

            bool hasActiveVikingVisual = state.GuessWhoVikingVisual != null && state.GuessWhoVikingVisual.Root != null;
            bool hasActiveFallbackRig = state.GuessWhoRig != null && state.GuessWhoRig.Root != null;

            if (state.IsGuessWhoVariant && (hasActiveVikingVisual || hasActiveFallbackRig))
            {
                if (state.GuessWhoVariantId != clampedVariant)
                {
                    state.GuessWhoVariantId = clampedVariant;
                    if (hasActiveVikingVisual)
                    {
                        VikingVisualCloneFactory.ApplyVillagerVariant(state.GuessWhoVikingVisual, clampedVariant);
                        GuessWhoNpcController.ApplyGuessWhoNpcCapeOverride(state.GuessWhoVikingVisual, clampedVariant);
                    }
                    else if (hasActiveFallbackRig)
                    {
                        GuessWhoNpcController.ApplyVariantColorsToRig(state.GuessWhoRig, clampedVariant);
                    }
                }

                if (Time.unscaledTime >= state.NextSuppressSweepTime)
                {
                    SuppressPlayerVisuals(player, state);
                    state.NextSuppressSweepTime = Time.unscaledTime + SuppressSweepIntervalSeconds;
                }

                return;
            }

            if (state.VisualHolder != null)
            {
                DestroyHolderImmediateDetach(state.VisualHolder);
                state.VisualHolder = null;
            }

            // Create unparented first so VisEquipment.UpdateVisuals() runs cleanly before parenting under Player.
            VikingVisualCloneFactory.ClonedVikingVisual vikingVisual =
                VikingVisualCloneFactory.CreateVillagerClone(clampedVariant, null, unchecked((int)player.GetPlayerID()));

            if (vikingVisual != null && vikingVisual.Root != null)
            {
                GuessWhoNpcController.ApplyGuessWhoNpcCapeOverride(vikingVisual, clampedVariant);
                state.GuessWhoVikingVisual = vikingVisual;
                state.GuessWhoRig = null;
                state.VisualHolder = vikingVisual.Root;
                vikingVisual.Root.transform.SetParent(player.transform, false);
                vikingVisual.Root.transform.localPosition = Vector3.zero;
                vikingVisual.Root.transform.localRotation = Quaternion.identity;
                vikingVisual.Root.transform.localScale = Vector3.one;
            }
            else
            {
                GuessWhoNpcController.VillagerVisualRig rig = GuessWhoNpcController.CreateVillagerVisualRig(
                    $"PH_GuessWhoPlayer_{player.GetPlayerID()}",
                    clampedVariant,
                    player.transform);

                state.GuessWhoVikingVisual = null;
                state.GuessWhoRig = rig;
                state.VisualHolder = rig != null ? rig.Root : null;
            }

            state.IsGuessWhoVariant = true;
            state.GuessWhoVariantId = clampedVariant;
            state.HasLastWorldPos = true;
            state.LastWorldPos = player.transform.position;
            state.HasLastYaw = true;
            state.LastYawDeg = player.transform.eulerAngles.y;
            state.WasGrounded = player.IsOnGround();
            state.MovePhase = 0f;
            state.GuessWhoStationaryTimer = 0f;
            state.GuessWhoHammerTimer = 0f;
            state.GuessWhoNextHammerSwingTime = 0f;
            state.GuessWhoHasHammerEquipped = false;
            state.GuessWhoAutoPoiEmoteActive = false;

            SuppressPlayerVisuals(player, state);
            state.NextSuppressSweepTime = Time.unscaledTime + SuppressSweepIntervalSeconds;
        }

        public static void ClearGuessWhoVariantVisual(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (!States.TryGetValue(player, out DisguiseVisualState state) || !state.IsGuessWhoVariant)
            {
                return;
            }

            ClearDisguise(player);
        }

        public static void ClearDisguise(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (!States.TryGetValue(player, out DisguiseVisualState state))
            {
                PropColliderController.RestoreOriginalCollider(player);
                PropOrbitCameraPatches.ApplyBodyLockConstraints(player, false);
                HoverSpoofPatches.ClearSpoofProxy(player);
                return;
            }

            state.IsDisguised = false;
            state.IsGuessWhoVariant = false;
            state.GuessWhoVariantId = 0;
            state.GuessWhoVikingVisual = null;
            state.GuessWhoRig = null;
            state.PrefabHash = 0;
            state.PropFlags = 0;
            state.NextSuppressSweepTime = 0f;
            state.WasPetrified = false;
            state.HasLastWorldPos = false;
            state.HasLastYaw = false;
            state.HasLastFootprintPos = false;
            state.MovePhase = 0f;
            state.LandingSquashTimer = 0f;
            state.TauntBounceTimer = 0f;
            state.TauntSpinDirection = 1f;
            state.MorphPopTimer = 0f;
            state.MiragePopTimer = 0f;
            state.GuessWhoStationaryTimer = 0f;
            state.GuessWhoHammerTimer = 0f;
            state.GuessWhoNextHammerSwingTime = 0f;
            state.GuessWhoHasHammerEquipped = false;
            state.GuessWhoAutoPoiEmoteActive = false;
            state.NextWispSparkTime = 0f;

            if (state.VisualHolder != null)
            {
                DestroyHolderImmediateDetach(state.VisualHolder);
                state.VisualHolder = null;
            }

            if (state.HasCapturedAnimatorState && player.m_animator != null)
            {
                player.m_animator.cullingMode = state.OriginalCullingMode;
                state.HasCapturedAnimatorState = false;
            }

            foreach (KeyValuePair<GameObject, bool> kvp in state.EquipmentObjectStates)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.SetActive(kvp.Value);
                }
            }
            state.EquipmentObjectStates.Clear();

            foreach (KeyValuePair<Renderer, RendererSnapshot> kvp in state.RendererSnapshots)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.shadowCastingMode = kvp.Value.ShadowMode;
                    kvp.Key.enabled = kvp.Value.Enabled;
                }
            }
            state.RendererSnapshots.Clear();

            foreach (KeyValuePair<Light, bool> kvp in state.LightStates)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.enabled = kvp.Value;
                }
            }
            state.LightStates.Clear();

            foreach (KeyValuePair<ParticleSystem, ParticleSnapshot> kvp in state.ParticleStates)
            {
                ParticleSystem ps = kvp.Key;
                if (ps == null)
                {
                    continue;
                }

                ParticleSystem.EmissionModule emission = ps.emission;
                emission.enabled = kvp.Value.EmissionEnabled;
                if (kvp.Value.WasPlaying && !ps.isPlaying)
                {
                    ps.Play(true);
                }
            }
            state.ParticleStates.Clear();

            PropColliderController.RestoreOriginalCollider(player);
            PropOrbitCameraPatches.ApplyBodyLockConstraints(player, false);
            HoverSpoofPatches.ClearSpoofProxy(player);

            player.m_lodVisible = false;
            player.SetVisible(true);

            VisEquipment visEq = GetVisEquipment(player);
            if (visEq != null)
            {
                if (visEq.m_bodyModel != null)
                {
                    visEq.m_bodyModel.enabled = true;
                }

                visEq.UpdateEquipmentVisuals();
                visEq.UpdateLodgroup();
            }

            States.Remove(player);
            UntrackPlayer(player);
        }

        public static void ClearAllDisguises()
        {
            var playersToClear = new List<Player>();

            lock (TrackLock)
            {
                for (int i = TrackedPlayers.Count - 1; i >= 0; i--)
                {
                    if (TrackedPlayers[i].TryGetTarget(out Player p) && p != null)
                    {
                        playersToClear.Add(p);
                    }
                    else
                    {
                        TrackedPlayers.RemoveAt(i);
                    }
                }

                _trackedDisguiseCount = TrackedPlayers.Count;
            }

            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player p = allPlayers[i];
                    if (p != null && !playersToClear.Contains(p) && IsVisuallyDisguised(p))
                    {
                        playersToClear.Add(p);
                    }
                }
            }

            for (int i = 0; i < playersToClear.Count; i++)
            {
                ClearDisguise(playersToClear[i]);
            }

            lock (TrackLock)
            {
                TrackedPlayers.Clear();
                _trackedDisguiseCount = 0;
            }

            HoverSpoofPatches.ClearAllSpoofProxies();
            ClearAllFootprints();
            RestoreGuessWhoPlayerCollisions();
        }

        public static void PlayLocalGuessWhoSwapShimmer(Vector3 worldPos)
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            // Subtle, quiet local-only warm-gold shimmer on Body-Swap (zero loud Odin smoke on destination villager).
            var shimmer = new GameObject("PH_GuessWhoSwapShimmer");
            shimmer.hideFlags = HideFlags.HideAndDontSave;
            shimmer.transform.position = worldPos + Vector3.up * 0.9f;

            ParticleSystem ps = shimmer.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.32f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.88f, 0.45f, 0.72f),
                new Color(0.95f, 0.78f, 0.32f, 0.45f));
            main.gravityModifier = -0.10f;
            main.maxParticles = 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, new ParticleSystem.MinMaxCurve(6f, 10f)) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.32f;

            ParticleSystemRenderer psRenderer = shimmer.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.shadowCastingMode = ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                Material mat = GetOrCreateWispSparkMaterial();
                if (mat != null)
                {
                    psRenderer.sharedMaterial = mat;
                }
            }

            ps.Play();
            UnityEngine.Object.Destroy(shimmer, 0.45f);
        }

        private static void SyncGuessWhoPlayerCollisionBypass(float now)
        {
            bool shouldIgnore = PropHuntState.IsRoundActive &&
                                PropHuntState.CurrentMode == MatchMode.GuessWho &&
                                PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt;
            if (!shouldIgnore)
            {
                if (IgnoredGuessWhoCollisionPairs.Count > 0)
                {
                    RestoreGuessWhoPlayerCollisions();
                }

                return;
            }

            if (now < _nextGuessWhoCollisionSyncTime)
            {
                return;
            }

            _nextGuessWhoCollisionSyncTime = now + 0.5f;
            List<Player> players = Player.GetAllPlayers();
            if (players == null || players.Count < 2)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                Player pa = players[i];
                if (pa == null || pa.IsDead() || !PropHuntState.IsAlive(pa))
                {
                    continue;
                }

                CapsuleCollider colA = pa.m_collider;
                if (colA == null)
                {
                    continue;
                }

                for (int j = i + 1; j < players.Count; j++)
                {
                    Player pb = players[j];
                    if (pb == null || pb.IsDead() || !PropHuntState.IsAlive(pb))
                    {
                        continue;
                    }

                    CapsuleCollider colB = pb.m_collider;
                    if (colB == null || colA == colB)
                    {
                        continue;
                    }

                    int idA = colA.GetInstanceID();
                    int idB = colB.GetInstanceID();
                    var key = idA < idB ? (idA, idB) : (idB, idA);
                    if (IgnoredGuessWhoCollisionKeys.Add(key))
                    {
                        Physics.IgnoreCollision(colA, colB, true);
                        IgnoredGuessWhoCollisionPairs.Add((colA, colB));
                    }
                }
            }
        }

        public static void RestoreGuessWhoPlayerCollisions()
        {
            for (int i = 0; i < IgnoredGuessWhoCollisionPairs.Count; i++)
            {
                var pair = IgnoredGuessWhoCollisionPairs[i];
                if (pair.A != null && pair.B != null)
                {
                    Physics.IgnoreCollision(pair.A, pair.B, false);
                }
            }

            IgnoredGuessWhoCollisionPairs.Clear();
            IgnoredGuessWhoCollisionKeys.Clear();
            _nextGuessWhoCollisionSyncTime = 0f;
        }

        public static void TriggerLocalTauntBounce(Player player)
        {
            TriggerTauntBounce(player, 0);
        }

        public static void TriggerTauntBounce(Player player, int tauntVariant = 0)
        {
            if (player == null || GUIManager.IsHeadless())
            {
                return;
            }

            if (!States.TryGetValue(player, out DisguiseVisualState state))
            {
                int activeHash = PropHuntState.GetDisguiseHash(player);
                if (activeHash != 0)
                {
                    ApplyDisguise(player, activeHash);
                }

                if (!States.TryGetValue(player, out state))
                {
                    return;
                }
            }

            if (state.IsGuessWhoVariant)
            {
                TriggerGuessWhoContextEmote(player, tauntVariant);
                return;
            }

            if (!state.IsDisguised || state.VisualHolder == null)
            {
                return;
            }

            // Avoid restarting mid-crouch when local tap and server broadcast arrive back-to-back.
            if (state.TauntBounceTimer > TauntBounceDuration * 0.82f)
            {
                return;
            }

            state.TauntBounceTimer = TauntBounceDuration;
            state.TauntSpinDirection = (tauntVariant & 1) == 0 ? 1f : -1f;
            state.MorphPopTimer = 0f;
            state.LandingSquashTimer = 0f;
            TrackPlayer(player);
            EnsureDisguiseHolderRenderersEnabled(state.VisualHolder);
        }

        public static void TriggerMirageArrivalPop(Player player)
        {
            if (player == null || GUIManager.IsHeadless())
            {
                return;
            }

            if (States.TryGetValue(player, out DisguiseVisualState state) &&
                state.IsDisguised &&
                state.VisualHolder != null)
            {
                state.MiragePopTimer = MirageArrivalPopDuration;
            }
        }

        public static void TriggerGuessWhoContextEmote(Player player, int variantSeed = 0)
        {
            if (player == null || GUIManager.IsHeadless())
            {
                return;
            }

            if (!States.TryGetValue(player, out DisguiseVisualState state) ||
                !state.IsGuessWhoVariant ||
                state.GuessWhoVikingVisual == null ||
                state.GuessWhoVikingVisual.Root == null)
            {
                return;
            }

            int seed = variantSeed + state.GuessWhoEmoteCycle;
            state.GuessWhoEmoteCycle++;

            if (!GuessWhoNpcController.ResolveHiderContextActivityClient(
                    player.transform.position,
                    seed,
                    allowGenericTavernEmote: true,
                    out string emoteName,
                    out bool isHammerWork))
            {
                return;
            }

            if (isHammerWork)
            {
                VikingVisualCloneFactory.ClearLoopEmote(state.GuessWhoVikingVisual);
                if (!state.GuessWhoHasHammerEquipped)
                {
                    VikingVisualCloneFactory.SetRightHandItem(state.GuessWhoVikingVisual, "Hammer", 1);
                    state.GuessWhoHasHammerEquipped = true;
                }

                state.GuessWhoHammerTimer = GuessWhoHiderHammerDurationSec;
                VikingVisualCloneFactory.TriggerAttack(state.GuessWhoVikingVisual, "swing_hammer");
                Vector3 dustPos = player.transform.position + player.transform.forward * 0.55f + Vector3.up * 0.90f;
                GuessWhoNpcController.SpawnZeroZdoSawDustPuff(dustPos);
                state.GuessWhoNextHammerSwingTime = Time.unscaledTime + GuessWhoHammerSwingIntervalSec;
                state.GuessWhoAutoPoiEmoteActive = true;
                return;
            }

            if (state.GuessWhoHasHammerEquipped)
            {
                VikingVisualCloneFactory.SetRightHandItem(state.GuessWhoVikingVisual, string.Empty, 1);
                state.GuessWhoHasHammerEquipped = false;
                state.GuessWhoHammerTimer = 0f;
                state.GuessWhoNextHammerSwingTime = 0f;
            }

            if (!string.IsNullOrEmpty(emoteName))
            {
                VikingVisualCloneFactory.UpdateLocomotion(
                    state.GuessWhoVikingVisual,
                    forwardSpeed: 0f,
                    turnSpeed: 0f,
                    isGrounded: player.IsOnGround(),
                    isAttacking: false,
                    emoteTrigger: emoteName);
                state.GuessWhoAutoPoiEmoteActive = true;
            }
        }

        public static void TickDisguiseVisuals(float dt)
        {
            if (dt <= 0f || GUIManager.IsHeadless())
            {
                return;
            }

            float safeDt = Mathf.Min(dt, 0.25f);
            float now = Time.unscaledTime;

            TickWeatherFootprints(now);
            SyncGuessWhoPlayerCollisionBypass(now);

            if (!HasActiveDisguises)
            {
                return;
            }

            SharedTickPlayers.Clear();

            lock (TrackLock)
            {
                for (int i = TrackedPlayers.Count - 1; i >= 0; i--)
                {
                    if (TrackedPlayers[i].TryGetTarget(out Player p) && p != null)
                    {
                        SharedTickPlayers.Add(p);
                    }
                    else
                    {
                        TrackedPlayers.RemoveAt(i);
                    }
                }

                _trackedDisguiseCount = TrackedPlayers.Count;
            }

            bool wisplightActive = PropHuntConfig.EffectiveWisplightActive;

            for (int i = 0; i < SharedTickPlayers.Count; i++)
            {
                Player p = SharedTickPlayers[i];
                if (p == null || !States.TryGetValue(p, out DisguiseVisualState state))
                {
                    continue;
                }

                if (state.IsGuessWhoVariant &&
                    ((state.GuessWhoVikingVisual != null && state.GuessWhoVikingVisual.Root != null) ||
                     (state.GuessWhoRig != null && state.GuessWhoRig.Root != null)))
                {
                    Vector3 curPos = p.transform.position;
                    Vector3 planarVelGw = Vector3.zero;
                    float speed = 0f;
                    if (state.HasLastWorldPos)
                    {
                        Vector3 d = curPos - state.LastWorldPos;
                        d.y = 0f;
                        planarVelGw = d / safeDt;
                        speed = planarVelGw.magnitude;
                    }
                    else
                    {
                        state.HasLastWorldPos = true;
                    }

                    state.LastWorldPos = curPos;

                    float curYaw = p.transform.eulerAngles.y;
                    float turnSpeedRad = 0f;
                    if (state.HasLastYaw)
                    {
                        turnSpeedRad = Mathf.DeltaAngle(state.LastYawDeg, curYaw) * Mathf.Deg2Rad / safeDt;
                    }
                    else
                    {
                        state.HasLastYaw = true;
                    }

                    state.LastYawDeg = curYaw;

                    if (state.GuessWhoVikingVisual != null && state.GuessWhoVikingVisual.Root != null)
                    {
                        float forwardSpeed = Vector3.Dot(planarVelGw, p.transform.forward);
                        float sidewaySpeed = Vector3.Dot(planarVelGw, p.transform.right);
                        bool groundedGw = p.IsOnGround();
                        string autoEmoteTrigger = null;

                        if (speed > 0.35f || !groundedGw)
                        {
                            state.GuessWhoStationaryTimer = 0f;
                            if (state.GuessWhoHasHammerEquipped)
                            {
                                VikingVisualCloneFactory.SetRightHandItem(state.GuessWhoVikingVisual, string.Empty, 1);
                                state.GuessWhoHasHammerEquipped = false;
                                state.GuessWhoHammerTimer = 0f;
                                state.GuessWhoNextHammerSwingTime = 0f;
                            }

                            if (state.GuessWhoAutoPoiEmoteActive)
                            {
                                VikingVisualCloneFactory.ClearLoopEmote(state.GuessWhoVikingVisual);
                                state.GuessWhoAutoPoiEmoteActive = false;
                            }
                        }
                        else
                        {
                            if (state.GuessWhoHammerTimer > 0f)
                            {
                                state.GuessWhoHammerTimer = Mathf.Max(0f, state.GuessWhoHammerTimer - safeDt);
                                if (state.GuessWhoHammerTimer > 0f && now >= state.GuessWhoNextHammerSwingTime)
                                {
                                    VikingVisualCloneFactory.TriggerAttack(state.GuessWhoVikingVisual, "swing_hammer");
                                    Vector3 dustPos = curPos + p.transform.forward * 0.55f + Vector3.up * 0.90f;
                                    GuessWhoNpcController.SpawnZeroZdoSawDustPuff(dustPos);
                                    state.GuessWhoNextHammerSwingTime = now + GuessWhoHammerSwingIntervalSec;
                                }
                                else if (state.GuessWhoHammerTimer <= 0f && state.GuessWhoHasHammerEquipped)
                                {
                                    VikingVisualCloneFactory.SetRightHandItem(state.GuessWhoVikingVisual, string.Empty, 1);
                                    state.GuessWhoHasHammerEquipped = false;
                                    state.GuessWhoNextHammerSwingTime = 0f;
                                    state.GuessWhoAutoPoiEmoteActive = false;
                                }
                            }
                            else
                            {
                                state.GuessWhoStationaryTimer += safeDt;
                                if (!state.GuessWhoAutoPoiEmoteActive &&
                                    state.GuessWhoStationaryTimer >= GuessWhoStationaryAutoEmoteDelaySec &&
                                    GuessWhoNpcController.ResolveHiderContextActivityClient(
                                        curPos,
                                        state.GuessWhoEmoteCycle,
                                        allowGenericTavernEmote: false,
                                        out string poiEmote,
                                        out bool poiHammer))
                                {
                                    state.GuessWhoEmoteCycle++;
                                    state.GuessWhoAutoPoiEmoteActive = true;
                                    if (poiHammer)
                                    {
                                        VikingVisualCloneFactory.SetRightHandItem(state.GuessWhoVikingVisual, "Hammer", 1);
                                        state.GuessWhoHasHammerEquipped = true;
                                        state.GuessWhoHammerTimer = GuessWhoHiderHammerDurationSec;
                                        VikingVisualCloneFactory.TriggerAttack(state.GuessWhoVikingVisual, "swing_hammer");
                                        Vector3 dustPos = curPos + p.transform.forward * 0.55f + Vector3.up * 0.90f;
                                        GuessWhoNpcController.SpawnZeroZdoSawDustPuff(dustPos);
                                        state.GuessWhoNextHammerSwingTime = now + GuessWhoHammerSwingIntervalSec;
                                    }
                                    else
                                    {
                                        autoEmoteTrigger = poiEmote;
                                    }
                                }
                            }
                        }

                        VikingVisualCloneFactory.UpdateLocomotion(
                            state.GuessWhoVikingVisual,
                            forwardSpeed,
                            turnSpeedRad,
                            groundedGw,
                            isAttacking: false,
                            emoteTrigger: autoEmoteTrigger,
                            sidewaySpeed: sidewaySpeed);
                    }
                    else if (state.GuessWhoRig != null && state.GuessWhoRig.Root != null)
                    {
                        GuessWhoNpcAnimState anim = speed > 0.25f ? GuessWhoNpcAnimState.Walk : GuessWhoNpcAnimState.Idle;
                        GuessWhoNpcController.AnimateVillagerRig(state.GuessWhoRig, anim, speed, safeDt, ref state.MovePhase);
                    }

                    if (now >= state.NextSuppressSweepTime)
                    {
                        SuppressPlayerVisuals(p, state);
                        state.NextSuppressSweepTime = now + SuppressSweepIntervalSeconds;
                    }

                    continue;
                }

                if (!state.IsDisguised || state.VisualHolder == null)
                {
                    continue;
                }

                if (!state.VisualHolder.activeSelf)
                {
                    state.VisualHolder.SetActive(true);
                }

                if (now >= state.NextSuppressSweepTime)
                {
                    SuppressPlayerVisuals(p, state);
                    state.NextSuppressSweepTime = now + SuppressSweepIntervalSeconds;
                }

                int liveFlags = PropHuntState.GetPropFlags(p);
                if (liveFlags != state.PropFlags)
                {
                    state.PropFlags = liveFlags;
                }
                SyncPetrifiedVisualState(p, state);

                Transform holderTf = state.VisualHolder.transform;
                Vector3 currentPos = p.transform.position;
                Vector3 planarVel = Vector3.zero;
                if (state.HasLastWorldPos)
                {
                    Vector3 delta = currentPos - state.LastWorldPos;
                    delta.y = 0f;
                    planarVel = delta / safeDt;
                }
                else
                {
                    state.HasLastWorldPos = true;
                    state.WasGrounded = p.IsOnGround();
                }

                state.LastWorldPos = currentPos;
                float planarSpeed = planarVel.magnitude;

                bool grounded = p.IsOnGround();
                bool isLocked = PropHuntState.IsPositionLocked(p);
                bool isPetrified = (state.PropFlags & PropHuntState.PropFlagPetrified) != 0;

                if (!state.WasGrounded && grounded && !isLocked && !isPetrified)
                {
                    state.LandingSquashTimer = LandingSquashDuration;
                }
                state.WasGrounded = grounded;

                if (state.LandingSquashTimer > 0f)
                {
                    state.LandingSquashTimer = Mathf.Max(0f, state.LandingSquashTimer - safeDt);
                }

                if (state.TauntBounceTimer > 0f)
                {
                    state.TauntBounceTimer = Mathf.Max(0f, state.TauntBounceTimer - safeDt);
                }

                if (state.MorphPopTimer > 0f)
                {
                    state.MorphPopTimer = Mathf.Max(0f, state.MorphPopTimer - safeDt);
                }

                if (state.MiragePopTimer > 0f)
                {
                    state.MiragePopTimer = Mathf.Max(0f, state.MiragePopTimer - safeDt);
                }

                bool hasActiveBounce = state.TauntBounceTimer > 0f;
                bool hasActiveMorphPop = state.MorphPopTimer > 0f;
                bool hasActiveMiragePop = state.MiragePopTimer > 0f;

                if (isPetrified)
                {
                    state.MovePhase = 0f;
                    state.LandingSquashTimer = 0f;
                    state.TauntBounceTimer = 0f;
                    state.MorphPopTimer = 0f;
                    state.MiragePopTimer = 0f;
                    RestoreVisualHolderLocalTransform(holderTf);
                    continue;
                }

                bool onOpenWorldSlope = (PropHuntState.IsOpenWorldMatch || currentPos.y < PropHuntState.SkyArenaMinAltitudeY) && grounded;
                Quaternion slopeTiltLocal = onOpenWorldSlope
                    ? SampleLocalOpenWorldSlopeTilt(p.transform, currentPos, OpenWorldPropMaxSlopeTiltDeg)
                    : Quaternion.identity;
                bool hasSlopeTilt = onOpenWorldSlope && Quaternion.Angle(Quaternion.identity, slopeTiltLocal) > 0.35f;

                if ((isLocked && !hasActiveBounce && !hasActiveMorphPop && !hasActiveMiragePop && !hasSlopeTilt) ||
                    (!isLocked && grounded && planarSpeed <= 0.25f &&
                     state.LandingSquashTimer <= 0f && !hasActiveBounce && !hasActiveMorphPop && !hasActiveMiragePop && !hasSlopeTilt))
                {
                    state.MovePhase = 0f;
                    RestoreVisualHolderLocalTransform(holderTf);
                    continue;
                }

                float hopY = 0f;
                Quaternion targetLocalRot = slopeTiltLocal;
                Vector3 targetLocalScale = Vector3.one;

                if (!isLocked && grounded && planarSpeed > 0.25f)
                {
                    float speedFactor = Mathf.Clamp01(planarSpeed / 6.5f);
                    state.MovePhase += safeDt * Mathf.Lerp(7.5f, 13.5f, speedFactor);
                    if (state.MovePhase > Mathf.PI * 200f)
                    {
                        state.MovePhase -= Mathf.PI * 200f;
                    }

                    hopY = Mathf.Abs(Mathf.Sin(state.MovePhase)) * 0.09f * Mathf.Clamp01(planarSpeed / 1.5f);

                    Vector3 localVel = p.transform.InverseTransformDirection(planarVel);
                    float pitchDeg = Mathf.Clamp(localVel.z * 1.15f, -8f, 8f);
                    float rollDeg = Mathf.Clamp(-localVel.x * 1.15f + Mathf.Sin(state.MovePhase) * 3.5f * speedFactor, -8f, 8f);
                    targetLocalRot = slopeTiltLocal * Quaternion.Euler(pitchDeg, 0f, rollDeg);
                }
                else
                {
                    state.MovePhase = 0f;
                }

                if (!isLocked && state.LandingSquashTimer > 0f)
                {
                    float squashT = 1f - (state.LandingSquashTimer / LandingSquashDuration);
                    Vector3 squashScale = Vector3.Lerp(new Vector3(1.12f, 0.86f, 1.12f), Vector3.one, squashT);
                    targetLocalScale = Vector3.Scale(targetLocalScale, squashScale);
                }

                Quaternion tauntRot = Quaternion.identity;
                float airborneParabola = 0f;
                if (hasActiveBounce)
                {
                    // Full 360° mid-air jump-pirouette (+0.88m parabolic peak at t = 0.42) with crisp
                    // elastic squash (1.22x / 0.78y) at takeoff/landing and stretch (0.86x / 1.24y) at apex.
                    float t = Mathf.Clamp01(1f - (state.TauntBounceTimer / TauntBounceDuration));
                    float spinDir = state.TauntSpinDirection >= 0f ? 1f : -1f;
                    Vector3 takeoffSquash = new Vector3(TauntBounceSquashXZ, TauntBounceSquashY, TauntBounceSquashXZ);
                    Vector3 apexStretch = new Vector3(TauntBounceStretchXZ, TauntBounceStretchY, TauntBounceStretchXZ);
                    Vector3 landingSquash = new Vector3(TauntBounceSquashXZ, TauntBounceSquashY, TauntBounceSquashXZ);
                    Vector3 tauntScale;

                    if (t < TauntBounceTakeoffEndT)
                    {
                        float u = t / TauntBounceTakeoffEndT;
                        float ease = u * u * (3f - 2f * u);
                        tauntScale = Vector3.Lerp(Vector3.one, takeoffSquash, ease);
                    }
                    else if (t < TauntBounceLandingStartT)
                    {
                        float u = (t - TauntBounceTakeoffEndT) / (TauntBounceLandingStartT - TauntBounceTakeoffEndT);
                        airborneParabola = 4f * u * (1f - u);
                        hopY += airborneParabola * TauntBouncePeakHeightMeters;

                        float spinU = u * u * (3f - 2f * u);
                        float spinYaw = spinU * TauntBounceSpinDegrees * spinDir;
                        float tiltDeg = airborneParabola * 10f * spinDir;
                        tauntRot = Quaternion.Euler(0f, spinYaw, tiltDeg);

                        if (u < 0.5f)
                        {
                            float s = u / 0.5f;
                            float ease = s * s * (3f - 2f * s);
                            tauntScale = Vector3.Lerp(takeoffSquash, apexStretch, ease);
                        }
                        else
                        {
                            float s = (u - 0.5f) / 0.5f;
                            float ease = s * s * (3f - 2f * s);
                            tauntScale = Vector3.Lerp(apexStretch, landingSquash, ease);
                        }
                    }
                    else
                    {
                        float u = (t - TauntBounceLandingStartT) / (1f - TauntBounceLandingStartT);
                        float elastic = 1f - Mathf.Exp(-6.5f * u) * Mathf.Cos(u * Mathf.PI * 1.5f);
                        tauntScale = Vector3.LerpUnclamped(landingSquash, Vector3.one, elastic);
                    }

                    targetLocalScale = Vector3.Scale(targetLocalScale, tauntScale);
                }

                if (hasActiveMorphPop)
                {
                    // Crisp 0.24s elastic morph pop: 0.42 -> 1.12 -> 1.00
                    float popT = Mathf.Clamp01(1f - (state.MorphPopTimer / MorphPopDuration));
                    float popScale;
                    if (popT < 0.58f)
                    {
                        float u = popT / 0.58f;
                        float easeOut = 1f - (1f - u) * (1f - u);
                        popScale = Mathf.Lerp(0.42f, 1.12f, easeOut);
                    }
                    else
                    {
                        float u = (popT - 0.58f) / 0.42f;
                        float ease = u * u * (3f - 2f * u);
                        popScale = Mathf.Lerp(1.12f, 1.00f, ease);
                    }

                    targetLocalScale *= popScale;
                }

                if (hasActiveMiragePop)
                {
                    // Elastic Mirage arrival pop: 0.40 -> 1.12 -> 1.00 over 0.28s.
                    float popT = Mathf.Clamp01(1f - (state.MiragePopTimer / MirageArrivalPopDuration));
                    float popScale;
                    if (popT < 0.62f)
                    {
                        float u = popT / 0.62f;
                        float easeOut = 1f - (1f - u) * (1f - u);
                        popScale = Mathf.Lerp(0.40f, 1.12f, easeOut);
                    }
                    else
                    {
                        float u = (popT - 0.62f) / 0.38f;
                        float ease = u * u * (3f - 2f * u);
                        popScale = Mathf.Lerp(1.12f, 1.00f, ease);
                    }

                    targetLocalScale *= popScale;
                }

                Quaternion bounceBaseRot = airborneParabola > 0.001f
                    ? Quaternion.Slerp(targetLocalRot, Quaternion.identity, airborneParabola)
                    : targetLocalRot;

                holderTf.localPosition = new Vector3(0f, hopY, 0f);
                holderTf.localRotation = hasActiveBounce
                    ? (bounceBaseRot * tauntRot)
                    : Quaternion.Slerp(holderTf.localRotation, targetLocalRot, Mathf.Clamp01(safeDt * 14f));
                holderTf.localScale = targetLocalScale;

                if (wisplightActive && !isLocked && !isPetrified && planarSpeed > 3.5f && now >= state.NextWispSparkTime)
                {
                    state.NextWispSparkTime = now + WispSparkIntervalSeconds;
                    SpawnWispSprintSpark(currentPos + Vector3.up * 0.25f);
                }
            }

            SharedTickPlayers.Clear();
        }

        private static Quaternion SampleLocalOpenWorldSlopeTilt(Transform playerTf, Vector3 worldPos, float maxTiltDeg)
        {
            if (playerTf == null)
            {
                return Quaternion.identity;
            }

            if (Physics.Raycast(
                    worldPos + Vector3.up * 0.8f,
                    Vector3.down,
                    out RaycastHit hit,
                    2.4f,
                    TerrainLayerMask,
                    QueryTriggerInteraction.Ignore) &&
                hit.normal.y > 0.5f)
            {
                Vector3 localNormal = playerTf.InverseTransformDirection(hit.normal).normalized;
                Quaternion fullTilt = Quaternion.FromToRotation(Vector3.up, localNormal);
                return Quaternion.RotateTowards(Quaternion.identity, fullTilt, maxTiltDeg);
            }

            return Quaternion.identity;
        }

        private static void RestoreVisualHolderLocalTransform(Transform holderTf)
        {
            if (holderTf == null)
            {
                return;
            }

            if (holderTf.localPosition != Vector3.zero)
            {
                holderTf.localPosition = Vector3.zero;
            }

            if (holderTf.localRotation != Quaternion.identity)
            {
                holderTf.localRotation = Quaternion.identity;
            }

            if (holderTf.localScale != Vector3.one)
            {
                holderTf.localScale = Vector3.one;
            }
        }

        private static void ApplyPetrifiedVisualOnNewHolder(Player player, DisguiseVisualState state)
        {
            if (player == null || state == null || state.VisualHolder == null)
            {
                return;
            }

            bool isPetrified = (state.PropFlags & PropHuntState.PropFlagPetrified) != 0;
            ApplyPetrifiedPropertyBlock(state.VisualHolder, isPetrified);

            if (isPetrified && !state.WasPetrified)
            {
                SpawnPetrifiedIceFx(player.transform.position + Vector3.up * 0.5f);
            }

            state.WasPetrified = isPetrified;
        }

        private static void SyncPetrifiedVisualState(Player player, DisguiseVisualState state)
        {
            if (player == null || state == null || state.VisualHolder == null)
            {
                return;
            }

            bool isPetrified = (state.PropFlags & PropHuntState.PropFlagPetrified) != 0;
            if (isPetrified == state.WasPetrified)
            {
                return;
            }

            ApplyPetrifiedPropertyBlock(state.VisualHolder, isPetrified);

            if (isPetrified && !state.WasPetrified)
            {
                SpawnPetrifiedIceFx(player.transform.position + Vector3.up * 0.5f);
            }

            state.WasPetrified = isPetrified;
        }

        private static void ApplyPetrifiedPropertyBlock(GameObject visualHolder, bool petrified)
        {
            if (visualHolder == null)
            {
                return;
            }

            if (petrified && _petrifiedPropertyBlock == null)
            {
                _petrifiedPropertyBlock = new MaterialPropertyBlock();
                _petrifiedPropertyBlock.SetColor(ShaderPropColor, PetrifiedTintColor);
                _petrifiedPropertyBlock.SetColor(ShaderPropEmissionColor, PetrifiedEmissionColor);
            }

            SharedHolderRenderers.Clear();
            try
            {
                visualHolder.GetComponentsInChildren(true, SharedHolderRenderers);
                for (int i = 0; i < SharedHolderRenderers.Count; i++)
                {
                    Renderer r = SharedHolderRenderers[i];
                    if (r == null)
                    {
                        continue;
                    }

                    r.SetPropertyBlock(petrified ? _petrifiedPropertyBlock : null);
                }
            }
            finally
            {
                SharedHolderRenderers.Clear();
            }
        }

        private static void SpawnMorphPuffVfx(Vector3 worldPos)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(HashVfxSawDust);
            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance == null)
            {
                return;
            }

            instance.hideFlags = HideFlags.HideAndDontSave;

            ZNetView[] views = instance.GetComponentsInChildren<ZNetView>(true);
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(views[i], false);
                }
            }

            ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            // Stop and clear first so oversized playOnAwake burst particles never survive before clamping.
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null)
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null)
                {
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                main.loop = false;
                if (main.duration > MorphPuffLifetimeSeconds)
                {
                    main.duration = MorphPuffLifetimeSeconds;
                }

                main.startLifetime = ClampMinMaxCurve(main.startLifetime, MorphPuffLifetimeSeconds);
                main.startSize = ClampMinMaxCurve(main.startSize, MorphPuffMaxStartSize);
                if (main.startSize3D)
                {
                    main.startSizeX = ClampMinMaxCurve(main.startSizeX, MorphPuffMaxStartSize);
                    main.startSizeY = ClampMinMaxCurve(main.startSizeY, MorphPuffMaxStartSize);
                    main.startSizeZ = ClampMinMaxCurve(main.startSizeZ, MorphPuffMaxStartSize);
                }

                ParticleSystem.ShapeModule shape = ps.shape;
                if (shape.enabled)
                {
                    if (shape.radius > MorphPuffMaxRadius)
                    {
                        shape.radius = MorphPuffMaxRadius;
                    }

                    Vector3 shapeScale = shape.scale;
                    float maxDiameter = MorphPuffMaxRadius * 2f;
                    shape.scale = new Vector3(
                        Mathf.Min(shapeScale.x, maxDiameter),
                        Mathf.Min(shapeScale.y, maxDiameter),
                        Mathf.Min(shapeScale.z, maxDiameter));
                }

                ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
                if (sol.enabled && sol.sizeMultiplier > 1f)
                {
                    sol.sizeMultiplier = 1f;
                }

                ParticleSystemRenderer psRenderer = ps.GetComponent<ParticleSystemRenderer>();
                if (psRenderer != null)
                {
                    psRenderer.maxParticleSize = MorphPuffMaxScreenParticleSize;
                    psRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    psRenderer.receiveShadows = false;
                }
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null && ps.gameObject.activeInHierarchy)
                {
                    ps.Play(false);
                }
            }

            UnityEngine.Object.Destroy(instance, MorphPuffLifetimeSeconds);
        }

        private static ParticleSystem.MinMaxCurve ClampMinMaxCurve(ParticleSystem.MinMaxCurve curve, float maxValue)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    if (curve.constant > maxValue)
                    {
                        curve.constant = maxValue;
                    }
                    return curve;

                case ParticleSystemCurveMode.TwoConstants:
                    return new ParticleSystem.MinMaxCurve(
                        Mathf.Min(curve.constantMin, maxValue),
                        Mathf.Min(curve.constantMax, maxValue));

                default:
                    if (curve.curveMultiplier > maxValue)
                    {
                        curve.curveMultiplier = maxValue;
                    }
                    return curve;
            }
        }

        private static void EnsureDisguiseHolderRenderersEnabled(GameObject visualHolder)
        {
            if (visualHolder == null)
            {
                return;
            }

            if (!visualHolder.activeSelf)
            {
                visualHolder.SetActive(true);
            }

            Transform holderTf = visualHolder.transform;
            for (int i = 0; i < holderTf.childCount; i++)
            {
                Transform child = holderTf.GetChild(i);
                if (child != null && !child.gameObject.activeSelf)
                {
                    child.gameObject.SetActive(true);
                }
            }

            SharedHolderRenderers.Clear();
            try
            {
                visualHolder.GetComponentsInChildren(true, SharedHolderRenderers);
                int activeVisibleMeshCount = 0;

                for (int i = 0; i < SharedHolderRenderers.Count; i++)
                {
                    Renderer r = SharedHolderRenderers[i];
                    if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer))
                    {
                        continue;
                    }

                    if (r.gameObject.activeInHierarchy)
                    {
                        if (!r.enabled)
                        {
                            r.enabled = true;
                        }

                        if (r.forceRenderingOff)
                        {
                            r.forceRenderingOff = false;
                        }

                        if (HasVisibleMesh(r))
                        {
                            activeVisibleMeshCount++;
                        }
                    }
                }

                // Recover Valheim prefabs (e.g. piece_chest_wood) whose WearNTear shares the same
                // GameObject across m_new / m_worn / m_broken, causing deactivation of the sole
                // visual branch during strip setup.
                if (activeVisibleMeshCount == 0 && SharedHolderRenderers.Count > 0)
                {
                    int bestPriority = int.MaxValue;
                    for (int i = 0; i < SharedHolderRenderers.Count; i++)
                    {
                        Renderer r = SharedHolderRenderers[i];
                        if (!HasVisibleMesh(r))
                        {
                            continue;
                        }

                        int priority = ClassifyVisualBranchPriority(r.transform, holderTf);
                        if (priority < bestPriority)
                        {
                            bestPriority = priority;
                        }
                    }

                    if (bestPriority < int.MaxValue)
                    {
                        for (int i = 0; i < SharedHolderRenderers.Count; i++)
                        {
                            Renderer r = SharedHolderRenderers[i];
                            if (!HasVisibleMesh(r))
                            {
                                continue;
                            }

                            if (ClassifyVisualBranchPriority(r.transform, holderTf) != bestPriority)
                            {
                                continue;
                            }

                            ActivateHierarchyUpTo(r.transform, holderTf);
                            r.enabled = true;
                            r.forceRenderingOff = false;
                        }
                    }
                }
            }
            finally
            {
                SharedHolderRenderers.Clear();
            }
        }

        private static bool HasVisibleMesh(Renderer renderer)
        {
            if (renderer == null || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
            {
                return false;
            }

            if (renderer is MeshRenderer)
            {
                MeshFilter mf = renderer.GetComponent<MeshFilter>();
                return mf != null && mf.sharedMesh != null;
            }

            if (renderer is SkinnedMeshRenderer smr)
            {
                return smr.sharedMesh != null;
            }

            return false;
        }

        private static int ClassifyVisualBranchPriority(Transform target, Transform holderRoot)
        {
            bool sawPreferred = false;
            bool sawExcluded = false;
            Transform cur = target;
            while (cur != null && cur != holderRoot && cur.parent != holderRoot)
            {
                string n = cur.name;
                if (!string.IsNullOrEmpty(n))
                {
                    if (n.Equals("new", StringComparison.OrdinalIgnoreCase) ||
                        n.Equals("default", StringComparison.OrdinalIgnoreCase) ||
                        n.IndexOf("new", StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        sawPreferred = true;
                    }

                    if (n.IndexOf("worn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("broken", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("destroyed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("wet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("empty", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("collider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("ghost", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sawExcluded = true;
                    }
                }

                cur = cur.parent;
            }

            if (sawPreferred && !sawExcluded)
            {
                return 1;
            }

            if (!sawExcluded)
            {
                return 2;
            }

            return 3;
        }

        private static void ActivateHierarchyUpTo(Transform target, Transform stopInclusive)
        {
            Transform cur = target;
            while (cur != null)
            {
                if (!cur.gameObject.activeSelf)
                {
                    cur.gameObject.SetActive(true);
                }

                if (cur == stopInclusive)
                {
                    break;
                }

                cur = cur.parent;
            }
        }

        private static void EnsureDisguiseHolderGrounded(GameObject visualHolder, int prefabHash)
        {
            if (visualHolder == null)
            {
                return;
            }

            Transform holderTf = visualHolder.transform;
            holderTf.localPosition = Vector3.zero;
            holderTf.localRotation = Quaternion.identity;
            holderTf.localScale = Vector3.one;

            if (holderTf.childCount <= 0)
            {
                return;
            }

            Matrix4x4 holderWorldToLocal = holderTf.worldToLocalMatrix;
            Bounds combinedBounds = default;
            bool hasBounds = false;

            SharedHolderMeshFilters.Clear();
            SharedHolderSkinnedRenderers.Clear();
            try
            {
                visualHolder.GetComponentsInChildren(false, SharedHolderMeshFilters);
                for (int i = 0; i < SharedHolderMeshFilters.Count; i++)
                {
                    MeshFilter mf = SharedHolderMeshFilters[i];
                    if (mf == null || mf.sharedMesh == null)
                    {
                        continue;
                    }

                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || mr.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    {
                        continue;
                    }

                    Matrix4x4 localMatrix = holderWorldToLocal * mf.transform.localToWorldMatrix;
                    EncapsulateLocalBoundsCorners(ref combinedBounds, ref hasBounds, mf.sharedMesh.bounds, localMatrix);
                }

                visualHolder.GetComponentsInChildren(false, SharedHolderSkinnedRenderers);
                for (int i = 0; i < SharedHolderSkinnedRenderers.Count; i++)
                {
                    SkinnedMeshRenderer smr = SharedHolderSkinnedRenderers[i];
                    if (smr == null || smr.sharedMesh == null || !smr.enabled || smr.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    {
                        continue;
                    }

                    Matrix4x4 localMatrix = holderWorldToLocal * smr.transform.localToWorldMatrix;
                    EncapsulateLocalBoundsCorners(ref combinedBounds, ref hasBounds, smr.sharedMesh.bounds, localMatrix);
                }
            }
            finally
            {
                SharedHolderMeshFilters.Clear();
                SharedHolderSkinnedRenderers.Clear();
            }

            if (!hasBounds)
            {
                return;
            }

            string prefabName = null;
            if (PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry) && entry != null)
            {
                prefabName = entry.PrefabName;
            }
            else if (ZNetScene.instance != null)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
                if (prefab != null)
                {
                    prefabName = prefab.name;
                }
            }

            float rootSink = PropCloneFactory.GetSubterraneanRootSinkMeters(prefabName);
            float targetMinY = -rootSink;
            float deltaY = targetMinY - combinedBounds.min.y;
            if (Mathf.Abs(deltaY) > 0.005f)
            {
                for (int i = 0; i < holderTf.childCount; i++)
                {
                    Transform child = holderTf.GetChild(i);
                    if (child != null)
                    {
                        child.localPosition += new Vector3(0f, deltaY, 0f);
                    }
                }
            }
        }

        private static void EncapsulateLocalBoundsCorners(
            ref Bounds target,
            ref bool hasBounds,
            Bounds meshBounds,
            Matrix4x4 matrix)
        {
            Vector3 min = meshBounds.min;
            Vector3 max = meshBounds.max;

            for (int x = 0; x < 2; x++)
            {
                float px = x == 0 ? min.x : max.x;
                for (int y = 0; y < 2; y++)
                {
                    float py = y == 0 ? min.y : max.y;
                    for (int z = 0; z < 2; z++)
                    {
                        float pz = z == 0 ? min.z : max.z;
                        Vector3 corner = matrix.MultiplyPoint3x4(new Vector3(px, py, pz));
                        if (!hasBounds)
                        {
                            target = new Bounds(corner, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            target.Encapsulate(corner);
                        }
                    }
                }
            }
        }

        private static void SpawnPetrifiedIceFx(Vector3 worldPos)
        {
            SpawnGuardedPrefab(HashVfxIceHit, worldPos, IceVfxLifetimeSeconds, playAudio: false);
            SpawnGuardedPrefab(HashSfxIceHit, worldPos, IceVfxLifetimeSeconds, playAudio: true);
        }

        private static void SpawnGuardedPrefab(int prefabHash, Vector3 worldPos, float lifetime, bool playAudio)
        {
            if (ZNetScene.instance == null || prefabHash == 0)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance == null)
            {
                return;
            }

            if (playAudio)
            {
                ZSFX zsfx = instance.GetComponentInChildren<ZSFX>(true);
                AudioSource source = instance.GetComponentInChildren<AudioSource>(true);
                if (source == null || !source.isPlaying)
                {
                    if (zsfx != null)
                    {
                        zsfx.Play();
                    }
                    else if (source != null && source.clip != null)
                    {
                        source.Play();
                    }
                }
            }

            UnityEngine.Object.Destroy(instance, lifetime);
        }

        private static void SpawnWispSprintSpark(Vector3 worldPos)
        {
            var spark = new GameObject("PH_WispSpark");
            spark.transform.position = worldPos;

            ParticleSystem ps = spark.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = WispSparkLifetimeSeconds;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, WispSparkLifetimeSeconds);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.60f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.45f, 0.94f, 1.0f, 0.95f),
                new Color(0.75f, 0.98f, 1.0f, 0.80f));
            main.gravityModifier = -0.15f;
            main.maxParticles = 4;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, new ParticleSystem.MinMaxCurve(1f, 3f)) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            ParticleSystemRenderer psRenderer = spark.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.shadowCastingMode = ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                Material mat = GetOrCreateWispSparkMaterial();
                if (mat != null)
                {
                    psRenderer.sharedMaterial = mat;
                }
            }

            Light pointLight = spark.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = new Color(0.45f, 0.94f, 1.0f, 1.0f);
            pointLight.range = 1.8f;
            pointLight.intensity = 0.9f;
            pointLight.shadows = LightShadows.None;

            ps.Play();
            spark.AddComponent<WispSparkFader>();
            UnityEngine.Object.Destroy(spark, 0.5f);
        }

        private static Material GetOrCreateWispSparkMaterial()
        {
            if (_sharedWispSparkMaterial != null)
            {
                return _sharedWispSparkMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader)
            {
                name = "PH_WispSparkMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            mat.color = new Color(0.45f, 0.94f, 1.0f, 0.95f);
            if (mat.HasProperty(ShaderPropEmissionColor))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(ShaderPropEmissionColor, new Color(0.28f, 0.86f, 1.0f, 1.0f));
            }

            _sharedWispSparkMaterial = mat;
            return _sharedWispSparkMaterial;
        }

        public static void SyncDisguiseVisuals(Player player)
        {
            if (player == null)
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(player);
            int disguiseHash = PropHuntState.GetDisguiseHash(player);
            bool alive = PropHuntState.IsAlive(player);

            if (PropHuntState.IsRoundActive && PropHuntState.CurrentMode == MatchMode.GuessWho)
            {
                if (role == PlayerRole.Hider && alive)
                {
                    byte variantId = player == Player.m_localPlayer
                        ? (byte)Mathf.Clamp(PropHuntState.LocalGuessWhoVariantId, 0, GuessWhoSimulation.VariantCount - 1)
                        : PropHuntState.GetGuessWhoVariant(player);
                    ApplyGuessWhoVariantVisual(player, variantId);
                }
                else if (IsVisuallyDisguised(player))
                {
                    ClearDisguise(player);
                }

                return;
            }

            if (States.TryGetValue(player, out DisguiseVisualState existingState) && existingState.IsGuessWhoVariant)
            {
                ClearGuessWhoVariantVisual(player);
            }

            if (PropHuntState.IsRoundActive && role == PlayerRole.Hider && alive && disguiseHash != 0)
            {
                ApplyDisguise(player, disguiseHash);
            }
            else if (IsVisuallyDisguised(player))
            {
                ClearDisguise(player);
            }
        }

        public static GameObject GetActiveVisualHolder(Player player)
        {
            if (player == null)
            {
                return null;
            }

            if (States.TryGetValue(player, out DisguiseVisualState state) && state.IsDisguised)
            {
                return state.VisualHolder;
            }

            return null;
        }

        internal static bool IsVisuallyDisguised(Player player)
        {
            return player != null &&
                   States.TryGetValue(player, out DisguiseVisualState state) &&
                   (state.IsDisguised || state.IsGuessWhoVariant);
        }

        internal static void ReapplyVisualSuppression(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (States.TryGetValue(player, out DisguiseVisualState state) &&
                (state.IsDisguised || state.IsGuessWhoVariant))
            {
                SuppressPlayerVisuals(player, state);
            }
        }

        private static void SuppressPlayerVisuals(Player player, DisguiseVisualState state)
        {
            if (player == null || state == null)
            {
                return;
            }

            if (player.m_animator != null)
            {
                if (!state.HasCapturedAnimatorState)
                {
                    state.OriginalCullingMode = player.m_animator.cullingMode;
                    state.HasCapturedAnimatorState = true;
                }

                player.m_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            Transform holderTransform = state.VisualHolder != null ? state.VisualHolder.transform : null;
            VisEquipment visEq = GetVisEquipment(player);

            if (visEq != null)
            {
                if (visEq.m_bodyModel != null)
                {
                    SuppressRenderer(visEq.m_bodyModel, state);
                }

                for (int i = 0; i < VisSingleInstanceGetters.Length; i++)
                {
                    GameObject go = VisSingleInstanceGetters[i](visEq);
                    if (go != null)
                    {
                        SuppressEquipmentObject(go, holderTransform, state);
                    }
                }

                for (int i = 0; i < VisListInstanceGetters.Length; i++)
                {
                    List<GameObject> list = VisListInstanceGetters[i](visEq);
                    if (list != null)
                    {
                        SuppressEquipmentObjectList(list, holderTransform, state);
                    }
                }
            }

            try
            {
                SharedRenderers.Clear();
                player.GetComponentsInChildren(true, SharedRenderers);
                for (int i = 0; i < SharedRenderers.Count; i++)
                {
                    Renderer r = SharedRenderers[i];
                    if (r == null)
                    {
                        continue;
                    }

                    if (IsInsideVisualHolder(r.transform, holderTransform))
                    {
                        if (state.IsDisguised &&
                            (r is MeshRenderer || r is SkinnedMeshRenderer) &&
                            r.gameObject.activeInHierarchy &&
                            !r.enabled)
                        {
                            r.enabled = true;
                        }

                        continue;
                    }

                    SuppressRenderer(r, state);
                }

                SharedLights.Clear();
                player.GetComponentsInChildren(true, SharedLights);
                for (int i = 0; i < SharedLights.Count; i++)
                {
                    Light light = SharedLights[i];
                    if (light == null || IsInsideVisualHolder(light.transform, holderTransform))
                    {
                        continue;
                    }

                    if (!state.LightStates.ContainsKey(light))
                    {
                        state.LightStates[light] = light.enabled;
                    }

                    light.enabled = false;
                }

                SharedParticles.Clear();
                player.GetComponentsInChildren(true, SharedParticles);
                for (int i = 0; i < SharedParticles.Count; i++)
                {
                    ParticleSystem ps = SharedParticles[i];
                    if (ps == null || IsInsideVisualHolder(ps.transform, holderTransform))
                    {
                        continue;
                    }

                    if (!state.ParticleStates.ContainsKey(ps))
                    {
                        state.ParticleStates[ps] = new ParticleSnapshot(ps.emission.enabled, ps.isPlaying);
                    }

                    ParticleSystem.EmissionModule emission = ps.emission;
                    emission.enabled = false;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            finally
            {
                SharedRenderers.Clear();
                SharedLights.Clear();
                SharedParticles.Clear();
            }
        }

        private static void SuppressEquipmentObjectList(
            List<GameObject> instances,
            Transform holderTransform,
            DisguiseVisualState state)
        {
            if (instances == null)
            {
                return;
            }

            for (int i = 0; i < instances.Count; i++)
            {
                SuppressEquipmentObject(instances[i], holderTransform, state);
            }
        }

        private static void SuppressEquipmentObject(
            GameObject instance,
            Transform holderTransform,
            DisguiseVisualState state)
        {
            if (instance == null || IsInsideVisualHolder(instance.transform, holderTransform))
            {
                return;
            }

            if (!state.EquipmentObjectStates.ContainsKey(instance))
            {
                state.EquipmentObjectStates[instance] = instance.activeSelf;
            }

            try
            {
                SharedEquipRenderers.Clear();
                instance.GetComponentsInChildren(true, SharedEquipRenderers);
                for (int i = 0; i < SharedEquipRenderers.Count; i++)
                {
                    if (SharedEquipRenderers[i] != null)
                    {
                        SuppressRenderer(SharedEquipRenderers[i], state);
                    }
                }
            }
            finally
            {
                SharedEquipRenderers.Clear();
            }

            if (instance.activeSelf)
            {
                instance.SetActive(false);
            }
        }

        private static void SuppressRenderer(Renderer renderer, DisguiseVisualState state)
        {
            if (renderer == null)
            {
                return;
            }

            if (!state.RendererSnapshots.ContainsKey(renderer))
            {
                state.RendererSnapshots[renderer] = new RendererSnapshot(renderer.enabled, renderer.shadowCastingMode);
            }

            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
        }

        private static bool IsInsideVisualHolder(Transform target, Transform holderTransform)
        {
            return target != null && holderTransform != null && target.IsChildOf(holderTransform);
        }

        private static VisEquipment GetVisEquipment(Player player)
        {
            if (player == null)
            {
                return null;
            }

            if (player.m_visEquipment != null)
            {
                return player.m_visEquipment;
            }

            VisEquipment visEq = player.GetComponent<VisEquipment>();
            if (visEq == null)
            {
                visEq = player.GetComponentInChildren<VisEquipment>(true);
            }

            return visEq;
        }

        private static void DestroyHolderImmediateDetach(GameObject holder)
        {
            if (holder == null)
            {
                return;
            }

            holder.SetActive(false);
            holder.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(holder);
        }

        public static void ClearAllFootprints()
        {
            for (int i = 0; i < FootprintPool.Length; i++)
            {
                PooledFootprintDecal decal = FootprintPool[i];
                if (decal == null)
                {
                    continue;
                }

                decal.Active = false;
                if (decal.Root != null)
                {
                    UnityEngine.Object.Destroy(decal.Root);
                }

                FootprintPool[i] = null;
            }

            if (_sharedFootprintQuadMesh != null)
            {
                UnityEngine.Object.Destroy(_sharedFootprintQuadMesh);
                _sharedFootprintQuadMesh = null;
            }

            _activeFootprintCount = 0;
            _nextFootprintPoolIndex = 0;
            FootprintTracksByPlayerId.Clear();
            CachedFireplaces.Clear();
            _nextFireplaceCacheRefreshTime = 0f;
            PropHuntState.LocalHearthDryActive = false;
        }

        private static void TickWeatherFootprints(float now)
        {
            // Always tick fadeout on any currently visible pooled footprint decals.
            if (_activeFootprintCount > 0)
            {
                int remainingActive = 0;
                for (int i = 0; i < FootprintPool.Length; i++)
                {
                    PooledFootprintDecal decal = FootprintPool[i];
                    if (decal == null || !decal.Active)
                    {
                        continue;
                    }

                    if (decal.Root == null)
                    {
                        decal.Active = false;
                        continue;
                    }

                    float elapsed = now - decal.SpawnTime;
                    if (elapsed >= decal.Lifetime)
                    {
                        decal.Active = false;
                        decal.Root.SetActive(false);
                        continue;
                    }

                    float fade01 = 1f - Mathf.Clamp01(elapsed / Mathf.Max(0.1f, decal.Lifetime));
                    if (decal.Renderer != null && decal.PropBlock != null)
                    {
                        Color baseColor = decal.IsFrost ? FootprintFrostBaseColor : FootprintMudBaseColor;
                        baseColor.a *= fade01;
                        decal.PropBlock.SetColor(ShaderPropColor, baseColor);
                        decal.Renderer.SetPropertyBlock(decal.PropBlock);
                    }

                    remainingActive++;
                }

                _activeFootprintCount = remainingActive;
            }

            if (!PropHuntState.IsRoundActive ||
                PropHuntState.CurrentMode.UsesVillagerDisguise() ||
                !PropHuntConfig.EffectiveWeatherFootprintsEnabled ||
                !IsFootprintWeatherActive(out bool isFrost))
            {
                PropHuntState.LocalHearthDryActive = false;
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float dryRadius = balance != null && balance.HearthDryRadiusMeters > 0.1f
                ? balance.HearthDryRadiusMeters
                : DefaultHearthDryRadiusMeters;
            float lifetimeSec = balance != null && balance.FootprintLifetimeSec > 0.25f
                ? balance.FootprintLifetimeSec
                : DefaultFootprintLifetimeSec;

            if (now >= _nextFireplaceCacheRefreshTime)
            {
                RefreshFireplaceCache();
                _nextFireplaceCacheRefreshTime = now + FireplaceCacheRefreshIntervalSec;
            }

            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers == null || allPlayers.Count == 0)
            {
                PropHuntState.LocalHearthDryActive = false;
                return;
            }

            bool updatedLocalDry = false;
            float strideSq = FootprintStrideDistanceMeters * FootprintStrideDistanceMeters;

            for (int i = 0; i < allPlayers.Count; i++)
            {
                Player p = allPlayers[i];
                if (p == null ||
                    PropHuntState.GetRole(p) != PlayerRole.Hider ||
                    !PropHuntState.IsAlive(p) ||
                    p.IsDead() ||
                    PropHuntState.IsPlayerPetrified(p))
                {
                    continue;
                }

                Vector3 curPos = p.transform.position;
                bool isBurningPropDisguise = IsDisguisedAsBurningHeatSource(p);
                bool nearBurningHearth = !isBurningPropDisguise && IsNearBurningFireplace(curPos, dryRadius);
                bool isDry = isBurningPropDisguise || nearBurningHearth;

                if (p == Player.m_localPlayer)
                {
                    PropHuntState.LocalHearthDryActive = isDry;
                    updatedLocalDry = true;
                }

                long pid = p.GetPlayerID();
                if (!FootprintTracksByPlayerId.TryGetValue(pid, out FootprintPlayerTrack track))
                {
                    track = new FootprintPlayerTrack
                    {
                        HasLastPos = true,
                        LastPos = curPos,
                        NextFootIsLeft = false
                    };
                    FootprintTracksByPlayerId[pid] = track;
                    continue;
                }

                if (isDry || PropHuntState.IsPositionLocked(p) || !p.IsOnGround())
                {
                    track.HasLastPos = true;
                    track.LastPos = curPos;
                    continue;
                }

                if (!track.HasLastPos)
                {
                    track.HasLastPos = true;
                    track.LastPos = curPos;
                    continue;
                }

                Vector3 delta = curPos - track.LastPos;
                delta.y = 0f;
                float distSq = delta.sqrMagnitude;
                if (distSq < strideSq)
                {
                    continue;
                }

                // Skip teleport snaps (> 8m in one frame) so portal/body-swap warps do not leave stray footprints.
                if (distSq > 64f)
                {
                    track.LastPos = curPos;
                    continue;
                }

                float headingYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                Vector3 right = Quaternion.Euler(0f, headingYaw, 0f) * Vector3.right;
                float sideSign = track.NextFootIsLeft ? -1f : 1f;
                track.NextFootIsLeft = !track.NextFootIsLeft;
                track.LastPos = curPos;

                Vector3 printPos = curPos + right * (sideSign * 0.14f) + Vector3.up * 0.035f;
                SpawnPooledFootprintDecal(printPos, headingYaw, isFrost, lifetimeSec, now);
            }

            if (!updatedLocalDry)
            {
                PropHuntState.LocalHearthDryActive = false;
            }
        }

        private static bool IsFootprintWeatherActive(out bool isFrost)
        {
            isFrost = false;

            ArenaWeatherPreset preset = PropHuntConfig.EffectiveWeatherPreset;
            if (preset == ArenaWeatherPreset.Blizzard)
            {
                isFrost = true;
                return true;
            }

            if (preset == ArenaWeatherPreset.Thunderstorm || preset == ArenaWeatherPreset.MistyFog)
            {
                isFrost = false;
                return true;
            }

            EnvSetup currentEnv = EnvMan.instance != null ? EnvMan.instance.GetCurrentEnvironment() : null;
            string envName = currentEnv != null ? currentEnv.m_name : null;
            if (string.IsNullOrEmpty(envName))
            {
                return false;
            }

            if (envName.IndexOf("Snow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Blizzard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("DeepNorth", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                isFrost = true;
                return true;
            }

            if (envName.IndexOf("Thunder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Fog", StringComparison.OrdinalIgnoreCase) >= 0 ||
                envName.IndexOf("Swamp", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                isFrost = false;
                return true;
            }

            return false;
        }

        private static bool IsDisguisedAsBurningHeatSource(Player player)
        {
            if (player == null || !PropHuntState.IsDisguised(player))
            {
                return false;
            }

            int propFlags = PropHuntState.GetPropFlags(player);
            if ((propFlags & PropHuntState.PropFlagFireplaceBurning) == 0)
            {
                return false;
            }

            int prefabHash = PropHuntState.GetDisguiseHash(player);
            if (prefabHash == 0 ||
                !PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry) ||
                entry == null ||
                string.IsNullOrEmpty(entry.PrefabName))
            {
                return false;
            }

            string name = entry.PrefabName;
            return name.IndexOf("brazier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("sconce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("torch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("hearth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("fire_pit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("bonfire", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void RefreshFireplaceCache()
        {
            CachedFireplaces.Clear();
            Fireplace[] all = UnityEngine.Object.FindObjectsByType<Fireplace>(FindObjectsSortMode.None);
            if (all == null)
            {
                return;
            }

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null)
                {
                    CachedFireplaces.Add(all[i]);
                }
            }
        }

        private static bool IsNearBurningFireplace(Vector3 worldPos, float radiusMeters)
        {
            float radiusSq = radiusMeters * radiusMeters;
            for (int i = CachedFireplaces.Count - 1; i >= 0; i--)
            {
                Fireplace fp = CachedFireplaces[i];
                if (fp == null)
                {
                    CachedFireplaces.RemoveAt(i);
                    continue;
                }

                if (!fp.gameObject.activeInHierarchy || !fp.IsBurning())
                {
                    continue;
                }

                if ((fp.transform.position - worldPos).sqrMagnitude <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private static void SpawnPooledFootprintDecal(
            Vector3 worldPos,
            float yawDeg,
            bool isFrost,
            float lifetimeSec,
            float now)
        {
            int slot = _nextFootprintPoolIndex;
            _nextFootprintPoolIndex = (_nextFootprintPoolIndex + 1) % MaxPooledFootprints;

            PooledFootprintDecal decal = FootprintPool[slot];
            if (decal == null || decal.Root == null)
            {
                var quad = new GameObject($"PH_FootprintDecal_{slot}");
                MeshFilter mf = quad.AddComponent<MeshFilter>();
                mf.sharedMesh = GetOrCreateFootprintQuadMesh();

                MeshRenderer rend = quad.AddComponent<MeshRenderer>();
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                Material mat = GetOrCreateFootprintMaterial();
                if (mat != null)
                {
                    rend.sharedMaterial = mat;
                }

                decal = new PooledFootprintDecal
                {
                    Root = quad,
                    Renderer = rend,
                    PropBlock = new MaterialPropertyBlock()
                };
                FootprintPool[slot] = decal;
            }

            Transform tf = decal.Root.transform;
            tf.position = worldPos;
            tf.rotation = Quaternion.Euler(90f, yawDeg, 0f);
            tf.localScale = new Vector3(0.22f, 0.34f, 1f);

            decal.SpawnTime = now;
            decal.Lifetime = lifetimeSec;
            decal.IsFrost = isFrost;

            if (decal.Renderer != null && decal.PropBlock != null)
            {
                decal.PropBlock.SetColor(ShaderPropColor, isFrost ? FootprintFrostBaseColor : FootprintMudBaseColor);
                decal.Renderer.SetPropertyBlock(decal.PropBlock);
            }

            if (!decal.Root.activeSelf)
            {
                decal.Root.SetActive(true);
            }

            if (!decal.Active)
            {
                decal.Active = true;
                _activeFootprintCount++;
            }
        }

        private static Mesh GetOrCreateFootprintQuadMesh()
        {
            if (_sharedFootprintQuadMesh != null)
            {
                return _sharedFootprintQuadMesh;
            }

            var mesh = new Mesh
            {
                name = "PH_FootprintQuadMesh",
                hideFlags = HideFlags.HideAndDontSave
            };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.normals = new[]
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _sharedFootprintQuadMesh = mesh;
            return _sharedFootprintQuadMesh;
        }

        private static Material GetOrCreateFootprintMaterial()
        {
            if (_sharedFootprintMaterial != null)
            {
                return _sharedFootprintMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader)
            {
                name = "PH_FootprintMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            mat.color = Color.white;
            _sharedFootprintMaterial = mat;
            return _sharedFootprintMaterial;
        }

        public static void DestroyMaterials()
        {
            if (_sharedWispSparkMaterial != null)
            {
                UnityEngine.Object.Destroy(_sharedWispSparkMaterial);
                _sharedWispSparkMaterial = null;
            }

            if (_sharedFootprintMaterial != null)
            {
                UnityEngine.Object.Destroy(_sharedFootprintMaterial);
                _sharedFootprintMaterial = null;
            }

            if (_sharedFootprintQuadMesh != null)
            {
                UnityEngine.Object.Destroy(_sharedFootprintQuadMesh);
                _sharedFootprintQuadMesh = null;
            }
        }

        private static DisguiseVisualState GetOrCreateState(Player player)
        {
            if (!States.TryGetValue(player, out DisguiseVisualState state))
            {
                state = new DisguiseVisualState();
                States.Add(player, state);
                TrackPlayer(player);
            }

            return state;
        }

        private static void TrackPlayer(Player player)
        {
            lock (TrackLock)
            {
                bool found = false;
                for (int i = TrackedPlayers.Count - 1; i >= 0; i--)
                {
                    if (!TrackedPlayers[i].TryGetTarget(out Player existing) || existing == null)
                    {
                        TrackedPlayers.RemoveAt(i);
                        continue;
                    }

                    if (ReferenceEquals(existing, player))
                    {
                        found = true;
                    }
                }

                if (!found)
                {
                    TrackedPlayers.Add(new WeakReference<Player>(player));
                }

                _trackedDisguiseCount = TrackedPlayers.Count;
            }
        }

        private static void UntrackPlayer(Player player)
        {
            lock (TrackLock)
            {
                for (int i = TrackedPlayers.Count - 1; i >= 0; i--)
                {
                    if (!TrackedPlayers[i].TryGetTarget(out Player existing) || existing == null || ReferenceEquals(existing, player))
                    {
                        TrackedPlayers.RemoveAt(i);
                    }
                }

                _trackedDisguiseCount = TrackedPlayers.Count;
            }
        }
    }
}
