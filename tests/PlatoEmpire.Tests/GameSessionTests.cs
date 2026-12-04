using PlatoEmpire.Game;
using PlatoEmpire.Play;

namespace PlatoEmpire.Tests;

/// <summary>The screen-independent game session the phone version drives (ISS-008).</summary>
public class GameSessionTests
{
    static GameSession Session(Action<GameSettings>? configure = null)
    {
        var settings = GameSession.PhoneDefaults();
        settings.Seed = 42;
        configure?.Invoke(settings);
        return new GameSession(settings);
    }

    // ------------------------------------------------------------------ setup and clock

    [Fact]
    public void Phone_games_start_against_one_rival_empire()
    {
        var s = GameSession.PhoneDefaults();
        Assert.Equal(1, s.Opponents);
        Assert.Equal(2, new GameWorld(s).ActiveTeams.Count);
    }

    [Fact]
    public void One_second_of_real_time_runs_thirty_game_steps()
    {
        var session = Session();
        int steps = 0;
        for (int i = 0; i < 60; i++) steps += session.Advance(1.0 / 60);   // 60 frames of a 60 Hz screen
        Assert.InRange(steps, 29, 30);
        Assert.Equal(steps, session.World.Tick);
    }

    [Fact]
    public void A_long_gap_such_as_switching_apps_does_not_fast_forward_the_game()
    {
        var session = Session();
        int steps = session.Advance(30);   // thirty seconds away from the game
        Assert.InRange(steps, 1, (int)(GameSession.MaxCatchUpSeconds * GameWorld.TicksPerSecond));
    }

    [Fact]
    public void Paused_and_finished_games_do_not_advance()
    {
        var session = Session();
        session.Paused = true;
        Assert.Equal(0, session.Advance(1));
        Assert.Equal(0, session.World.Tick);
    }

    // ------------------------------------------------------------------ commands (world coordinates)

    [Fact]
    public void Steering_toward_a_point_sets_the_course_and_starts_moving_if_stopped()
    {
        var session = Session();
        var me = session.World.Player;
        me.Warp = me.DesiredWarp = 0;

        session.SteerToward(me.Pos.X + 1000, me.Pos.Y);   // due east

        Assert.Equal(90, me.DesiredHeading, 6);
        Assert.Equal(4, me.DesiredWarp);
    }

    [Fact]
    public void Steering_keeps_the_current_warp_when_already_moving()
    {
        var session = Session();
        var me = session.World.Player;
        session.SetWarp(7);

        session.SteerToward(me.Pos.X, me.Pos.Y - 1000);   // due north

        Assert.Equal(0, me.DesiredHeading, 6);
        Assert.Equal(7, me.DesiredWarp);
    }

    [Fact]
    public void Torpedoes_fly_toward_the_chosen_point()
    {
        var session = Session();
        var me = session.World.Player;

        Assert.True(session.FireTorpedoAt(me.Pos.X, me.Pos.Y + 500));   // due south

        Assert.Equal(180, Geo.AngleOf(session.World.Torpedoes[^1].Vel), 6);
    }

    [Fact]
    public void Shields_toggle_and_warp_is_limited_to_the_ship()
    {
        var session = Session();
        var me = session.World.Player;

        session.ToggleShields();
        Assert.True(me.ShieldsUp);
        session.ToggleShields();
        Assert.False(me.ShieldsUp);

        session.SetWarp(50);
        Assert.Equal(me.Stats.MaxWarp, me.DesiredWarp);
    }

    // ------------------------------------------------------------------ the draw list

    [Fact]
    public void Snapshot_describes_the_player_and_every_planet()
    {
        var session = Session();
        var me = session.World.Player;
        var snap = Snapshot.Read(session.Snapshot());

        Assert.Equal(Snapshot.FormatVersion, snap.Version);
        Assert.True(snap.PlayerAlive);
        Assert.Equal(me.Pos.X, snap.PlayerX);
        Assert.Equal(me.Pos.Y, snap.PlayerY);
        Assert.Equal(session.World.Planets.Count, snap.Planets.Count);
        Assert.Equal(session.PlanetNames.Length, snap.Planets.Count);
        Assert.Contains(snap.Ships, s => s.IsPlayer && s.Id == me.Id);
        Assert.Equal(session.World.Ships.Count, session.ShipLabels.Length);
        Assert.Equal(me.Label, session.ShipLabels[me.Id]);
    }

    [Fact]
    public void Snapshot_hides_distant_cloaked_enemies_but_shows_visible_ones()
    {
        var session = Session(s => s.PlayerTeam = Team.Federation);
        var w = session.World;
        var enemy = w.Ships.First(s => s.Team != w.PlayerTeam);
        enemy.Pos = w.Player.Pos + new Vector(GameWorld.CloakVisibility * 3, 0);

        enemy.Cloaked = true;
        Assert.DoesNotContain(Snapshot.Read(session.Snapshot()).Ships, s => s.Id == enemy.Id);

        enemy.Cloaked = false;
        Assert.Contains(Snapshot.Read(session.Snapshot()).Ships, s => s.Id == enemy.Id);
    }

