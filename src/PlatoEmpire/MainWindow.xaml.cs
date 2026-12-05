using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using PlatoEmpire.Game;
using PlatoEmpire.Play;
using Vector = PlatoEmpire.Game.Vector;   // galaxy coordinates (not WPF's System.Windows.Vector)
using PlatoEmpire.UI;

namespace PlatoEmpire;

public sealed record MessageVm(string Text, Brush Brush);

public partial class MainWindow : Window
{
    internal const string Help =
        "CONTROLS\n" +
        "  Left click ............ set course toward the point (engages warp 4 if stopped)\n" +
        "  Left click on an enemy  target it (click it again to stop targeting)\n" +
        "  Right click ........... fire photon torpedo at the target, aimed where it will be;\n" +
        "                          with no target, toward the mouse\n" +
        "  SPACE / T ............. fire photon torpedo straight ahead\n" +
        "  P ..................... fire phasers at the target; with no target, toward the mouse\n" +
        "  Shift+click ........... fire phasers toward the mouse (even with a target)\n" +
        "  0 - 9 (or keypad) ..... set warp speed        Up/Down  warp +1 / -1\n" +
        "  Left/Right ............ turn course 15 degrees\n" +
        "  S shields   O orbit planet   B bomb   U beam armies up   D beam armies down\n" +
        "  C cloak (Romulans only)\n" +
        "  O works at any speed near a planet: the ship heads in at warp 2 and enters orbit.\n" +
        "  + / - (or keypad) ..... zoom, as does the mouse wheel\n" +
        "  Click the galaxy map .. set a long-range course\n" +
        "  [ / ] ................. enemy difficulty      ESC or PAUSE key ... pause / resume\n" +
        "  H or F1 ............... this help\n" +
        "  ENTER or / ............ type a PLATO-style command (ENTER runs it, ESC cancels)\n\n" +
        "TYPED COMMANDS\n" +
        "  Directions are in degrees, clockwise like a compass: 0 = up, 90 = right, 180 = down,\n" +
        "  270 = left. (The original PLATO game used 0 = right, counter-clockwise.)\n" +
        "  w 6 ........ set warp 6                 w 5 90 ..... warp 5 on course 90\n" +
        "  c 270 ...... set course 270             t 45 ....... fire a torpedo toward 45\n" +
        "  p 90 ....... fire phasers toward 90     s .......... toggle shields (s up / s down)\n" +
        "  o orbit   b bomb   u beam up   d beam down   cloak   diff 4 (set difficulty 1-5)\n" +
        "  pause   help or ?\n" +
        "  Long forms also work: warp, course, torp, torpedo, phaser, phasers, shields, orbit, bomb,\n" +
        "  up, beamup, down, beamdown, difficulty.\n\n" +
        "HOW TO CONQUER THE GALAXY\n" +
        "  Every world holds armies. Orbit an enemy world and BOMB it down to 4 armies.\n" +
        "  Orbit one of your own worlds and BEAM UP armies (up to your ship's troop capacity).\n" +
        "  Return to the enemy world and BEAM DOWN: each army kills one defender, and once the\n" +
        "  defenders reach zero your next army captures the planet. Planets shoot at enemy ships,\n" +
        "  and orbiting your own planets refuels and repairs you. Destroyed ships respawn at a\n" +
        "  friendly world - an empire with no worlds and no ships has fallen.\n" +
        "  With GROW & SHRINK fleets (a setup option), fleet size follows the worlds you hold: lose\n" +
        "  worlds and lost ships aren't replaced; gain worlds and your shipyards build new ships.\n" +
        "  Your own ship always returns, but counts toward your empire's limit.\n" +
        "  WIN by toppling every rival, or by holding the conquest share of all worlds (chosen at\n" +
        "  setup) for 30 seconds. Rivals can win the same way - break their grip if they get close.\n\n" +
        "                                (click or press any key to close)";

    readonly GameSettings setup = new();
    readonly ObservableCollection<MessageVm> messages = [];
    readonly List<RadioButton> liveDiffButtons = [];
    GameWorld? world;
    Targeting? targeting;   // the player's target, shared rules with the phone (ISS-013)
    TimeSpan lastRenderTime;
    double accumulator;
    bool paused;
    int frame;

