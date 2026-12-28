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
        PracticeSeeker = 2
    }
}
