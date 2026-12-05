using PlatoEmpire.Game;

namespace PlatoEmpire.Play;

/// <summary>
/// A game as a screen sees it (ISS-008): runs the game clock from real elapsed time, turns screen-independent
/// commands (steer toward a point, fire at a point, warp, shields, pause) into game actions, and describes what to
/// draw (<see cref="Snapshot"/>). Positions are galaxy coordinates; converting taps to them is the screen's job.
/// </summary>
public sealed class GameSession
{
    /// <summary>The most game time one call to <see cref="Advance"/> catches up, so returning to the app after a
    /// pause doesn't fast-forward the battle.</summary>
    public const double MaxCatchUpSeconds = 0.25;

    const double StepSeconds = 1.0 / GameWorld.TicksPerSecond;
    readonly List<GameMessage> newMessages;
    double accumulator;

    public GameSession(GameSettings settings)
    {
        World = new GameWorld(settings);
        targeting = new Targeting(World);
        newMessages = [.. World.Messages];   // the welcome messages, posted while the world was being built
        World.MessageAdded += newMessages.Add;
        PlanetNames = [.. World.Planets.Select(p => p.Name)];
    }

    /// <summary>The phone version's starting game: one rival empire (games typically end in about 15 minutes),
    /// at Ensign while the touch controls are being tuned.</summary>
    public static GameSettings PhoneDefaults() => new() { Opponents = 1, Difficulty = 2 };

    /// <summary>
    /// A game from the phone's setup screen (ISS-008 stage 3). Choices outside the Windows setup screen's ranges
    /// (empire, 1-3 rival empires, 1-8 ships per rival, 0-7 allied ships, conquest at 60/75/90% or off, fixed or
    /// growing fleets, difficulty 1-5) are brought back into range, so a stale saved choice can't break a game.
    /// </summary>
    public static GameSettings Setup(Team race, int rivals, int shipsPerRival, int allies, int conquestPercent,
        FleetRule fleetRule, int difficulty) => new()
    {
        PlayerTeam = RaceStats.Empires.Contains(race) ? race : Team.Federation,
        Opponents = Math.Clamp(rivals, 1, 3),
        ShipsPerEmpire = Math.Clamp(shipsPerRival, 1, 8),
        AlliedBots = Math.Clamp(allies, 0, 7),
        ConquestPercent = conquestPercent is 0 or 60 or 75 or 90 ? conquestPercent : 60,
        FleetRule = Enum.IsDefined(fleetRule) ? fleetRule : FleetRule.Fixed,
        Difficulty = Math.Clamp(difficulty, 1, DifficultyProfile.Levels.Length),
    };

    public GameWorld World { get; }
    public bool Paused { get; set; }
    public string[] PlanetNames { get; }

    /// <summary>Ship labels ("F1 Enterprise"), indexed by ship id. Grows if shipyards build new ships.</summary>
    public string[] ShipLabels => [.. World.Ships.Select(s => s.Label)];

    /// <summary>Advances the game by <paramref name="seconds"/> of real time; returns the number of steps run.</summary>
    public int Advance(double seconds)
    {
        if (Paused || World.Result != GameResult.None)
        {
            accumulator = 0;
            return 0;
        }
        accumulator += Math.Clamp(seconds, 0, MaxCatchUpSeconds);
        int steps = 0;
        while (accumulator >= StepSeconds)
        {
            World.Step();
            accumulator -= StepSeconds;
            steps++;
        }
        return steps;
    }

    Ship Me => World.Player;

    double AngleTo(double x, double y) => Geo.AngleOf(new Vector(x, y) - Me.Pos);

    /// <summary>Sets course toward a point; starts the ship moving (warp 4) if it was stopped and not in orbit.</summary>
    public void SteerToward(double x, double y)
    {
        if (!Me.Alive) return;
        World.SetCourse(Me, AngleTo(x, y));   // also cancels heading in to orbit
        if (Me.DesiredWarp == 0 && Me.Orbiting == null) World.SetWarp(Me, Math.Min(4, Me.Stats.MaxWarp));
    }