    public MainWindow()
    {
        InitializeComponent();
        HelpText.Text = Help;
        MessageList.ItemsSource = messages;
        BuildSetup();
        BuildLiveDifficulty();

        Tactical.MouseLeftButtonDown += Tactical_MouseLeftButtonDown;
        // Right click: a torpedo at the target, aimed where it will be; with no target, toward the mouse (ISS-013).
        Tactical.MouseRightButtonDown += (_, e) => { targeting?.FireTorpedo(MouseAim()); Tactical.Focus(); e.Handled = true; };
        Tactical.MouseMove += (_, e) => Tactical.MouseScreen = e.GetPosition(Tactical);
        Tactical.MouseLeave += (_, _) => Tactical.MouseScreen = null;
        Tactical.MouseWheel += (_, e) => Zoom(e.Delta > 0 ? 0.85 : 1 / 0.85);
        GalaxyMap.MapClicked += pos =>
        {
            if (world?.Player is { Alive: true } me) SteerToward(me, pos);
            Tactical.Focus();
        };

        CompositionTarget.Rendering += OnRendering;
        FitTo(this, SystemParameters.WorkArea);
    }

    /// <summary>
    /// Keeps the normal (restored) size inside the screen, so a centred window never pushes its title bar
    /// off the top on small or high-DPI screens (ISS-007).
    /// </summary>
    internal static void FitTo(Window window, Rect workArea)
    {
        window.MinWidth = Math.Min(window.MinWidth, workArea.Width);
        window.MinHeight = Math.Min(window.MinHeight, workArea.Height);
        window.Width = Math.Min(window.Width, workArea.Width);
        window.Height = Math.Min(window.Height, workArea.Height);

        // Centre in the work area ourselves: CenterScreen centres on the whole screen, taskbar included.
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = workArea.Left + (workArea.Width - window.Width) / 2;
        window.Top = workArea.Top + (workArea.Height - window.Height) / 2;
    }

    // ------------------------------------------------------------------ setup screen

    void BuildSetup()
    {
        AddChoices(RacePanel, "race",
            RaceStats.Empires.Select(t => (RaceStats.For(t).Name.ToUpperInvariant(), t)),
            setup.PlayerTeam, t =>
            {
                setup.PlayerTeam = t;
                var r = RaceStats.For(t);
                RaceDesc.Text = $"{r.Description}  (max warp {r.MaxWarp})";
                RaceDesc.Foreground = Palette.TeamBrush(t);
            });
        AddChoices(OpponentPanel, "opp", Enumerable.Range(1, 3).Select(i => (i.ToString(), i)), setup.Opponents, i => setup.Opponents = i);
        AddChoices(ShipsPanel, "ships", Enumerable.Range(1, 8).Select(i => (i.ToString(), i)), setup.ShipsPerEmpire, i => setup.ShipsPerEmpire = i);
        AddChoices(AlliesPanel, "allies", Enumerable.Range(0, 8).Select(i => (i.ToString(), i)), setup.AlliedBots, i => setup.AlliedBots = i);
        AddChoices(ConquestPanel, "conquest",
            new[] { ("60%", 60), ("75%", 75), ("90%", 90), ("OFF - ELIMINATION ONLY", 0) },
            setup.ConquestPercent, pct => setup.ConquestPercent = pct);
        AddChoices(FleetLimitPanel, "fleet",
            new[] { ("FIXED (ORIGINAL)", FleetRule.Fixed), ("GROW & SHRINK", FleetRule.ScaleWithWorlds) },
            setup.FleetRule, rule => setup.FleetRule = rule);
        AddChoices(SetupDiffPanel, "sdiff",
            DifficultyProfile.Levels.Select(d => ($"{d.Level} {d.Name.ToUpperInvariant()}", d.Level)),
            setup.Difficulty, level =>
            {
                setup.Difficulty = level;
                SetupDiffDesc.Text = DifficultyProfile.Get(level).Description;
            });
    }

    void BuildLiveDifficulty()
    {
        foreach (var d in DifficultyProfile.Levels)
        {
            var rb = MakeChoice(d.Level.ToString(), "ldiff", false);
            rb.ToolTip = $"{d.Name}: {d.Description}";
            int level = d.Level;
            rb.Checked += (_, _) =>
            {
                LiveDiffDesc.Text = $"{d.Name.ToUpperInvariant()} - {d.Description}";
                world?.SetDifficulty(level);
                Tactical.Focus();
            };
            liveDiffButtons.Add(rb);
            LiveDiffPanel.Children.Add(rb);
        }
    }

