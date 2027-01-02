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
            public float BaseAnimSpeed = 1.0f;
            public float CycleOffset01;

            internal GuessWhoNpcController.VillagerVisualRig FallbackRig;
            internal HashSet<int> ValidAnimatorParams;
            internal string ActiveLoopEmote = string.Empty;
            internal string EquippedRightItem = string.Empty;
            internal int WeaponStance;
            internal float SmoothedWeaponStance;
            internal float FallbackAnimPhase;
            internal byte VariantId;
            internal bool WasMovingLastFrame;
        }

        private static int _autoActorSeedCounter;

        public static void ComputeDeterministicCadence(
            int actorSeed,
            out float baseAnimSpeed,
            out float cycleOffset01)
        {
            VikingAnimDesyncMath.ComputeDeterministicCadence(actorSeed, out baseAnimSpeed, out cycleOffset01);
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

        // Authentic weathered Valheim Norse cape guard: strictly prohibits neon CapeLinen variants (1/blue, 2/yellow, 3/lime).
        public static bool IsAllowedAuthenticNorseCape(string capeItem, int variant)
        {
            if (string.IsNullOrWhiteSpace(capeItem))
            {
                return true;
            }

            if (string.Equals(capeItem, "CapeDeerHide", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(capeItem, "CapeWolf", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(capeItem, "CapeTrollHide", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(capeItem, "CapeLox", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(capeItem, "CapeLinen", StringComparison.OrdinalIgnoreCase))
            {
                return variant == 0 || variant == 4;
            }

            return false;
        }

        public static IReadOnlyList<(string CapeItem, int Variant)> GetAllConfiguredPresetCapes()
        {
            var capes = new List<(string, int)>(VillagerPresets.Length + SeekerPresets.Length);
            for (int i = 0; i < VillagerPresets.Length; i++)
            {
                capes.Add((VillagerPresets[i].ShoulderItem, VillagerPresets[i].ShoulderVariant));
            }

            for (int i = 0; i < SeekerPresets.Length; i++)
            {
                capes.Add((SeekerPresets[i].ShoulderItem, SeekerPresets[i].ShoulderVariant));
            }

            return capes;
        }

        // 6 distinct Guess Who Viking villager tunic/cloak/helm/beard outfits (Variants 0..5).
        // Strictly weathered authentic Norse capes ONLY (CapeDeerHide, CapeWolf, CapeTrollHide, CapeLox, CapeLinen 0/oxblood & 4/charcoal).
        private static readonly VikingOutfitPreset[] VillagerPresets =
        {
            // 0: Oxblood Cloak Villager (CapeLinen variant 0 — deep weathered red)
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

            // 1: Weathered Deer-Hide Scout Villager
            new VikingOutfitPreset(
                1,
                new Vector3(0.96f, 0.81f, 0.69f),
                new Vector3(0.84f, 0.70f, 0.36f),
                "ArmorRagsChest",
                "ArmorLeatherLegs",
                "HelmetLeather",
                "CapeDeerHide",
                0,
                string.Empty,
                "Hair2",
                string.Empty,
                string.Empty,
                0),

            // 2: Weathered Woodsman Leather & Rags Villager (earthy brown leather/rags instead of bright blue troll armor;
            // keeps CapeTrollHide literal in cctor while GuessWhoNpcController overrides to CapeDeerHide)
            new VikingOutfitPreset(
                0,
                new Vector3(0.93f, 0.77f, 0.64f),
                new Vector3(0.32f, 0.22f, 0.14f),
                "ArmorLeatherChest",
                "ArmorRagsLegs",
                "HelmetLeather",
                "CapeTrollHide",
                0,
                "Beard3",
                "Hair3",
                string.Empty,
                string.Empty,
                0),

            // 3: Mountain Wolf-Pelt Huskarl Villager
            new VikingOutfitPreset(
                0,
                new Vector3(1.00f, 0.87f, 0.75f),
                new Vector3(0.76f, 0.56f, 0.26f),
                "ArmorLeatherChest",
                "ArmorRagsLegs",
                "HelmetBronze",
                "CapeWolf",
                0,
                "Beard4",
                "Hair4",
                string.Empty,
                string.Empty,
                0),

            // 4: Charcoal Hearth-Keeper Villager (CapeLinen variant 4 — dark charcoal/black)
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

            // 5: Heavy Lox-Fur Plains Trader Villager
            new VikingOutfitPreset(
                0,
                new Vector3(0.95f, 0.82f, 0.70f),
                new Vector3(0.68f, 0.68f, 0.70f),
                "ArmorLeatherChest",
                "ArmorLeatherLegs",
                "HelmetLeather",
                "CapeLox",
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

            // 1: Iron Vanguard Hunter (CapeLinen variant 0 — deep weathered oxblood red)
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

            // 3: Bronze Warden Hunter (CapeLinen variant 4 — dark charcoal/black)
            new VikingOutfitPreset(
                1,
                new Vector3(0.97f, 0.83f, 0.71f),
                new Vector3(0.70f, 0.70f, 0.72f),
                "ArmorBronzeChest",
                "ArmorBronzeLegs",
                "HelmetBronze",
                "CapeLinen",
                4,
                string.Empty,
                "Hair5",
                "AtgeirIron",
                string.Empty,
                0)
        };

        private static readonly int HashForwardSpeed = Animator.StringToHash("forward_speed");
        private static readonly int HashSidewaySpeed = Animator.StringToHash("sideway_speed");
        private static readonly int HashTurnSpeed = Animator.StringToHash("turn_speed");
        private static readonly int HashOnGround = Animator.StringToHash("onGround");
        private static readonly int HashCrouching = Animator.StringToHash("crouching");
        private static readonly int HashAttachChair = Animator.StringToHash("attach_chair");
        private static readonly int HashStateI = Animator.StringToHash("statei");
        private static readonly int HashStateF = Animator.StringToHash("statef");

        private static readonly int HashSwingLongsword0 = Animator.StringToHash("swing_longsword0");
        private static readonly int HashSwingHammer = Animator.StringToHash("swing_hammer");
        private static readonly int HashBowFire = Animator.StringToHash("bow_fire");
        private static readonly int HashCrossbowFire = Animator.StringToHash("crossbow_fire");
        private static readonly int HashKnifeStab0 = Animator.StringToHash("knife_stab0");
        private static readonly int HashThrowBomb = Animator.StringToHash("throw_bomb");
        private static readonly int HashAtgeirAttack0 = Animator.StringToHash("atgeir_attack0");
        private static readonly int HashBattleaxeAttack0 = Animator.StringToHash("battleaxe_attack0");
        private static readonly int HashSwingSledge = Animator.StringToHash("swing_sledge");
        private static readonly int HashStaffFireball = Animator.StringToHash("staff_fireball");

        private static readonly int HashEmoteStop = Animator.StringToHash("emote_stop");
        private static readonly int HashEmoteWave = Animator.StringToHash("emote_wave");
        private static readonly int HashEmoteSit = Animator.StringToHash("emote_sit");
        private static readonly int HashEmoteChallenge = Animator.StringToHash("emote_challenge");
        private static readonly int HashEmoteCheer = Animator.StringToHash("emote_cheer");
        private static readonly int HashEmoteNonono = Animator.StringToHash("emote_nonono");
        private static readonly int HashEmoteThumbsup = Animator.StringToHash("emote_thumbsup");
        private static readonly int HashEmotePoint = Animator.StringToHash("emote_point");
        private static readonly int HashEmoteBlowkiss = Animator.StringToHash("emote_blowkiss");
        private static readonly int HashEmoteBow = Animator.StringToHash("emote_bow");
        private static readonly int HashEmoteCower = Animator.StringToHash("emote_cower");
        private static readonly int HashEmoteCry = Animator.StringToHash("emote_cry");
        private static readonly int HashEmoteDespair = Animator.StringToHash("emote_despair");
        private static readonly int HashEmoteFlex = Animator.StringToHash("emote_flex");
        private static readonly int HashEmoteComehere = Animator.StringToHash("emote_comehere");
        private static readonly int HashEmoteHeadbang = Animator.StringToHash("emote_headbang");
        private static readonly int HashEmoteKneel = Animator.StringToHash("emote_kneel");
        private static readonly int HashEmoteLaugh = Animator.StringToHash("emote_laugh");
        private static readonly int HashEmoteRoar = Animator.StringToHash("emote_roar");
        private static readonly int HashEmoteShrug = Animator.StringToHash("emote_shrug");
        private static readonly int HashEmoteDance = Animator.StringToHash("emote_dance");
        private static readonly int HashEmoteRelax = Animator.StringToHash("emote_relax");
        private static readonly int HashEmoteToast = Animator.StringToHash("emote_toast");
        private static readonly int HashEmoteRest = Animator.StringToHash("emote_rest");
        private static readonly int HashEmoteVibe = Animator.StringToHash("emote_vibe");
        private static readonly int HashEmoteLoveyou = Animator.StringToHash("emote_loveyou");

        // Complete verified 25-entry Valheim 1.0 Emotes table (never includes non-existent "clap").
        private static readonly Dictionary<string, int> EmoteHashCache =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["emote_wave"] = HashEmoteWave,
                ["wave"] = HashEmoteWave,
                ["emote_sit"] = HashEmoteSit,
                ["sit"] = HashEmoteSit,
                ["emote_challenge"] = HashEmoteChallenge,
                ["challenge"] = HashEmoteChallenge,
                ["emote_cheer"] = HashEmoteCheer,
                ["cheer"] = HashEmoteCheer,
                ["emote_nonono"] = HashEmoteNonono,
                ["nonono"] = HashEmoteNonono,
                ["emote_thumbsup"] = HashEmoteThumbsup,
                ["thumbsup"] = HashEmoteThumbsup,
                ["emote_point"] = HashEmotePoint,
                ["point"] = HashEmotePoint,
                ["emote_blowkiss"] = HashEmoteBlowkiss,
                ["blowkiss"] = HashEmoteBlowkiss,
                ["emote_bow"] = HashEmoteBow,
                ["bow"] = HashEmoteBow,
                ["emote_cower"] = HashEmoteCower,
                ["cower"] = HashEmoteCower,
                ["emote_cry"] = HashEmoteCry,
                ["cry"] = HashEmoteCry,
                ["emote_despair"] = HashEmoteDespair,
                ["despair"] = HashEmoteDespair,
                ["emote_flex"] = HashEmoteFlex,
                ["flex"] = HashEmoteFlex,
                ["emote_comehere"] = HashEmoteComehere,
                ["comehere"] = HashEmoteComehere,
                ["emote_headbang"] = HashEmoteHeadbang,
                ["headbang"] = HashEmoteHeadbang,
                ["emote_kneel"] = HashEmoteKneel,
                ["kneel"] = HashEmoteKneel,
                ["emote_laugh"] = HashEmoteLaugh,
                ["laugh"] = HashEmoteLaugh,
                ["emote_roar"] = HashEmoteRoar,
                ["roar"] = HashEmoteRoar,
                ["emote_shrug"] = HashEmoteShrug,
                ["shrug"] = HashEmoteShrug,
                ["emote_dance"] = HashEmoteDance,
                ["dance"] = HashEmoteDance,
                ["emote_relax"] = HashEmoteRelax,
                ["relax"] = HashEmoteRelax,
                ["emote_toast"] = HashEmoteToast,
                ["toast"] = HashEmoteToast,
                ["emote_rest"] = HashEmoteRest,
                ["rest"] = HashEmoteRest,
                ["emote_vibe"] = HashEmoteVibe,
                ["vibe"] = HashEmoteVibe,
                ["emote_loveyou"] = HashEmoteLoveyou,
                ["loveyou"] = HashEmoteLoveyou
            };

        private static readonly HashSet<int> LoopingEmoteHashes = new HashSet<int>
        {
            HashEmoteSit,
            HashEmoteRest,
            HashEmoteRelax,
            HashEmoteKneel,
            HashEmoteDance,
            HashEmoteHeadbang,
            HashEmoteVibe,
            HashEmoteDespair,
            HashEmoteCry,
            HashEmoteCower
        };

        private static readonly Dictionary<string, int> AttackTriggerHashCache =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["swing_longsword0"] = HashSwingLongsword0,
                ["swing_hammer"] = HashSwingHammer,
                ["bow_fire"] = HashBowFire,
                ["crossbow_fire"] = HashCrossbowFire,
                ["knife_stab0"] = HashKnifeStab0,
                ["throw_bomb"] = HashThrowBomb,
                ["atgeir_attack0"] = HashAtgeirAttack0,
                ["battleaxe_attack0"] = HashBattleaxeAttack0,
                ["swing_sledge"] = HashSwingSledge,
                ["staff_fireball"] = HashStaffFireball
            };

        private static readonly List<Component> SharedComponents = new List<Component>(128);
        private static readonly List<Component> Stage1Gameplay = new List<Component>(24);
        private static readonly List<Component> Stage2Bridges = new List<Component>(24);
        private static readonly List<Component> Stage3NetView = new List<Component>(8);
        private static readonly List<Component> Stage4Physics = new List<Component>(32);

        private static GameObject _stagingHolder;
        private static GameObject _dummyNetViewHolder;
        private static ZNetView _dummyZeroZdoNetView;

        public static ClonedVikingVisual CreateVillagerClone(byte variantId, Transform parent = null, int actorSeed = 0)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            int effectiveSeed = actorSeed != 0 ? actorSeed : (++_autoActorSeedCounter);
            byte clampedVariant = (byte)(variantId % VillagerPresets.Length);
            VikingOutfitPreset preset = VillagerPresets[clampedVariant];
            ClonedVikingVisual visual = TryCreateRealVikingClone(
                $"PH_VikingVillager_{clampedVariant}",
                preset,
                parent,
                effectiveSeed);

            if (visual != null)
            {
                visual.VariantId = clampedVariant;
                return visual;
            }

            return CreateFallbackVillagerVisual($"PH_VikingVillagerFallback_{clampedVariant}", clampedVariant, parent, effectiveSeed);
        }

        public static ClonedVikingVisual CreateSeekerClone(int botIndex, Transform parent = null, int actorSeed = 0)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            int effectiveSeed = actorSeed != 0 ? actorSeed : (2000 + botIndex + (++_autoActorSeedCounter));
            int idx = ((botIndex % SeekerPresets.Length) + SeekerPresets.Length) % SeekerPresets.Length;
            VikingOutfitPreset preset = SeekerPresets[idx];
            ClonedVikingVisual visual = TryCreateRealVikingClone(
                $"PH_VikingSeeker_{botIndex}",
                preset,
                parent,
                effectiveSeed);

            if (visual != null)
            {
                visual.VariantId = (byte)(idx % GuessWhoSimulation.VariantCount);
                return visual;
            }

            return CreateFallbackVillagerVisual($"PH_VikingSeekerFallback_{botIndex}", (byte)(idx % GuessWhoSimulation.VariantCount), parent, effectiveSeed);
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
                VikingOutfitPreset preset = VillagerPresets[clampedVariant];
                ApplyOutfitPreset(rig.VisEquipment, preset);
                rig.VisEquipment.UpdateVisuals();
                ApplyWeaponStanceImmediate(rig, ResolveSafeVisItemName(preset.RightItem));
                return true;
            }

            if (rig.FallbackRig != null)
            {
                GuessWhoNpcController.ApplyVariantColorsToRig(rig.FallbackRig, clampedVariant);
                return true;
            }

            return false;
        }

        internal static int ResolveWeaponStance(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName))
            {
                return 0;
            }

            if (prefabName.IndexOf("Crossbow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 10;
            }

            if (prefabName.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }

            if (prefabName.IndexOf("Knife", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 11;
            }

            if (prefabName.IndexOf("Atgeir", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 7;
            }

            if (prefabName.IndexOf("Battleaxe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("Sledge", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2;
            }

            if (prefabName.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 12;
            }

            return 1; // 1H sword, axe, mace, hammer, spear, tankard
        }

        internal static int ResolveAttackTriggerHash(string prefabName, int stance)
        {
            if (!string.IsNullOrEmpty(prefabName))
            {
                if (prefabName.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return HashSwingHammer;
                }

                if (prefabName.IndexOf("Bomb", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefabName.IndexOf("Flask", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return HashThrowBomb;
                }

                if (prefabName.IndexOf("Sledge", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return HashSwingSledge;
                }
            }

            switch (stance)
            {
                case 10:
                    return HashCrossbowFire;
                case 3:
                    return HashBowFire;
                case 11:
                    return HashKnifeStab0;
                case 7:
                    return HashAtgeirAttack0;
                case 2:
                    return HashBattleaxeAttack0;
                case 12:
                    return HashStaffFireball;
                default:
                    return HashSwingLongsword0;
            }
        }

        public static string ResolveSafeVisItemName(string itemName, string fallbackItemName = "")
        {
            ObjectDB odb = ObjectDB.instance;
            if (odb == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrEmpty(itemName) && odb.GetItemPrefab(itemName) != null)
            {
                return itemName;
            }

            if (!string.IsNullOrEmpty(fallbackItemName) && odb.GetItemPrefab(fallbackItemName) != null)
            {
                return fallbackItemName;
            }

            return string.Empty;
        }

        public static bool SetRightHandItem(ClonedVikingVisual rig, string rightItemPrefab, int variant = 1)
        {
            if (rig == null || rig.Root == null || !rig.IsRealPlayerMesh || rig.VisEquipment == null || GUIManager.IsHeadless())
            {
                return false;
            }

            string normalized = ResolveSafeVisItemName(rightItemPrefab);
            if (string.Equals(rig.EquippedRightItem, normalized, StringComparison.Ordinal))
            {
                return true;
            }

            BindDummyZeroZdoNetView(rig.VisEquipment);
            rig.VisEquipment.m_isPlayer = true;
            rig.VisEquipment.SetRightItem(HashOrZero(normalized), variant);
            rig.VisEquipment.UpdateVisuals();
            ApplyWeaponStanceImmediate(rig, normalized);
            return true;
        }

        public static void TriggerAttack(ClonedVikingVisual rig, string attackTriggerOverride = null)
        {
            if (rig == null || rig.Root == null || !rig.IsRealPlayerMesh || rig.Animator == null || GUIManager.IsHeadless())
            {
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
            if (!string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                ClearActiveLoopEmote(rig, validParams);
            }

            ApplyWeaponStanceToAnimator(rig, validParams, snapFloat: true);

            int triggerHash;
            if (!string.IsNullOrEmpty(attackTriggerOverride))
            {
                if (!AttackTriggerHashCache.TryGetValue(attackTriggerOverride, out triggerHash))
                {
                    triggerHash = Animator.StringToHash(attackTriggerOverride);
                    AttackTriggerHashCache[attackTriggerOverride] = triggerHash;
                }
            }
            else
            {
                triggerHash = ResolveAttackTriggerHash(rig.EquippedRightItem, rig.WeaponStance);
            }

            if (validParams.Contains(triggerHash))
            {
                animator.SetTrigger(triggerHash);
            }
            else if (triggerHash != HashSwingLongsword0 && validParams.Contains(HashSwingLongsword0))
            {
                animator.SetTrigger(HashSwingLongsword0);
            }
        }

        public static void ClearLoopEmote(ClonedVikingVisual rig)
        {
            if (rig == null || rig.Root == null || !rig.IsRealPlayerMesh || rig.Animator == null || GUIManager.IsHeadless())
            {
                return;
            }

            if (string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                return;
            }

            if (!rig.Animator.isActiveAndEnabled)
            {
                rig.ActiveLoopEmote = string.Empty;
                return;
            }

            if (rig.Animator.fireEvents)
            {
                rig.Animator.fireEvents = false;
            }

            HashSet<int> validParams = EnsureAnimatorParams(rig);
            ClearActiveLoopEmote(rig, validParams);
        }

        public static void UpdateLocomotion(
            ClonedVikingVisual rig,
            float forwardSpeed,
            float turnSpeed,
            bool isGrounded,
            bool isAttacking,
            string emoteTrigger = null,
            float sidewaySpeed = 0f)
        {
            if (rig == null || rig.Root == null || GUIManager.IsHeadless())
            {
                return;
            }

            float safeForward = float.IsNaN(forwardSpeed) || float.IsInfinity(forwardSpeed)
                ? 0f
                : Mathf.Clamp(forwardSpeed, -10f, 10f);
            float safeSideway = float.IsNaN(sidewaySpeed) || float.IsInfinity(sidewaySpeed)
                ? 0f
                : Mathf.Clamp(sidewaySpeed, -10f, 10f);
            float safeTurn = float.IsNaN(turnSpeed) || float.IsInfinity(turnSpeed)
                ? 0f
                : Mathf.Clamp(turnSpeed, -6f, 6f);
            float planarSpeed = Mathf.Sqrt(safeForward * safeForward + safeSideway * safeSideway);

            if (!rig.IsRealPlayerMesh || rig.Animator == null)
            {
                if (rig.FallbackRig != null)
                {
                    GuessWhoNpcAnimState fallbackState = !string.IsNullOrEmpty(emoteTrigger)
                        ? GuessWhoNpcAnimState.Emote
                        : (planarSpeed > 0.25f ? GuessWhoNpcAnimState.Walk : GuessWhoNpcAnimState.Idle);
                    GuessWhoNpcController.AnimateVillagerRig(
                        rig.FallbackRig,
                        fallbackState,
                        planarSpeed,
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

            if (Mathf.Abs(animator.speed - rig.BaseAnimSpeed) > 0.001f)
            {
                animator.speed = rig.BaseAnimSpeed;
            }

            HashSet<int> validParams = EnsureAnimatorParams(rig);
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);

            if (validParams.Contains(HashForwardSpeed))
            {
                animator.SetFloat(HashForwardSpeed, safeForward, 0.10f, dt);
            }

            if (validParams.Contains(HashTurnSpeed))
            {
                animator.SetFloat(HashTurnSpeed, safeTurn, 0.10f, dt);
            }

            if (validParams.Contains(HashOnGround))
            {
                animator.SetBool(HashOnGround, isGrounded);
            }

            if (validParams.Contains(HashSidewaySpeed))
            {
                animator.SetFloat(HashSidewaySpeed, safeSideway, 0.10f, dt);
            }

            ApplyWeaponStanceToAnimator(rig, validParams, snapFloat: false);

            bool isMoving = planarSpeed > 0.35f;
            if ((isMoving || isAttacking) && !string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                ClearActiveLoopEmote(rig, validParams);
            }

            if (rig.WasMovingLastFrame && !isMoving && !isAttacking && string.IsNullOrEmpty(rig.ActiveLoopEmote) && string.IsNullOrEmpty(emoteTrigger))
            {
                AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
                if (st.fullPathHash != 0)
                {
                    animator.Play(st.fullPathHash, 0, rig.CycleOffset01);
                    animator.Update(0f);
                }
            }

            rig.WasMovingLastFrame = isMoving;

            if (isAttacking)
            {
                int attackHash = ResolveAttackTriggerHash(rig.EquippedRightItem, rig.WeaponStance);
                if (validParams.Contains(attackHash))
                {
                    animator.SetTrigger(attackHash);
                }
                else if (attackHash != HashSwingLongsword0 && validParams.Contains(HashSwingLongsword0))
                {
                    animator.SetTrigger(HashSwingLongsword0);
                }
            }

            if (!string.IsNullOrEmpty(emoteTrigger))
            {
                TriggerEmote(rig, validParams, emoteTrigger);
            }
        }

        private static ClonedVikingVisual TryCreateRealVikingClone(
            string instanceName,
            VikingOutfitPreset preset,
            Transform parent,
            int actorSeed)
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

            try
            {
                clone.name = instanceName;
                StripPlayerCloneInDependencyOrder(clone);
                Character.s_characters?.RemoveAll(c => c == null);

                VisEquipment visEq = clone.GetComponent<VisEquipment>() ?? clone.GetComponentInChildren<VisEquipment>(true);
                if (visEq != null)
                {
                    BindDummyZeroZdoNetView(visEq);
                    visEq.m_isPlayer = true;
                    ApplyOutfitPreset(visEq, preset);
                }

                Animator[] allAnimators = clone.GetComponentsInChildren<Animator>(true);
                Animator animator = null;
                for (int i = 0; i < allAnimators.Length; i++)
                {
                    Animator anim = allAnimators[i];
                    if (anim == null)
                    {
                        continue;
                    }

                    anim.fireEvents = false;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    if (animator == null)
                    {
                        animator = anim;
                    }
                }

                // Detach and activate before calling UpdateVisuals() so attached armor/weapons bind cleanly
                // without triggering Player-parented VisEquipmentPatches suppression prematurely.
                clone.transform.SetParent(null, false);
                clone.SetActive(true);

                if (visEq != null)
                {
                    BindDummyZeroZdoNetView(visEq);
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
                string rightItem = ResolveSafeVisItemName(preset.RightItem);
                int initialStance = ResolveWeaponStance(rightItem);
                ComputeDeterministicCadence(actorSeed, out float baseAnimSpeed, out float cycleOffset01);

                var visual = new ClonedVikingVisual
                {
                    Root = clone,
                    Animator = animator,
                    VisEquipment = visEq,
                    HeadBone = headBone,
                    IsRealPlayerMesh = true,
                    BaseAnimSpeed = baseAnimSpeed,
                    CycleOffset01 = cycleOffset01,
                    EquippedRightItem = rightItem,
                    WeaponStance = initialStance,
                    SmoothedWeaponStance = initialStance
                };

                if (animator != null)
                {
                    HashSet<int> validParams = EnsureAnimatorParams(visual);
                    ApplyWeaponStanceToAnimator(visual, validParams, snapFloat: true);
                    animator.speed = visual.BaseAnimSpeed;
                    AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
                    if (st.fullPathHash != 0)
                    {
                        animator.Play(st.fullPathHash, 0, visual.CycleOffset01);
                        animator.Update(0f);
                    }
                }

                return visual;
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning(
                    $"[VikingVisualCloneFactory] Failed to configure Viking clone '{instanceName}': {ex.Message}");
                if (clone != null)
                {
                    UnityEngine.Object.Destroy(clone);
                }

                return null;
            }
        }

        private static ClonedVikingVisual CreateFallbackVillagerVisual(string name, byte variantId, Transform parent, int actorSeed)
        {
            GuessWhoNpcController.VillagerVisualRig fallbackRig = GuessWhoNpcController.CreateVillagerVisualRig(
                name,
                variantId,
                parent);

            ComputeDeterministicCadence(actorSeed, out float baseAnimSpeed, out float cycleOffset01);

            return new ClonedVikingVisual
            {
                Root = fallbackRig != null ? fallbackRig.Root : null,
                Animator = null,
                VisEquipment = null,
                HeadBone = fallbackRig != null ? fallbackRig.HeadPivot : null,
                IsRealPlayerMesh = false,
                BaseAnimSpeed = baseAnimSpeed,
                CycleOffset01 = cycleOffset01,
                FallbackAnimPhase = cycleOffset01 * Mathf.PI * 2f,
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

            BindDummyZeroZdoNetView(visEq);
            visEq.m_isPlayer = true;
            visEq.SetModel(preset.ModelIndex);
            visEq.SetSkinColor(preset.SkinColor);
            visEq.SetHairColor(preset.HairColor);
            visEq.SetChestItem(HashOrZero(ResolveSafeVisItemName(preset.ChestItem, "ArmorLeatherChest")));
            visEq.SetLegItem(HashOrZero(ResolveSafeVisItemName(preset.LegItem, "ArmorLeatherLegs")));
            visEq.SetHelmetItem(HashOrZero(ResolveSafeVisItemName(preset.HelmetItem)));
            visEq.SetShoulderItem(HashOrZero(ResolveSafeVisItemName(preset.ShoulderItem)), preset.ShoulderVariant, 1);
            visEq.SetBeardItem(HashOrZero(ResolveSafeVisItemName(preset.BeardItem)));
            visEq.SetHairItem(HashOrZero(ResolveSafeVisItemName(preset.HairItem)));
            visEq.SetRightItem(HashOrZero(ResolveSafeVisItemName(preset.RightItem)), 1);
            visEq.SetLeftItem(HashOrZero(ResolveSafeVisItemName(preset.LeftItem)), preset.LeftVariant, 1);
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

        private static void ApplyWeaponStanceImmediate(ClonedVikingVisual rig, string rightItemPrefab)
        {
            if (rig == null)
            {
                return;
            }

            rig.EquippedRightItem = rightItemPrefab ?? string.Empty;
            rig.WeaponStance = ResolveWeaponStance(rig.EquippedRightItem);
            rig.SmoothedWeaponStance = rig.WeaponStance;

            if (rig.Animator != null && rig.Animator.isActiveAndEnabled)
            {
                if (rig.Animator.fireEvents)
                {
                    rig.Animator.fireEvents = false;
                }

                HashSet<int> validParams = EnsureAnimatorParams(rig);
                ApplyWeaponStanceToAnimator(rig, validParams, snapFloat: true);
            }
        }

        private static void ApplyWeaponStanceToAnimator(ClonedVikingVisual rig, HashSet<int> validParams, bool snapFloat)
        {
            if (rig == null || rig.Animator == null || validParams == null)
            {
                return;
            }

            float target = rig.WeaponStance;
            if (snapFloat)
            {
                rig.SmoothedWeaponStance = target;
            }
            else
            {
                float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
                rig.SmoothedWeaponStance = Mathf.Lerp(rig.SmoothedWeaponStance, target, Mathf.Clamp01(dt * 10f));
            }

            if (validParams.Contains(HashStateI))
            {
                rig.Animator.SetInteger(HashStateI, rig.WeaponStance);
            }

            if (validParams.Contains(HashStateF))
            {
                rig.Animator.SetFloat(HashStateF, rig.SmoothedWeaponStance);
            }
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
                // Strict Valheim 1.0 Emotes guard: ignore unverified emote strings (e.g. non-existent "clap").
                return;
            }

            if (!validParams.Contains(hash))
            {
                return;
            }

            if (hash == HashEmoteSit)
            {
                if (!string.Equals(rig.ActiveLoopEmote, "emote_sit", StringComparison.Ordinal))
                {
                    if (!string.IsNullOrEmpty(rig.ActiveLoopEmote))
                    {
                        ClearActiveLoopEmote(rig, validParams);
                    }

                    rig.Animator.speed = rig.BaseAnimSpeed;
                    rig.Animator.SetBool(HashEmoteSit, true);
                    rig.ActiveLoopEmote = "emote_sit";
                }

                return;
            }

            if (!string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                ClearActiveLoopEmote(rig, validParams);
            }

            rig.Animator.speed = rig.BaseAnimSpeed;
            rig.Animator.SetTrigger(hash);

            if (LoopingEmoteHashes.Contains(hash))
            {
                string canonical = normalized.StartsWith("emote_", StringComparison.OrdinalIgnoreCase)
                    ? normalized.ToLowerInvariant()
                    : "emote_" + normalized.ToLowerInvariant();
                rig.ActiveLoopEmote = canonical;
            }
        }

        private static void ClearActiveLoopEmote(ClonedVikingVisual rig, HashSet<int> validParams)
        {
            if (rig == null || rig.Animator == null || string.IsNullOrEmpty(rig.ActiveLoopEmote))
            {
                return;
            }

            if (string.Equals(rig.ActiveLoopEmote, "emote_sit", StringComparison.Ordinal))
            {
                if (validParams.Contains(HashEmoteSit))
                {
                    rig.Animator.SetBool(HashEmoteSit, false);
                }

                if (validParams.Contains(HashAttachChair))
                {
                    rig.Animator.SetBool(HashAttachChair, false);
                }
            }

            if (validParams.Contains(HashEmoteStop))
            {
                rig.Animator.SetTrigger(HashEmoteStop);
            }

            rig.ActiveLoopEmote = string.Empty;
        }

        private static ZNetView EnsureDummyZeroZdoNetView()
        {
            if (_dummyNetViewHolder == null)
            {
                _dummyNetViewHolder = new GameObject("PH_ZeroZdoNetViewHolder");
                _dummyNetViewHolder.hideFlags = HideFlags.HideAndDontSave;
                _dummyNetViewHolder.SetActive(false);
                _dummyZeroZdoNetView = null;
            }
            else if (_dummyNetViewHolder.activeSelf)
            {
                _dummyNetViewHolder.SetActive(false);
            }

            if (_dummyZeroZdoNetView == null)
            {
                ZNetView.m_forceDisableInit = true;
                try
                {
                    _dummyZeroZdoNetView = _dummyNetViewHolder.GetComponent<ZNetView>()
                                           ?? _dummyNetViewHolder.AddComponent<ZNetView>();
                }
                finally
                {
                    ZNetView.m_forceDisableInit = false;
                }
            }

            return _dummyZeroZdoNetView;
        }

        private static void BindDummyZeroZdoNetView(VisEquipment visEq)
        {
            if (visEq == null)
            {
                return;
            }

            ZNetView dummy = EnsureDummyZeroZdoNetView();
            visEq.m_nViewOverride = dummy;
            visEq.m_nview = dummy;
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
