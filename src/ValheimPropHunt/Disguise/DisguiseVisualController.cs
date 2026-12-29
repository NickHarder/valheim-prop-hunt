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
using ValheimPropHunt.Stealth;

namespace ValheimPropHunt.Disguise
{
    public static class DisguiseVisualController
    {
        private const float SuppressSweepIntervalSeconds = 0.25f;

        private sealed class DisguiseVisualState
        {
            public GameObject VisualHolder;
            public int PrefabHash;
            public int PropFlags;
            public float NextSuppressSweepTime;
            public bool IsDisguised;
            public bool HasCapturedAnimatorState;
            public AnimatorCullingMode OriginalCullingMode;

            public readonly Dictionary<Renderer, RendererSnapshot> RendererSnapshots = new Dictionary<Renderer, RendererSnapshot>();
            public readonly Dictionary<GameObject, bool> EquipmentObjectStates = new Dictionary<GameObject, bool>();
            public readonly Dictionary<Light, bool> LightStates = new Dictionary<Light, bool>();
            public readonly Dictionary<ParticleSystem, ParticleSnapshot> ParticleStates = new Dictionary<ParticleSystem, ParticleSnapshot>();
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
        private static readonly List<Light> SharedLights = new List<Light>(8);
        private static readonly List<ParticleSystem> SharedParticles = new List<ParticleSystem>(16);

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
            if (state.IsDisguised && state.PrefabHash == prefabHash && state.PropFlags == propFlags && state.VisualHolder != null)
            {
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

            SuppressPlayerVisuals(player, state);
            state.NextSuppressSweepTime = Time.unscaledTime + SuppressSweepIntervalSeconds;
            float radiusHint = PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry)
                ? entry.ColliderRadiusHint
                : 0f;
            PropColliderController.ApplyPropCollider(player, holder, PropHuntState.GetScaleHint(player), radiusHint);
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
            state.PrefabHash = 0;
            state.PropFlags = 0;
            state.NextSuppressSweepTime = 0f;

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

        public static void SyncDisguiseVisuals(Player player)
        {
            if (player == null)
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(player);
            int disguiseHash = PropHuntState.GetDisguiseHash(player);
            bool alive = PropHuntState.IsAlive(player);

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
            return player != null && States.TryGetValue(player, out DisguiseVisualState state) && state.IsDisguised;
        }

        internal static void ReapplyVisualSuppression(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (States.TryGetValue(player, out DisguiseVisualState state) && state.IsDisguised)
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
