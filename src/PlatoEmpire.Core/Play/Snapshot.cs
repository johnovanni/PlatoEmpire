using PlatoEmpire.Game;

namespace PlatoEmpire.Play;

/// <summary>
/// What the player can see, flattened to a list of numbers once per frame for a screen to draw (ISS-008). A flat
/// numeric list crosses cheaply from C# to the phone version's JavaScript; <c>wwwroot/js/game.js</c> reads it with
/// the same layout, and <see cref="Read"/> decodes it for tests.
///
/// Layout: a header of <see cref="HeaderLength"/> values (indexes below), then five sections, each a count followed
/// by that many fixed-size records: planets (x, y, owner, armies, isHome); ships (id, x, y, heading, team, flags,
/// shield fraction, damage fraction, armies; flags 1 = player, 2 = shields up, 4 = cloaked); torpedoes (x, y, vx, vy,
/// team); beams (x1, y1, x2, y2, team, life fraction, fromPlanet); explosions (x, y, age fraction, radius, team).
/// Teams are <see cref="Team"/> values; ship ids index <see cref="GameSession.ShipLabels"/>.
/// </summary>
public static class Snapshot
{
    /// <summary>Version 2 added the target ship (ISS-010); version 3 the orbit and cloak buttons' state.</summary>
    public const int FormatVersion = 3;

    // Header indexes.
    public const int Version = 0, Tick = 1, Result = 2, Paused = 3, PlayerAlive = 4, PlayerX = 5, PlayerY = 6,
        Heading = 7, DesiredHeading = 8, Warp = 9, DesiredWarp = 10, MaxWarp = 11, Energy = 12, Hull = 13,
        Shield = 14, ShieldsUp = 15, RespawnSeconds = 16, PlayerTeam = 17, ConquestLeader = 18,
        ConquestSeconds = 19, Armies = 20, ArmyCapacity = 21, TorpsFree = 22, TorpsMax = 23, PhaserReady = 24,
        Cloaked = 25, OrbitingPlanet = 26, TargetId = 27, OrbitAction = 28, OrbitCandidate = 29,
        OrbitRequested = 30, CanCloak = 31;
    public const int HeaderLength = 32;

    public const int PlanetFields = 5, ShipFields = 9, TorpedoFields = 5, BeamFields = 7, ExplosionFields = 5;

    /// <param name="targetId">Id of the ship the player's weapons are aimed at, or -1 for none.</param>
    /// <param name="orbitCandidate">Index of the planet the ORBIT button would go to, or -1 for none.</param>
    /// <param name="orbitRequested">Whether the ship is heading in to orbit.</param>
    public static double[] Write(GameWorld w, bool paused, int targetId = -1, int orbitCandidate = -1, bool orbitRequested = false)
    {
        var me = w.Player;
        var d = new List<double>(HeaderLength + 600);
        double B(bool b) => b ? 1 : 0;

        d.Add(FormatVersion);
        d.Add(w.Tick);
        d.Add(w.Result switch { GameResult.Victory => 1, GameResult.Defeat => 2, _ => 0 });
        d.Add(B(paused));
        d.Add(B(me.Alive));
        d.Add(me.Pos.X);
        d.Add(me.Pos.Y);
        d.Add(me.Heading);
        d.Add(me.DesiredHeading);
        d.Add(me.Warp);
        d.Add(me.DesiredWarp);
        d.Add(me.EffectiveMaxWarp);
        d.Add(me.Energy / me.Stats.MaxEnergy);
        d.Add(1 - me.HullFraction);
        d.Add(me.Shield / me.Stats.MaxShield);
        d.Add(B(me.ShieldsUp));
        d.Add(me.Alive ? 0 : me.Stranded ? -1 : Math.Ceiling(me.RespawnTimer / (double)GameWorld.TicksPerSecond));
        d.Add((int)w.PlayerTeam);
        d.Add(w.ConquestLeader is { } leader ? (int)leader : -1);
        d.Add(Math.Ceiling(w.ConquestTicksRemaining / (double)GameWorld.TicksPerSecond));
        d.Add(me.Armies);
        d.Add(me.Stats.ArmyCapacity);
        d.Add(me.Stats.MaxTorps - me.ActiveTorps);
        d.Add(me.Stats.MaxTorps);
        d.Add(B(me.PhaserCooldown == 0));
        d.Add(B(me.Cloaked));
        d.Add(me.Orbiting is { } orbit ? w.Planets.IndexOf(orbit) : -1);
        d.Add(targetId);
        d.Add((int)me.Action);   // OrbitAction: 0 none, 1 bomb, 2 beam up, 3 beam down
        d.Add(orbitCandidate);
        d.Add(B(orbitRequested));
        d.Add(B(me.Stats.CanCloak));

        d.Add(w.Planets.Count);
        foreach (var p in w.Planets)
            d.AddRange([p.Pos.X, p.Pos.Y, (int)p.Owner, p.Armies, B(p.IsHome)]);

        var ships = w.Ships.Where(s => s.Alive && (s == me || w.CanSee(me, s))).ToList();
        d.Add(ships.Count);
        foreach (var s in ships)
        {
            int flags = (s == me ? 1 : 0) | (s.ShieldsUp ? 2 : 0) | (s.Cloaked ? 4 : 0);
            d.AddRange([s.Id, s.Pos.X, s.Pos.Y, s.Heading, (int)s.Team, flags,
                        s.Shield / s.Stats.MaxShield, s.HullFraction, s.Armies]);
        }

        d.Add(w.Torpedoes.Count);
        foreach (var t in w.Torpedoes)
            d.AddRange([t.Pos.X, t.Pos.Y, t.Vel.X, t.Vel.Y, (int)t.Team]);

        d.Add(w.Beams.Count);
        foreach (var b in w.Beams)
            d.AddRange([b.From.X, b.From.Y, b.To.X, b.To.Y, (int)b.Team, (double)b.Life / b.MaxLife, B(b.FromPlanet)]);

        d.Add(w.Explosions.Count);
        foreach (var e in w.Explosions)
            d.AddRange([e.Pos.X, e.Pos.Y, (double)e.Age / e.MaxAge, e.Radius, (int)e.Team]);

        return [.. d];
    }

