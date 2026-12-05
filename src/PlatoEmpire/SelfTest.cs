using System.Diagnostics;
using System.Text;
using PlatoEmpire.Game;

namespace PlatoEmpire;

/// <summary>Plays full bot-vs-bot games (the player's ship on autopilot) at every difficulty.</summary>
public static class SelfTest
{
    public static string Run()
    {
        var sb = new StringBuilder();
        const int maxTicks = GameWorld.TicksPerSecond * 60 * 40;
        foreach (var level in DifficultyProfile.Levels)
        {
            try
            {
                var world = new GameWorld(new GameSettings
                {
                    PlayerTeam = Team.Federation, Opponents = 3, ShipsPerEmpire = 4, AlliedBots = 3,
                    Difficulty = level.Level, Seed = 1000 + level.Level, PlayerAutopilot = true,
                });
                int captures = 0;
                world.MessageAdded += m => { if (m.Text.Contains("captured")) captures++; };

                var sw = Stopwatch.StartNew();
                while (world.Result == GameResult.None && world.Tick < maxTicks) world.Step();
                sw.Stop();

                sb.AppendLine($"== {level.Level} {level.Name}: result={world.Result} after {world.Tick / GameWorld.TicksPerSecond / 60.0:0.0} min, " +
                              $"{sw.Elapsed.TotalMicroseconds / Math.Max(1, world.Tick):0} us/tick, captures={captures}");
                foreach (var team in world.ActiveTeams)
                {
                    var ships = world.Ships.Where(s => s.Team == team).ToList();
                    sb.AppendLine($"   {team,-10} planets={world.Planets.Count(p => p.Owner == team),2} " +
                                  $"kills={ships.Sum(s => s.Kills),3} deaths={ships.Sum(s => s.Deaths),3} " +
                                  $"captures={ships.Sum(s => s.Captures),2}{(world.Eliminated.Contains(team) ? "  ELIMINATED" : "")}");
                }
                sb.AppendLine($"   Neutral    planets={world.Planets.Count(p => p.Owner == Team.Neutral),2}");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"== {level.Level} {level.Name}: EXCEPTION {ex}");
            }
        }
        return sb.ToString();
    }

    sealed record Outcome(bool Finished, bool ByConquest, double Minutes, int Eliminated, int Captures, int PeakWorlds, int PeakShips, bool RivalsWon, int PlayerWorlds);

    /// <summary>
    /// Compares rules: the same seeds and difficulty levels played under each fleet rule.
    /// Reports how many games finish within the time limit, how they ended, and how close leaders got.
    /// </summary>
    public static string Compare(int seedsPerLevel = 6, int minutes = 40)
    {
        int maxTicks = GameWorld.TicksPerSecond * 60 * minutes;
        var sb = new StringBuilder();
        sb.AppendLine($"Bot-only games, 4 empires x 4 ships, {seedsPerLevel} seeds per level, {minutes}-minute limit, conquest at 60%.");
        sb.AppendLine("The autopilot player's side always flies at Lieutenant; \"level\" is the rivals' difficulty.");
        sb.AppendLine();
        sb.AppendLine("fleet rule  level       finished  rivals-won  your-worlds  conquest  elim'd  avg-min  captures  peak-worlds  peak-ships");

        foreach (var rule in new[] { FleetRule.Fixed, FleetRule.ScaleWithWorlds })
        {
            var all = new List<Outcome>();
            foreach (var level in DifficultyProfile.Levels)
            {
                var games = Enumerable.Range(1, seedsPerLevel).Select(seed => Play(rule, level.Level, seed, maxTicks)).ToList();
                all.AddRange(games);
                sb.AppendLine(Row(Label(rule), $"{level.Level} {level.Name}", games));
            }
            sb.AppendLine(Row(Label(rule), "ALL", all));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    static string Label(FleetRule rule) => rule == FleetRule.Fixed ? "fixed" : "grow&shrink";

    static Outcome Play(FleetRule rule, int level, int seed, int maxTicks)
    {
        var world = new GameWorld(new GameSettings
        {
            PlayerTeam = Team.Federation, Opponents = 3, ShipsPerEmpire = 4, AlliedBots = 3,
            Difficulty = level, Seed = seed * 100 + level, PlayerAutopilot = true, FleetRule = rule,
        });
        int captures = 0, peak = 0, peakShips = 0;
        world.MessageAdded += m => { if (m.Text.Contains(" captured from ")) captures++; };
        while (world.Result == GameResult.None && world.Tick < maxTicks)
        {
            world.Step();
            if (world.Tick % 30 == 0)
            {
                peak = Math.Max(peak, world.ActiveTeams.Max(t => world.Planets.Count(p => p.Owner == t)));
                peakShips = Math.Max(peakShips, world.ActiveTeams.Max(world.AliveShips));
            }
        }
        bool finished = world.Result != GameResult.None;
        return new Outcome(finished, finished && world.EndReason.Contains("conquered"),
            world.Tick / (double)GameWorld.TicksPerSecond / 60, world.Eliminated.Count, captures, peak, peakShips, world.Result == GameResult.Defeat, world.Planets.Count(p => p.Owner == world.PlayerTeam));
    }

    static string Row(string rule, string label, List<Outcome> games)
    {
        var done = games.Where(g => g.Finished).ToList();
        string avgMin = done.Count > 0 ? done.Average(g => g.Minutes).ToString("0.0") : "-";
        return $"{rule,-11} {label,-12} {done.Count,3}/{games.Count,-4} {games.Count(g => g.RivalsWon),10}  {games.Average(g => g.PlayerWorlds),11:0.0}  {games.Count(g => g.ByConquest),8}  " +
               $"{games.Average(g => g.Eliminated),6:0.0}  {avgMin,7}  {games.Average(g => g.Captures),8:0.0}  {games.Average(g => g.PeakWorlds),11:0.0}  {games.Average(g => g.PeakShips),10:0.0}";
    }

    /// <summary>
    /// Race balance: four-empire games with every bot at the same skill (Lieutenant, which is also the ally level),
    /// rotating which race the autopilot "player" flies. Reports wins and average worlds held per race.
    /// </summary>
    public static string RaceBalance(int games = 40, int minutes = 40)
    {
        int maxTicks = GameWorld.TicksPerSecond * 60 * minutes;
        var wins = RaceStats.Empires.ToDictionary(t => t, _ => 0);
        var worlds = RaceStats.Empires.ToDictionary(t => t, _ => 0.0);
        var eliminated = RaceStats.Empires.ToDictionary(t => t, _ => 0);
        int finished = 0;

        for (int g = 0; g < games; g++)
        {
            var world = new GameWorld(new GameSettings
            {
                PlayerTeam = RaceStats.Empires[g % 4], Opponents = 3, ShipsPerEmpire = 4, AlliedBots = 3,
                Difficulty = DifficultyProfile.Ally.Level, Seed = 5000 + g, PlayerAutopilot = true,
            });
            while (world.Result == GameResult.None && world.Tick < maxTicks) world.Step();

            foreach (var t in RaceStats.Empires)
            {
                worlds[t] += world.Planets.Count(p => p.Owner == t);
                if (world.Eliminated.Contains(t)) eliminated[t]++;
            }
            if (world.Result == GameResult.None) continue;
            finished++;
            // The winner is the player's team on Victory; otherwise the empire holding the most worlds.
            var winner = world.Result == GameResult.Victory
                ? world.PlayerTeam
                : RaceStats.Empires.Where(t => t != world.PlayerTeam).MaxBy(t => world.Planets.Count(p => p.Owner == t));
            wins[winner]++;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{games} four-empire games, all bots at {DifficultyProfile.Ally.Name}, {minutes}-minute limit; {finished} finished.");
        sb.AppendLine();
        sb.AppendLine("race         wins  avg-worlds-at-end  eliminated");
        foreach (var t in RaceStats.Empires)
            sb.AppendLine($"{t,-12} {wins[t],4}  {worlds[t] / games,17:0.0}  {eliminated[t],10}");
        return sb.ToString();
    }

    /// <summary>
    /// Difficulty ladder (ISS-002): one-on-one games, the autopilot player's side (always Lieutenant) against a single
    /// rival empire at each level, equal ships, rotating races. Harder levels should win more.
    /// </summary>
    public static string DifficultyLadder(int gamesPerLevel = 16, int minutes = 30)
    {
        int maxTicks = GameWorld.TicksPerSecond * 60 * minutes;
        var sb = new StringBuilder();
        sb.AppendLine($"One-on-one games: your side (Lieutenant) vs one rival empire, 4 ships each, {gamesPerLevel} games per level, {minutes}-minute limit.");
        sb.AppendLine();
        sb.AppendLine("rival level   rival-wins  your-wins  your-worlds  rival-worlds");
        foreach (var level in DifficultyProfile.Levels)
        {
            int rivalWins = 0, playerWins = 0;
            double playerWorlds = 0, rivalWorlds = 0;
            for (int g = 0; g < gamesPerLevel; g++)
            {
                var world = new GameWorld(new GameSettings
                {
                    Seed = 9000 + g, PlayerAutopilot = true, PlayerTeam = RaceStats.Empires[g % 4], Opponents = 1,
                    ShipsPerEmpire = 4, AlliedBots = 3, Difficulty = level.Level,
                });
                while (world.Result == GameResult.None && world.Tick < maxTicks) world.Step();
                var rival = world.ActiveTeams.First(t => t != world.PlayerTeam);
                playerWorlds += world.Planets.Count(p => p.Owner == world.PlayerTeam);
                rivalWorlds += world.Planets.Count(p => p.Owner == rival);
                if (world.Result == GameResult.Defeat) rivalWins++;
                if (world.Result == GameResult.Victory) playerWins++;
            }
            sb.AppendLine($"{level.Level} {level.Name,-11} {rivalWins,6}/{gamesPerLevel,-3} {playerWins,6}/{gamesPerLevel,-3} " +
                          $"{playerWorlds / gamesPerLevel,11:0.0}  {rivalWorlds / gamesPerLevel,12:0.0}");
        }
        return sb.ToString();
    }

    /// <summary>
    /// Torpedo accuracy by way of aiming (ISS-013 balance check): target lock (aimed where the target will be, no
    /// error), aiming by hand straight at the ship (no lead, no error), and each difficulty level's own bot gunnery
    /// (its lead and aim error). The shooter is the player's ship, flying a slow circle and firing every 2/3 second
    /// when in torpedo range; the target is one enemy bot at each difficulty level, flying and dodging under its own
    /// brain. Neither ship can be destroyed, and the bot is brought back to 700 units if it wanders beyond 1200, so
    /// every run is a long, even duel in deep space. A hit is a torpedo that ends on a ship before its time runs out.
    /// </summary>
    public static string AimCheck(int seedsPerCell = 8, int seconds = 120)
    {
        var methods = new List<(string name, Func<Ship, Ship, Random, double> aim)>
        {
            ("target lock (lead, no error)", (me, t, _) => Geo.LeadAngle(me.Pos, t.Pos, t.Velocity, me.Stats.TorpSpeed)),
            ("by hand at the ship (no lead)", (me, t, _) => Geo.AngleOf(t.Pos - me.Pos)),
        };
        foreach (var p in DifficultyProfile.Levels)
            methods.Add(($"{p.Level} {p.Name} bot aim", (me, t, rng) =>
                (p.LeadTargets ? Geo.LeadAngle(me.Pos, t.Pos, t.Velocity, me.Stats.TorpSpeed) : Geo.AngleOf(t.Pos - me.Pos))
                + Geo.Gaussian(rng) * p.AimErrorDeg));

        var sb = new StringBuilder();
        sb.AppendLine($"Torpedo hit rate by way of aiming, against one enemy bot at each difficulty level " +
                      $"({seedsPerCell} duels of {seconds}s per cell; bots dodge from Commander up).");
        sb.AppendLine();
        sb.Append($"{"aim",-32}");
        foreach (var p in DifficultyProfile.Levels) sb.Append($"{p.Name,12}");
        sb.AppendLine($"{"all",8}");

        foreach (var (name, aim) in methods)
        {
            sb.Append($"{name,-32}");
            int allShots = 0, allHits = 0;
            foreach (var level in DifficultyProfile.Levels)
            {
                int shots = 0, hits = 0;
                for (int seed = 0; seed < seedsPerCell; seed++)
                {
                    var (s, h) = AimDuel(level.Level, seed, seconds, aim);
                    shots += s;
                    hits += h;
                }
                allShots += shots;
                allHits += hits;
                sb.Append($"{100.0 * hits / Math.Max(1, shots),11:0}%");
            }
            sb.AppendLine($"{100.0 * allHits / Math.Max(1, allShots),7:0}%");
        }
        return sb.ToString();
    }

    static (int shots, int hits) AimDuel(int level, int seed, int seconds, Func<Ship, Ship, Random, double> aim)
    {
        var w = new GameWorld(new GameSettings
        {
            Seed = 7000 + seed, PlayerTeam = RaceStats.Empires[seed % 4], Opponents = 1, ShipsPerEmpire = 1,
            AlliedBots = 0, Difficulty = level, FleetRule = FleetRule.Fixed,
        });
        var me = w.Player;
        var enemy = w.Ships.First(s => s.Team != w.PlayerTeam);
        var rng = new Random(seed);

        // Deep space: the point furthest from every planet, so planets never join in.
        Vector space = default;
        double best = -1;
        for (double x = 1000; x <= 9000; x += 250)
        for (double y = 1000; y <= 9000; y += 250)
        {
            var p = new Vector(x, y);
            double d = w.Planets.Min(pl => (pl.Pos - p).Length);
            if (d > best) { best = d; space = p; }
        }
        me.Pos = space;
        me.Orbiting = null;
        me.Heading = me.DesiredHeading = 0;
        me.Warp = me.DesiredWarp = 3;
        enemy.Pos = space + new Vector(700, 0);
        enemy.Orbiting = null;

        int shots = 0, hits = 0;
        var mine = new Dictionary<Torpedo, int>();   // the player's torpedoes in flight, with their remaining life
        double torpRange = me.Stats.TorpSpeed * me.Stats.TorpLife * 0.8;
        for (int tick = 0; tick < seconds * GameWorld.TicksPerSecond; tick++)
        {
            me.Hull = enemy.Hull = 0;                 // nobody is destroyed: the duel runs its full length
            me.Energy = me.Stats.MaxEnergy;
            me.DesiredHeading = Geo.Norm(me.DesiredHeading + 0.5);   // a slow circle
            if ((enemy.Pos - me.Pos).Length > 1200)
            {
                enemy.Pos = me.Pos + Geo.Dir(rng.NextDouble() * 360) * 700;
                enemy.Orbiting = null;
            }

            double dist = (enemy.Pos - me.Pos).Length;
            if (tick % 20 == 0 && enemy.Alive && dist < torpRange && w.CanSee(me, enemy) && w.FireTorpedo(me, aim(me, enemy, rng)))
                shots++;
            foreach (var t in w.Torpedoes)
                if (t.Owner == me && !mine.ContainsKey(t)) mine[t] = t.Life;

            w.Step();

            foreach (var t in mine.Keys.ToList())
            {
                if (w.Torpedoes.Contains(t)) { mine[t] = t.Life; continue; }
                if (mine[t] > 1) hits++;   // gone before its time ran out: it hit a ship
                mine.Remove(t);
            }
        }
        return (shots, hits);
    }

    /// <summary>Renders the tactical and galaxy views of a mid-game world to PNG files (visual smoke test).</summary>
    public static void Snapshot(string folder)
    {
        var world = new GameWorld(new GameSettings { Seed = 7, PlayerAutopilot = true, Difficulty = 3 });
        while (world.Tick < 2400) world.Step();

        void Save(System.Windows.FrameworkElement view, int w, int h, string name)
        {
            view.Measure(new System.Windows.Size(w, h));
            view.Arrange(new System.Windows.Rect(0, 0, w, h));
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bmp.Render(view);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using var fs = System.IO.File.Create(System.IO.Path.Combine(folder, name));
            enc.Save(fs);
        }

        // The help panel as laid out in the smallest allowed window (MinWidth 1100 x MinHeight 720).
        var help = new System.Windows.Controls.Border
        {
            Background = System.Windows.Media.Brushes.Black,
            BorderBrush = UI.Palette.PlasmaBrush,
            BorderThickness = new System.Windows.Thickness(2),
            Padding = new System.Windows.Thickness(30, 22, 30, 22),
            Child = new System.Windows.Controls.TextBlock
            {
                Text = MainWindow.Help, FontSize = 14, LineHeight = 20,
                FontFamily = new System.Windows.Media.FontFamily("Consolas"), Foreground = UI.Palette.PlasmaBrush,
            },
        };
        help.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        Save(help, (int)Math.Ceiling(help.DesiredSize.Width), (int)Math.Ceiling(help.DesiredSize.Height), "help.png");

        foreach (var (radius, name) in new[] { (600.0, "tactical-zoomed-in.png"), (4000.0, "tactical-zoomed-out.png") })
            Save(new UI.TacticalView { World = world, ViewRadius = radius }, 1000, 700, name);
        // The nearest visible enemy as the player's target, to show the target brackets (ISS-013).
        var target = world.Ships.Where(s => s.Alive && s.Team != world.PlayerTeam && world.CanSee(world.Player, s))
            .MinBy(s => (s.Pos - world.Player.Pos).Length);
        var tactical = new UI.TacticalView { World = world, Target = target };
        Save(tactical, 1000, 700, "tactical.png");
        Save(new UI.GalaxyMapView { World = world, ViewRect = tactical.VisibleWorldRect }, 320, 320, "galaxy.png");
    }
}
