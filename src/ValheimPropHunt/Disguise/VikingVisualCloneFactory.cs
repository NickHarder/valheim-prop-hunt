using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.Disguise
{
    /// <summary>
    /// Zero-ZDO skinned Valheim 1.0 Viking visual clone factory using <see cref="VisEquipment"/>
    /// and <see cref="Animator"/> with strict dependency-ordered component stripping and
    /// <c>ZNetView.m_forceDisableInit</c> protection.
    /// </summary>
    public static class VikingVisualCloneFactory
    {
        public sealed class ClonedVikingVisual
        {
            public GameObject Root;
            public Animator Animator;
            public VisEquipment VisEquipment;
            public Transform HeadBone;
            public bool IsRealPlayerMesh;

            internal GuessWhoNpcController.VillagerVisualRig FallbackRig;
            internal HashSet<int> ValidAnimatorParams;
            internal string ActiveLoopEmote = string.Empty;
            internal float FallbackAnimPhase;
            internal byte VariantId;
        }

        private readonly struct VikingOutfitPreset
        {
            public readonly int ModelIndex;
            public readonly Vector3 SkinColor;
            public readonly Vector3 HairColor;
            public readonly string ChestItem;
            public readonly string LegItem;
            public readonly string HelmetItem;
            public readonly string ShoulderItem;
            public readonly int ShoulderVariant;
            public readonly string BeardItem;
            public readonly string HairItem;
            public readonly string RightItem;
            public readonly string LeftItem;
            public readonly int LeftVariant;

            public VikingOutfitPreset(
                int modelIndex,
                Vector3 skinColor,
                Vector3 hairColor,
                string chestItem,
                string legItem,
                string helmetItem,
                string shoulderItem,
                int shoulderVariant,
                string beardItem,
                string hairItem,
                string rightItem,
                string leftItem,
                int leftVariant)
            {
                ModelIndex = modelIndex;
                SkinColor = skinColor;
                HairColor = hairColor;
                ChestItem = chestItem;
                LegItem = legItem;
                HelmetItem = helmetItem;
                ShoulderItem = shoulderItem;
                ShoulderVariant = shoulderVariant;
                BeardItem = beardItem;
                HairItem = hairItem;
                RightItem = rightItem;
                LeftItem = leftItem;
                LeftVariant = leftVariant;
            }
        }

        // 6 distinct Guess Who Viking villager tunic/cloak/helm/beard outfits (Variants 0..5).
        private static readonly VikingOutfitPreset[] VillagerPresets =
        {
            // 0: Crimson Cloak Villager
            new VikingOutfitPreset(
                0,
                new Vector3(1.00f, 0.85f, 0.72f),
                new Vector3(0.58f, 0.24f, 0.14f),
                "ArmorLeatherChest",
                "ArmorLeatherLegs",
                string.Empty,
                "CapeLinen",
                0,
                "Beard1",
                "Hair1",
                string.Empty,
                string.Empty,
                0),

            // 1: Cobalt Cloak Villager
            new VikingOutfitPreset(
                1,
                new Vector3(0.96f, 0.81f, 0.69f),
                new Vector3(0.84f, 0.70f, 0.36f),
                "ArmorRagsChest",
                "ArmorLeatherLegs",
                "HelmetLeather",
                "CapeLinen",
                1,
                string.Empty,
                "Hair2",
                string.Empty,
                string.Empty,
                0),

            // 2: Emerald Forest Villager
            new VikingOutfitPreset(
                0,
                new Vector3(0.93f, 0.77f, 0.64f),
                new Vector3(0.32f, 0.22f, 0.14f),
                "ArmorTrollLeatherChest",
                "ArmorLeatherLegs",
                "HelmetTrollLeather",
                "CapeLinen",
                3,
                "Beard3",
                "Hair3",
                string.Empty,
                string.Empty,
                0),

            // 3: Amber Gold Villager
            new VikingOutfitPreset(
                0,
                new Vector3(1.00f, 0.87f, 0.75f),
                new Vector3(0.76f, 0.56f, 0.26f),
                "ArmorLeatherChest",
                "ArmorRagsLegs",
                "HelmetBronze",
                "CapeLinen",
                2,
                "Beard4",
                "Hair4",
                string.Empty,
                string.Empty,
                0),

            // 4: Royal Dark-Cloak Villager
            new VikingOutfitPreset(
                1,
                new Vector3(0.90f, 0.74f, 0.62f),
                new Vector3(0.18f, 0.15f, 0.14f),
                "ArmorRagsChest",
                "ArmorRagsLegs",
                string.Empty,
                "CapeLinen",
                4,
                string.Empty,
                "Hair5",
                string.Empty,
                string.Empty,
                0),

            // 5: Nordic Hunter Villager
            new VikingOutfitPreset(
                0,
                new Vector3(0.95f, 0.82f, 0.70f),
                new Vector3(0.68f, 0.68f, 0.70f),
                "ArmorLeatherChest",
                "ArmorLeatherLegs",
                "HelmetLeather",
                "CapeDeerHide",
                0,
                "Beard6",
                "Hair2",
                string.Empty,
                string.Empty,
                0)
        };

        // 4 distinct armored AI Seeker Hunter outfits.
        private static readonly VikingOutfitPreset[] SeekerPresets =
        {
            // 0: Wolf Jarl Hunter
            new VikingOutfitPreset(
                0,
                new Vector3(0.98f, 0.84f, 0.72f),
                new Vector3(0.78f, 0.64f, 0.34f),
                "ArmorWolfChest",
                "ArmorWolfLegs",
                "HelmetDrake",
                "CapeWolf",
                0,
                "Beard2",
                "Hair1",
                "SwordIron",
                "ShieldBanded",
                0),

            // 1: Iron Vanguard Hunter
            new VikingOutfitPreset(
                1,
                new Vector3(0.94f, 0.79f, 0.67f),
                new Vector3(0.62f, 0.22f, 0.12f),
                "ArmorIronChest",
                "ArmorIronLegs",
                "HelmetIron",
                "CapeLinen",
                0,
                string.Empty,
                "Hair3",
                "AxeIron",
                "ShieldIronBuckler",
                0),

            // 2: Padded Berserker Hunter
            new VikingOutfitPreset(
                0,
                new Vector3(0.91f, 0.76f, 0.64f),
                new Vector3(0.24f, 0.18f, 0.13f),
                "ArmorPaddedCuirass",
                "ArmorPaddedGreaves",
                "HelmetPadded",
                "CapeLox",
                0,
                "Beard5",
                "Hair4",
                "MaceIron",
                "ShieldBanded",
                1),

            // 3: Bronze Warden Hunter
            new VikingOutfitPreset(
                1,
                new Vector3(0.97f, 0.83f, 0.71f),
                new Vector3(0.70f, 0.70f, 0.72f),
                "ArmorBronzeChest",
                "ArmorBronzeLegs",
                "HelmetBronze",
                "CapeLinen",
                1,
                string.Empty,
                "Hair5",
                "AtgeirIron",
                string.Empty,
                0)
        };

        private static readonly int HashForwardSpeed = Animator.StringToHash("forward_speed");
        private static readonly int HashTurnSpeed = Animator.StringToHash("turn_speed");
        private static readonly int HashOnGround = Animator.StringToHash("onground");
        private static readonly int HashSwingLongsword = Animator.StringToHash("swing_longsword");
        private static readonly int HashEmoteStop = Animator.StringToHash("emote_stop");
        private static readonly int HashEmoteWave = Animator.StringToHash("emote_wave");
        private static readonly int HashEmoteToast = Animator.StringToHash("emote_toast");
        private static readonly int HashEmoteLaugh = Animator.StringToHash("emote_laugh");
        private static readonly int HashEmotePoint = Animator.StringToHash("emote_point");
        private static readonly int HashEmoteSit = Animator.StringToHash("emote_sit");

        private static readonly Dictionary<string, int> EmoteHashCache =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["emote_wave"] = HashEmoteWave,
                ["wave"] = HashEmoteWave,
                ["emote_toast"] = HashEmoteToast,
                ["toast"] = HashEmoteToast,
                ["emote_laugh"] = HashEmoteLaugh,
                ["laugh"] = HashEmoteLaugh,
                ["emote_point"] = HashEmotePoint,
                ["point"] = HashEmotePoint,
                ["emote_sit"] = HashEmoteSit,
                ["sit"] = HashEmoteSit
            };

        private static readonly List<Component> SharedComponents = new List<Component>(128);
        private static readonly List<Component> Stage1Gameplay = new List<Component>(24);
        private static readonly List<Component> Stage2Bridges = new List<Component>(24);
        private static readonly List<Component> Stage3NetView = new List<Component>(8);
        private static readonly List<Component> Stage4Physics = new List<Component>(32);

        private static GameObject _stagingHolder;

        public static ClonedVikingVisual CreateVillagerClone(byte variantId, Transform parent = null)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            byte clampedVariant = (byte)(variantId % VillagerPresets.Length);
            VikingOutfitPreset preset = VillagerPresets[clampedVariant];
            ClonedVikingVisual visual = TryCreateRealVikingClone(
                $"PH_VikingVillager_{clampedVariant}",
                preset,
                parent);

            if (visual != null)
            {
                visual.VariantId = clampedVariant;
                return visual;
            }

            return CreateFallbackVillagerVisual($"PH_VikingVillagerFallback_{clampedVariant}", clampedVariant, parent);
        }

        public static ClonedVikingVisual CreateSeekerClone(int botIndex, Transform parent = null)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            int idx = ((botIndex % SeekerPresets.Length) + SeekerPresets.Length) % SeekerPresets.Length;
            VikingOutfitPreset preset = SeekerPresets[idx];
            ClonedVikingVisual visual = TryCreateRealVikingClone(
                $"PH_VikingSeeker_{botIndex}",
                preset,
                parent);

            if (visual != null)
            {
                visual.VariantId = (byte)(idx % GuessWhoSimulation.VariantCount);
                return visual;
            }

            return CreateFallbackVillagerVisual($"PH_VikingSeekerFallback_{botIndex}", (byte)(idx % GuessWhoSimulation.VariantCount), parent);
        }

        public static bool ApplyVillagerVariant(ClonedVikingVisual rig, byte variantId)
        {
            if (rig == null || rig.Root == null || GUIManager.IsHeadless())
            {
                return false;
            }

            byte clampedVariant = (byte)(variantId % VillagerPresets.Length);
            rig.VariantId = clampedVariant;

            if (rig.IsRealPlayerMesh && rig.VisEquipment != null)
            {
                ApplyOutfitPreset(rig.VisEquipment, VillagerPresets[clampedVariant]);
                rig.VisEquipment.UpdateVisuals();
                return true;
            }

            if (rig.FallbackRig != null)
            {
                GuessWhoNpcController.ApplyVariantColorsToRig(rig.FallbackRig, clampedVariant);
                return true;
            }

            return false;
        }

        public static void UpdateLocomotion(
            ClonedVikingVisual rig,
            float forwardSpeed,
            float turnSpeed,
            bool isGrounded,
            bool isAttacking,
            string emoteTrigger = null)
        {
            if (rig == null || rig.Root == null || GUIManager.IsHeadless())
            {
                return;
            }

            float safeForward = float.IsNaN(forwardSpeed) || float.IsInfinity(forwardSpeed)
                ? 0f
                : Mathf.Clamp(forwardSpeed, -10f, 10f);
            float safeTurn = float.IsNaN(turnSpeed) || float.IsInfinity(turnSpeed)
                ? 0f
                : Mathf.Clamp(turnSpeed, -6f, 6f);

            if (!rig.IsRealPlayerMesh || rig.Animator == null)
            {
                if (rig.FallbackRig != null)
                {
                    GuessWhoNpcAnimState fallbackState = !string.IsNullOrEmpty(emoteTrigger)
                        ? GuessWhoNpcAnimState.Emote
                        : (Mathf.Abs(safeForward) > 0.25f ? GuessWhoNpcAnimState.Walk : GuessWhoNpcAnimState.Idle);
                    GuessWhoNpcController.AnimateVillagerRig(
                        rig.FallbackRig,
                        fallbackState,
                        Mathf.Abs(safeForward),
                        Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f),
                        ref rig.FallbackAnimPhase);
                }

                return;
            }

            Animator animator = rig.Animator;
            if (!animator.isActiveAndEnabled)
            {
                return;
            }

            if (animator.fireEvents)
            {
                animator.fireEvents = false;
            }

            HashSet<int> validParams = EnsureAnimatorParams(rig);

            if (validParams.Contains(HashForwardSpeed))
            {
                animator.SetFloat(HashForwardSpeed, safeForward);
            }

            if (validParams.Contains(HashTurnSpeed))
            {
                animator.SetFloat(HashTurnSpeed, safeTurn);
            }

            if (validParams.Contains(HashOnGround))
            {
                animator.SetBool(HashOnGround, isGrounded);
            }

            bool isMoving = Mathf.Abs(safeForward) > 0.35f;
            if ((isMoving || isAttacking) && !string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                ClearActiveLoopEmote(rig, validParams);
            }

            if (isAttacking && validParams.Contains(HashSwingLongsword))
            {
                animator.SetTrigger(HashSwingLongsword);
            }

            if (!string.IsNullOrEmpty(emoteTrigger))
            {
                TriggerEmote(rig, validParams, emoteTrigger);
            }
        }

        private static ClonedVikingVisual TryCreateRealVikingClone(
            string instanceName,
            VikingOutfitPreset preset,
            Transform parent)
        {
            GameObject playerPrefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Player") : null;
            if (playerPrefab == null)
            {
                return null;
            }

            GameObject staging = EnsureStagingHolder();
            if (staging == null)
            {
                return null;
            }

            GameObject clone = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                clone = UnityEngine.Object.Instantiate(playerPrefab, Vector3.zero, Quaternion.identity, staging.transform);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (clone == null)
            {
                return null;
            }

            clone.name = instanceName;
            StripPlayerCloneInDependencyOrder(clone);

            VisEquipment visEq = clone.GetComponent<VisEquipment>() ?? clone.GetComponentInChildren<VisEquipment>(true);
            if (visEq != null)
            {
                visEq.m_nview = null;
                visEq.m_isPlayer = true;
                ApplyOutfitPreset(visEq, preset);
            }

            Animator animator = clone.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.fireEvents = false;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }

            // Detach and activate before calling UpdateVisuals() so attached armor/weapons bind cleanly
            // without triggering Player-parented VisEquipmentPatches suppression prematurely.
            clone.transform.SetParent(null, false);
            clone.SetActive(true);

            if (visEq != null)
            {
                visEq.UpdateVisuals();
            }

            if (parent != null)
            {
                clone.transform.SetParent(parent, false);
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = Vector3.one;
            }

            Transform headBone = ResolveHeadBone(clone, animator);

            var visual = new ClonedVikingVisual
            {
                Root = clone,
                Animator = animator,
                VisEquipment = visEq,
                HeadBone = headBone,
                IsRealPlayerMesh = true
            };

            if (animator != null)
            {
                EnsureAnimatorParams(visual);
            }

            return visual;
        }

        private static ClonedVikingVisual CreateFallbackVillagerVisual(string name, byte variantId, Transform parent)
        {
            GuessWhoNpcController.VillagerVisualRig fallbackRig = GuessWhoNpcController.CreateVillagerVisualRig(
                name,
                variantId,
                parent);

            return new ClonedVikingVisual
            {
                Root = fallbackRig != null ? fallbackRig.Root : null,
                Animator = null,
                VisEquipment = null,
                HeadBone = fallbackRig != null ? fallbackRig.HeadPivot : null,
                IsRealPlayerMesh = false,
                FallbackRig = fallbackRig,
                VariantId = variantId
            };
        }

        private static void StripPlayerCloneInDependencyOrder(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                SharedComponents.Clear();
                Stage1Gameplay.Clear();
                Stage2Bridges.Clear();
                Stage3NetView.Clear();
                Stage4Physics.Clear();

                root.GetComponentsInChildren(true, SharedComponents);
                for (int i = 0; i < SharedComponents.Count; i++)
                {
                    Component comp = SharedComponents[i];
                    if (comp == null)
                    {
                        continue;
                    }

                    // Pass 1: Gameplay / Character / AI brains
                    if (comp is Player ||
                        comp is PlayerController ||
                        comp is Humanoid ||
                        comp is MonsterAI ||
                        comp is BaseAI ||
                        comp is Character ||
                        comp is Skills ||
                        comp is Ragdoll)
                    {
                        Stage1Gameplay.Add(comp);
                    }
                    // Pass 2: Animation event / Footstep / Talker / Sync / Audio bridges
                    else if (comp is CharacterAnimEvent ||
                             comp is FootStep ||
                             comp is Talker ||
                             comp is ZSyncTransform ||
                             comp is ZSyncAnimation ||
                             comp is ImpactEffect ||
                             comp is Floating ||
                             comp is ZSFX ||
                             comp is AudioSource)
                    {
                        Stage2Bridges.Add(comp);
                    }
                    // Pass 3: Network identity (after all ZNetView dependents)
                    else if (comp is ZNetView)
                    {
                        Stage3NetView.Add(comp);
                    }
                    // Pass 4: Physics colliders & rigidbodies (Joints first via separate check below)
                    else if (comp is Joint || comp is Collider || comp is Rigidbody)
                    {
                        Stage4Physics.Add(comp);
                    }
                    // Explicitly KEEP: VisEquipment, Animator, LODGroup, SkinnedMeshRenderer, MeshRenderer, MeshFilter, Cloth
                }

                DestroyComponentsImmediate(Stage1Gameplay);
                DestroyComponentsImmediate(Stage2Bridges);
                DestroyComponentsImmediate(Stage3NetView);

                // Destroy Joints -> Colliders -> Rigidbodies cleanly.
                for (int i = 0; i < Stage4Physics.Count; i++)
                {
                    if (Stage4Physics[i] is Joint && Stage4Physics[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(Stage4Physics[i], false);
                    }
                }

                for (int i = 0; i < Stage4Physics.Count; i++)
                {
                    if (Stage4Physics[i] is Collider && Stage4Physics[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(Stage4Physics[i], false);
                    }
                }

                for (int i = 0; i < Stage4Physics.Count; i++)
                {
                    if (Stage4Physics[i] is Rigidbody && Stage4Physics[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(Stage4Physics[i], false);
                    }
                }
            }
            finally
            {
                SharedComponents.Clear();
                Stage1Gameplay.Clear();
                Stage2Bridges.Clear();
                Stage3NetView.Clear();
                Stage4Physics.Clear();
            }
        }

        private static void DestroyComponentsImmediate(List<Component> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Component comp = list[i];
                if (comp != null)
                {
                    UnityEngine.Object.DestroyImmediate(comp, false);
                }
            }
        }

        private static void ApplyOutfitPreset(VisEquipment visEq, VikingOutfitPreset preset)
        {
            if (visEq == null)
            {
                return;
            }

            visEq.m_nview = null;
            visEq.m_isPlayer = true;
            visEq.SetModel(preset.ModelIndex);
            visEq.SetSkinColor(preset.SkinColor);
            visEq.SetHairColor(preset.HairColor);
            visEq.SetChestItem(HashOrZero(preset.ChestItem));
            visEq.SetLegItem(HashOrZero(preset.LegItem));
            visEq.SetHelmetItem(HashOrZero(preset.HelmetItem));
            visEq.SetShoulderItem(HashOrZero(preset.ShoulderItem), preset.ShoulderVariant, 1);
            visEq.SetBeardItem(HashOrZero(preset.BeardItem));
            visEq.SetHairItem(HashOrZero(preset.HairItem));
            visEq.SetRightItem(HashOrZero(preset.RightItem), 1);
            visEq.SetLeftItem(HashOrZero(preset.LeftItem), preset.LeftVariant, 1);
        }

        private static int HashOrZero(string prefabName)
        {
            return string.IsNullOrEmpty(prefabName) ? 0 : prefabName.GetStableHashCode();
        }

        private static Transform ResolveHeadBone(GameObject clone, Animator animator)
        {
            if (animator != null)
            {
                try
                {
                    Transform bone = animator.GetBoneTransform(HumanBodyBones.Head);
                    if (bone != null)
                    {
                        return bone;
                    }
                }
                catch
                {
                    // Fall through to hierarchy lookup if rig is non-humanoid.
                }
            }

            if (clone != null)
            {
                Transform found = clone.transform.Find("Visual/Armature/Hips/Spine/Spine1/Spine2/Neck/Head");
                if (found != null)
                {
                    return found;
                }

                return clone.transform;
            }

            return null;
        }

        private static HashSet<int> EnsureAnimatorParams(ClonedVikingVisual rig)
        {
            if (rig.ValidAnimatorParams != null)
            {
                return rig.ValidAnimatorParams;
            }

            var set = new HashSet<int>();
            if (rig.Animator != null)
            {
                AnimatorControllerParameter[] parameters = rig.Animator.parameters;
                if (parameters != null)
                {
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        set.Add(parameters[i].nameHash);
                    }
                }
            }

            rig.ValidAnimatorParams = set;
            return set;
        }

        private static void TriggerEmote(ClonedVikingVisual rig, HashSet<int> validParams, string emoteTrigger)
        {
            if (rig == null || rig.Animator == null || string.IsNullOrWhiteSpace(emoteTrigger))
            {
                return;
            }

            string normalized = emoteTrigger.Trim();
            if (!EmoteHashCache.TryGetValue(normalized, out int hash))
            {
                string prefixed = normalized.StartsWith("emote_", StringComparison.OrdinalIgnoreCase)
                    ? normalized.ToLowerInvariant()
                    : "emote_" + normalized.ToLowerInvariant();
                hash = Animator.StringToHash(prefixed);
                EmoteHashCache[normalized] = hash;
                EmoteHashCache[prefixed] = hash;
            }

            if (!validParams.Contains(hash))
            {
                return;
            }

            if (hash == HashEmoteSit)
            {
                if (!string.Equals(rig.ActiveLoopEmote, "emote_sit", StringComparison.Ordinal))
                {
                    rig.Animator.SetBool(HashEmoteSit, true);
                    rig.ActiveLoopEmote = "emote_sit";
                }

                return;
            }

            if (!string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                ClearActiveLoopEmote(rig, validParams);
            }

            rig.Animator.SetTrigger(hash);
        }

        private static void ClearActiveLoopEmote(ClonedVikingVisual rig, HashSet<int> validParams)
        {
            if (rig == null || rig.Animator == null || string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                return;
            }

            if (EmoteHashCache.TryGetValue(rig.ActiveLoopEmote, out int loopHash) && validParams.Contains(loopHash))
            {
                rig.Animator.SetBool(loopHash, false);
            }

            if (validParams.Contains(HashEmoteStop))
            {
                rig.Animator.SetTrigger(HashEmoteStop);
            }

            rig.ActiveLoopEmote = string.Empty;
        }

        private static GameObject EnsureStagingHolder()
        {
            if (_stagingHolder == null)
            {
                _stagingHolder = new GameObject("PH_VikingCloneStaging");
                _stagingHolder.hideFlags = HideFlags.HideAndDontSave;
                _stagingHolder.SetActive(false);
            }

            if (_stagingHolder.activeSelf)
            {
                _stagingHolder.SetActive(false);
            }

            return _stagingHolder;
        }
    }
}