    public bool FireTorpedoAt(double x, double y) => Me.Alive && World.FireTorpedo(Me, AngleTo(x, y));

    public bool FirePhaserAt(double x, double y) => Me.Alive && World.FirePhaser(Me, AngleTo(x, y));

    // ------------------------------------------------------------------ targeting (ISS-010, shared by ISS-013)

    readonly Targeting targeting;

    /// <summary>The enemy ship the weapons fire at, while it's alive and visible; otherwise none.</summary>
    public Ship? Target => targeting.Target;

    /// <summary>
    /// A tap on the map at a galaxy point. Tapping a visible enemy ship (within <paramref name="tolerance"/> galaxy
    /// units, nearest first) makes it the target, or clears the target if it already was; it doesn't steer.
    /// Tapping anywhere else steers there and keeps the target. Returns true if the tap was on an enemy ship.
    /// </summary>
    public bool Tap(double x, double y, double tolerance)
    {
        if (targeting.Select(new Vector(x, y), tolerance)) return true;
        SteerToward(x, y);
        return false;
    }

    /// <summary>Fires a torpedo at the target, aimed where it will be, or straight ahead if there's no target.</summary>
    public bool FireTorpedo() => targeting.FireTorpedo(Me.Heading);

    /// <summary>Fires phasers at the target, or straight ahead if there's none.</summary>
    public bool FirePhaser() => targeting.FirePhaser(Me.Heading);

    public void SetWarp(double warp) => World.SetWarp(Me, warp);   // also cancels heading in to orbit

    public void ToggleShields() => World.SetShields(Me, !Me.ShieldsUp);

    // ------------------------------------------------------------------ planets and cloak (ISS-008 stage 3)

    /// <summary>How close a planet must be for the ORBIT button to appear (<see cref="GameWorld.OrbitApproachRange"/>).</summary>
    public const double OrbitApproachRange = GameWorld.OrbitApproachRange;

    /// <summary>Warp used while heading in to orbit (<see cref="GameWorld.OrbitApproachWarp"/>).</summary>
    public const double OrbitApproachWarp = GameWorld.OrbitApproachWarp;

    /// <summary>The planet ORBIT would go to, or null (<see cref="GameWorld.OrbitCandidate"/>).</summary>
    public Planet? OrbitCandidate => World.OrbitCandidate(Me);

    /// <summary>True while the ship is heading in to orbit after ORBIT was tapped.</summary>
    public bool OrbitRequested => Me.OrbitApproach != null;

    /// <summary>The ORBIT button: see <see cref="GameWorld.RequestOrbit"/>, shared with the Windows O key.</summary>
    public void Orbit() => World.RequestOrbit(Me);

    /// <summary>The BOMB, BEAM UP and BEAM DOWN buttons, while in orbit. Tapping the one in progress stops it;
    /// the game explains when one can't be done (own planet, bays full, no armies aboard...).</summary>
    public void Bomb() => World.SetAction(Me, OrbitAction.Bomb);
    public void BeamUp() => World.SetAction(Me, OrbitAction.BeamUp);
    public void BeamDown() => World.SetAction(Me, OrbitAction.BeamDown);

    /// <summary>The CLOAK button, shown only for ships that have a cloaking device (Romulans).</summary>
    public void ToggleCloak() => World.SetCloak(Me, !Me.Cloaked);

    /// <summary>Messages posted since the last call, oldest first.</summary>
    public IReadOnlyList<GameMessage> TakeNewMessages()
    {
        var taken = newMessages.ToList();
        newMessages.Clear();
        return taken;
    }

    public double[] Snapshot() =>
        Play.Snapshot.Write(World, Paused, Target?.Id ?? -1, OrbitCandidate is { } p ? World.Planets.IndexOf(p) : -1, OrbitRequested);
}
