using PlatoEmpire.Game;

namespace PlatoEmpire.Play;

/// <summary>
/// The player's target (ISS-010, shared with Windows by ISS-013): a click or tap on a visible enemy ship targets it,
/// and the weapons then fire at it, torpedoes aimed where it will be, as a ship's computer would. Both versions use
/// this one copy of the rules; what happens with no target (straight ahead on the phone, toward the mouse pointer on
/// Windows) is up to the caller.
/// </summary>
public sealed class Targeting(GameWorld world)
{
    Ship? target;

    Ship Me => world.Player;

    /// <summary>The targeted enemy ship while it's alive and visible to the player; otherwise none.</summary>
    public Ship? Target
    {
        get
        {
            if (target is { } t && !(t.Alive && t.Team != Me.Team && world.CanSee(Me, t))) target = null;
            return target;
        }
    }

    /// <summary>
    /// A click or tap at a galaxy point. On a visible enemy ship (within <paramref name="reach"/> galaxy units, nearest
    /// first) it targets that ship, or stops targeting it if it already was; returns true. Anywhere else it changes
    /// nothing and returns false, and the caller steers there (the target is kept).
    /// </summary>
    public bool Select(Vector point, double reach)
    {
        var hit = world.Ships
            .Where(s => s.Alive && s.Team != Me.Team && world.CanSee(Me, s) && (s.Pos - point).Length <= reach)
            .MinBy(s => (s.Pos - point).Length);
        if (hit == null) return false;
        target = hit == Target ? null : hit;
        return true;
    }

    /// <summary>Fires a torpedo at the target, aimed where it will be, or at <paramref name="noTargetAngle"/> with no
    /// target (nothing is fired if that's null). Torpedoes still miss ships that turn or change speed.</summary>
    public bool FireTorpedo(double? noTargetAngle)
    {
        if (!Me.Alive) return false;
        double? angle = Target is { } t ? Geo.LeadAngle(Me.Pos, t.Pos, t.Velocity, Me.Stats.TorpSpeed) : noTargetAngle;
        return angle is { } a && world.FireTorpedo(Me, a);
    }

    /// <summary>Fires phasers straight at the target (they hit instantly, so no leading), or at
    /// <paramref name="noTargetAngle"/> with no target (nothing is fired if that's null).</summary>
    public bool FirePhaser(double? noTargetAngle)
    {
        if (!Me.Alive) return false;
        double? angle = Target is { } t ? Geo.AngleOf(t.Pos - Me.Pos) : noTargetAngle;
        return angle is { } a && world.FirePhaser(Me, a);
    }
}