    static RadioButton MakeChoice(string label, string group, bool isChecked) => new()
    {
        Content = label,
        GroupName = group,
        IsChecked = isChecked,
        Style = (Style)Application.Current.FindResource("Choice"),
    };

    static void AddChoices<T>(Panel panel, string group, IEnumerable<(string label, T value)> items, T selected, Action<T> onPick)
    {
        foreach (var (label, value) in items)
        {
            var rb = MakeChoice(label, group, EqualityComparer<T>.Default.Equals(value, selected));
            rb.Checked += (_, _) => onPick(value);
            panel.Children.Add(rb);
        }
        onPick(selected);
    }

    void Start_Click(object sender, RoutedEventArgs e) => StartGame();

    void NewGame_Click(object sender, RoutedEventArgs e)
    {
        GameOverOverlay.Visibility = Visibility.Collapsed;
        SetupOverlay.Visibility = Visibility.Visible;
    }

    void Help_Click(object sender, MouseButtonEventArgs e) => HelpOverlay.Visibility = Visibility.Collapsed;

    void StartGame()
    {
        if (world != null)
        {
            world.MessageAdded -= AddMessage;
            world.GameEnded -= OnGameEnded;
        }

        world = new GameWorld(setup.Clone());
        targeting = new Targeting(world);
        messages.Clear();
        foreach (var m in world.Messages) AddMessage(m);
        world.MessageAdded += AddMessage;
        world.GameEnded += OnGameEnded;

        Tactical.World = world;
        GalaxyMap.World = world;
        liveDiffButtons[world.Difficulty.Level - 1].IsChecked = true;

        SetupOverlay.Visibility = Visibility.Collapsed;
        GameOverOverlay.Visibility = Visibility.Collapsed;
        HelpOverlay.Visibility = Visibility.Collapsed;
        paused = false;
        accumulator = 0;
        Tactical.Focus();
    }

    void OnGameEnded(GameResult result)
    {
        var me = world!.Player;
        GameOverTitle.Text = result == GameResult.Victory ? "V I C T O R Y" : "D E F E A T";
        GameOverText.Text =
            $"{world.EndReason}\n\n" +
            $"Game time {FormatTime(world.Tick)}   ·   Difficulty {world.Difficulty.Name}\n" +
            $"Kills {me.Kills}   ·   Planets captured {me.Captures}   ·   Ships lost {me.Deaths}";
        GameOverOverlay.Visibility = Visibility.Visible;
    }

    // ------------------------------------------------------------------ main loop

    void OnRendering(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == lastRenderTime) return;
        double dt = Math.Min(0.25, (now - lastRenderTime).TotalSeconds);
        lastRenderTime = now;

        if (world == null) return;
        bool running = !paused && world.Result == GameResult.None && SetupOverlay.Visibility != Visibility.Visible
                       && HelpOverlay.Visibility != Visibility.Visible;
        if (running)
        {
            accumulator += dt;
            const double step = 1.0 / GameWorld.TicksPerSecond;
            while (accumulator >= step)
            {
                world.Step();
                accumulator -= step;
            }
        }

        Tactical.Paused = paused;
        Tactical.Target = targeting?.Target;
        Tactical.InvalidateVisual();
        GalaxyMap.ViewRect = Tactical.VisibleWorldRect;
        GalaxyMap.InvalidateVisual();

