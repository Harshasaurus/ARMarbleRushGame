namespace MarbleCraft.Sim
{
    /// <summary>Match lifecycle phases across Lobby, Calibration, Build, Race, and End.</summary>
    public enum MatchPhase : byte
    {
        Lobby = 0,
        Calibration = 1,
        Syncing = 2,
        BuildPhase = 3,
        ValidateAndBake = 4,
        Countdown = 5,
        RacePhase = 6,
        RoundResult = 7,
        UpgradeBuildPhase = 8,
        Paused = 9,
        MatchEnded = 10
    }
}
