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
        newMessages = [.. World.Messages];   // the welcome messages, posted while the world was being built
        World.MessageAdded += newMessages.Add;
        PlanetNames = [.. World.Planets.Select(p => p.Name)];
    }

    /// <summary>The phone version's starting game: one rival empire (games typically end in about 15 minutes),
    /// at Ensign while the touch controls are being tuned.</summary>
    public static GameSettings PhoneDefaults() => new() { Opponents = 1, Difficulty = 2 };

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
        World.SetCourse(Me, AngleTo(x, y));
        if (Me.DesiredWarp == 0 && Me.Orbiting == null) World.SetWarp(Me, Math.Min(4, Me.Stats.MaxWarp));
    }

    public bool FireTorpedoAt(double x, double y) => Me.Alive && World.FireTorpedo(Me, AngleTo(x, y));

    public bool FirePhaserAt(double x, double y) => Me.Alive && World.FirePhaser(Me, AngleTo(x, y));

    public void SetWarp(double warp) => World.SetWarp(Me, warp);

    public void ToggleShields() => World.SetShields(Me, !Me.ShieldsUp);

    /// <summary>Messages posted since the last call, oldest first.</summary>
    public IReadOnlyList<GameMessage> TakeNewMessages()
    {
        var taken = newMessages.ToList();
        newMessages.Clear();
        return taken;
    }

    public double[] Snapshot() => Play.Snapshot.Write(World, Paused);
}