        frame++;
        if (frame % 3 == 0) UpdateStatus();
        if (frame % 20 == 0) UpdateScoreboard();
    }

    static int ConquestSeconds(GameWorld w) => (int)Math.Ceiling(w.ConquestTicksRemaining / (double)GameWorld.TicksPerSecond);

    static string FormatTime(int ticks)
    {
        int secs = ticks / GameWorld.TicksPerSecond;
        return $"{secs / 60:00}:{secs % 60:00}";
    }

    void AddMessage(GameMessage m)
    {
        messages.Add(new MessageVm($"{FormatTime(m.Tick)}  {m.Text}", Palette.MessageBrush(m.Team)));
        while (messages.Count > 150) messages.RemoveAt(0);
        MessageScroll.ScrollToEnd();
    }

    void UpdateStatus()
    {
        if (world == null) return;
        var me = world.Player;
        var st = me.Stats;
        ShipTitle.Text = $"{me.Callsign}  {st.Name.ToUpperInvariant()} {me.Name.ToUpperInvariant()}";
        ShipTitle.Foreground = Palette.TeamBrush(me.Team);
        GameClock.Text = FormatTime(world.Tick);
        ShipLine1.Text = $"WARP {me.Warp:0.0} > {me.DesiredWarp:0} (max {me.EffectiveMaxWarp:0.#})   COURSE {me.Heading:000} > {me.DesiredHeading:000}";

        EnergyBar.Value = me.Energy / st.MaxEnergy;
        EnergyText.Text = $"{me.Energy:0}";
        HullBar.Value = 1 - me.HullFraction;
        HullText.Text = $"{100 * (1 - me.HullFraction):0}%";
        ShieldBar.Value = me.Shield / st.MaxShield;
        ShieldBar.Fill = me.ShieldsUp ? Palette.PlasmaBrush : Palette.PlasmaDim;
        ShieldText.Text = me.ShieldsUp ? "UP" : "DOWN";

        ShipLine2.Text = $"ARMIES {me.Armies}/{st.ArmyCapacity}   TORPS {st.MaxTorps - me.ActiveTorps}/{st.MaxTorps}   PHASER {(me.PhaserCooldown == 0 ? "READY" : "....")}\n" +
                         $"KILLS {me.Kills}   CAPTURES {me.Captures}   LOSSES {me.Deaths}\n" +
                         (targeting?.Target is { } target ? $"TARGET {target.Label.ToUpperInvariant()}" : "NO TARGET - CLICK AN ENEMY SHIP");

        string status;
        if (!me.Alive)
            status = me.Stranded ? "NO FRIENDLY WORLDS - CANNOT RESPAWN" : $"DESTROYED - NEW SHIP IN {me.RespawnTimer / GameWorld.TicksPerSecond + 1}s";
        else if (me.Orbiting is { } p)
        {
            string action = me.Action switch
            {
                OrbitAction.Bomb => " - BOMBING",
                OrbitAction.BeamUp => " - BEAMING UP",
                OrbitAction.BeamDown => " - BEAMING DOWN",
                _ => "",
            };
            status = $"ORBITING {p.Name.ToUpperInvariant()} [{GameWorld.OwnerName(p).ToUpperInvariant()}, {p.Armies} ARMIES]{action}";
        }
        else
        {
            var near = world.Planets.MinBy(pl => (pl.Pos - me.Pos).LengthSquared)!;
            double d = (near.Pos - me.Pos).Length;
            status = me.OrbitApproach is { } approach ? $"HEADING IN TO ORBIT {approach.Name.ToUpperInvariant()}" :
                     d <= GameWorld.OrbitApproachRange ? $"NEAR {near.Name.ToUpperInvariant()} - PRESS O TO ORBIT" :
                     me.DesiredWarp == 0 ? "ALL STOP - PRESS 1-9 FOR WARP" : $"NEAREST WORLD {near.Name.ToUpperInvariant()} @ {d:0}";
        }
        if (me.Cloaked) status += "   [CLOAKED]";
        ShipStatus.Text = status;
    }

    void UpdateScoreboard()
    {
        if (world == null) return;
        ScoreText.Inlines.Clear();
        ScoreText.Inlines.Add(new Run(world.Settings.FleetRule != FleetRule.Fixed
            ? "EMPIRE        WORLDS  SHIPS/MAX ARMIES\n"
            : "EMPIRE        WORLDS  SHIPS  ARMIES\n") { Foreground = Palette.PlasmaDim });
        foreach (var team in RaceStats.Empires.Where(world.ActiveTeams.Contains).Append(Team.Neutral))
        {
            var r = RaceStats.For(team);
            int worlds = world.Planets.Count(p => p.Owner == team);
            int armies = world.Planets.Where(p => p.Owner == team).Sum(p => p.Armies);
            var ships = world.Ships.Where(s => s.Team == team).ToList();
            string line = world.Eliminated.Contains(team)
                ? $"{r.Name.ToUpperInvariant(),-13} -- FALLEN --"
                : team == Team.Neutral
                    ? $"{r.Name.ToUpperInvariant(),-13} {worlds,6}      -  {armies,6}"
                    : $"{r.Name.ToUpperInvariant(),-13} {worlds,6}  {ships.Count(s => s.Alive),2}/{world.FleetCap(team),-2} {armies,6}";
            if (team == world.PlayerTeam) line += "  <";
            ScoreText.Inlines.Add(new Run(line + "\n") { Foreground = Palette.TeamBrush(team) });
        }

        if (world.ConquestEnabled)
        {
            ScoreText.Inlines.Add(new Run($"\nCONQUEST: HOLD {world.ConquestPlanetsNeeded} OF {world.Planets.Count} WORLDS\n") { Foreground = Palette.PlasmaDim });
            if (world.ConquestLeader is { } leader)
                ScoreText.Inlines.Add(new Run($"{RaceStats.For(leader).Plural.ToUpperInvariant()} WIN IN {ConquestSeconds(world)}s!\n")
                    { Foreground = Palette.TeamBrush(leader), FontWeight = FontWeights.Bold });
        }

        ScoreText.Inlines.Add(new Run("\nCAPTAIN             KILLS CAPT LOSS\n") { Foreground = Palette.PlasmaDim });
        foreach (var s in world.Ships.OrderByDescending(s => s.Kills * 2 + s.Captures * 3 - s.Deaths).Take(10))
        {
            string name = (s.IsPlayer ? "*" : " ") + s.Label;
            ScoreText.Inlines.Add(new Run($"{name,-20} {s.Kills,5} {s.Captures,4} {s.Deaths,4}\n") { Foreground = Palette.TeamBrush(s.Team) });
        }
    }

    // ------------------------------------------------------------------ input

    void Tactical_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Tactical.Focus();
        e.Handled = true;
        if (world?.Player is not { Alive: true } me) return;
        var screen = e.GetPosition(Tactical);
        var point = Tactical.ScreenToWorld(screen);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            world.FirePhaser(me, Geo.AngleOf(point - me.Pos));
        else if (!targeting!.Select(point, ClickReach(screen, point)))   // on an enemy ship: (un)target it
            SteerToward(me, point);                                       // anywhere else: steer there
    }

    /// <summary>How close (galaxy units) a click must be to a ship to target it: about 30 pixels, as on the phone,
    /// and never less than a torpedo's hit radius and a half.</summary>
    double ClickReach(Point screen, Vector point) =>
        Math.Max((Tactical.ScreenToWorld(new Point(screen.X + 30, screen.Y)) - point).Length, GameWorld.TorpedoHitRadius * 1.5);

    void SteerToward(Ship me, Vector target)
    {
        world!.SetCourse(me, Geo.AngleOf(target - me.Pos));
        if (me.DesiredWarp == 0 && me.Orbiting == null) world.SetWarp(me, Math.Min(4, me.Stats.MaxWarp));
    }

    double? MouseAim()
    {
        if (world?.Player is not { Alive: true } me || Tactical.MouseScreen is not { } m) return null;
        return Geo.AngleOf(Tactical.ScreenToWorld(m) - me.Pos);
    }

    void FireTorpAhead()
    {
        if (world?.Player is { Alive: true } me) world.FireTorpedo(me, me.Heading);
    }

    void Zoom(double factor) => Tactical.ViewRadius = Math.Clamp(Tactical.ViewRadius * factor, 600, 4000);

    void ChangeDifficulty(int delta)
    {
        if (world == null) return;
        int level = Math.Clamp(world.Difficulty.Level + delta, 1, DifficultyProfile.Levels.Length);
        liveDiffButtons[level - 1].IsChecked = true;
    }

    void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (CommandBox.IsKeyboardFocusWithin)
        {
            if (e.Key == Key.Enter)
            {
                ExecuteCommand(CommandBox.Text);
                CommandBox.Clear();
                Tactical.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                CommandBox.Clear();
                Tactical.Focus();
                e.Handled = true;
            }
            return;
        }

        if (SetupOverlay.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Enter) { StartGame(); e.Handled = true; }
            return;
        }
        if (HelpOverlay.Visibility == Visibility.Visible)
        {
            HelpOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }
        if (world == null || GameOverOverlay.Visibility == Visibility.Visible) return;

        var me = world.Player;
        e.Handled = true;
        switch (e.Key)
        {
            case >= Key.D0 and <= Key.D9:
                world.SetWarp(me, e.Key - Key.D0);
                break;
            case >= Key.NumPad0 and <= Key.NumPad9:
                world.SetWarp(me, e.Key - Key.NumPad0);
                break;
            case Key.Up:
                world.SetWarp(me, Math.Round(me.DesiredWarp) + 1);
                break;
            case Key.Down:
                world.SetWarp(me, Math.Max(0, Math.Round(me.DesiredWarp) - 1));
                break;
            case Key.Left:
                world.SetCourse(me, me.DesiredHeading - 15);
                break;
            case Key.Right:
                world.SetCourse(me, me.DesiredHeading + 15);
                break;
            case Key.Space:
            case Key.T:
                FireTorpAhead();   // always straight ahead, target or not (ISS-013)
                break;
            case Key.P:
                targeting?.FirePhaser(MouseAim());
                break;
            case Key.S:
                world.SetShields(me, !me.ShieldsUp);
                break;
            case Key.O:
                world.RequestOrbit(me);
                break;
            case Key.B:
                world.SetAction(me, OrbitAction.Bomb);
                break;
            case Key.U:
                world.SetAction(me, OrbitAction.BeamUp);
                break;
            case Key.D:
                world.SetAction(me, OrbitAction.BeamDown);
                break;
            case Key.C:
                world.SetCloak(me, !me.Cloaked);
                break;
            case Key.OemPlus:
            case Key.Add:
                Zoom(0.85);
                break;
            case Key.OemMinus:
            case Key.Subtract:
                Zoom(1 / 0.85);
                break;
            case Key.OemOpenBrackets:
                ChangeDifficulty(-1);
                break;
            case Key.OemCloseBrackets:
                ChangeDifficulty(+1);
                break;
            case Key.Escape:
            case Key.Pause:
                paused = !paused;
                break;
            case Key.H:
            case Key.F1:
                HelpOverlay.Visibility = Visibility.Visible;
                break;
            case Key.Enter:
            case Key.OemQuestion:
                CommandBox.Focus();
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    /// <summary>PLATO-style typed commands, e.g. "w 6", "c 270", "w 5 90", "t 45", "p 90".</summary>
    void ExecuteCommand(string text)
    {
        if (world == null) return;
        var me = world.Player;
        var parts = text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;
        double? Arg(int i) => parts.Length > i && double.TryParse(parts[i], out var v) ? v : null;

        switch (parts[0])
        {
            case "w" or "warp" when Arg(1) is { } warp:
                if (Arg(2) is { } heading) world.SetCourse(me, heading);
                world.SetWarp(me, warp);
                break;
            case "c" or "course" when Arg(1) is { } course:
                world.SetCourse(me, course);
                break;
            case "t" or "torp" or "torpedo" when Arg(1) is { } dir:
                world.FireTorpedo(me, dir);
                break;
            case "p" or "phaser" or "phasers" when Arg(1) is { } dir:
                world.FirePhaser(me, dir);
                break;
            case "s" or "shields" or "shield":
                world.SetShields(me, parts.Length > 1 ? parts[1] is "up" or "on" : !me.ShieldsUp);
                break;
            case "o" or "orbit":
                world.RequestOrbit(me);
                break;
            case "b" or "bomb":
                world.SetAction(me, OrbitAction.Bomb);
                break;
            case "u" or "up" or "beamup":
                world.SetAction(me, OrbitAction.BeamUp);
                break;
            case "d" or "down" or "beamdown":
                world.SetAction(me, OrbitAction.BeamDown);
                break;
            case "cloak":
                world.SetCloak(me, !me.Cloaked);
                break;
            case "diff" or "difficulty" when Arg(1) is { } level:
                ChangeDifficulty((int)level - world.Difficulty.Level);
                break;
            case "pause":
                paused = !paused;
                break;
            case "help" or "?":
                HelpOverlay.Visibility = Visibility.Visible;
                break;
            default:
                world.Post($"Unknown command '{text.Trim()}'. Try: w 6, c 270, t 45, p 90, o, b, u, d, s, help", null);
                break;
        }
    }
}