    // ------------------------------------------------------------------ decoding (tests)

    public sealed record PlanetView(double X, double Y, double Owner, double Armies, bool IsHome);
    public sealed record ShipView(int Id, double X, double Y, double Heading, double Team, bool IsPlayer,
        bool ShieldsUp, bool Cloaked, double ShieldFraction, double DamageFraction, double Armies);
    public sealed record TorpedoView(double X, double Y, double Vx, double Vy, double Team);
    public sealed record Decoded(double[] Header, IReadOnlyList<PlanetView> Planets, IReadOnlyList<ShipView> Ships,
        IReadOnlyList<TorpedoView> Torpedoes, int BeamCount, int ExplosionCount)
    {
        public int Version => (int)Header[Snapshot.Version];
        public bool PlayerAlive => Header[Snapshot.PlayerAlive] != 0;
        public double PlayerX => Header[Snapshot.PlayerX];
        public double PlayerY => Header[Snapshot.PlayerY];
        public int TargetId => (int)Header[Snapshot.TargetId];
    }

    public static Decoded Read(double[] d)
    {
        int i = HeaderLength;
        var header = d[..HeaderLength];

        int n = (int)d[i++];
        var planets = new List<PlanetView>();
        for (int k = 0; k < n; k++, i += PlanetFields)
            planets.Add(new(d[i], d[i + 1], d[i + 2], d[i + 3], d[i + 4] != 0));

        n = (int)d[i++];
        var ships = new List<ShipView>();
        for (int k = 0; k < n; k++, i += ShipFields)
        {
            int flags = (int)d[i + 5];
            ships.Add(new((int)d[i], d[i + 1], d[i + 2], d[i + 3], d[i + 4],
                (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, d[i + 6], d[i + 7], d[i + 8]));
        }

        n = (int)d[i++];
        var torps = new List<TorpedoView>();
        for (int k = 0; k < n; k++, i += TorpedoFields)
            torps.Add(new(d[i], d[i + 1], d[i + 2], d[i + 3], d[i + 4]));

        int beams = (int)d[i++];
        i += beams * BeamFields;
        int explosions = (int)d[i++];
        i += explosions * ExplosionFields;
        if (i != d.Length) throw new FormatException($"snapshot has {d.Length} values; layout accounts for {i}");

        return new(header, planets, ships, torps, beams, explosions);
    }
}
