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

    [JSExport]
    public static void NewGame() => session = new GameSession(GameSession.PhoneDefaults());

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
}
