using SantaKit;

public class NaughtyVsNice : SantaMod
{
    public override void OnEnable()
    {
        Add(new TeamMode());
        Add(new TeamLives());
    }
}

public class TeamMode : GameMode
{
    public TeamMode()
    {
        Id = "naughty-vs-nice";
        Name = "Naughty vs Nice";
        Description = "Two teams. Every knockout counts, and you come back. First to 30.";
        Goal = "Red against green. First team to 30 knockouts";
        Teams = 2;
        PointsToWin = 30;
        Minutes = 8;
        RespawnDelay = 4;
    }

    public override void OnSpawn(Santa s) { s.State.EquippedWeapon = 1; }
}

public class TeamLives : GameMode
{
    public TeamLives()
    {
        Id = "naughty-vs-nice/one-life";
        Name = "Last Team Standing";
        Description = "Two teams and one life each. The last team with a Santa on their feet wins.";
        Goal = "Red against green. One life each";
        Teams = 2;
        Respawns = false;
        Minutes = 0;
    }
}
