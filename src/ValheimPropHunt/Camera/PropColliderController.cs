using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Camera
{
    public static class PropColliderController
    {
        private const float MinRadius = 0.25f;
        private const float MaxRadius = 0.55f;
        private const float MinHeight = 0.50f;
        private const float MaxHeight = 1.80f;
        private const int SolidFitMask = (1 << 0) | (1 << 10) | (1 << 11) | (1 << 15) | (1 << 20);

        private static readonly Collider[] OverlapBuffer = new Collider[32];
        private static readonly List<Renderer> SharedRendererBuffer = new List<Renderer>(16);

        private static readonly Vector3[] FitCandidateOffsets =
        {
            Vector3.zero,
            new Vector3(0f, 0.15f, 0f),
            new Vector3(0.22f, 0.05f, 0f),
            new Vector3(-0.22f, 0.05f, 0f),
            new Vector3(0f, 0.05f, 0.22f),
            new Vector3(0f, 0.05f, -0.22f),
            new Vector3(0f, 0.28f, 0f)
        };

        private sealed class OriginalColliderState
        {
            public readonly float Radius;
            public readonly float Height;
            public readonly Vector3 Center;
            public float CurrentPropHeight;

            public OriginalColliderState(float radius, float height, Vector3 center)
            {
                Radius = radius;
                Height = height;
                Center = center;
                CurrentPropHeight = height;
            }
        }

        private static readonly ConditionalWeakTable<Player, OriginalColliderState> OriginalStates =
            new ConditionalWeakTable<Player, OriginalColliderState>();

        private static readonly List<WeakReference<Player>> TrackedPlayers = new List<WeakReference<Player>>();
        private static readonly object SyncLock = new object();

        public static void ComputeClampedDimensions(
            GameObject propVisualHolder,
            float scaleHint,
            out float radius,
            out float height)
        {
            if (TryComputeLocalRendererBounds(propVisualHolder, out Bounds localBounds))
            {
                float maxExtentXZ = Mathf.Max(localBounds.extents.x, localBounds.extents.z);
                radius = Mathf.Clamp(maxExtentXZ, MinRadius, MaxRadius);
                height = Mathf.Clamp(localBounds.size.y, MinHeight, MaxHeight);
            }
            else
            {
                float safeHint = scaleHint > 0.05f ? scaleHint : 1.0f;
                radius = Mathf.Clamp(safeHint * 0.40f, MinRadius, MaxRadius);
                height = Mathf.Clamp(safeHint, MinHeight, MaxHeight);
            }

            height = Mathf.Max(height, radius * 2f);
            height = Mathf.Clamp(height, MinHeight, MaxHeight);
        }

        public static bool CanFitPropBounds(
            Player player,
            GameObject propVisualHolder,
            float scaleHint,
            out Vector3 safePosition)
        {
            safePosition = player != null ? player.transform.position : Vector3.zero;
            if (player == null)
            {
                return false;
            }

            ComputeClampedDimensions(propVisualHolder, scaleHint, out float radius, out float height);

            Vector3 basePos = player.transform.position;
            float testRadius = radius * 0.90f;
            float p0OffsetY = radius + 0.06f;
            float p1OffsetY = Mathf.Max(radius + 0.07f, height - radius);

            for (int i = 0; i < FitCandidateOffsets.Length; i++)
            {
                Vector3 candidatePos = basePos + FitCandidateOffsets[i];
                Vector3 p0 = candidatePos + Vector3.up * p0OffsetY;
                Vector3 p1 = candidatePos + Vector3.up * p1OffsetY;

                int hitCount = Physics.OverlapCapsuleNonAlloc(
                    p0,
                    p1,
                    testRadius,
                    OverlapBuffer,
                    SolidFitMask,
                    QueryTriggerInteraction.Ignore);

                bool obstructed = false;
                for (int j = 0; j < hitCount; j++)
                {
                    Collider col = OverlapBuffer[j];
                    if (col == null || col.transform.IsChildOf(player.transform))
                    {
                        continue;
                    }

                    obstructed = true;
                    break;
                }

                if (!obstructed)
                {
                    safePosition = candidatePos;
                    return true;
                }
            }

            return false;
        }

        public static void ApplyPropCollider(Player player, GameObject propVisualHolder, float scaleHint)
        {
            if (player == null)
            {
                return;
            }

            player.m_crouchToggled = false;
            player.m_zanim?.SetBool(Player.s_crouching, false);

            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (capsule == null)
            {
                return;
            }

            OriginalColliderState state;
            if (!OriginalStates.TryGetValue(player, out state))
            {
                state = new OriginalColliderState(capsule.radius, capsule.height, capsule.center);
                OriginalStates.Add(player, state);
                TrackPlayer(player);
            }

            ComputeClampedDimensions(propVisualHolder, scaleHint, out float radius, out float height);

            capsule.radius = radius;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
            state.CurrentPropHeight = height;
        }

        public static void RestoreOriginalCollider(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (OriginalStates.TryGetValue(player, out OriginalColliderState state))
            {
                CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
                if (capsule != null)
                {
                    capsule.radius = state.Radius;
                    capsule.height = state.Height;
                    capsule.center = state.Center;
                }

                OriginalStates.Remove(player);
            }
        }

        public static void RestoreAllColliders()
        {
            List<Player> playersToRestore = new List<Player>();

            lock (SyncLock)
            {
                for (int i = TrackedPlayers.Count - 1; i >= 0; i--)
                {
                    if (TrackedPlayers[i].TryGetTarget(out Player player) && player != null)
                    {
                        playersToRestore.Add(player);
                    }
                }

                TrackedPlayers.Clear();
            }

            for (int i = 0; i < playersToRestore.Count; i++)
            {
                RestoreOriginalCollider(playersToRestore[i]);
            }
        }

        public static float GetCurrentPropHeight(Player player)
        {
            if (player == null)
            {
                return 1.0f;
            }

            if (OriginalStates.TryGetValue(player, out OriginalColliderState state))
            {
                return state.CurrentPropHeight;
            }

            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (capsule != null && capsule.height > 0.01f)
            {
                return capsule.height;
            }

            return Mathf.Clamp(PropHuntState.GetScaleHint(player), MinHeight, MaxHeight);
        }

        public static float GetCurrentPropRadius(Player player)
        {
            if (player == null)
            {
                return 0.35f;
            }

            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (capsule != null && capsule.radius > 0.01f)
            {
                return Mathf.Clamp(capsule.radius, MinRadius, MaxRadius);
            }

            return 0.35f;
        }

        private static void TrackPlayer(Player player)
        {
            lock (SyncLock)
            {
                for (int i = TrackedPlayers.Count - 1; i >= 0; i--)
                {
                    if (!TrackedPlayers[i].TryGetTarget(out Player existing) || existing == null)
                    {
                        TrackedPlayers.RemoveAt(i);
                    }
                    else if (ReferenceEquals(existing, player))
                    {
                        return;
                    }
                }

                TrackedPlayers.Add(new WeakReference<Player>(player));
            }
        }

        private static bool TryComputeLocalRendererBounds(GameObject propVisualHolder, out Bounds combined)
        {
            combined = default;
            if (propVisualHolder == null)
            {
                return false;
            }

            SharedRendererBuffer.Clear();
            try
            {
                propVisualHolder.GetComponentsInChildren(false, SharedRendererBuffer);
                if (SharedRendererBuffer.Count == 0)
                {
                    return false;
                }

                Transform root = propVisualHolder.transform;
                bool initialized = false;

                for (int i = 0; i < SharedRendererBuffer.Count; i++)
                {
                    Renderer r = SharedRendererBuffer[i];
                    if (r == null || !r.enabled)
                    {
                        continue;
                    }

                    if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                    {
                        continue;
                    }

                    if (r.TryGetComponent<MeshFilter>(out MeshFilter meshFilter) && meshFilter.sharedMesh != null)
                    {
                        EncapsulateTransformedBounds(ref combined, ref initialized, root, r.transform, meshFilter.sharedMesh.bounds);
                    }
                    else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    {
                        EncapsulateTransformedBounds(ref combined, ref initialized, root, r.transform, smr.sharedMesh.bounds);
                    }
                    else
                    {
                        Bounds worldBounds = r.bounds;
                        if (worldBounds.size.sqrMagnitude > 1e-6f)
                        {
                            EncapsulateWorldBoundsIntoLocal(ref combined, ref initialized, root, worldBounds);
                        }
                    }
                }

                return initialized && combined.size.sqrMagnitude > 1e-4f;
            }
            finally
            {
                SharedRendererBuffer.Clear();
            }
        }

        private static void EncapsulateTransformedBounds(
            ref Bounds combined,
            ref bool initialized,
            Transform targetSpace,
            Transform sourceSpace,
            Bounds localBounds)
        {
            Vector3 c = localBounds.center;
            Vector3 e = localBounds.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 localCorner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                        Vector3 worldCorner = sourceSpace.TransformPoint(localCorner);
                        Vector3 rootPoint = targetSpace.InverseTransformPoint(worldCorner);
                        EncapsulatePoint(ref combined, ref initialized, rootPoint);
                    }
                }
            }
        }

        private static void EncapsulateWorldBoundsIntoLocal(
            ref Bounds combined,
            ref bool initialized,
            Transform targetSpace,
            Bounds worldBounds)
        {
            Vector3 c = worldBounds.center;
            Vector3 e = worldBounds.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 worldCorner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                        Vector3 rootPoint = targetSpace.InverseTransformPoint(worldCorner);
                        EncapsulatePoint(ref combined, ref initialized, rootPoint);
                    }
                }
            }
        }

        private static void EncapsulatePoint(ref Bounds combined, ref bool initialized, Vector3 point)
        {
            if (!initialized)
            {
                combined = new Bounds(point, Vector3.zero);
                initialized = true;
            }
            else
            {
                combined.Encapsulate(point);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdateCrouch), new[] { typeof(float) })]
        private static class UpdateCrouchPatch
        {
            private static bool Prefix(Player __instance)
            {
                if (__instance != null && PropHuntState.IsDisguised(__instance))
                {
                    __instance.m_crouchToggled = false;
                    __instance.m_zanim?.SetBool(Player.s_crouching, false);
                    return false;
                }

                return true;
            }
        }
    }
}
