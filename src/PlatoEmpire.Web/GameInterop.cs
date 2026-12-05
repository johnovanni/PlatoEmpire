using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using PlatoEmpire.Game;
using PlatoEmpire.Play;

namespace PlatoEmpire.Web;

/// <summary>
/// The bridge between the page (wwwroot/js/game.js) and the game. JavaScript calls the [JSExport] methods as
/// <c>exports.PlatoEmpire.Web.GameInterop.Name(...)</c>; positions are galaxy coordinates.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class GameInterop
{
    static GameSession session = new(GameSession.PhoneDefaults());

    /// <summary>Starts the page's game loop (the <c>start</c> function exported by game.js).</summary>
    [JSImport("start", "game")]
    internal static partial void Start();

    /// <summary>Starts a new game with the setup screen's choices (see <see cref="GameSession.Setup"/>).</summary>
    [JSExport]
    public static void NewGame(int race, int rivals, int shipsPerRival, int allies, int conquestPercent, int fleetRule, int difficulty) =>
        session = new GameSession(GameSession.Setup((Team)race, rivals, shipsPerRival, allies, conquestPercent, (FleetRule)fleetRule, difficulty));

    /// <summary>For the setup screen: team number, name, description and top warp of each empire, in a flat list.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] RaceInfo() =>
        [.. RaceStats.Empires.SelectMany(t => { var r = RaceStats.For(t); return new[] { ((int)t).ToString(), r.Name, r.Description, r.MaxWarp.ToString() }; })];

    /// <summary>For the setup screen: name and description of each difficulty level, in a flat list.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] DifficultyInfo() => [.. DifficultyProfile.Levels.SelectMany(d => new[] { d.Name, d.Description })];

    /// <summary>Advances the game by real elapsed seconds and returns what to draw (layout: <see cref="Snapshot"/>).</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] Frame(double seconds)
    {
        session.Advance(seconds);
        return session.Snapshot();
    }

    [JSExport]
    public static double GalaxySize() => GameWorld.GalaxySize;

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] PlanetNames() => session.PlanetNames;

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] ShipLabels() => session.ShipLabels;

    /// <summary>New messages since the last call, as pairs: text, then team number ("-1" for game messages).</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] TakeMessages() =>
        [.. session.TakeNewMessages().SelectMany(m => new[] { m.Text, ((int?)m.Team ?? -1).ToString() })];

    /// <summary>A tap on the map: targets (or un-targets) a visible enemy ship within <paramref name="tolerance"/>
    /// galaxy units, otherwise steers there. Returns true if an enemy ship was tapped.</summary>
    [JSExport]
    public static bool Tap(double x, double y, double tolerance) => session.Tap(x, y, tolerance);

    /// <summary>Fires at the target (torpedoes lead it), or straight ahead with no target.</summary>
    [JSExport]
    public static bool FireTorpedo() => session.FireTorpedo();

    [JSExport]
    public static bool FirePhaser() => session.FirePhaser();

    [JSExport]
    public static void SetWarp(double warp) => session.SetWarp(warp);

    [JSExport]
    public static void ToggleShields() => session.ToggleShields();

    [JSExport]
    public static void SetPaused(bool paused) => session.Paused = paused;

    /// <summary>The context buttons (ISS-008 stage 3): see the <see cref="GameSession"/> methods of the same names.</summary>
    [JSExport]
    public static void Orbit() => session.Orbit();

    [JSExport]
    public static void Bomb() => session.Bomb();

    [JSExport]
    public static void BeamUp() => session.BeamUp();

    [JSExport]
    public static void BeamDown() => session.BeamDown();

    [JSExport]
    public static void ToggleCloak() => session.ToggleCloak();

#if DEBUG
    /// <summary>Development only, never in the published site: ends the current game at once, so the end-of-game
    /// screens can be checked in a browser without playing a whole game (ISS-011).</summary>
    [JSExport]
    public static void ForceResult(bool victory) =>
        session.World.End(victory ? GameResult.Victory : GameResult.Defeat, "Ended for testing.");
#endif
}
