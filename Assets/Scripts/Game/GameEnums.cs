namespace DiepMultiplayer
{
    public enum GameModeType
    {
        Tron = 0,
        BombTag = 1,
        DancingLine = 2
    }

    public enum SongCopyrightFilter
    {
        All = 0,
        NonCopyright = 1,
        Copyright = 2
    }

    public enum DancingLineSectionType
    {
        Intro = 0,
        Verse = 1,
        Chorus = 2,
        Drop = 3
    }

    public enum DancingLineBeatTrigger
    {
        Kick = 0,
        Snare = 1,
        HiHat = 2
    }

    public enum PowerUpType
    {
        None = 0,
        SpeedBoost = 1,
        Shield = 2,
        TrailBoost = 3,
        EMP = 4
    }

    public enum AmmoType
    {
        Blue = 1,
        Green = 3,
        Yellow = 5,
        Orange = 8,
        Red = 10
    }
}
