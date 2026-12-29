namespace ValheimPropHunt.Core
{
    public enum PropHuntPhase
    {
        Lobby = 0,
        PreHide = 1,
        ActiveHunt = 2,
        RoundEnd = 3,
        Reset = 4
    }

    public enum PlayerRole
    {
        None = 0,
        Hider = 1,
        Seeker = 2,
        Spectator = 3
    }

    public enum PropSizeTier
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public enum WinningTeam
    {
        Draw = 0,
        Hiders = 1,
        Seekers = 2
    }

    public enum MatchMode
    {
        Standard = 0,
        PracticeHider = 1,
        PracticeSeeker = 2,
        Infected = 3,
        PropRoulette = 4,
        Doppelganger = 5,
        TagSwap = 6,
        FreezeTag = 7,
        HunterRevenge = 8,
        StormRoyale = 9,
        WispHunt = 10,
        GuessWho = 11
    }

    public static class MatchModeExtensions
    {
        public static bool IsPractice(this MatchMode mode)
        {
            return mode == MatchMode.PracticeHider || mode == MatchMode.PracticeSeeker;
        }

        public static bool IsCompetitive(this MatchMode mode)
        {
            return !mode.IsPractice();
        }

        public static bool ShouldBlockPropSampling(this MatchMode mode, PropHuntPhase phase)
        {
            if (mode == MatchMode.GuessWho)
            {
                return true;
            }

            return mode == MatchMode.PropRoulette && phase == PropHuntPhase.ActiveHunt;
        }

        public static bool SupportsPropSampling(this MatchMode mode)
        {
            return mode != MatchMode.GuessWho;
        }

        public static bool UsesVillagerDisguise(this MatchMode mode)
        {
            return mode == MatchMode.GuessWho;
        }

        public static bool SupportsHiderBots(this MatchMode mode)
        {
            return mode.IsCompetitive();
        }

        public static bool SupportsFreezeRescue(this MatchMode mode)
        {
            return mode == MatchMode.FreezeTag;
        }

        public static bool IsTagSwapMode(this MatchMode mode)
        {
            return mode == MatchMode.TagSwap;
        }

        public static bool UsesWisplightShroud(this MatchMode mode)
        {
            return mode == MatchMode.WispHunt;
        }

        public static string[] GetPartyHubSubModes()
        {
            return new[]
            {
                "Standard",
                "GuessWho",
                "Infected",
                "PropRoulette",
                "Doppelganger",
                "TagSwap",
                "FreezeTag",
                "HunterRevenge",
                "StormRoyale",
                "WispHunt"
            };
        }

        public static string ToDisplayName(this MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.Standard:
                    return "Standard";
                case MatchMode.PracticeHider:
                    return "Hider Practice";
                case MatchMode.PracticeSeeker:
                    return "Seeker Practice";
                case MatchMode.Infected:
                    return "Infected";
                case MatchMode.PropRoulette:
                    return "Prop Roulette";
                case MatchMode.Doppelganger:
                    return "Doppelganger";
                case MatchMode.TagSwap:
                    return "Tag Swap";
                case MatchMode.FreezeTag:
                    return "Freeze Tag";
                case MatchMode.HunterRevenge:
                    return "Hunter Revenge";
                case MatchMode.StormRoyale:
                    return "Odin's Storm";
                case MatchMode.WispHunt:
                    return "Wisplight Hunt";
                case MatchMode.GuessWho:
                    return "Guess Who";
                default:
                    return mode.ToString();
            }
        }
    }

    public enum ClutchAbilityType
    {
        DecoyDrop = 1,
        SmokePuff = 2
    }

    public enum SeekerLoadoutClass
    {
        ScoutBlade = 0,
        WardenSword = 1,
        BreakerMace = 2,
        SweeperPolearm = 3
    }

    public enum SeekerUtilityType
    {
        FrostTagBow = 0,
        HarpoonTether = 1
    }

    public enum SeekerLoadoutMode
    {
        MatchKitSelector = 0,
        SurvivalGearNormalized = 1
    }

    public enum ArenaWeatherPreset
    {
        ClearNoon = 0,
        GoldenSunset = 1,
        MidnightTorchlight = 2,
        MistyFog = 3,
        Thunderstorm = 4,
        Blizzard = 5
    }

    public enum PropTierFilter
    {
        All = 0,
        SmallOnly = 1,
        MediumOnly = 2,
        LargeOnly = 3,
        SmallAndMedium = 4,
        MediumAndLarge = 5
    }

    public enum RulePreset
    {
        Custom = 0,
        Classic = 1,
        PartyChaos = 2,
        Hardcore = 3,
        NightHunt = 4,
        TinyTerror = 5
    }
}
