using PlatoEmpire.Game;
using PlatoEmpire.Play;

namespace PlatoEmpire.Tests;

/// <summary>The player's targeting rules, shared by the phone and Windows versions (ISS-010, ISS-013). The phone's use
/// of them (no target: straight ahead) is covered in <see cref="GameSessionTests"/>.</summary>
public class TargetingTests
{
    /// <summary>Bots off; the player parked in deep space heading east, one enemy 600 east of it.</summary>
    static (GameWorld w, Targeting targeting, Ship me, Ship enemy) Duel()
    {
        var w = TestWorld.Quiet();
        var me = w.Player;
        var enemy = TestWorld.Enemy(w);
        var space = TestWorld.DeepSpace(w);
        TestWorld.Park(me, space, heading: 90);
        TestWorld.Park(enemy, space + new Vector(600, 0));
        return (w, new Targeting(w), me, enemy);
    }

    [Fact]
    public void With_no_target_weapons_fire_at_the_given_angle()
    {
        var (w, targeting, _, _) = Duel();

        Assert.True(targeting.FireTorpedo(225));   // Windows: toward the mouse pointer

        Assert.Equal(225, Geo.AngleOf(w.Torpedoes[^1].Vel), 6);
    }

    [Fact]
    public void With_no_target_and_no_angle_nothing_is_fired()
    {
        var (w, targeting, _, _) = Duel();   // Windows: the mouse is off the map

        Assert.False(targeting.FireTorpedo(null));
        Assert.False(targeting.FirePhaser(null));

        Assert.Empty(w.Torpedoes);
        Assert.Empty(w.Beams);
    }

    [Fact]
    public void With_a_target_the_given_angle_is_ignored_and_torpedoes_lead_it()
    {
        var (w, targeting, me, enemy) = Duel();
        enemy.Heading = 0;
        enemy.Warp = 6;
        Assert.True(targeting.Select(enemy.Pos, 50));

        Assert.True(targeting.FireTorpedo(225));

        double lead = Geo.LeadAngle(me.Pos, enemy.Pos, enemy.Velocity, me.Stats.TorpSpeed);
        Assert.Equal(lead, Geo.AngleOf(w.Torpedoes[^1].Vel), 6);
    }

    [Fact]
    public void With_a_target_phasers_fire_straight_at_it()
    {
        var (w, targeting, me, enemy) = Duel();
        TestWorld.Park(enemy, me.Pos + new Vector(0, 300));   // due south
        targeting.Select(enemy.Pos, 50);

        Assert.True(targeting.FirePhaser(0));   // the pointer is due north; ignored

        Assert.True(enemy.Hull > 0);
    }

    [Fact]
    public void Selecting_empty_space_changes_nothing_and_keeps_the_target()
    {
        var (_, targeting, me, enemy) = Duel();
        targeting.Select(enemy.Pos, 50);

        Assert.False(targeting.Select(me.Pos + new Vector(0, -1000), 50));

        Assert.Same(enemy, targeting.Target);
        Assert.Equal(90, me.DesiredHeading);   // steering is the caller's job
    }

    [Fact]
    public void Windows_help_explains_targeting()
    {
        Assert.Contains("Left click on an enemy  target it", MainWindow.Help);
        Assert.Contains("Right click ........... fire photon torpedo at the target, aimed where it will be", MainWindow.Help);
        Assert.Contains("SPACE / T ............. fire photon torpedo straight ahead", MainWindow.Help);
    }
}
