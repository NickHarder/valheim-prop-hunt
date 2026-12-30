using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.UI
{
    public enum PropHuntAbilityIcon
    {
        Disguise = 0,
        FreezeLock = 1,
        Taunt = 2,
        DecoyClone = 3,
        MirageSwap = 4,
        SmokePuff = 5,
        EchoRecon = 6,
        AnkleBiter = 7,
        ForsakenSurge = 8
    }

    public enum PropHuntRadarLegendIcon
    {
        PlayerHider = 0,
        Seeker = 1,
        StormRing = 2,
        BifrostPortal = 3,
        MeadFermenter = 4,
        WardBell = 5,
        ReconMunin = 6
    }

    public enum PropHuntIconCategory
    {
        Ability = 0,
        MatchMode = 1,
        SeekerKit = 2,
        SeekerUtility = 3,
        RadarLegend = 4
    }

    public readonly struct PropHuntIconDescriptor
    {
        public string Key { get; }
        public int CellIndex { get; }
        public PropHuntIconCategory Category { get; }
        public string DisplayName { get; }

        public PropHuntIconDescriptor(
            string key,
            int cellIndex,
            PropHuntIconCategory category,
            string displayName)
        {
            Key = key;
            CellIndex = cellIndex;
            Category = category;
            DisplayName = displayName;
        }
    }

    /// <summary>
    /// Procedural 4x-SSAA 64x64 SDF/vector Sprite atlas for Prop Hunt uGUI panels.
    /// Strictly gated behind <see cref="GUIManager.IsHeadless"/> so dedicated servers allocate
    /// zero GPU textures or sprites, and never mutates vanilla <c>ItemData.m_shared.m_icons</c>.
    /// </summary>
    public static class PropHuntIconAtlas
    {
        public const int IconSizePx = 64;
        public const int SsaaFactor = 4;
        public const int AtlasGridColumns = 8;
        public const int AtlasGridRows = 8;
        public const int AtlasTextureSizePx = IconSizePx * AtlasGridColumns; // 512x512

        public const int AbilityIconCount = 9;
        public const int MatchModeIconCount = 12;
        public const int SeekerKitIconCount = 4;
        public const int SeekerUtilityIconCount = 2;
        public const int RadarLegendIconCount = 7;
        public const int TotalIconCount =
            AbilityIconCount +
            MatchModeIconCount +
            SeekerKitIconCount +
            SeekerUtilityIconCount +
            RadarLegendIconCount; // 34

        // Canonical icon keys (34 total)
        public const string KeyAbilityDisguise = "ability_disguise";
        public const string KeyAbilityFreezeLock = "ability_freeze_lock";
        public const string KeyAbilityTaunt = "ability_taunt";
        public const string KeyAbilityDecoyClone = "ability_decoy_clone";
        public const string KeyAbilityMirageSwap = "ability_mirage_swap";
        public const string KeyAbilitySmokePuff = "ability_smoke_puff";
        public const string KeyAbilityEchoRecon = "ability_echo_recon";
        public const string KeyAbilityAnkleBiter = "ability_ankle_biter";
        public const string KeyAbilityForsakenSurge = "ability_forsaken_surge";

        public const string KeyModeStandard = "mode_standard";
        public const string KeyModePracticeHider = "mode_practice_hider";
        public const string KeyModePracticeSeeker = "mode_practice_seeker";
        public const string KeyModeInfected = "mode_infected";
        public const string KeyModePropRoulette = "mode_prop_roulette";
        public const string KeyModeDoppelganger = "mode_doppelganger";
        public const string KeyModeTagSwap = "mode_tag_swap";
        public const string KeyModeFreezeTag = "mode_freeze_tag";
        public const string KeyModeHunterRevenge = "mode_hunter_revenge";
        public const string KeyModeStormRoyale = "mode_storm_royale";
        public const string KeyModeWispHunt = "mode_wisp_hunt";
        public const string KeyModeGuessWho = "mode_guess_who";

        public const string KeyKitScoutBlade = "kit_scout_blade";
        public const string KeyKitWardenSword = "kit_warden_sword";
        public const string KeyKitBreakerMace = "kit_breaker_mace";
        public const string KeyKitSweeperPolearm = "kit_sweeper_polearm";

        public const string KeyUtilFrostTagBow = "util_frost_tag_bow";
        public const string KeyUtilHarpoonTether = "util_harpoon_tether";

        public const string KeyRadarHider = "radar_hider";
        public const string KeyRadarSeeker = "radar_seeker";
        public const string KeyRadarStormRing = "radar_storm_ring";
        public const string KeyRadarBifrostPortal = "radar_bifrost_portal";
        public const string KeyRadarMeadFermenter = "radar_mead_fermenter";
        public const string KeyRadarWardBell = "radar_ward_bell";
        public const string KeyRadarReconMunin = "radar_recon_munin";

        private static readonly PropHuntIconDescriptor[] CatalogEntries =
        {
            // 9 Ability Pills (0..8)
            new PropHuntIconDescriptor(KeyAbilityDisguise, 0, PropHuntIconCategory.Ability, "Disguise / Copy"),
            new PropHuntIconDescriptor(KeyAbilityFreezeLock, 1, PropHuntIconCategory.Ability, "Freeze Lock"),
            new PropHuntIconDescriptor(KeyAbilityTaunt, 2, PropHuntIconCategory.Ability, "Taunt"),
            new PropHuntIconDescriptor(KeyAbilityDecoyClone, 3, PropHuntIconCategory.Ability, "Decoy Clone"),
            new PropHuntIconDescriptor(KeyAbilityMirageSwap, 4, PropHuntIconCategory.Ability, "Mirage Swap"),
            new PropHuntIconDescriptor(KeyAbilitySmokePuff, 5, PropHuntIconCategory.Ability, "Smoke Puff"),
            new PropHuntIconDescriptor(KeyAbilityEchoRecon, 6, PropHuntIconCategory.Ability, "Echo Recon"),
            new PropHuntIconDescriptor(KeyAbilityAnkleBiter, 7, PropHuntIconCategory.Ability, "Ankle-Biter Tackle"),
            new PropHuntIconDescriptor(KeyAbilityForsakenSurge, 8, PropHuntIconCategory.Ability, "Forsaken Surge"),

            // 12 MatchMode Crest Badges (9..20)
            new PropHuntIconDescriptor(KeyModeStandard, 9, PropHuntIconCategory.MatchMode, "Standard"),
            new PropHuntIconDescriptor(KeyModePracticeHider, 10, PropHuntIconCategory.MatchMode, "Hider Practice"),
            new PropHuntIconDescriptor(KeyModePracticeSeeker, 11, PropHuntIconCategory.MatchMode, "Seeker Practice"),
            new PropHuntIconDescriptor(KeyModeInfected, 12, PropHuntIconCategory.MatchMode, "Infected"),
            new PropHuntIconDescriptor(KeyModePropRoulette, 13, PropHuntIconCategory.MatchMode, "Prop Roulette"),
            new PropHuntIconDescriptor(KeyModeDoppelganger, 14, PropHuntIconCategory.MatchMode, "Doppelganger"),
            new PropHuntIconDescriptor(KeyModeTagSwap, 15, PropHuntIconCategory.MatchMode, "Tag Swap"),
            new PropHuntIconDescriptor(KeyModeFreezeTag, 16, PropHuntIconCategory.MatchMode, "Freeze Tag"),
            new PropHuntIconDescriptor(KeyModeHunterRevenge, 17, PropHuntIconCategory.MatchMode, "Hunter Revenge"),
            new PropHuntIconDescriptor(KeyModeStormRoyale, 18, PropHuntIconCategory.MatchMode, "Odin's Storm"),
            new PropHuntIconDescriptor(KeyModeWispHunt, 19, PropHuntIconCategory.MatchMode, "Wisplight Hunt"),
            new PropHuntIconDescriptor(KeyModeGuessWho, 20, PropHuntIconCategory.MatchMode, "Guess Who"),

            // 4 Seeker Kit Icons (21..24)
            new PropHuntIconDescriptor(KeyKitScoutBlade, 21, PropHuntIconCategory.SeekerKit, "Scout Blade"),
            new PropHuntIconDescriptor(KeyKitWardenSword, 22, PropHuntIconCategory.SeekerKit, "Warden Sword"),
            new PropHuntIconDescriptor(KeyKitBreakerMace, 23, PropHuntIconCategory.SeekerKit, "Breaker Mace"),
            new PropHuntIconDescriptor(KeyKitSweeperPolearm, 24, PropHuntIconCategory.SeekerKit, "Sweeper Polearm"),

            // 2 Seeker Utility Icons (25..26)
            new PropHuntIconDescriptor(KeyUtilFrostTagBow, 25, PropHuntIconCategory.SeekerUtility, "Frost Tag Bow"),
            new PropHuntIconDescriptor(KeyUtilHarpoonTether, 26, PropHuntIconCategory.SeekerUtility, "Harpoon Tether"),

            // 7 Radar Legend Icons (27..33)
            new PropHuntIconDescriptor(KeyRadarHider, 27, PropHuntIconCategory.RadarLegend, "Player / Hider"),
            new PropHuntIconDescriptor(KeyRadarSeeker, 28, PropHuntIconCategory.RadarLegend, "Seeker"),
            new PropHuntIconDescriptor(KeyRadarStormRing, 29, PropHuntIconCategory.RadarLegend, "Storm Ring"),
            new PropHuntIconDescriptor(KeyRadarBifrostPortal, 30, PropHuntIconCategory.RadarLegend, "Bifrost Portal"),
            new PropHuntIconDescriptor(KeyRadarMeadFermenter, 31, PropHuntIconCategory.RadarLegend, "Mead Fermenter"),
            new PropHuntIconDescriptor(KeyRadarWardBell, 32, PropHuntIconCategory.RadarLegend, "Ward Bell"),
            new PropHuntIconDescriptor(KeyRadarReconMunin, 33, PropHuntIconCategory.RadarLegend, "Recon / Munin")
        };

        private static readonly Dictionary<string, int> KeyToCellIndex = BuildKeyLookup();
        private static readonly IReadOnlyList<PropHuntIconDescriptor> ReadOnlyCatalog = Array.AsReadOnly(CatalogEntries);
        private static readonly IReadOnlyList<string> ReadOnlyKeys = BuildKeyList();

        private static Texture2D _atlasTexture;
        private static Sprite[] _spritesByCell;
        private static bool _initialized;

        public static IReadOnlyList<PropHuntIconDescriptor> Catalog => ReadOnlyCatalog;
        public static IReadOnlyList<string> AllIconKeys => ReadOnlyKeys;
        public static bool IsInitialized => _initialized && _atlasTexture != null;

        public static int GetIconKeyCount()
        {
            return CatalogEntries.Length;
        }

        public static bool HasIconKey(string key)
        {
            return !string.IsNullOrEmpty(key) && KeyToCellIndex.ContainsKey(key);
        }

        public static string GetAbilityKey(PropHuntAbilityIcon ability)
        {
            switch (ability)
            {
                case PropHuntAbilityIcon.Disguise:
                    return KeyAbilityDisguise;
                case PropHuntAbilityIcon.FreezeLock:
                    return KeyAbilityFreezeLock;
                case PropHuntAbilityIcon.Taunt:
                    return KeyAbilityTaunt;
                case PropHuntAbilityIcon.DecoyClone:
                    return KeyAbilityDecoyClone;
                case PropHuntAbilityIcon.MirageSwap:
                    return KeyAbilityMirageSwap;
                case PropHuntAbilityIcon.SmokePuff:
                    return KeyAbilitySmokePuff;
                case PropHuntAbilityIcon.EchoRecon:
                    return KeyAbilityEchoRecon;
                case PropHuntAbilityIcon.AnkleBiter:
                    return KeyAbilityAnkleBiter;
                case PropHuntAbilityIcon.ForsakenSurge:
                    return KeyAbilityForsakenSurge;
                default:
                    return KeyAbilityDisguise;
            }
        }

        public static string GetModeKey(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.Standard:
                    return KeyModeStandard;
                case MatchMode.PracticeHider:
                    return KeyModePracticeHider;
                case MatchMode.PracticeSeeker:
                    return KeyModePracticeSeeker;
                case MatchMode.Infected:
                    return KeyModeInfected;
                case MatchMode.PropRoulette:
                    return KeyModePropRoulette;
                case MatchMode.Doppelganger:
                    return KeyModeDoppelganger;
                case MatchMode.TagSwap:
                    return KeyModeTagSwap;
                case MatchMode.FreezeTag:
                    return KeyModeFreezeTag;
                case MatchMode.HunterRevenge:
                    return KeyModeHunterRevenge;
                case MatchMode.StormRoyale:
                    return KeyModeStormRoyale;
                case MatchMode.WispHunt:
                    return KeyModeWispHunt;
                case MatchMode.GuessWho:
                    return KeyModeGuessWho;
                default:
                    return KeyModeStandard;
            }
        }

        public static string GetKitKey(SeekerLoadoutClass kit)
        {
            switch (kit)
            {
                case SeekerLoadoutClass.ScoutBlade:
                    return KeyKitScoutBlade;
                case SeekerLoadoutClass.WardenSword:
                    return KeyKitWardenSword;
                case SeekerLoadoutClass.BreakerMace:
                    return KeyKitBreakerMace;
                case SeekerLoadoutClass.SweeperPolearm:
                    return KeyKitSweeperPolearm;
                default:
                    return KeyKitWardenSword;
            }
        }

        public static string GetUtilityKey(SeekerUtilityType utility)
        {
            return utility == SeekerUtilityType.HarpoonTether
                ? KeyUtilHarpoonTether
                : KeyUtilFrostTagBow;
        }

        public static string GetRadarLegendKey(PropHuntRadarLegendIcon legend)
        {
            switch (legend)
            {
                case PropHuntRadarLegendIcon.PlayerHider:
                    return KeyRadarHider;
                case PropHuntRadarLegendIcon.Seeker:
                    return KeyRadarSeeker;
                case PropHuntRadarLegendIcon.StormRing:
                    return KeyRadarStormRing;
                case PropHuntRadarLegendIcon.BifrostPortal:
                    return KeyRadarBifrostPortal;
                case PropHuntRadarLegendIcon.MeadFermenter:
                    return KeyRadarMeadFermenter;
                case PropHuntRadarLegendIcon.WardBell:
                    return KeyRadarWardBell;
                case PropHuntRadarLegendIcon.ReconMunin:
                    return KeyRadarReconMunin;
                default:
                    return KeyRadarHider;
            }
        }

        public static void EnsureInitialized()
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            if (_initialized && _atlasTexture != null && _spritesByCell != null)
            {
                return;
            }

            BuildAtlas();
        }

        public static Sprite GetSprite(string key)
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            if (string.IsNullOrEmpty(key) || !KeyToCellIndex.TryGetValue(key, out int cellIndex))
            {
                return null;
            }

            EnsureInitialized();
            if (_spritesByCell == null || cellIndex < 0 || cellIndex >= _spritesByCell.Length)
            {
                return null;
            }

            return _spritesByCell[cellIndex];
        }

        public static Sprite GetAbilitySprite(PropHuntAbilityIcon ability)
        {
            return GetSprite(GetAbilityKey(ability));
        }

        public static Sprite GetModeSprite(MatchMode mode)
        {
            return GetSprite(GetModeKey(mode));
        }

        public static Sprite GetKitSprite(SeekerLoadoutClass kit)
        {
            return GetSprite(GetKitKey(kit));
        }

        public static Sprite GetUtilitySprite(SeekerUtilityType utility)
        {
            return GetSprite(GetUtilityKey(utility));
        }

        public static Sprite GetRadarLegendSprite(PropHuntRadarLegendIcon legend)
        {
            return GetSprite(GetRadarLegendKey(legend));
        }

        public static void Dispose()
        {
            if (_spritesByCell != null)
            {
                for (int i = 0; i < _spritesByCell.Length; i++)
                {
                    if (_spritesByCell[i] != null)
                    {
                        UnityEngine.Object.Destroy(_spritesByCell[i]);
                        _spritesByCell[i] = null;
                    }
                }

                _spritesByCell = null;
            }

            if (_atlasTexture != null)
            {
                UnityEngine.Object.Destroy(_atlasTexture);
                _atlasTexture = null;
            }

            _initialized = false;
        }

        private static void BuildAtlas()
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            Dispose();

            var pixels = new Color32[AtlasTextureSizePx * AtlasTextureSizePx];
            for (int i = 0; i < CatalogEntries.Length; i++)
            {
                int cell = CatalogEntries[i].CellIndex;
                int col = cell % AtlasGridColumns;
                int row = cell / AtlasGridColumns;
                int originX = col * IconSizePx;
                int originY = row * IconSizePx;
                RasterizeCellSsaa4x(pixels, originX, originY, cell);
            }

            _atlasTexture = new Texture2D(AtlasTextureSizePx, AtlasTextureSizePx, TextureFormat.RGBA32, false)
            {
                name = "ValheimPropHunt_IconAtlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            _atlasTexture.SetPixels32(pixels);
            _atlasTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            _spritesByCell = new Sprite[CatalogEntries.Length];
            var pivot = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < CatalogEntries.Length; i++)
            {
                int cell = CatalogEntries[i].CellIndex;
                int col = cell % AtlasGridColumns;
                int row = cell / AtlasGridColumns;
                var rect = new Rect(col * IconSizePx, row * IconSizePx, IconSizePx, IconSizePx);
                Sprite sprite = Sprite.Create(_atlasTexture, rect, pivot, 100f, 0u, SpriteMeshType.FullRect);
                sprite.name = "PHIcon_" + CatalogEntries[i].Key;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                _spritesByCell[cell] = sprite;
            }

            _initialized = true;
        }

        private static Dictionary<string, int> BuildKeyLookup()
        {
            var dict = new Dictionary<string, int>(CatalogEntries.Length, StringComparer.Ordinal);
            for (int i = 0; i < CatalogEntries.Length; i++)
            {
                dict[CatalogEntries[i].Key] = CatalogEntries[i].CellIndex;
            }

            return dict;
        }

        private static IReadOnlyList<string> BuildKeyList()
        {
            var keys = new string[CatalogEntries.Length];
            for (int i = 0; i < CatalogEntries.Length; i++)
            {
                keys[i] = CatalogEntries[i].Key;
            }

            return Array.AsReadOnly(keys);
        }

        private static void RasterizeCellSsaa4x(Color32[] atlasPixels, int originX, int originY, int cellIndex)
        {
            const float invSamples = 1f / (SsaaFactor * SsaaFactor);
            const float invSize = 1f / IconSizePx;

            for (int py = 0; py < IconSizePx; py++)
            {
                int atlasRowOffset = (originY + py) * AtlasTextureSizePx + originX;
                for (int px = 0; px < IconSizePx; px++)
                {
                    float accR = 0f;
                    float accG = 0f;
                    float accB = 0f;
                    float accA = 0f;

                    for (int sy = 0; sy < SsaaFactor; sy++)
                    {
                        float fy = ((py + (sy + 0.5f) * 0.25f) * invSize) * 2f - 1f;
                        for (int sx = 0; sx < SsaaFactor; sx++)
                        {
                            float fx = ((px + (sx + 0.5f) * 0.25f) * invSize) * 2f - 1f;
                            SampleIcon(cellIndex, fx, fy, out float sr, out float sg, out float sb, out float sa);
                            accR += sr * sa;
                            accG += sg * sa;
                            accB += sb * sa;
                            accA += sa;
                        }
                    }

                    float outA = accA * invSamples;
                    if (outA <= 0.0005f)
                    {
                        atlasPixels[atlasRowOffset + px] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        float invA = 1f / (accA > 1e-5f ? accA : 1f);
                        byte r = ToByte(accR * invA);
                        byte g = ToByte(accG * invA);
                        byte b = ToByte(accB * invA);
                        byte a = ToByte(outA);
                        atlasPixels[atlasRowOffset + px] = new Color32(r, g, b, a);
                    }
                }
            }
        }

        private static void SampleIcon(
            int cellIndex,
            float x,
            float y,
            out float r,
            out float g,
            out float b,
            out float a)
        {
            r = 0f;
            g = 0f;
            b = 0f;
            a = 0f;

            // Radar legend icons use circular dark-bezel medallions; all other icons use rounded Nordic badges.
            bool isRadar = cellIndex >= 27;
            GetRimColor(cellIndex, out float rimR, out float rimG, out float rimB);

            float badgeSd = isRadar
                ? SdCircle(x, y, 0f, 0f, 0.90f)
                : SdRoundedBox(x, y, 0f, 0f, 0.88f, 0.88f, 0.22f);

            float outerCov = Cov(badgeSd);
            if (outerCov <= 0f)
            {
                return;
            }

            // Deep Nordic slate backdrop with subtle vertical sheen
            float grad = Clamp01(0.55f + y * 0.35f - (x * x + y * y) * 0.15f);
            float bgR = 0.07f + grad * 0.08f;
            float bgG = 0.09f + grad * 0.10f;
            float bgB = 0.13f + grad * 0.13f;

            // Subtle inner glow tinted by icon accent color
            float centerGlow = Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 0.95f) * 0.18f;
            bgR += rimR * centerGlow;
            bgG += rimG * centerGlow;
            bgB += rimB * centerGlow;

            BlendOver(ref r, ref g, ref b, ref a, bgR, bgG, bgB, outerCov * 0.96f);

            // Crisp metallic accent rim
            float rimBand = isRadar
                ? Cov(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.84f)) - 0.055f)
                : Cov(Mathf.Abs(SdRoundedBox(x, y, 0f, 0f, 0.83f, 0.83f, 0.19f)) - 0.050f);
            if (rimBand > 0f)
            {
                float bevel = 0.78f + 0.28f * Clamp01(y * 0.65f + 0.5f);
                BlendOver(ref r, ref g, ref b, ref a, rimR * bevel, rimG * bevel, rimB * bevel, rimBand);
            }

            // Foreground SDF glyph
            SampleGlyph(cellIndex, x, y, ref r, ref g, ref b, ref a);
        }

        private static void GetRimColor(int cellIndex, out float r, out float g, out float b)
        {
            switch (cellIndex)
            {
                // Ability Pills
                case 0: r = 0.28f; g = 0.84f; b = 0.56f; return; // Disguise emerald
                case 1: r = 0.96f; g = 0.78f; b = 0.28f; return; // Freeze Lock gold
                case 2: r = 1.00f; g = 0.58f; b = 0.22f; return; // Taunt amber
                case 3: r = 0.42f; g = 0.78f; b = 1.00f; return; // Decoy cyan
                case 4: r = 0.36f; g = 0.92f; b = 1.00f; return; // Mirage Bifrost cyan
                case 5: r = 0.74f; g = 0.82f; b = 0.90f; return; // Smoke silver
                case 6: r = 1.00f; g = 0.88f; b = 0.30f; return; // Echo Recon gold
                case 7: r = 0.96f; g = 0.36f; b = 0.28f; return; // Ankle-Biter crimson
                case 8: r = 1.00f; g = 0.82f; b = 0.22f; return; // Forsaken Surge gold

                // MatchMode Badges
                case 9: r = 0.92f; g = 0.72f; b = 0.32f; return;  // Standard
                case 10: r = 0.36f; g = 0.86f; b = 0.52f; return; // PracticeHider
                case 11: r = 0.94f; g = 0.44f; b = 0.32f; return; // PracticeSeeker
                case 12: r = 0.40f; g = 0.94f; b = 0.36f; return; // Infected
                case 13: r = 0.96f; g = 0.62f; b = 0.22f; return; // PropRoulette
                case 14: r = 0.76f; g = 0.48f; b = 0.98f; return; // Doppelganger
                case 15: r = 0.34f; g = 0.82f; b = 0.96f; return; // TagSwap
                case 16: r = 0.44f; g = 0.88f; b = 1.00f; return; // FreezeTag
                case 17: r = 0.96f; g = 0.34f; b = 0.26f; return; // HunterRevenge
                case 18: r = 0.42f; g = 0.70f; b = 1.00f; return; // StormRoyale
                case 19: r = 0.34f; g = 0.96f; b = 0.92f; return; // WispHunt
                case 20: r = 0.94f; g = 0.76f; b = 0.34f; return; // GuessWho

                // Seeker Kits & Utilities
                case 21: r = 0.48f; g = 0.88f; b = 0.72f; return; // ScoutBlade
                case 22: r = 0.82f; g = 0.86f; b = 0.94f; return; // WardenSword
                case 23: r = 0.94f; g = 0.52f; b = 0.28f; return; // BreakerMace
                case 24: r = 0.96f; g = 0.78f; b = 0.34f; return; // SweeperPolearm
                case 25: r = 0.46f; g = 0.88f; b = 1.00f; return; // FrostTagBow
                case 26: r = 0.40f; g = 0.76f; b = 0.90f; return; // HarpoonTether

                // Radar Legend
                case 27: r = 0.28f; g = 0.93f; b = 0.45f; return; // Hider green
                case 28: r = 1.00f; g = 0.40f; b = 0.28f; return; // Seeker red
                case 29: r = 0.26f; g = 0.88f; b = 1.00f; return; // Storm cyan
                case 30: r = 0.76f; g = 0.38f; b = 1.00f; return; // Portal purple
                case 31: r = 1.00f; g = 0.72f; b = 0.20f; return; // Mead amber
                case 32: r = 1.00f; g = 0.88f; b = 0.30f; return; // Ward Bell gold
                case 33: r = 1.00f; g = 0.56f; b = 0.22f; return; // Recon / Munin orange-gold
                default: r = 0.85f; g = 0.78f; b = 0.52f; return;
            }
        }

        private static void SampleGlyph(
            int cellIndex,
            float x,
            float y,
            ref float r,
            ref float g,
            ref float b,
            ref float a)
        {
            switch (cellIndex)
            {
                case 0: // [G] Disguise / Copy — Oak barrel + morph sparkle
                    DrawBarrel(x, y - 0.04f, 0.38f, 0.44f, ref r, ref g, ref b, ref a);
                    DrawStar4(x + 0.34f, y + 0.34f, 0.24f, 0.36f, 0.98f, 0.68f, ref r, ref g, ref b, ref a);
                    DrawStar4(x - 0.38f, y + 0.26f, 0.14f, 1.00f, 0.92f, 0.45f, ref r, ref g, ref b, ref a);
                    return;

                case 1: // [F] Freeze Lock — Golden padlock
                {
                    float shackle = Mathf.Abs(SdCircle(x, y, 0f, 0.20f, 0.25f)) - 0.075f;
                    shackle = Mathf.Max(shackle, -y + 0.14f);
                    Fill(shackle, 0.84f, 0.88f, 0.95f, ref r, ref g, ref b, ref a);
                    float body = SdRoundedBox(x, y, 0f, -0.18f, 0.38f, 0.32f, 0.08f);
                    Fill(body, 0.96f, 0.76f, 0.24f, ref r, ref g, ref b, ref a);
                    float keyhole = Mathf.Min(
                        SdCircle(x, y, 0f, -0.11f, 0.085f),
                        SdSegment(x, y, 0f, -0.12f, 0f, -0.32f, 0.048f));
                    Fill(keyhole, 0.14f, 0.11f, 0.08f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 2: // [T] Taunt — Nordic warhorn + soundwaves
                {
                    float horn = Mathf.Min(
                        SdSegment(x, y, -0.44f, -0.26f, 0.06f, 0.16f, 0.08f + Clamp01((x + 0.44f) * 0.9f) * 0.13f),
                        SdCircle(x, y, 0.06f, 0.18f, 0.18f));
                    Fill(horn, 0.94f, 0.74f, 0.34f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.26f, -0.12f, -0.10f, 0.06f, 0.035f), 0.35f, 0.24f, 0.12f, ref r, ref g, ref b, ref a);
                    float w1 = Mathf.Max(Mathf.Abs(SdCircle(x, y, 0.10f, 0.14f, 0.32f)) - 0.035f, -x + 0.16f);
                    float w2 = Mathf.Max(Mathf.Abs(SdCircle(x, y, 0.10f, 0.14f, 0.48f)) - 0.035f, -x + 0.24f);
                    Fill(Mathf.Min(w1, w2), 1.00f, 0.88f, 0.42f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 3: // [X] Decoy Clone — Twin Viking silhouettes
                    DrawVikingSilhouette(x - 0.22f, y + 0.02f, 0.78f, 0.36f, 0.74f, 0.96f, 0.65f, ref r, ref g, ref b, ref a);
                    DrawVikingSilhouette(x + 0.20f, y - 0.04f, 0.86f, 0.88f, 0.94f, 1.00f, 1.00f, ref r, ref g, ref b, ref a);
                    return;

                case 4: // [Alt+X] Mirage Swap — Twin Bifrost swap arrows
                {
                    float topShaft = SdSegment(x, y, -0.44f, 0.22f, 0.30f, 0.22f, 0.07f);
                    float topHead = SdTriangle(x, y, 0.50f, 0.22f, 0.18f, 0.44f, 0.18f, 0.00f);
                    Fill(Mathf.Min(topShaft, topHead), 0.32f, 0.94f, 1.00f, ref r, ref g, ref b, ref a);

                    float botShaft = SdSegment(x, y, 0.44f, -0.22f, -0.30f, -0.22f, 0.07f);
                    float botHead = SdTriangle(x, y, -0.50f, -0.22f, -0.18f, 0.00f, -0.18f, -0.44f);
                    Fill(Mathf.Min(botShaft, botHead), 1.00f, 0.82f, 0.32f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 5: // [C] Smoke Puff — Billowing smoke cloud
                {
                    float cloud = SdCircle(x, y, -0.28f, -0.06f, 0.26f);
                    cloud = Mathf.Min(cloud, SdCircle(x, y, 0.02f, 0.14f, 0.32f));
                    cloud = Mathf.Min(cloud, SdCircle(x, y, 0.30f, -0.02f, 0.25f));
                    cloud = Mathf.Min(cloud, SdCircle(x, y, 0.00f, -0.16f, 0.26f));
                    Fill(cloud, 0.78f, 0.86f, 0.94f, ref r, ref g, ref b, ref a);
                    float puffHi = Mathf.Min(SdCircle(x, y, -0.04f, 0.18f, 0.18f), SdCircle(x, y, 0.20f, 0.04f, 0.14f));
                    Fill(puffHi, 0.95f, 0.98f, 1.00f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 6: // [R] Echo Recon — Sonar rings + directional ping
                {
                    float r1 = Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.52f)) - 0.045f;
                    float r2 = Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.30f)) - 0.045f;
                    Fill(Mathf.Min(r1, r2), 1.00f, 0.88f, 0.32f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, 0f, 0f, 0.38f, 0.38f, 0.04f), 0.45f, 0.96f, 1.00f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, 0f, 0.10f), 1.00f, 0.96f, 0.75f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0.30f, 0.30f, 0.09f), 1.00f, 0.42f, 0.28f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 7: // [K] Ankle-Biter Tackle — Lunging armored boot + impact burst
                {
                    float leg = SdRoundedBox(x, y, -0.14f, 0.18f, 0.16f, 0.30f, 0.06f);
                    float foot = SdRoundedBox(x, y, 0.06f, -0.18f, 0.36f, 0.16f, 0.08f);
                    Fill(Mathf.Min(leg, foot), 0.90f, 0.56f, 0.28f, ref r, ref g, ref b, ref a);
                    float speed1 = SdSegment(x, y, -0.56f, 0.08f, -0.36f, 0.08f, 0.035f);
                    float speed2 = SdSegment(x, y, -0.54f, -0.16f, -0.34f, -0.16f, 0.035f);
                    Fill(Mathf.Min(speed1, speed2), 1.00f, 0.84f, 0.36f, ref r, ref g, ref b, ref a);
                    DrawStar4(x + 0.44f, y - 0.18f, 0.18f, 1.00f, 0.38f, 0.26f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 8: // [U] Forsaken Surge — Golden Nordic lightning bolt
                {
                    float b1 = SdTriangle(x, y, 0.14f, 0.58f, -0.34f, -0.04f, 0.06f, -0.04f);
                    float b2 = SdTriangle(x, y, -0.12f, -0.58f, 0.36f, 0.04f, -0.06f, 0.04f);
                    float bolt = Mathf.Min(b1, b2);
                    Fill(bolt - 0.04f, 1.00f, 0.62f, 0.16f, ref r, ref g, ref b, ref a);
                    Fill(bolt, 1.00f, 0.94f, 0.42f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 9: // Mode: Standard — Oak barrel + magnifying glass
                {
                    DrawBarrel(x - 0.12f, y - 0.04f, 0.30f, 0.38f, ref r, ref g, ref b, ref a);
                    float lensRing = Mathf.Abs(SdCircle(x, y, 0.20f, 0.14f, 0.22f)) - 0.055f;
                    float handle = SdSegment(x, y, 0.36f, -0.02f, 0.54f, -0.24f, 0.055f);
                    Fill(SdCircle(x, y, 0.20f, 0.14f, 0.18f), 0.38f, 0.86f, 1.00f, 0.45f, ref r, ref g, ref b, ref a);
                    Fill(Mathf.Min(lensRing, handle), 0.96f, 0.82f, 0.42f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 10: // Mode: PracticeHider — Prop crate + compass star
                    DrawBarrel(x - 0.10f, y - 0.06f, 0.30f, 0.34f, ref r, ref g, ref b, ref a);
                    DrawStar4(x + 0.26f, y + 0.24f, 0.28f, 0.42f, 0.96f, 0.62f, ref r, ref g, ref b, ref a);
                    return;

                case 11: // Mode: PracticeSeeker — Bullseye target
                {
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.50f)) - 0.06f, 0.96f, 0.36f, 0.28f, ref r, ref g, ref b, ref a);
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.28f)) - 0.06f, 0.96f, 0.94f, 0.90f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, 0f, 0.11f), 0.98f, 0.32f, 0.26f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 12: // Mode: Infected — Bio-rune skull
                {
                    float cranium = SdCircle(x, y, 0f, 0.14f, 0.34f);
                    float jaw = SdRoundedBox(x, y, 0f, -0.22f, 0.20f, 0.16f, 0.06f);
                    Fill(Mathf.Min(cranium, jaw), 0.48f, 0.96f, 0.42f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, -0.13f, 0.14f, 0.09f), 0.08f, 0.16f, 0.10f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0.13f, 0.14f, 0.09f), 0.08f, 0.16f, 0.10f, ref r, ref g, ref b, ref a);
                    Fill(SdTriangle(x, y, 0f, 0.00f, -0.06f, -0.10f, 0.06f, -0.10f), 0.08f, 0.16f, 0.10f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 13: // Mode: PropRoulette — Spinning wheel + pointer
                {
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, -0.04f, 0.44f)) - 0.08f, 0.98f, 0.68f, 0.24f, ref r, ref g, ref b, ref a);
                    float spokes = Mathf.Min(
                        SdSegment(x, y, -0.38f, -0.04f, 0.38f, -0.04f, 0.04f),
                        SdSegment(x, y, 0f, -0.42f, 0f, 0.34f, 0.04f));
                    spokes = Mathf.Min(spokes, SdSegment(x, y, -0.28f, -0.32f, 0.28f, 0.24f, 0.035f));
                    spokes = Mathf.Min(spokes, SdSegment(x, y, -0.28f, 0.24f, 0.28f, -0.32f, 0.035f));
                    Fill(spokes, 0.92f, 0.86f, 0.72f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, -0.04f, 0.11f), 1.00f, 0.88f, 0.36f, ref r, ref g, ref b, ref a);
                    Fill(SdTriangle(x, y, 0f, 0.34f, -0.14f, 0.60f, 0.14f, 0.60f), 0.98f, 0.34f, 0.28f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 14: // Mode: Doppelganger — Mirrored twin masks
                {
                    float m1 = SdRoundedBox(x + 0.18f, y - 0.04f, 0f, 0f, 0.22f, 0.32f, 0.12f);
                    Fill(m1, 0.72f, 0.44f, 0.96f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, -0.24f, 0.10f, 0.055f), 0.12f, 0.08f, 0.18f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, -0.10f, 0.10f, 0.055f), 0.12f, 0.08f, 0.18f, ref r, ref g, ref b, ref a);

                    float m2 = SdRoundedBox(x - 0.18f, y + 0.04f, 0f, 0f, 0.22f, 0.32f, 0.12f);
                    Fill(m2, 0.96f, 0.86f, 0.56f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0.11f, -0.00f, 0.055f), 0.16f, 0.12f, 0.08f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0.25f, -0.00f, 0.055f), 0.16f, 0.12f, 0.08f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 15: // Mode: TagSwap — Circular chase arrows
                {
                    float topArc = Mathf.Max(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.40f)) - 0.07f, -y + 0.04f);
                    float topArrow = SdTriangle(x, y, 0.44f, 0.02f, 0.22f, 0.24f, 0.54f, 0.26f);
                    Fill(Mathf.Min(topArc, topArrow), 0.36f, 0.88f, 1.00f, ref r, ref g, ref b, ref a);

                    float botArc = Mathf.Max(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.40f)) - 0.07f, y + 0.04f);
                    float botArrow = SdTriangle(x, y, -0.44f, -0.02f, -0.22f, -0.24f, -0.54f, -0.26f);
                    Fill(Mathf.Min(botArc, botArrow), 1.00f, 0.72f, 0.26f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 16: // Mode: FreezeTag — 6-point frost crystal
                {
                    float s1 = SdSegment(x, y, 0f, -0.52f, 0f, 0.52f, 0.055f);
                    float s2 = SdSegment(x, y, -0.45f, -0.26f, 0.45f, 0.26f, 0.055f);
                    float s3 = SdSegment(x, y, -0.45f, 0.26f, 0.45f, -0.26f, 0.055f);
                    float hex = SdCircle(x, y, 0f, 0f, 0.16f);
                    Fill(Mathf.Min(Mathf.Min(s1, s2), Mathf.Min(s3, hex)), 0.56f, 0.94f, 1.00f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, 0f, 0.07f), 0.95f, 0.99f, 1.00f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 17: // Mode: HunterRevenge — Crossed blazing axes
                {
                    float h1 = SdSegment(x, y, -0.46f, -0.46f, 0.42f, 0.42f, 0.055f);
                    float h2 = SdSegment(x, y, 0.46f, -0.46f, -0.42f, 0.42f, 0.055f);
                    Fill(Mathf.Min(h1, h2), 0.68f, 0.46f, 0.24f, ref r, ref g, ref b, ref a);
                    float b1 = SdTriangle(x, y, 0.18f, 0.48f, 0.52f, 0.18f, 0.16f, 0.16f);
                    float b2 = SdTriangle(x, y, -0.18f, 0.48f, -0.52f, 0.18f, -0.16f, 0.16f);
                    Fill(Mathf.Min(b1, b2), 1.00f, 0.42f, 0.26f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 18: // Mode: StormRoyale — Shrinking storm ring + lightning
                {
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.50f)) - 0.06f, 0.36f, 0.78f, 1.00f, ref r, ref g, ref b, ref a);
                    float bolt = Mathf.Min(
                        SdTriangle(x, y, 0.10f, 0.36f, -0.22f, -0.02f, 0.04f, -0.02f),
                        SdTriangle(x, y, -0.10f, -0.36f, 0.22f, 0.02f, -0.04f, 0.02f));
                    Fill(bolt, 1.00f, 0.90f, 0.38f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 19: // Mode: WispHunt — Glowing cyan wisp orb + halo
                {
                    Fill(SdCircle(x, y, 0f, 0f, 0.46f), 0.18f, 0.72f, 0.84f, 0.35f, ref r, ref g, ref b, ref a);
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.36f)) - 0.035f, 0.44f, 0.96f, 1.00f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, 0f, 0.20f), 0.56f, 0.98f, 1.00f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0.04f, 0.05f, 0.10f), 0.95f, 1.00f, 1.00f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 20: // Mode: GuessWho — Hooded villager + '?' mark
                {
                    DrawVikingSilhouette(x - 0.14f, y - 0.04f, 0.86f, 0.86f, 0.76f, 0.52f, 1.00f, ref r, ref g, ref b, ref a);
                    float qArc = Mathf.Max(Mathf.Abs(SdCircle(x, y, 0.30f, 0.26f, 0.14f)) - 0.045f, -y + 0.14f);
                    float qStem = SdSegment(x, y, 0.36f, 0.16f, 0.28f, -0.02f, 0.042f);
                    float qDot = SdCircle(x, y, 0.28f, -0.18f, 0.055f);
                    Fill(Mathf.Min(Mathf.Min(qArc, qStem), qDot), 1.00f, 0.88f, 0.36f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 21: // Kit: ScoutBlade — Sleek diagonal chitin dagger
                {
                    float blade = SdTriangle(x, y, 0.48f, 0.48f, -0.06f, 0.14f, 0.14f, -0.06f);
                    Fill(blade, 0.62f, 0.94f, 0.84f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.12f, 0.12f, 0.12f, -0.12f, 0.045f), 0.96f, 0.78f, 0.34f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.06f, -0.06f, -0.42f, -0.42f, 0.06f), 0.62f, 0.42f, 0.22f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 22: // Kit: WardenSword — Classic Nordic longsword
                {
                    float blade = Mathf.Min(
                        SdSegment(x, y, -0.08f, -0.08f, 0.42f, 0.42f, 0.085f),
                        SdTriangle(x, y, 0.56f, 0.56f, 0.32f, 0.46f, 0.46f, 0.32f));
                    Fill(blade, 0.86f, 0.92f, 0.98f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.26f, 0.06f, 0.06f, -0.26f, 0.055f), 0.96f, 0.78f, 0.32f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.14f, -0.14f, -0.44f, -0.44f, 0.055f), 0.58f, 0.36f, 0.18f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, -0.48f, -0.48f, 0.08f), 0.96f, 0.78f, 0.32f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 23: // Kit: BreakerMace — Heavy spiked iron mace
                {
                    Fill(SdSegment(x, y, -0.46f, -0.46f, 0.14f, 0.14f, 0.06f), 0.64f, 0.42f, 0.20f, ref r, ref g, ref b, ref a);
                    float head = SdCircle(x, y, 0.24f, 0.24f, 0.22f);
                    head = Mathf.Min(head, SdTriangle(x, y, 0.24f, 0.58f, 0.16f, 0.38f, 0.32f, 0.38f));
                    head = Mathf.Min(head, SdTriangle(x, y, 0.58f, 0.24f, 0.38f, 0.16f, 0.38f, 0.32f));
                    head = Mathf.Min(head, SdTriangle(x, y, 0.52f, 0.52f, 0.34f, 0.40f, 0.40f, 0.34f));
                    head = Mathf.Min(head, SdTriangle(x, y, -0.04f, 0.42f, 0.10f, 0.34f, 0.14f, 0.24f));
                    head = Mathf.Min(head, SdTriangle(x, y, 0.42f, -0.04f, 0.34f, 0.10f, 0.24f, 0.14f));
                    Fill(head, 0.82f, 0.86f, 0.92f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 24: // Kit: SweeperPolearm — Long iron atgeir + spin arc
                {
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.52f)) - 0.03f, 1.00f, 0.82f, 0.34f, 0.55f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.50f, -0.50f, 0.24f, 0.24f, 0.048f), 0.70f, 0.48f, 0.24f, ref r, ref g, ref b, ref a);
                    float blade = SdTriangle(x, y, 0.54f, 0.54f, 0.08f, 0.28f, 0.32f, 0.06f);
                    Fill(blade, 0.88f, 0.93f, 0.98f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 25: // Utility: FrostTagBow — Recurve bow + icy arrow
                {
                    float bowArc = Mathf.Max(Mathf.Abs(SdCircle(x, y, -0.34f, 0f, 0.52f)) - 0.055f, -x - 0.18f);
                    Fill(bowArc, 0.78f, 0.54f, 0.26f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.18f, -0.48f, -0.18f, 0.48f, 0.024f), 0.88f, 0.92f, 0.96f, ref r, ref g, ref b, ref a);
                    Fill(SdSegment(x, y, -0.36f, 0f, 0.38f, 0f, 0.042f), 0.52f, 0.94f, 1.00f, ref r, ref g, ref b, ref a);
                    Fill(SdTriangle(x, y, 0.56f, 0f, 0.30f, 0.16f, 0.30f, -0.16f), 0.72f, 0.97f, 1.00f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 26: // Utility: HarpoonTether — Barbed spear + rope coil
                {
                    Fill(SdSegment(x, y, -0.48f, -0.48f, 0.34f, 0.34f, 0.048f), 0.76f, 0.62f, 0.38f, ref r, ref g, ref b, ref a);
                    float head = SdTriangle(x, y, 0.54f, 0.54f, 0.14f, 0.34f, 0.34f, 0.14f);
                    float barb = SdSegment(x, y, 0.32f, 0.32f, 0.08f, 0.42f, 0.04f);
                    Fill(Mathf.Min(head, barb), 0.56f, 0.90f, 0.98f, ref r, ref g, ref b, ref a);
                    Fill(Mathf.Abs(SdCircle(x, y, -0.26f, 0.24f, 0.16f)) - 0.038f, 0.90f, 0.76f, 0.48f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 27: // Radar Legend: Player / Hider — Emerald ally dot
                    Fill(SdCircle(x, y, 0f, 0f, 0.42f), 0.28f, 0.94f, 0.46f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, -0.10f, 0.12f, 0.14f), 0.76f, 1.00f, 0.82f, ref r, ref g, ref b, ref a);
                    return;

                case 28: // Radar Legend: Seeker — Crimson chevron
                {
                    float chev = SdTriangle(x, y, 0f, 0.50f, -0.42f, -0.34f, 0.42f, -0.34f);
                    float notch = SdTriangle(x, y, 0f, -0.04f, -0.24f, -0.40f, 0.24f, -0.40f);
                    Fill(Mathf.Max(chev, -notch), 1.00f, 0.40f, 0.28f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 29: // Radar Legend: Storm Ring — Glowing safe ring
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.46f)) - 0.09f, 0.26f, 0.88f, 1.00f, ref r, ref g, ref b, ref a);
                    return;

                case 30: // Radar Legend: Bifrost Portal — Purple vortex
                    Fill(SdCircle(x, y, 0f, 0f, 0.46f), 0.76f, 0.36f, 1.00f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, 0f, 0.22f), 0.94f, 0.80f, 1.00f, ref r, ref g, ref b, ref a);
                    return;

                case 31: // Radar Legend: Mead Fermenter — Amber foaming tankard
                {
                    Fill(SdRoundedBox(x, y, -0.04f, -0.06f, 0.28f, 0.34f, 0.07f), 1.00f, 0.72f, 0.20f, ref r, ref g, ref b, ref a);
                    float handle = Mathf.Abs(SdCircle(x, y, 0.28f, -0.06f, 0.14f)) - 0.045f;
                    Fill(Mathf.Max(handle, -x + 0.22f), 0.94f, 0.68f, 0.22f, ref r, ref g, ref b, ref a);
                    float foam = Mathf.Min(SdCircle(x, y, -0.14f, 0.30f, 0.14f), SdCircle(x, y, 0.08f, 0.32f, 0.15f));
                    Fill(foam, 1.00f, 0.96f, 0.86f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 32: // Radar Legend: Ward Bell — Golden bell + clapper
                {
                    float dome = Mathf.Min(
                        SdCircle(x, y, 0f, 0.14f, 0.26f),
                        SdTriangle(x, y, 0f, 0.38f, -0.40f, -0.26f, 0.40f, -0.26f));
                    Fill(dome, 1.00f, 0.86f, 0.28f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, -0.34f, 0.10f), 1.00f, 0.96f, 0.70f, ref r, ref g, ref b, ref a);
                    return;
                }

                case 33: // Radar Legend: Recon / Munin — Pulsing orange-gold ping
                    Fill(Mathf.Abs(SdCircle(x, y, 0f, 0f, 0.46f)) - 0.065f, 1.00f, 0.86f, 0.34f, ref r, ref g, ref b, ref a);
                    Fill(SdCircle(x, y, 0f, 0f, 0.20f), 1.00f, 0.48f, 0.20f, ref r, ref g, ref b, ref a);
                    return;
            }
        }

        private static void DrawBarrel(
            float x,
            float y,
            float hx,
            float hy,
            ref float r,
            ref float g,
            ref float b,
            ref float a)
        {
            float bulge = 1f - 0.18f * Clamp01(Mathf.Abs(y) / Mathf.Max(0.05f, hy));
            float body = SdRoundedBox(x, y, 0f, 0f, hx * bulge, hy, 0.10f);
            Fill(body, 0.72f, 0.46f, 0.22f, ref r, ref g, ref b, ref a);
            float hoopTop = Mathf.Max(body, Mathf.Abs(y - hy * 0.42f) - 0.05f);
            float hoopBot = Mathf.Max(body, Mathf.Abs(y + hy * 0.42f) - 0.05f);
            Fill(Mathf.Min(hoopTop, hoopBot), 0.36f, 0.40f, 0.46f, ref r, ref g, ref b, ref a);
        }

        private static void DrawVikingSilhouette(
            float x,
            float y,
            float scale,
            float sr,
            float sg,
            float sb,
            float alpha,
            ref float r,
            ref float g,
            ref float b,
            ref float a)
        {
            float sx = x / scale;
            float sy = y / scale;
            float head = SdCircle(sx, sy, 0f, 0.28f, 0.18f);
            float torso = SdRoundedBox(sx, sy, 0f, -0.18f, 0.28f, 0.26f, 0.14f);
            Fill(Mathf.Min(head, torso) * scale, sr, sg, sb, alpha, ref r, ref g, ref b, ref a);
        }

        private static void DrawStar4(
            float x,
            float y,
            float radius,
            float sr,
            float sg,
            float sb,
            ref float r,
            ref float g,
            ref float b,
            ref float a)
        {
            float d1 = SdDiamond(x, y, 0f, 0f, radius, radius * 0.30f);
            float d2 = SdDiamond(x, y, 0f, 0f, radius * 0.30f, radius);
            Fill(Mathf.Min(d1, d2), sr, sg, sb, ref r, ref g, ref b, ref a);
        }

        private static void Fill(
            float sd,
            float sr,
            float sg,
            float sb,
            ref float r,
            ref float g,
            ref float b,
            ref float a)
        {
            Fill(sd, sr, sg, sb, 1f, ref r, ref g, ref b, ref a);
        }

        private static void Fill(
            float sd,
            float sr,
            float sg,
            float sb,
            float opacity,
            ref float r,
            ref float g,
            ref float b,
            ref float a)
        {
            float c = Cov(sd) * opacity;
            if (c > 0f)
            {
                BlendOver(ref r, ref g, ref b, ref a, sr, sg, sb, c);
            }
        }

        private static void BlendOver(
            ref float dstR,
            ref float dstG,
            ref float dstB,
            ref float dstA,
            float srcR,
            float srcG,
            float srcB,
            float srcA)
        {
            float inv = 1f - srcA;
            float outA = srcA + dstA * inv;
            if (outA <= 1e-5f)
            {
                dstR = 0f;
                dstG = 0f;
                dstB = 0f;
                dstA = 0f;
                return;
            }

            float invOutA = 1f / outA;
            dstR = (srcR * srcA + dstR * dstA * inv) * invOutA;
            dstG = (srcG * srcA + dstG * dstA * inv) * invOutA;
            dstB = (srcB * srcA + dstB * dstA * inv) * invOutA;
            dstA = outA;
        }

        private static float Cov(float sd)
        {
            const float aa = 0.032f;
            return Clamp01(0.5f - sd / aa);
        }

        private static float SdCircle(float x, float y, float cx, float cy, float radius)
        {
            float dx = x - cx;
            float dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        private static float SdRoundedBox(float x, float y, float cx, float cy, float hx, float hy, float radius)
        {
            float dx = Mathf.Abs(x - cx) - (hx - radius);
            float dy = Mathf.Abs(y - cy) - (hy - radius);
            float ox = dx > 0f ? dx : 0f;
            float oy = dy > 0f ? dy : 0f;
            float inside = dx > dy ? dx : dy;
            if (inside > 0f) inside = 0f;
            return Mathf.Sqrt(ox * ox + oy * oy) + inside - radius;
        }

        private static float SdSegment(float x, float y, float ax, float ay, float bx, float by, float radius)
        {
            float pax = x - ax;
            float pay = y - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-6f ? Clamp01((pax * bax + pay * bay) / denom) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        private static float SdDiamond(float x, float y, float cx, float cy, float rx, float ry)
        {
            float nx = Mathf.Abs(x - cx) / Mathf.Max(0.001f, rx);
            float ny = Mathf.Abs(y - cy) / Mathf.Max(0.001f, ry);
            return (nx + ny - 1f) * Mathf.Min(rx, ry) * 0.7071f;
        }

        private static float SdTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float e0x = bx - ax, e0y = by - ay;
            float e1x = cx - bx, e1y = cy - by;
            float e2x = ax - cx, e2y = ay - cy;

            float v0x = px - ax, v0y = py - ay;
            float v1x = px - bx, v1y = py - by;
            float v2x = px - cx, v2y = py - cy;

            float t0 = Clamp01((v0x * e0x + v0y * e0y) / Mathf.Max(1e-6f, e0x * e0x + e0y * e0y));
            float t1 = Clamp01((v1x * e1x + v1y * e1y) / Mathf.Max(1e-6f, e1x * e1x + e1y * e1y));
            float t2 = Clamp01((v2x * e2x + v2y * e2y) / Mathf.Max(1e-6f, e2x * e2x + e2y * e2y));

            float pq0x = v0x - e0x * t0, pq0y = v0y - e0y * t0;
            float pq1x = v1x - e1x * t1, pq1y = v1y - e1y * t1;
            float pq2x = v2x - e2x * t2, pq2y = v2y - e2y * t2;

            float s = Mathf.Sign(e0x * e2y - e0y * e2x);
            float d0 = pq0x * pq0x + pq0y * pq0y;
            float d1 = pq1x * pq1x + pq1y * pq1y;
            float d2 = pq2x * pq2x + pq2y * pq2y;
            float minD = Mathf.Min(d0, Mathf.Min(d1, d2));

            float s0 = s * (v0x * e0y - v0y * e0x);
            float s1 = s * (v1x * e1y - v1y * e1x);
            float s2 = s * (v2x * e2y - v2y * e2x);
            float minS = Mathf.Min(s0, Mathf.Min(s1, s2));

            return -Mathf.Sqrt(minD) * (minS >= 0f ? 1f : -1f);
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        private static byte ToByte(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 1f) return 255;
            return (byte)(v * 255f + 0.5f);
        }
    }
}
