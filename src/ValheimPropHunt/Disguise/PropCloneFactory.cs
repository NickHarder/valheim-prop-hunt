using System;
using System.Collections.Generic;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Disguise
{
    public static class PropCloneFactory
    {
        private static readonly List<Component> SharedAllComponents = new List<Component>(128);
        private static readonly List<Component> Stage1a = new List<Component>(32);
        private static readonly List<Component> Stage1b = new List<Component>(16);
        private static readonly List<Component> Stage2 = new List<Component>(4);
        private static readonly List<Component> Stage3 = new List<Component>(16);
        private static readonly List<Component> Stage4 = new List<Component>(32);
        private static readonly List<Component> Stage5a = new List<Component>(8);
        private static readonly List<Component> Stage5b = new List<Component>(32);
        private static readonly List<Component> Stage5c = new List<Component>(8);
        private static readonly List<Component> Stage6 = new List<Component>(16);

        private static readonly List<Fireplace> SharedFireplaces = new List<Fireplace>(4);
        private static readonly List<WearNTear> SharedWearNTears = new List<WearNTear>(4);
        private static readonly List<MeshRenderer> SharedMeshRenderers = new List<MeshRenderer>(32);
        private static readonly List<SkinnedMeshRenderer> SharedSkinnedMeshRenderers = new List<SkinnedMeshRenderer>(8);
        private static readonly List<MeshFilter> SharedMeshFilters = new List<MeshFilter>(32);

        public static GameObject CreateVisualPropClone(int prefabHash, Transform parent)
        {
            return CreateVisualPropClone(prefabHash, parent, PropHuntState.PropFlagFireplaceBurning);
        }

        public static GameObject CreateVisualPropClone(int prefabHash, Transform parent, int propFlags)
        {
            if (prefabHash == 0 || ZNetScene.instance == null)
            {
                return null;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                Jotunn.Logger.LogWarning($"[PropCloneFactory] Missing prefab for hash {prefabHash}.");
                return null;
            }

            var holder = new GameObject("PropVisualHolder");
            holder.SetActive(false);

            if (parent != null)
            {
                holder.transform.SetParent(parent, false);
            }

            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;

            GameObject clone = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                clone = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (clone == null)
            {
                UnityEngine.Object.Destroy(holder);
                return null;
            }

            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;

            ApplyVisualSubStateBeforeStrip(clone, propFlags);
            StripInDependencyOrder(clone);
            EnsureRenderersEnabled(clone);
            AlignBottomToGround(clone, holder.transform, prefab.name);

            holder.SetActive(true);
            return holder;
        }

        private static void ApplyVisualSubStateBeforeStrip(GameObject clone, int propFlags)
        {
            if (clone == null)
            {
                return;
            }

            try
            {
                SharedFireplaces.Clear();
                clone.GetComponentsInChildren(true, SharedFireplaces);
                for (int i = 0; i < SharedFireplaces.Count; i++)
                {
                    Fireplace fp = SharedFireplaces[i];
                    if (fp == null)
                    {
                        continue;
                    }

                    bool burning = (propFlags & PropHuntState.PropFlagFireplaceBurning) != 0 || fp.m_infiniteFuel;
                    if (propFlags == 0)
                    {
                        burning = false;
                    }

                    SetActiveSafe(fp.m_enabledObject, burning);
                    SetActiveSafe(fp.m_enabledObjectHigh, burning);
                    SetActiveSafe(fp.m_enabledObjectLow, false);
                    SetActiveSafe(fp.m_fullObject, burning);
                    SetActiveSafe(fp.m_emptyObject, !burning);
                }

                SharedWearNTears.Clear();
                clone.GetComponentsInChildren(true, SharedWearNTears);
                for (int i = 0; i < SharedWearNTears.Count; i++)
                {
                    WearNTear wnt = SharedWearNTears[i];
                    if (wnt == null)
                    {
                        continue;
                    }

                    // Disable worn/broken/wet BEFORE enabling m_new: pieces like piece_chest_wood
                    // share the exact same GameObject across m_new/m_worn/m_broken!
                    SetActiveSafe(wnt.m_worn, false);
                    SetActiveSafe(wnt.m_broken, false);
                    SetActiveSafe(wnt.m_wet, false);
                    SetActiveSafe(wnt.m_new, true);
                }
            }
            finally
            {
                SharedFireplaces.Clear();
                SharedWearNTears.Clear();
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null)
            {
                go.SetActive(active);
            }
        }

        private static void StripInDependencyOrder(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                SharedAllComponents.Clear();
                Stage1a.Clear();
                Stage1b.Clear();
                Stage2.Clear();
                Stage3.Clear();
                Stage4.Clear();
                Stage5a.Clear();
                Stage5b.Clear();
                Stage5c.Clear();
                Stage6.Clear();

                root.GetComponentsInChildren(true, SharedAllComponents);

                for (int i = 0; i < SharedAllComponents.Count; i++)
                {
                    Component comp = SharedAllComponents[i];
                    if (comp == null)
                    {
                        continue;
                    }

                    // Stage 1a: ZNetView dependents (specific behaviors first)
                    if (comp is Door ||
                        comp is Sign ||
                        comp is TeleportWorld ||
                        comp is Bed ||
                        comp is Chair ||
                        comp is PrivateArea ||
                        comp is ItemStand ||
                        comp is ArmorStand ||
                        comp is Container ||
                        comp is CinderSpawner ||
                        comp is Fireplace ||
                        comp is Smelter ||
                        comp is Fermenter ||
                        comp is Beehive ||
                        comp is CraftingStation ||
                        comp is StationExtension ||
                        comp is CookingStation ||
                        comp is SapCollector ||
                        comp is Turret ||
                        comp is Trap ||
                        comp is ShieldGenerator ||
                        comp is WispSpawner ||
                        comp is MineRock ||
                        comp is MineRock5 ||
                        comp is TreeBase ||
                        comp is TreeLog ||
                        comp is Pickable ||
                        comp is Plant ||
                        comp is ItemDrop ||
                        comp is MapTable ||
                        comp is CinderSpawner ||
                        comp is LiquidVolume ||
                        comp is Radiator ||
                        comp is Incinerator ||
                        comp is TerrainModifier ||
                        comp is TimedDestruction ||
                        comp is OfferingBowl ||
                        comp is Feast ||
                        comp is Catapult ||
                        comp is HitArea)
                    {
                        Stage1a.Add(comp);
                    }
                    // Stage 1b: Core ZNetView dependents (Destructible/WearNTear/Piece/ZSync/MaterialVariation/RandomMaterialValues/EffectArea/StaticPhysics/SmokeSpawner)
                    else if (comp is Destructible ||
                             comp is WearNTear ||
                             comp is Piece ||
                             comp is ZSyncTransform ||
                             comp is ZSyncAnimation ||
                             comp is MaterialVariation ||
                             comp is RandomMaterialValues ||
                             comp is EffectArea ||
                             comp is StaticPhysics ||
                             comp is SmokeSpawner)
                    {
                        Stage1b.Add(comp);
                    }
                    // Stage 2: ZNetView itself
                    else if (comp is ZNetView)
                    {
                        Stage2.Add(comp);
                    }
                    // Stage 3: AI / Character / World simulation
                    else if (comp is Tameable ||
                             comp is Procreation ||
                             comp is Growup ||
                             comp is BaseAI ||
                             comp is Character ||
                             comp is VisEquipment ||
                             comp is FootStep ||
                             comp is Ragdoll ||
                             comp is Floating ||
                             comp is Ship ||
                             comp is Vagon ||
                             comp is SpawnArea ||
                             comp is CreatureSpawner ||
                             comp is GuidePoint ||
                             comp is Aoe ||
                             comp is Windmill ||
                             comp is Demister ||
                             comp is Mister ||
                             comp is MusicLocation)
                    {
                        Stage3.Add(comp);
                    }
                    // Stage 5: Physics chain (Joint -> Collider -> Rigidbody)
                    else if (comp is Joint)
                    {
                        Stage5a.Add(comp);
                    }
                    else if (comp is Collider)
                    {
                        Stage5b.Add(comp);
                    }
                    else if (comp is Rigidbody)
                    {
                        Stage5c.Add(comp);
                    }
                    // Stage 6: Audio & LOD (check ZSFX before MonoBehaviour catch-all)
                    else if (comp is ZSFX || comp is AudioSource || comp is LODGroup)
                    {
                        Stage6.Add(comp);
                    }
                    // Stage 4: All remaining MonoBehaviour scripts (Hoverable/Interactable & custom Valheim scripts)
                    else if (comp is MonoBehaviour)
                    {
                        Stage4.Add(comp);
                    }
                }

                DestroyBucket(Stage1a);
                DestroyBucket(Stage1b);
                DestroyBucket(Stage2);
                DestroyBucket(Stage3);
                DestroyBucket(Stage4);
                DestroyBucket(Stage5a);
                DestroyBucket(Stage5b);
                DestroyBucket(Stage5c);
                DestroyBucket(Stage6);
            }
            finally
            {
                SharedAllComponents.Clear();
                Stage1a.Clear();
                Stage1b.Clear();
                Stage2.Clear();
                Stage3.Clear();
                Stage4.Clear();
                Stage5a.Clear();
                Stage5b.Clear();
                Stage5c.Clear();
                Stage6.Clear();
            }
        }

        private static void DestroyBucket(List<Component> bucket)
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

        private static bool IsActiveUpToRoot(Transform t, Transform root)
        {
            if (t == null || root == null)
            {
                return false;
            }

            Transform current = t;
            while (current != null)
            {
                if (!current.gameObject.activeSelf)
                {
                    return false;
                }

                if (current == root)
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private static void EnsureRenderersEnabled(GameObject root)
        {
            try
            {
                SharedMeshRenderers.Clear();
                root.GetComponentsInChildren(true, SharedMeshRenderers);
                for (int i = 0; i < SharedMeshRenderers.Count; i++)
                {
                    MeshRenderer mr = SharedMeshRenderers[i];
                    if (mr != null && IsActiveUpToRoot(mr.transform, root.transform))
                    {
                        mr.enabled = true;
                    }
                }

                SharedSkinnedMeshRenderers.Clear();
                root.GetComponentsInChildren(true, SharedSkinnedMeshRenderers);
                for (int i = 0; i < SharedSkinnedMeshRenderers.Count; i++)
                {
                    SkinnedMeshRenderer smr = SharedSkinnedMeshRenderers[i];
                    if (smr != null && IsActiveUpToRoot(smr.transform, root.transform))
                    {
                        smr.enabled = true;
                    }
                }
            }
            finally
            {
                SharedMeshRenderers.Clear();
                SharedSkinnedMeshRenderers.Clear();
            }
        }

        /// <summary>
        /// Natural subterranean root-skirt sink (0.14m–0.24m) for Valheim nature rocks, stumps, saplings,
        /// and bushes so disguised Hiders sit flush in soil instead of floating on buried root skirts.
        /// </summary>
        public static float GetSubterraneanRootSinkMeters(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return 0f;
            }

            string normalized = prefabName.Trim();
            if (normalized.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(0, normalized.Length - "(Clone)".Length).Trim();
            }

            if (string.Equals(normalized, "Rock_4", StringComparison.OrdinalIgnoreCase))
            {
                return 0.24f;
            }

            if (string.Equals(normalized, "stubbe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "FirTree_small", StringComparison.OrdinalIgnoreCase))
            {
                return 0.20f;
            }

            if (string.Equals(normalized, "Rock_3", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Beech_small1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Beech_small2", StringComparison.OrdinalIgnoreCase))
            {
                return 0.18f;
            }

            if (string.Equals(normalized, "Beech_Sapling", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "RaspberryBush", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "BlueberryBush", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Bush02_en", StringComparison.OrdinalIgnoreCase))
            {
                return 0.16f;
            }

            if (string.Equals(normalized, "shrub_2", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Bush01", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "CloudberryBush", StringComparison.OrdinalIgnoreCase))
            {
                return 0.14f;
            }

            return 0f;
        }

        private static void AlignBottomToGround(GameObject clone, Transform holderTransform, string prefabName = null)
        {
            Bounds combinedBounds = default;
            bool hasBounds = false;
            Matrix4x4 holderWorldToLocal = holderTransform.worldToLocalMatrix;

            try
            {
                SharedMeshFilters.Clear();
                clone.GetComponentsInChildren(true, SharedMeshFilters);
                for (int i = 0; i < SharedMeshFilters.Count; i++)
                {
                    MeshFilter mf = SharedMeshFilters[i];
                    if (mf == null || mf.sharedMesh == null || !IsActiveUpToRoot(mf.transform, clone.transform))
                    {
                        continue;
                    }

                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled)
                    {
                        continue;
                    }

                    Matrix4x4 localMatrix = holderWorldToLocal * mf.transform.localToWorldMatrix;
                    EncapsulateTransformedBounds(ref combinedBounds, ref hasBounds, mf.sharedMesh.bounds, localMatrix);
                }

                SharedSkinnedMeshRenderers.Clear();
                clone.GetComponentsInChildren(true, SharedSkinnedMeshRenderers);
                for (int i = 0; i < SharedSkinnedMeshRenderers.Count; i++)
                {
                    SkinnedMeshRenderer smr = SharedSkinnedMeshRenderers[i];
                    if (smr == null || smr.sharedMesh == null || !smr.enabled || !IsActiveUpToRoot(smr.transform, clone.transform))
                    {
                        continue;
                    }

                    Matrix4x4 localMatrix = holderWorldToLocal * smr.transform.localToWorldMatrix;
                    EncapsulateTransformedBounds(ref combinedBounds, ref hasBounds, smr.sharedMesh.bounds, localMatrix);
                }
            }
            finally
            {
                SharedMeshFilters.Clear();
                SharedSkinnedMeshRenderers.Clear();
            }

            if (hasBounds)
            {
                float minY = combinedBounds.min.y;
                float rootSink = GetSubterraneanRootSinkMeters(prefabName);
                clone.transform.localPosition += new Vector3(0f, -minY - rootSink, 0f);
            }
        }

        private static void EncapsulateTransformedBounds(
            ref Bounds target,
            ref bool hasBounds,
            Bounds localBounds,
            Matrix4x4 matrix)
        {
            Vector3 min = localBounds.min;
            Vector3 max = localBounds.max;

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
    }
}