    [Fact]
    public void Snapshot_includes_torpedoes_in_flight()
    {
        var session = Session();
        var me = session.World.Player;
        session.FireTorpedoAt(me.Pos.X + 500, me.Pos.Y);

        var torp = Assert.Single(Snapshot.Read(session.Snapshot()).Torpedoes);
        Assert.Equal((double)me.Team, torp.Team);
    }

    // ------------------------------------------------------------------ targeting (ISS-010)

    /// <summary>A session with bots switched off and the player and one enemy parked in deep space, 600 apart.</summary>
    static (GameSession session, Ship me, Ship enemy) Duel()
    {
        var session = Session();
        var w = session.World;
        foreach (var s in w.Ships) s.Brain = null;
        var me = w.Player;
        var enemy = w.Ships.First(s => s.Team != w.PlayerTeam);
        var space = new Vector(5000, 5000);
        TestWorld.Park(me, space, heading: 90);
        TestWorld.Park(enemy, space + new Vector(600, 0));
        return (session, me, enemy);
    }

    [Fact]
    public void Tapping_an_enemy_targets_it_without_steering()
    {
        var (session, me, enemy) = Duel();
        double heading = me.DesiredHeading, warp = me.DesiredWarp;

        Assert.True(session.Tap(enemy.Pos.X + 20, enemy.Pos.Y, tolerance: 50));

        Assert.Same(enemy, session.Target);
        Assert.Equal(heading, me.DesiredHeading);
        Assert.Equal(warp, me.DesiredWarp);
    }

    [Fact]
    public void Tapping_the_target_again_clears_it()
    {
        var (session, _, enemy) = Duel();
        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);

        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);

        Assert.Null(session.Target);
    }

    [Fact]
    public void Tapping_empty_space_steers_and_keeps_the_target()
    {
        var (session, me, enemy) = Duel();
        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);

        Assert.False(session.Tap(me.Pos.X, me.Pos.Y - 1000, 50));   // due north, nobody there

        Assert.Equal(0, me.DesiredHeading, 6);
        Assert.Same(enemy, session.Target);
    }

    [Fact]
    public void Allies_are_never_targeted()
    {
        var (session, me, _) = Duel();
        var ally = session.World.Ships.First(s => s.Team == me.Team && !s.IsPlayer);
        TestWorld.Park(ally, me.Pos + new Vector(0, 400));

        Assert.False(session.Tap(ally.Pos.X, ally.Pos.Y, 50));

        Assert.Null(session.Target);
    }

    [Fact]
    public void Torpedoes_lead_a_moving_target()
    {
        var (session, me, enemy) = Duel();
        enemy.Heading = 0;   // moving north across the line of fire
        enemy.Warp = 6;
        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);

        Assert.True(session.FireTorpedo());

        double lead = Geo.LeadAngle(me.Pos, enemy.Pos, enemy.Velocity, me.Stats.TorpSpeed);
        Assert.Equal(lead, Geo.AngleOf(session.World.Torpedoes[^1].Vel), 6);
        Assert.True(lead < 89, $"a target moving north should be led north of due east, got {lead:0.0}");
    }

    [Fact]
    public void Phasers_hit_the_target()
    {
        var (session, me, enemy) = Duel();
        TestWorld.Park(enemy, me.Pos + new Vector(0, 300));   // due south, beside the ship's course
        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);

        Assert.True(session.FirePhaser());

        Assert.True(enemy.Hull > 0);
    }

    [Fact]
    public void Without_a_target_weapons_fire_straight_ahead()
    {
        var (session, me, _) = Duel();
        me.Heading = 135;

        Assert.True(session.FireTorpedo());

        Assert.Equal(135, Geo.AngleOf(session.World.Torpedoes[^1].Vel), 6);
    }

    [Fact]
    public void The_target_is_dropped_when_destroyed_or_out_of_sight()
    {
        var (session, me, enemy) = Duel();
        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);
        enemy.Cloaked = true;   // 600 away: beyond cloak detection range
        Assert.Null(session.Target);

        enemy.Cloaked = false;
        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);
        session.World.ApplyDamage(enemy, 1000, me, null);
        Assert.Null(session.Target);
    }

    [Fact]
    public void Snapshot_reports_the_target()
    {
        var (session, _, enemy) = Duel();
        Assert.Equal(-1, Snapshot.Read(session.Snapshot()).TargetId);

        session.Tap(enemy.Pos.X, enemy.Pos.Y, 50);

        Assert.Equal(enemy.Id, Snapshot.Read(session.Snapshot()).TargetId);
    }

    [Fact]
    public void New_messages_are_handed_out_once()
    {
        var session = Session();
        var first = session.TakeNewMessages();
        Assert.NotEmpty(first);   // the welcome messages
        Assert.Empty(session.TakeNewMessages());
    }
}
