using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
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
        private const float TauntBounceDuration = 0.24f;
        private const float WispSparkIntervalSeconds = 0.28f;
        private const float WispSparkLifetimeSeconds = 0.45f;
        private const float IceVfxLifetimeSeconds = 3.0f;

        private static readonly int HashVfxIceHit = "vfx_ice_hit".GetStableHashCode();
        private static readonly int HashSfxIceHit = "sfx_ice_hit".GetStableHashCode();
        private static readonly int ShaderPropColor = Shader.PropertyToID("_Color");
        private static readonly int ShaderPropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color PetrifiedTintColor = new Color(0.55f, 0.88f, 1.0f, 1.0f);
        private static readonly Color PetrifiedEmissionColor = new Color(0.12f, 0.35f, 0.55f, 1.0f);

        private sealed class DisguiseVisualState
        {
            public GameObject VisualHolder;
            public int PrefabHash;
            public int PropFlags;
            public float NextSuppressSweepTime;
            public bool IsDisguised;
            public bool IsGuessWhoVariant;
            public byte GuessWhoVariantId;
            public GuessWhoNpcController.VillagerVisualRig GuessWhoRig;
            public bool HasCapturedAnimatorState;
            public AnimatorCullingMode OriginalCullingMode;

            public bool WasPetrified;
            public bool HasLastWorldPos;
            public Vector3 LastWorldPos;
            public bool WasGrounded = true;
            public float MovePhase;
            public float LandingSquashTimer;
            public float TauntBounceTimer;
            public float NextWispSparkTime;

            public readonly Dictionary<Renderer, RendererSnapshot> RendererSnapshots = new Dictionary<Renderer, RendererSnapshot>();
            public readonly Dictionary<GameObject, bool> EquipmentObjectStates = new Dictionary<GameObject, bool>();
            public readonly Dictionary<Light, bool> LightStates = new Dictionary<Light, bool>();
            public readonly Dictionary<ParticleSystem, ParticleSnapshot> ParticleStates = new Dictionary<ParticleSystem, ParticleSnapshot>();
        }

        private sealed class WispSparkFader : MonoBehaviour
        {
            private float _elapsed;

            private void Update()
            {
                _elapsed += Time.deltaTime;
                transform.position += Vector3.up * (0.55f * Time.deltaTime);
                float t = Mathf.Clamp01(_elapsed / WispSparkLifetimeSeconds);
                float s = Mathf.Lerp(0.14f, 0.005f, t);
                transform.localScale = new Vector3(s, s, s);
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
        private static readonly List<Light> SharedLights = new List<Light>(8);
        private static readonly List<ParticleSystem> SharedParticles = new List<ParticleSystem>(16);
        private static readonly List<Player> SharedTickPlayers = new List<Player>(16);

        private static MaterialPropertyBlock _petrifiedPropertyBlock;
        private static Material _sharedWispSparkMaterial;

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

            state.VisualHolder = preparedHolder;
            state.PrefabHash = prefabHash;
            state.PropFlags = propFlags;
            state.IsDisguised = true;
            state.HasLastWorldPos = true;
            state.LastWorldPos = player.transform.position;
            state.WasGrounded = player.IsOnGround();
            state.MovePhase = 0f;
            state.LandingSquashTimer = 0f;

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

            state.VisualHolder = holder;
            state.PrefabHash = prefabHash;
            state.PropFlags = propFlags;
            state.IsDisguised = true;
            state.HasLastWorldPos = true;
            state.LastWorldPos = player.transform.position;
            state.WasGrounded = player.IsOnGround();
            state.MovePhase = 0f;
            state.LandingSquashTimer = 0f;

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
            if (player == null)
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

            if (state.IsGuessWhoVariant &&
                state.GuessWhoRig != null &&
                state.GuessWhoRig.Root != null)
            {
                if (state.GuessWhoVariantId != clampedVariant)
                {
                    state.GuessWhoVariantId = clampedVariant;
                    GuessWhoNpcController.ApplyVariantColorsToRig(state.GuessWhoRig, clampedVariant);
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

            GuessWhoNpcController.VillagerVisualRig rig = GuessWhoNpcController.CreateVillagerVisualRig(
                $"PH_GuessWhoPlayer_{player.GetPlayerID()}",
                clampedVariant,
                player.transform);

            state.GuessWhoRig = rig;
            state.VisualHolder = rig != null ? rig.Root : null;
            state.IsGuessWhoVariant = true;
            state.GuessWhoVariantId = clampedVariant;
            state.HasLastWorldPos = true;
            state.LastWorldPos = player.transform.position;
            state.WasGrounded = player.IsOnGround();
            state.MovePhase = 0f;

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
            state.GuessWhoRig = null;
            state.PrefabHash = 0;
            state.PropFlags = 0;
            state.NextSuppressSweepTime = 0f;
            state.WasPetrified = false;
            state.HasLastWorldPos = false;
            state.MovePhase = 0f;
            state.LandingSquashTimer = 0f;
            state.TauntBounceTimer = 0f;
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
        }

        public static void TriggerLocalTauntBounce(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (States.TryGetValue(player, out DisguiseVisualState state) && state.IsDisguised)
            {
                state.TauntBounceTimer = TauntBounceDuration;
            }
        }

        public static void TickDisguiseVisuals(float dt)
        {
            if (dt <= 0f || !HasActiveDisguises)
            {
                return;
            }

            float safeDt = Mathf.Min(dt, 0.25f);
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

            float now = Time.unscaledTime;
            bool wisplightActive = PropHuntConfig.EffectiveWisplightActive;

            for (int i = 0; i < SharedTickPlayers.Count; i++)
            {
                Player p = SharedTickPlayers[i];
                if (p == null || !States.TryGetValue(p, out DisguiseVisualState state))
                {
                    continue;
                }

                if (state.IsGuessWhoVariant && state.GuessWhoRig != null && state.GuessWhoRig.Root != null)
                {
                    Vector3 curPos = p.transform.position;
                    float speed = 0f;
                    if (state.HasLastWorldPos)
                    {
                        Vector3 d = curPos - state.LastWorldPos;
                        d.y = 0f;
                        speed = d.magnitude / safeDt;
                    }
                    else
                    {
                        state.HasLastWorldPos = true;
                    }

                    state.LastWorldPos = curPos;
                    GuessWhoNpcAnimState anim = speed > 0.25f ? GuessWhoNpcAnimState.Walk : GuessWhoNpcAnimState.Idle;
                    GuessWhoNpcController.AnimateVillagerRig(state.GuessWhoRig, anim, speed, safeDt, ref state.MovePhase);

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

                if (isLocked ||
                    isPetrified ||
                    (grounded && planarSpeed <= 0.25f && state.LandingSquashTimer <= 0f && state.TauntBounceTimer <= 0f))
                {
                    state.MovePhase = 0f;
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
                    continue;
                }

                float hopY = 0f;
                Quaternion targetLocalRot = Quaternion.identity;
                Vector3 targetLocalScale = Vector3.one;

                if (grounded && planarSpeed > 0.25f)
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
                    targetLocalRot = Quaternion.Euler(pitchDeg, 0f, rollDeg);
                }
                else
                {
                    state.MovePhase = 0f;
                }

                if (state.LandingSquashTimer > 0f)
                {
                    float squashT = 1f - (state.LandingSquashTimer / LandingSquashDuration);
                    Vector3 squashScale = Vector3.Lerp(new Vector3(1.12f, 0.86f, 1.12f), Vector3.one, squashT);
                    targetLocalScale = Vector3.Scale(targetLocalScale, squashScale);
                }

                if (state.TauntBounceTimer > 0f)
                {
                    float bounceT = 1f - (state.TauntBounceTimer / TauntBounceDuration);
                    float arc = Mathf.Sin(bounceT * Mathf.PI);
                    hopY += arc * 0.14f;
                    float xzScale = 1f + arc * 0.14f;
                    float yScale = 1f + arc * 0.20f;
                    targetLocalScale = Vector3.Scale(targetLocalScale, new Vector3(xzScale, yScale, xzScale));
                }

                holderTf.localPosition = new Vector3(0f, hopY, 0f);
                holderTf.localRotation = Quaternion.Slerp(holderTf.localRotation, targetLocalRot, Mathf.Clamp01(safeDt * 14f));
                holderTf.localScale = targetLocalScale;

                if (wisplightActive && !isLocked && !isPetrified && planarSpeed > 3.5f && now >= state.NextWispSparkTime)
                {
                    state.NextWispSparkTime = now + WispSparkIntervalSeconds;
                    SpawnWispSprintSpark(currentPos + Vector3.up * 0.25f);
                }
            }

            SharedTickPlayers.Clear();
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
            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            if (spark == null)
            {
                return;
            }

            spark.name = "PH_WispSpark";
            Collider col = spark.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                UnityEngine.Object.Destroy(col);
            }

            spark.transform.position = worldPos;
            spark.transform.localScale = new Vector3(0.14f, 0.14f, 0.14f);

            Renderer r = spark.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                Material mat = GetOrCreateWispSparkMaterial();
                if (mat != null)
                {
                    r.sharedMaterial = mat;
                }
            }

            spark.AddComponent<WispSparkFader>();
            UnityEngine.Object.Destroy(spark, 0.5f);
        }

        private static Material GetOrCreateWispSparkMaterial()
        {
            if (_sharedWispSparkMaterial != null)
            {
                return _sharedWispSparkMaterial;
            }

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader);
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
                    if (player == Player.m_localPlayer)
                    {
                        ApplyGuessWhoVariantVisual(player, (byte)PropHuntState.LocalGuessWhoVariantId);
                    }
                    else if (States.TryGetValue(player, out DisguiseVisualState remoteState) && remoteState.IsDisguised)
                    {
                        ClearDisguise(player);
                    }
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
                    if (r == null || IsInsideVisualHolder(r.transform, holderTransform))
                    {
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
