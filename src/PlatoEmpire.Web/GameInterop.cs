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

    [JSExport]
    public static void SteerToward(double x, double y) => session.SteerToward(x, y);

    [JSExport]
    public static bool FireTorpedoAt(double x, double y) => session.FireTorpedoAt(x, y);

    [JSExport]
    public static bool FirePhaserAt(double x, double y) => session.FirePhaserAt(x, y);

    [JSExport]
    public static void SetWarp(double warp) => session.SetWarp(warp);

    [JSExport]
    public static void ToggleShields() => session.ToggleShields();

    [JSExport]
    public static void SetPaused(bool paused) => session.Paused = paused;
}
