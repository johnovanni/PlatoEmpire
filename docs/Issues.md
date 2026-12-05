# Issues

Bugs and change requests for the PLATO Empire recreation. Each issue is analysed and given a proposed fix here
first; code changes start only once the issue is approved.

**Status values:** Open · Approved · Fixed (awaiting verification) · Closed · Deferred · Rejected · Won't fix

**Requirements and tests:** this project has no formal requirements document. Issues reference the behaviour
documented in [original-vs-recreation.md](original-vs-recreation.md) and the README, and the existing xUnit test
classes in `tests/PlatoEmpire.Tests`.

| ID | Title | Type | Status |
|---|---|---|---|
| [ISS-001](#iss-001-bots-dont-play-to-their-races-strengths) | Bots don't play to their race's strengths | Enhancement (balance) | Closed |
| [ISS-002](#iss-002-higher-difficulty-relies-on-a-damage-bonus-instead-of-smarter-play) | Higher difficulty relies on a damage bonus instead of smarter play | Enhancement | Closed |
| [ISS-003](#iss-003-torpedo-detonation-area-damage-and-burst-fire-are-missing) | Torpedo detonation, area damage and burst fire are missing | Enhancement (fidelity) | Rejected |
| [ISS-004](#iss-004-ship-names-can-repeat-in-large-grow--shrink-fleets) | Ship names can repeat in large Grow & shrink fleets | Change request | Closed |
| [ISS-005](#iss-005-shipyards-can-build-one-ship-past-the-fleet-limit) | Shipyards can build one ship past the fleet limit | Bug (minor) | Closed |
| [ISS-006](#iss-006-the-app-has-no-icon) | The app has no icon | Change request | Closed |
| [ISS-007](#iss-007-the-window-can-open-larger-than-the-screen-with-its-title-bar-out-of-reach) | The window can open larger than the screen, with its title bar out of reach | Bug | Closed |
| [ISS-008](#iss-008-the-game-cant-be-played-on-a-phone) | The game can't be played on a phone | Change request | Approved (stage 3 of 4 in progress) |
| [ISS-009](#iss-009-phone-controls-can-be-lost-when-the-screen-size-changes) | Phone controls can be lost when the screen size changes | Bug | Closed |
| [ISS-010](#iss-010-on-the-phone-you-can-only-fire-where-youre-steering) | On the phone, you can only fire where you're steering | Change request | Closed |
| [ISS-011](#iss-011-on-the-phone-a-new-game-opens-on-the-last-games-winlose-screen) | On the phone, a new game opens on the last game's Win/Lose screen | Bug | Closed |
| [ISS-012](#iss-012-on-windows-orbiting-at-speed-just-says-too-fast) | On Windows, orbiting at speed just says "too fast" | Change request | Closed |
| [ISS-013](#iss-013-on-windows-you-cant-click-a-ship-to-target-it-as-on-the-phone) | On Windows, you can't click a ship to target it as on the phone | Change request | Closed |

---

## ISS-001: Bots don't play to their race's strengths

- **Type:** Enhancement (balance)
- **Status:** Closed 2026-10-17 at the user's request; released in v1.1.0. (Approved and implemented 2026-10-17.)
- **Reported:** 2026-10-17, from the gameplay review. Originally raised for Orions only; widened on 2026-10-17 to
  cover all four races.

### Problem

Every race's bots play the same way, so the race differences only show up as stat numbers. The Orions suffer most:
they're the weakest race in the recreation. In the `--races` balance test (40 four-empire games, all bots at
Lieutenant) they averaged **3.7 worlds** at the end against 6.0–7.1 for the other races, won no games, and were
eliminated twice. In the original game the Orions usually won the tournaments.

### Cause

`BotBrain` gives every race the same behavior; only Romulan cloaking differs.

The Orions are hit hardest because their strengths are all about mobility (fastest speed, acceleration, turning and
torpedoes; 8-army troop capacity; fastest energy regeneration), and no bot behavior uses them. Orion bots bomb planets
from orbit and fight even battles like everyone else, where their weak weapons, hull and shields lose. Their
logistics advantage is large and unused: combining troop capacity and speed, an Orion moves about 1.5× as many
armies per minute as a Federation or Klingon ship and about 2× a Romulan.

The other races' strengths are also underused: Federation shields and phaser range, Klingon agility, and Romulan
firepower (beyond the cloak ambush).

### Affected

- `Game/BotBrain.cs`: planning (`Think`), target choice (`PickEnemy`), retreat rules and fighting (`Fight`).
- [original-vs-recreation.md](original-vs-recreation.md), "Race balance testing": the documented Orion weakness.

### Tests

- **No test fails.** This is a balance problem, not a rule violation.
- **Test gap:** `RaceTests` only checks the race stat numbers. Nothing checks that each race's bots play to their
  strengths, and the `--races` balance check isn't part of the automated test run.

### Proposed fix

Add a per-race **doctrine** that adjusts bot behavior on top of the difficulty level. Each empire is a single race,
so every doctrine must still cover the whole conquest cycle (bomb, ferry, capture, defend). Doctrines **shift
priorities**; they don't lock a race out of any job.

| Race | Strengths (current stats) | Weaknesses | Doctrine |
|---|---|---|---|
| **Federation** | Medium speed and weapons, strongest shields (100) with Romulans, longest phaser range (700) with Klingons, 6 armies | No standout specialty | **Steady line.** The best ship for sitting in orbit under fire, so it leads **bombing** and **defends** home worlds. Fights at the edge of its phaser range, and stays near allies rather than chasing alone |
| **Klingon** | Medium speed and weapons, the most agile medium ship (turn 7, acceleration 0.18), 6 armies | Lighter shields (90) | **Aggressive hunter.** Engages from further away, presses attacks on damaged ships, and pursues them. Uses its agility to circle at close range. Prioritizes enemy **troop carriers** and ships bombing Klingon worlds. Retreats a little later than average |
| **Romulan** | Strongest phasers (35) and torpedoes (26), cloak, strong shields (100) | Slowest ship (warp 7) and slowest turning; only 5 armies | **Ambush and siege.** Cloaked approach and ambush (already built). A good **bomber**, thanks to its firepower and shields. Doesn't chase faster ships (especially Orions) beyond short range. Fights near its own and contested worlds instead of crossing open space |
| **Orion** | Fastest ship (warp 9), quickest acceleration and turning, fastest torpedoes and energy regeneration, 8 armies | Weakest weapons (28 / 20), hull (85) and shields (85) | **Raider and transport.** **Ferries armies first**, capturing worlds that allies have bombed down. Avoids even fights, retreats early and breaks off when shields are low. **Hit and run** against slower ships from the edge of their phaser range. **Raids** poorly defended rear worlds and **intercepts** loaded troop carriers |

**How it's built:** a `RaceDoctrine` record of tuning values that `BotBrain` reads alongside the difficulty
profile, so each race's numbers live in one place and can be tuned with the `--races` test. For example:
preference weights for bombing versus ferrying, retreat threshold offset, engagement range, preferred fighting
distance, how far to chase faster ships, target priority for damaged ships and carriers, and whether to stay near
allies.

### Acceptance

- New unit tests show each doctrine in action:
  - **Orion:** chooses ferrying over bombing when a capturable world exists; disengages from a healthy Romulan.
  - **Klingon:** prefers a damaged enemy or a loaded troop carrier over a healthy, empty ship.
  - **Romulan:** stops chasing an Orion that pulls away beyond short range.
  - **Federation:** chooses bombing over ferrying when both are available, and fights from near its phaser range
    rather than closing in.
- In the `--races` test:
  - every race averages between 4.5 and 7.5 worlds;
  - no race wins more than half of the finished games;
  - no race is eliminated in more than 10% of games.
- Results are recorded in original-vs-recreation.md.

### Resolution

**Implemented as proposed**, in `Game/Doctrine.cs` (the `RaceDoctrine` record and the four doctrines) and
`Game/BotBrain.cs`. Two refinements came out of testing:

- **Romulan chase limit:** only applies to faster ships that are **pulling away**. As first written it applied to
  any faster ship more than 900 units away, and since every other race is faster, Romulans would almost never have
  started a fight.
- **Federation bombing preference** is tested comparatively (Federation bots ferry under half the time, Orions over
  75%) instead of "always bombs", because a race that never ferries could never capture anything.

**Two bugs found and fixed along the way:**

1. **Plans flip-flopped.** The new ferry-or-bomb choice was re-rolled on every planning step, so bots switched
   between the two every half-second and finished neither. The same re-rolling made bombing targets hop between
   planets; that part predates this issue. Bots now keep an unfinished bombing or ferry job while it's still valid.
2. **An Orion pinned itself against the galaxy edge.** It broke off a fight when its shields ran low, then rejoined
   on the next planning step, over and over. Meanwhile the edge avoidance only checked the course the bot *wanted*,
   not where the ship was actually heading. Orions now stay broken off until their shields recover to 60%, and edge
   avoidance also checks the ship's actual heading.

**Tests added:** `DoctrineTests` (14 tests: each race's doctrine, plus plan stickiness for every race), and Orion
variants of `BotTests.Bot_fighting_a_target_on_the_edge_stays_off_the_edge`. Some older tests assumed every bot
attacks any enemy; they now use a Klingon bot explicitly, because Orion bots deliberately avoid healthy,
better-armed ships. All 179 tests pass.

**Balance results** (`--races`, 40 games, all bots at Lieutenant):

| Race | Before | After |
|---|---|---|
| Federation | 6.0 worlds, 1 win | 6.4 worlds |
| Klingon | 6.8 worlds, 1 win | 6.3 worlds |
| Romulan | 7.1 worlds, 2 wins | 6.6 worlds |
| Orion | 3.7 worlds, eliminated 2× | 4.8 worlds |

Every race is inside 4.5–7.5 worlds and none was eliminated. **However, none of the 40 games finished** (before: 4),
so the "no race wins more than half" check passes only because there were no winners. With the races evenly
matched, equal-skill bot empires rarely break through. In the `--compare` test, finishes within 40 minutes went from
3 to 2 of 30 with fixed fleets, and from 12 to 10 of 30 with Grow & shrink fleets. A human player is expected to
tip the balance; ISS-002 (smarter difficulty) may also change this.

**To verify:** play-test, especially as and against Orions, then push.

---

## ISS-002: Higher difficulty relies on a damage bonus instead of smarter play

- **Type:** Enhancement
- **Status:** Closed 2026-10-17 at the user's request; released in v1.1.0. (Approved 2026-10-17 to follow ISS-001; implemented 2026-10-17.)
- **Reported:** 2026-10-17, from the gameplay review

### Problem

Raising the difficulty mostly makes enemy bots aim better, react faster and hit harder. The "hit harder" part is a
straight stat bonus: enemy bot weapons do 0.7× damage at Cadet, rising to 1.25× at Admiral. It breaks the fairness
principle that bots play by the same rules as the player, and the game-design review found it makes harder levels
feel unfair rather than smarter.

### Cause

`DifficultyProfile.DamageMultiplier` is applied to every enemy bot's torpedoes and phasers in
`GameWorld.DamageMultiplier`. Strategy barely changes between levels: from Lieutenant up, the main differences are
speed of reaction and accuracy.

### Affected

- `Game/Difficulty.cs` (`DamageMultiplier` and the per-level tactics flags).
- `Game/GameWorld.cs` (`DamageMultiplier`).
- `Game/BotBrain.cs` (tactics gated by difficulty).
- README "Difficulty" section, and the setup screen's level descriptions.

### Tests

- **No test fails.** Two existing tests enforce the current behavior and would change:
  - `DifficultyTests.Enemy_bot_weapons_scale_with_difficulty` requires the bonus.
  - `DifficultyTests.Each_level_is_at_least_as_hard_as_the_last` requires the multiplier to rise with each level.

### Proposed fix

1. Remove the damage multiplier: every ship's weapons do their race's normal damage at every level.
2. Make higher levels play smarter instead:
   - **Commander and above:** focus fire on damaged enemies and troop carriers; respond to the conquest countdown by
     attacking the leader's worlds; retreat before being destroyed rather than after.
   - **Admiral:** coordinate invasions (one ship bombs while another brings armies), and use race doctrines (ISS-001)
     fully. Lower levels apply the doctrines more loosely.
   - **Cadet and Ensign** stay simple, with slow reactions and poor aim.
3. Update the level descriptions shown on the setup screen and in the README.

### Acceptance

- Bot weapons do identical damage at every difficulty level (replaces the existing test).
- In bot-only games where the player's team stays at Lieutenant, rivals at Commander and Admiral win clearly more
  often than rivals at Cadet and Ensign, measured with `--selftest` or `--compare`.

### Dependency

Builds on the doctrine mechanism from ISS-001; best done after it.

### Resolution

**Implemented as proposed**, in `Game/Difficulty.cs`, `Game/Doctrine.cs`, `Game/BotBrain.cs` and `Game/GameWorld.cs`:

- **No damage bonus:** the multiplier is gone; every ship's weapons do their race's normal damage at every level.
- **Doctrine strength:** Cadet applies race doctrines at 40%, Ensign at 70%, Lieutenant and above in full.
  `RaceDoctrine.Scaled` blends the numbers toward default behavior; the on/off tactics (avoiding even fights, hit
  and run, raiding, giving up chases, breaking off) apply only from half strength. Lieutenant is unchanged, so the
  ISS-001 balance results still hold (rerun: identical).
- **Commander and above:** focus fire (a bonus for enemies that allies are already attacking, damaged ships and
  carriers); conquest response (while a rival holds the conquest countdown, bombing and invasion targets are limited
  to that rival's worlds, and its ships are preferred targets).
- **Admiral:** coordinated invasions. While more allies are bombing than bringing armies, an Admiral fetches armies;
  a loaded Admiral lands them on a world an ally is bombing.
- The setup screen's level descriptions and the README describe the new levels.

**A pre-existing problem found while measuring.** Once the damage bonus was removed, Commanders and Admirals proved
*weaker* than Lieutenants: Admiral bots captured about half as many worlds (30 versus 68 in a 4-game sample).
Switching the new tactics off made no difference, so the cause was older. Testing the old settings one at a time
showed **engagement range** was responsible: at 3,200 units, Admirals spent their time chasing distant ships instead
of conquering. With Lieutenant's 2,200 they captured 88. The damage bonus had been hiding this. **Engagement range is
now capped at 2,200 for Lieutenant and above**, and smarter target choice does the job range used to.

**Tests:** `SmartDifficultyTests` (11 tests). Each compares two levels to show the new behavior: doctrine strength,
Cadet Orions attacking where skilled ones don't, focus fire, conquest response, and both parts of coordinated
invasions. In `DifficultyTests`, the damage-bonus test is replaced by "bot weapons do the same damage at every level"
(torpedoes and phasers, levels 1, 3 and 5), and the level-ordering test now checks the new tactics and allows equal
engagement ranges. All 206 tests pass.

**Acceptance:** the original plan (finish rates in `--compare`) turned out not to work. Too few four-empire games
finish, and harder rivals mostly take worlds from each other rather than from you. A new **`--difficulty`** command
plays one-on-one games: your side at Lieutenant against one rival empire, equal ships, 16 games per level.

| Rival level | Rival wins | Your wins | Worlds at the end (you : rival) |
|---|---|---|---|
| Cadet | 0 / 16 | 14 / 16 | 15.0 : 6.4 |
| Ensign | 2 / 16 | 13 / 16 | 14.1 : 7.9 |
| Lieutenant | 6 / 16 | 6 / 16 | 11.4 : 11.7 |
| Commander | 11 / 16 | 3 / 16 | 9.4 : 13.4 |
| Admiral | 13 / 16 | 2 / 16 | 7.6 : 14.4 |

Each level beats the one below, and equal levels come out even.

**To verify:** play-test at Commander and Admiral (and Cadet, which no longer has its 30% damage handicap, so it
plays somewhat stronger than before).

---

## ISS-003: Torpedo detonation, area damage and burst fire are missing

- **Type:** Enhancement (fidelity to the original)
- **Status:** Rejected (decision 2026-11-08). Previously deferred on 2026-10-17.
- **Reported:** 2026-10-17, from the gameplay review
- **Decision (2026-10-17):** On hold because the extra commands would complicate the game's controls. Area damage
  alone needs no new controls and could be considered separately.
- **Decision (2026-11-08):** Rejected. Area damage, the one part that needed no new controls, was tried as an
  experiment to help a lone ship fighting several attackers, and made no meaningful difference:

  | Torpedo blast radius | Lone ship kills its target first (average over all 12 race pairings) |
  |---|---|
  | Off | 4.5% |
  | 100 units | 4.6% |
  | 200 units | 4.8% |
  | 300 units | 4.8% |

  Each figure is from 100 fights per race pairing, with one ship locked on one of three attackers and every ship
  at Lieutenant. The lone ship survives only about 4 seconds and lands too few hits (about 18 hull damage to its
  target) for the blast to matter. The experimental code was removed; the game is unchanged.

### Problem

The original Empire IV had three torpedo features the recreation lacks
(see [original-vs-recreation.md](original-vs-recreation.md), "Weapons and ship systems"):

- **Detonation:** detonate enemy torpedoes (`d`) and your own (`D`). Detonating enemy torpedoes was the main defense
  against them.
- **Area damage:** "Torp damage was area-of-effect", so one attacker could damage a whole group of ships orbiting a
  planet.
- **Burst fire:** `P` fired a burst of 3 torpedoes.

### Cause

Not implemented. Torpedoes in the recreation hit only the ship they touch, and can't be detonated.

### Affected

- `Game/GameWorld.cs`: torpedo update, a new detonate command, burst fire.
- `Game/BotBrain.cs`: bots using detonation defensively and burst fire offensively.
- `MainWindow.xaml.cs`: new keys and typed commands; the help screen.
- `UI/TacticalView.cs`: detonation and area-blast effects.
- README and original-vs-recreation.md (these rows move from ❌ to ✅).

### Tests

- **No test fails.** These are missing features.
- **Test gap:** none of the torpedo tests in `CombatTests` cover detonation, area damage or bursts.

### Proposed fix

1. **Area damage:** a torpedo that hits explodes and damages every enemy ship within 60 units, falling off with
   distance. As in the original, teammates' torpedoes still never hurt you. **Torpedoes keep detonating
   automatically on contact**; manual detonation (below) is an extra option, not a replacement. Torpedoes that
   reach the end of their range still vanish harmlessly.
2. **Detonation:**
   - **X:** detonate all enemy torpedoes within 400 units of your ship, for an energy cost. They burst harmlessly.
   - **Shift+X:** detonate all your own torpedoes in flight. Each explodes with area damage, which can catch a ship
     dodging past a torpedo.
3. **Burst fire:** **Shift+T** (and Shift+right-click) fires 3 torpedoes in a narrow spread, using 3 tubes and the
   matching energy.
4. **Typed commands:** `det`, `det own` and `burst 45`.
5. **Bots** detonate incoming torpedoes when they can't dodge them (higher difficulty levels), and use bursts
   against slow or orbiting targets.

**Key choice:** the original used `d`, `D` and `P`, but in this recreation **D** is beam down and **P** is phasers.
X and Shift+T avoid changing existing controls.

### Acceptance

- New `CombatTests` cover:
  - area damage hitting two nearby enemies but not a teammate;
  - detonation removing enemy torpedoes in range and spending energy;
  - detonating your own torpedoes damaging ships near them;
  - a burst firing 3 torpedoes and refusing when there aren't 3 free tubes.
- The help screen and README list the new controls; original-vs-recreation.md is updated.

---

## ISS-004: Ship names can repeat in large Grow & shrink fleets

- **Type:** Change request
- **Status:** Closed 2026-10-17 at the user's request; released in v1.1.0. (Approved 2026-10-17 with a change:
  beyond 39, reuse names with Roman numerals.)
- **Reported:** 2026-10-17, by the user: "Can we generate 39 names for each race?"

### Problem

Each race has 20 ship names. With **Grow & shrink** fleets, a side can be allowed up to 39 ships, so the 21st ship
and later reuse names ("R1 Praetor", then "R21 Praetor").

### Cause

GameWorld.AddShip takes names in order from RaceStats.ShipNames and starts over when the list runs out. The
largest possible fleet is 8 starting ships × 24 worlds ÷ 5 starting worlds = 38.4, rounded up to **39**.

### Affected

- Game/Races.cs: the four ShipNames lists.
- RaceTests.Each_race_has_twenty_distinct_ship_names (would become 39).

### Tests

- **No test fails**; 20 names per race is the current, tested design.
- **Test gap:** nothing checks the name count against the largest possible fleet.

### Proposed fix

1. Extend each race's list to **39 names**, keeping the existing 20 in the same order.
2. Replace the "twenty names" test with one that derives the largest possible fleet from the game's own limits
   (8 starting ships, all worlds held) and checks that every race has at least that many distinct names. If the
   limits ever change, the test fails instead of names silently repeating.
3. **Small related fix:** shipyards don't count stranded ships (destroyed ships waiting because their empire had no
   worlds) as part of the fleet. Normally a stranded ship returns before the shipyard acts: stranded ships retry
   every 30 ticks, the shipyard runs every 150 ticks (always also a retry tick), and ship updates run before the
   shipyard. **The gap:** if an empire with no worlds captures one on exactly a shipyard tick, and the capturing
   ship is updated *after* a stranded ship, that stranded ship has already been checked and found no world, so the
   shipyard builds a brand-new ship instead. That's one ship over the limit per occurrence. It's very rare, and
   running past 39 names would need it to happen repeatedly to an empire that then holds nearly every world.
   Counting stranded ships as part of the fleet closes the gap.

**Proposed new names (19 per race, in order after the current 20):**

- **Federation:** Ahwahnee, Bozeman, Challenger, Columbia, Discovery, Excelsior, Gettysburg, Hathaway, Horatio,
  Lakota, Melbourne, Merrimac, Monitor, Pegasus, Princeton, Stargazer, Sutherland, Thunderchild, Venture.
- **Klingon:** Buruk, Ch'Tak, Drovana, Hor'Cha, Kla'Diyus, Koraga, Ki'tang, M'Char, Malpara, Maht-H'a, Ning'tao,
  Orantho, Qu'Vat, Toh'Kaht, Vorn, Y'tem, T'Ong, Sompek, K'Vort.
- **Romulan:** Aj'rmr, Belhok, Dividices, Eletrix, Erinhe, Hrrhaen, Ihaekh, Llaiir, Mhiessan, Narada, Rhien, Vrax,
  Lleiset, Khellian, Ra'Kal, Hnaev, Tlaru, Siuren, Tal'Rihan.
- **Orion:** Barracuda, Blackbird, Cobra, Desperado, Falchion, Hellcat, Highwayman, Interloper, Kestrel, Mongoose,
  Outlaw, Predator, Prowler, Ravager, Renegade, Sabre, Shrike, Stiletto, Wolverine.

### Acceptance

- Every race has at least as many distinct names as the largest possible fleet (39 today).
- A fleet grown to 39 ships has no repeated names.
- An empire that captures a world on a shipyard tick, while its stranded ships wait, revives a stranded ship
  rather than building a new one (a test that recreates the timing exactly).

### Resolution

**Approved with a change** (2026-10-17): 39 names per race, and if a fleet ever needs more, "somehow", names are
reused with Roman numerals. Item 3 (the shipyard gap) wasn't part of the approval; it moved to
[ISS-005](#iss-005-shipyards-can-build-one-ship-past-the-fleet-limit).

- `Game/Races.cs`: each race now has the 39 names listed above, the original 20 first and in the same order.
  `RaceStats.ShipName(n)` names the nth ship; after the list runs out it reuses names with numerals, so the 40th
  Federation ship is "Enterprise II" and the 79th "Enterprise III". `RaceStats.ToRoman` formats the numerals.
- `Game/GameWorld.cs`: new ships are named with `ShipName`.
- **Tests:** `RaceTests` now checks that every race has at least as many distinct names as the largest possible
  fleet, worked out from the game's own limits (39 today), instead of a fixed count of 20. New tests cover the
  numeral naming (ships 1, 39, 40, 41, 78, 79 and 118), Roman numeral formatting, and uniqueness across 195 ships.
  All 193 tests pass.

---

## ISS-005: Shipyards can build one ship past the fleet limit

- **Type:** Bug (minor)
- **Status:** Closed 2026-10-17 at the user's request; released in v1.1.0. (Approved and fixed 2026-10-17.)
- **Reported:** 2026-10-17, split out of ISS-004 (item 3)

### Problem

With **Grow & shrink** fleets, an empire can occasionally build one more ship than its fleet limit allows.

### Cause

`GameWorld.RunShipyards` counts a fleet as its living ships plus destroyed ships waiting to return, but **not**
stranded ships (destroyed ships waiting because their empire had no worlds). Normally a stranded ship returns before
the shipyard acts: stranded ships retry every 30 ticks, the shipyard runs every 150 ticks (always also a retry
tick), and ship updates run before the shipyard. If an empire with no worlds captures one on exactly a shipyard
tick, and the capturing ship is updated *after* a stranded ship, that stranded ship has already been checked and
found no world, so the shipyard builds a brand-new ship instead.

### Affected

- `Game/GameWorld.cs`: `RunShipyards`.
- The rule in the README and original-vs-recreation.md that fleets are limited by worlds held.

### Tests

- **No test fails.** **Test gap:** `FleetLimitTests` has no test for an empire regaining a world while it has
  stranded ships.

### Proposed fix

Count stranded ships as part of the fleet in `RunShipyards`, so a regained world revives a stranded ship instead of
building a new one.

### Acceptance

- A test that recreates the timing exactly: an empire with stranded ships captures a world on a shipyard tick, and
  a stranded ship returns instead of a new ship being built.

### Resolution

- **Test first:** `FleetLimitTests.Capturing_a_world_on_a_shipyard_tick_revives_a_stranded_ship_instead_of_building_one`
  recreates the exact timing. An empire that started with 8 ships has lost every world: 7 ships are stranded, and
  the last (updated after them) captures a world on a shipyard tick. Before the fix it **failed**, with a 9th ship
  built. It now passes: no ship is built, and a stranded ship returns within a second.
- **Fix:** `GameWorld.RunShipyards` now counts every ship the empire owns, flying or not, so stranded ships count
  toward the fleet.
- All 194 tests pass.

---

## ISS-006: The app has no icon

- **Type:** Change request
- **Status:** Closed 2026-11-08, verified by the user; released in v1.2.0.
- **Reported:** 2026-10-25, while making icons for the qapow.com apps.

### Problem

The game shows the generic Windows icon in its title bar, on the taskbar and on `PlatoEmpire.exe` in Explorer. The
owner wants an icon of a Federation ship drawn in orange on black, with its shields up and the saucer at the top.

### Cause

No icon was ever added: `PlatoEmpire.csproj` has no `ApplicationIcon`, and `MainWindow` has no `Icon`.

### Affected

- `src/PlatoEmpire/PlatoEmpire.csproj`: the exe icon.
- `src/PlatoEmpire/MainWindow.xaml`: the title bar and taskbar icon.
- No game behaviour, rules or documentation change.

### Tests

- **No test fails.** This is new artwork, not a rule violation.
- **Test gap:** nothing checks that the app has an icon. It needs a check because a wrong resource path fails
  silently: the window falls back to the generic icon.

### Proposed fix

- Add `src/PlatoEmpire/Assets/PlatoEmpire.ico`, which has 16, 24, 32, 48, 64, 128 and 256 px images. It is
  rendered from an SVG drawing: a Federation ship in the game's plasma orange (`#FF9A1F`, glow `#FFD080`) on black,
  saucer to the top, inside a dashed shield bubble. The SVG source sits next to the .ico for future edits.
- Set `<ApplicationIcon>Assets\PlatoEmpire.ico</ApplicationIcon>` and add the file as a `<Resource>` in the csproj.
- Set `Icon="Assets/PlatoEmpire.ico"` on `MainWindow`.

### Acceptance

- `PlatoEmpire.exe` shows the ship icon in Explorer, and the running game shows it in the title bar and taskbar.
- A test fails if the icon resource cannot be loaded from the assembly.

### Resolution

- **Tests first:** `AppIconTests.Window_icon_is_embedded_with_every_size_from_16_to_256` loads
  `assets/platoempire.ico` from the assembly's WPF resources and checks it decodes with 16 to 256 px images.
  `AppIconTests.Exe_has_an_icon` checks that `PlatoEmpire.exe` carries a Win32 icon resource. Both **failed** before
  the fix (no resource; no exe icon) and pass now.
- **Fix:** added `Assets/PlatoEmpire.ico` (with its SVG source `Assets/PlatoEmpire.svg`), `ApplicationIcon` and a
  `Resource` item in `PlatoEmpire.csproj`, and `Icon="Assets/PlatoEmpire.ico"` on `MainWindow`.
- **Checked by running the game:** the ship icon shows on the exe, in the title bar and on the taskbar.
- All 208 tests pass.
- Released in v1.2.0.

---

## ISS-007: The window can open larger than the screen, with its title bar out of reach

- **Type:** Bug
- **Status:** Closed 2026-11-08, verified by the user; released in v1.2.0. (Approved 2026-10-25, with the request to
  start maximized.)
- **Reported:** 2026-10-25 by the owner: the main window sometimes opens too big for the screen and is hard to move.
  The owner also asked for the game to start maximized.

### Problem

On screens with less than about 920 device-independent pixels of usable height, the window opens taller than the
screen, and its title bar can end up above the top edge, so it can't be dragged. Examples are 1920×1080 at 125 %
scaling (about 816 usable) or 150 % (about 680), and 1366×768 at 100 % (about 728). The window can't be shrunk to
fit either, because its minimum size (1100×720) is also larger than some of these screens.

### Cause

`MainWindow.xaml` sets a fixed `Width="1440" Height="920"`, `MinWidth="1100" MinHeight="720"` and
`WindowStartupLocation="CenterScreen"`. Centering a window taller than the work area gives it a negative top, and
nothing limits the window to the screen.

### Affected

- `src/PlatoEmpire/MainWindow.xaml` and `MainWindow.xaml.cs`: startup window size, state and position.
- No game behaviour changes. The game screen already lays itself out for any window size.

### Tests

- **No test fails.** **Test gap:** nothing checks the main window's startup state or that its size fits the screen.

### Proposed fix

- Start the window maximized (`WindowState="Maximized"`), as the owner asked.
- Keep the normal (restored) size within the screen: in the constructor, limit `Width`/`Height` and
  `MinWidth`/`MinHeight` to `SystemParameters.WorkArea`, and centre the window in the work area (CenterScreen centres
  on the whole screen, so the taskbar can still cover the bottom). Then *Restore down* gives a window that is fully
  visible, with a reachable title bar.

### Acceptance

- A test checks that the main window starts maximized.
- A test checks that on a small work area (1280×680) the window's normal and minimum sizes fit inside it, and that
  on a large one the designed 1440×920 size is kept.
- A test checks that the restored window sits entirely inside the work area.
- Running the game: it opens maximized, and *Restore down* gives a window that can be moved.

### Resolution

- **Tests first:** `MainWindowTests.Main_window_starts_maximized` and
  `MainWindowTests.Normal_size_shrinks_to_fit_a_small_screen` **failed** before the fix (the window started `Normal`
  at 1440×920). `Normal_size_is_kept_on_a_large_screen` passed before and after, as intended.
- **Fix:** `MainWindow.xaml` sets `WindowState="Maximized"`. The constructor calls the new `MainWindow.FitTo`,
  which limits the normal and minimum sizes to `SystemParameters.WorkArea`.
- **Found while checking:** after *Restore down* on this PC (1920×1080 at 125 %), the title bar was reachable, but
  the bottom 56 px sat behind the taskbar, because `CenterScreen` centres on the whole screen. `FitTo` now centres
  the window in the work area itself. The test `Restored_window_sits_inside_the_work_area` was written with this
  change, not before it.
- **Checked by running the game:** it opens maximized, and *Restore down* gives a window at 0,0–1852,1012 physical
  px inside the 1920×1020 work area.
- All 212 tests pass.
- Released in v1.2.0.

---

## ISS-008: The game can't be played on a phone

- **Type:** Change request
- **Status:** Approved 2026-12-04; in progress. Stages 1 and 2 done 2026-12-04 (the owner found the prototype
  "definitely playable" after ISS-009 and ISS-010); stage 3 started 2026-12-04.
- **Reported:** 2026-12-04, by the owner: "What would it take to create a version of PlatoEmpire that I can play on
  my phone?" It must be playable on both iPhone (the owner's phone) and Android.

### Problem

The game only runs on Windows. It is built with WPF and controlled by keyboard and mouse: warp keys 0-9, letter keys
for shields, orbit, bombing, beaming and cloaking, typed commands, and mouse aiming. None of that works on a phone.

### Cause

- **The game core is almost portable already.** The rules, combat, races, bots, difficulty and fleet rules
  (`src/PlatoEmpire/Game`, about 1,800 lines) depend on Windows only through one math type,
  `System.Windows.Vector` (used in `BotBrain.cs`, `Entities.cs`, `GameWorld.cs` and `Geo.cs`).
- **The screen and controls are Windows-only.** The map, galaxy view, side panel and all input handling
  (`src/PlatoEmpire/UI` and `MainWindow`, about 1,200 lines) are WPF and assume a keyboard, mouse and large
  screen.

### Why a web app

- **Covers both phones from Windows.** A native iPhone app can only be built and signed on a Mac, and installing it
  beyond a test device needs Apple's developer account ($99/year). A web app has neither requirement.
- **Installs like an app.** Opened in Safari (iPhone) or Chrome (Android), it can be added to the home screen, gets
  its own icon and runs full-screen. Updates reach both phones as soon as they're published, with no app store.
- **Keeps the C# core and its tests.** Blazor WebAssembly runs the same C# game code in the browser.
- **App stores stay possible later.** The same web app could be wrapped as a store app; for iPhone that would
  still need a Mac, so it's a separate, later decision.

### Affected

- `src/PlatoEmpire/Game`: moved into a shared library; `System.Windows.Vector` replaced.
- `src/PlatoEmpire` (the Windows game) and `tests/PlatoEmpire.Tests`: reference the shared library. No
  behavior change.
- **New:** a web project for the phone version, its hosting, and a release step for it.
- README and original-vs-recreation.md: describe the phone version.

### Tests

- **No test fails.** This is a new version of the game, not a defect.
- **Test gap:** nothing tests the phone controls or layout. Planned coverage:
  - unit tests for the touch-control logic (taps and buttons into game commands), kept separate from drawing;
  - layout and touch checks in the built-in browser at phone screen sizes;
  - play-tests by the owner on iPhone, plus an Android check.

### Proposed fix

In four stages, each ending with something the owner can check:

1. **Shared core.** Move `src/PlatoEmpire/Game` into a new class library (`src/PlatoEmpire.Core`) with no
   Windows dependency, replacing `System.Windows.Vector` with a small vector type of our own. The Windows game
   and tests use the library. *Check:* all tests pass and the Windows game plays exactly as before.
2. **Playable prototype.** A Blazor WebAssembly app (`src/PlatoEmpire.Web`) that draws the map on an HTML
   canvas, in landscape, with basic touch controls: tap the map to set course, fire buttons for torpedoes and
   phasers (aimed at the last tap), a warp slider and a shields button. It has no setup screen yet, so it always
   starts a game against **one rival empire** (the setup screen's "Rival empires: 1", not one ship against one
   ship: each side still has a full fleet). Such games typically end in about 15 minutes; games against three
   rivals rarely finish within 40. It's published to a test page the owner opens on the iPhone. *Check:* the
   owner judges the feel, speed and readability; touch controls are adjusted over several rounds.
3. **Full game.**
   - **Setup screen:** race, rivals, ships, fleet rule, conquest share and difficulty, sized for touch.
   - **Context buttons:** orbit, bomb, beam up, beam down and cloak, shown only when they apply.
   - **Pop-up panels:** galaxy map, scoreboard and messages, instead of a permanent sidebar.
   - **Help:** written for touch controls.
   - **Pause and resume:** pause automatically when the app is switched away; resume a game in progress.
   - **Installing:** home-screen install with the ISS-006 ship icon, and offline play once installed.
4. **Release.** Build and publish the web version from GitHub Actions on version tags, alongside the Windows zip.

### Acceptance

- Playable in Safari on the owner's iPhone and in Chrome on an Android phone, in landscape.
- Can be added to the home screen and opened full-screen with the ship icon.
- Every game action is reachable by touch, with no keyboard; nothing important depends on sound.
- Runs smoothly (target 30 frames per second) on the owner's iPhone.
- The Windows version is unchanged, and all existing tests still pass.

### Progress

**Stage 1 (shared core): done 2026-12-04.**

- `src/PlatoEmpire/Game` moved (with its git history) into a new library, `src/PlatoEmpire.Core` (.NET 9, no
  Windows dependency), added to the solution. The Windows game and the tests reference it.
- `System.Windows.Vector` replaced by the game's own `Vector` (`src/PlatoEmpire.Core/Game/Vector.cs`) with the
  same name, members and operators, so the game code itself didn't change. Screen code that also uses WPF points
  says explicitly which `Vector` it means, and `TacticalView` gained a small `Offset` helper for the two places
  that move a screen point along a game direction.
- **New tests:** `VectorTests` (53 tests) checks every vector operation the game uses against WPF's own `Vector`,
  over 51 sets of random values. The only difference is rounding in the 16th-17th significant digit when dividing
  (WPF multiplies by the reciprocal); the game never divides a vector, so it can't affect play.
- **Checks:** all 265 tests pass. The seeded `--races` and `--difficulty` runs reproduce the earlier results
  digit for digit (6.4 / 6.3 / 6.6 / 4.8 worlds; rival wins 0, 2, 6, 11, 13 of 16), so games play out identically.
  The map renders correctly (`--snapshot`).

**Stage 2 (playable prototype): published 2026-12-04 at https://johnovanni.github.io/PlatoEmpire/; waiting for the owner's iPhone try-out.**

- **Shared session** (`src/PlatoEmpire.Core/Play`): `GameSession` runs the game clock from real time (at most
  0.25 s caught up after a pause, so switching apps doesn't fast-forward the battle), turns screen-independent
  commands into game actions, and collects new messages. `Snapshot` flattens what the player can see into a list
  of numbers once per frame (layout documented in the file; hidden cloaked enemies are left out).
  `GameSession.PhoneDefaults()`: one rival empire, at Ensign while the controls are tuned.
  **Tests:** `GameSessionTests` (12 tests) covers the clock, commands, snapshot contents and messages.
- **Web app** (`src/PlatoEmpire.Web`): Blazor WebAssembly with no Razor pages. `GameInterop.cs` exposes the
  session to JavaScript; `wwwroot/js/game.js` draws the map on a canvas (ported from the Windows map) and handles
  touch:
  - tap the map to steer there (since ISS-010, tapping an enemy ship targets it instead);
  - TORPEDO and PHASER buttons (bottom right; hold to keep firing) fire at the aim point, or straight ahead if
    nothing has been tapped;
  - warp slider and SHIELDS button (bottom left); zoom and PAUSE (top right); energy, hull and shield bars (top
    left); latest messages (top centre);
  - switching apps pauses the game; holding the phone upright shows "Turn your phone sideways to play."
- **Checked locally** in the built-in browser at an iPhone 14's landscape size (844x390): the game loads, tap to
  steer and aim, torpedoes, shields, zoom and pause all work, no console errors, and it draws a steady 30 frames per
  second. Portrait shows the rotate message.
- **Download:** about 3.3 MB on the first visit if GitHub Pages compresses the files, 8.5 MB if not; cached after
  that.
- **Publishing:** `.github/workflows/pages.yml` builds the web app and publishes it to
  `https://johnovanni.github.io/PlatoEmpire/` on changes to main. Pages was turned on (source: GitHub Actions)
  and the first publication succeeded on 2026-12-04; the live site loads and responds to taps with no errors.
- **Release signing:** the release workflow now also signs and verifies `PlatoEmpire.Core.dll`, the new DLL that
  holds the game rules, alongside `PlatoEmpire.exe` and `PlatoEmpire.dll`.
- **Noted for stage 3:** the welcome message says "(Press H for help.)", which comes from the shared game text and
  doesn't apply on a phone.
- **After the owner's first try-out (2026-12-04):** fixed ISS-009 (controls lost after zooming; pinch now zooms the
  map; controls fit smaller screens) and ISS-010 (tap a ship to target it; weapons lead the target), and
  republished. Both verified by the owner: "It's definitely playable."

**Stage 3 (full game): started 2026-12-04.**

- **Context buttons (done):** above the weapons, shown only when they apply:
  - **ORBIT** when a planet is within 560 (twice orbit range). If the ship is close and at warp 3 or less, it enters
    orbit at once, as on Windows; otherwise it heads for the planet at warp 2 and enters orbit on arrival, so there's
    no need to slow down by hand. Changing warp or steering elsewhere cancels the approach. The button stays lit
    while heading in.
  - **BOMB** in orbit of a world that isn't yours; **BEAM UP** in orbit of your own; **BEAM DOWN** in orbit with
    armies aboard. Each stays lit while under way; tap it again to stop. The game's own messages explain refusals
    (bays full, too few armies to bomb...).
  - **CLOAK** for Romulan ships only.
  - In `GameSession` (`Orbit`, `Bomb`, `BeamUp`, `BeamDown`, `ToggleCloak`, `OrbitCandidate`); snapshot format
    version 3 adds the orbit operation, the planet ORBIT would go to, whether the ship is heading in, and whether
    it can cloak. Leaving orbit is the warp slider, as before.
- **Setup screen (done):** shown when the page opens, after a game ends, and from the pause menu (NEW GAME). Same
  choices as Windows: empire (with its description and top speed), rival empires 1-3, ships per rival 1-8, allied
  ships 0-7, conquest share 60/75/90% or off, fleet rule, and difficulty 1-5 (with its description). Defaults stay at
  one rival and Ensign; the phone remembers the last choices. The choices scroll on small screens and ENGAGE stays in
  view. `GameSession.Setup` brings any out-of-range choice back into range.
- **Pause menu (done):** pausing (or switching apps) shows RESUME and NEW GAME in the middle of the screen, in place
  of the "PAUSED" text.
- **New tests** (`GameSessionTests`, 10): ORBIT appears only near a planet; enters at once when close and slow; heads
  in, slows and arrives from further out at speed; warp or steering cancels the approach; no planet near explains
  why; BOMB/BEAM start and stop orbit operations; only ships with a cloaking device cloak; the snapshot reports the
  orbit buttons' state; setup choices become the game settings; out-of-range choices are brought back. All 296
  tests pass.
- **Checked** in the built-in browser: ORBIT took the ship into orbit of Earth, BEAM UP appeared and loaded 6
  armies; a Romulan game against 2 rivals at Lieutenant started from the setup screen with CLOAK shown and working;
  the pause menu works; `empireLayoutCheck()` (now also with the context buttons at their fullest) finds no problems
  at all eight phone sizes.
- **Still to do in stage 3:** pop-up galaxy map, scoreboard and message log; help written for touch (the game's own
  texts still say "(Press H for help.)" and "Can cloak (C)"); resuming a game after the page is closed; home-screen
  install with the ship icon, and offline play.

### Open questions

- **Hosting:** decided 2026-12-04: GitHub Pages (`https://johnovanni.github.io/PlatoEmpire/`).
- **Default game on phones:** one rival empire is proposed for shorter sessions (still selectable up to three on
  the setup screen); the owner may prefer another default.
- **Scope of stage 2:** whether the prototype should be shown before stage 3 starts (recommended).

---

## ISS-009: Phone controls can be lost when the screen size changes

- **Type:** Bug
- **Status:** Closed 2026-12-04, verified by the owner on the iPhone ("It's definitely playable"). Approved and fixed
  2026-12-04.
- **Reported:** 2026-12-04 by the owner, trying the ISS-008 prototype on an iPhone: "I changed the screen size and lost
  access to controls."
- **Related:** ISS-008 (phone version), stage 2.

### Problem

After the screen size changed on the owner's iPhone, the game's controls could no longer be used. Exactly what
changed isn't known yet (see Open questions).

### Cause

Two likely causes, found while reproducing in the built-in browser:

1. **The controls have fixed sizes and don't adapt to smaller screens.** Buttons, the warp box and the status
   panel are sized in fixed pixels and pinned to the screen edges, so on a smaller visible area they crowd and
   overlap. A smaller area happens on small phones, and on any iPhone when Safari's page zoom ("aA" menu) is
   raised. Reproduced:
   - at 568×320 (an iPhone SE in landscape, or a larger iPhone zoomed to about 150%), the messages run over the
     status bars and zoom buttons, and SHIELDS sits against PHASER; still usable;
   - at 440×210 (a larger iPhone zoomed to about 200%), SHIELDS disappears behind PHASER, the warp box runs into
     the weapon buttons and almost no map is left.
2. **Pinch-zooming.** iPhone Safari lets users pinch-zoom any page, ignoring the page's request not to
   (``user-scalable=no``), as an Apple accessibility rule. Zooming in pushes the edge-pinned controls out of view.
   Not reproducible in the built-in browser, which can't pinch.

### Affected

- ``src/PlatoEmpire.Web/wwwroot/css/app.css``: control sizes and positions.
- ``src/PlatoEmpire.Web/wwwroot/js/game.js``: zoom handling and layout updates.
- ``src/PlatoEmpire.Web/wwwroot/index.html``.

### Tests

- **No test fails.** **Test gap:** nothing checks the phone layout. The ISS-008 plan's layout checks at phone sizes
  weren't automated, and stage 2 was only checked at one size (844×390).

### Proposed fix

1. **Controls that fit any screen:** size the buttons, warp box, status panel and messages relative to the screen
   (with minimum sizes for fingers), so they never overlap and always leave most of the map visible. Small screens
   get a compact layout: shorter labels and stacked buttons.
2. **Stay in view:** keep the controls positioned on the part of the page actually visible, using the browser's
   visual-viewport information, so they can't be zoomed off screen.
3. **Block accidental zooming** where Safari allows it: pinch and double-tap gestures on the game itself.
4. **Automated layout check:** a small check built into the page that reports any control overlapping another or
   outside the visible area, run in the built-in browser at common phone sizes: iPhone SE (568×320), iPhone 14
   (844×390), iPhone Pro Max (932×430) and a typical Android phone (800×360), each also at 150% and 200% zoom.

### Acceptance

- At every size above, every control is fully visible, none overlap, and the map keeps most of the screen.
- On the owner's iPhone, controls stay usable after changing Safari's page zoom and after pinching.

### Owner's answers (2026-12-04)

- **The controls were lost after zooming in with the game's own + button**, not with page zoom.
- **Pinch-zooming didn't work at all** (the page blocks it). The owner would like pinch to zoom.

**Revised likely cause:** tapping + quickly counts as a double-tap, which iPhone Safari treats as "zoom the page".
The game cancels the press (`pointerdown`) but not the follow-up touch events Safari uses to detect double-taps,
so the page zoomed in, pushing the edge-pinned controls out of view. Since pinching is blocked, there was no way
to zoom back out. Not reproducible in the built-in browser, which can't produce iPhone touch gestures; to be
confirmed on the owner's iPhone.

**Fix additions:**

- **No page zoom from double-taps:** also cancel the touch events (`touchstart`/`touchend`) and Safari's gesture
  events on the game, so neither double-taps nor pinches can zoom the page.
- **Pinch to zoom the map:** two fingers on the map zoom the game's view in and out (replacing or alongside the
  + and − buttons).
- **Recovery:** if the page is ever zoomed anyway (`visualViewport.scale` not 1), the page resets its zoom so the
  controls come back.
- The fixed-size controls (cause 1 above) are still fixed: they overlap on small screens and at higher Safari page
  zoom, which the owner may use.

### Resolution

Fixed 2026-12-04 (``game.js``, ``app.css``, ``index.html``):

- **No page zoom:** double-taps (a second touch within 0.4 s), multi-finger touches, finger drags and Safari's
  gesture events are cancelled everywhere on the page except the warp slider. The buttons already act on the press,
  so cancelling the follow-up touch events doesn't slow them down.
- **Recovery:** if the page gets zoomed anyway, the controls are scaled back down and moved to the part of the page
  that's showing (using ``visualViewport``), and the page re-applies its normal zoom. The map is sized from the
  page's layout, not the zoomed area, so it doesn't shrink either.
- **Pinch zooms the map:** two fingers on the map zoom the view in and out (same limits as the + and − buttons,
  which stay). A map tap now acts when the finger lifts, so a pinch never steers or targets. A mouse wheel also
  zooms, for trying the page on a computer.
- **Controls that fit:** sizes come from three layouts chosen by screen size: normal, compact (height up to 340 or
  width up to 640) and small (height up to 260 or width up to 480; buttons read SHLD, PHSR and TORP). Messages sit
  between the status panel and the top-right buttons, at most two lines each (the latest two on small screens).
- **Layout check:** ``window.empireLayoutCheck()`` in the page fills the message area with long sample messages,
  then reports any control off screen or overlapping another part of the HUD, and how much of the screen the map
  keeps clear.

**Checked** in the built-in browser with ``empireLayoutCheck()``: no problems at 568×320, 844×390, 932×430,
800×360, 621×287 (932×430 at 150%), 563×260 (844×390 at 150%), 466×215 (932×430 at 200%) and 422×195 (844×390 at
200%). The map keeps 58–79% of the screen clear. Simulated two-finger pinches zoom the map. Not checkable here: the
iPhone's own double-tap and pinch gestures, which need the owner's try-out.

---

## ISS-010: On the phone, you can only fire where you're steering

- **Type:** Change request
- **Status:** Closed 2026-12-04, verified by the owner on the iPhone ("It's definitely playable"). Approved and
  implemented 2026-12-04.
- **Reported:** 2026-12-04 by the owner, trying the ISS-008 prototype: "I feel like I'm at a disadvantage because I
  have to shoot in the direction I'm traveling."
- **Related:** ISS-008 (phone version), stage 2.

### Problem

In the prototype, one tap both steers the ship and sets the aim point, so torpedoes and phasers can only be fired
toward where the ship is heading. On Windows, the mouse aims anywhere independently of steering, and bots fire in
any direction, so phone players are at a disadvantage: they can't turn away while firing back, or keep a course
while shooting at a ship to the side.

### Cause

A deliberate prototype simplification: ``game.js`` sets the aim point on the same map tap that steers.

### Affected

- ``src/PlatoEmpire.Web/wwwroot/js/game.js``: tap handling, aiming and the target display.
- Possibly ``src/PlatoEmpire.Core/Play`` (``GameSession``, ``Snapshot``), if the target is tracked in the game.
- Help text (stage 3).

### Tests

- **No test fails.** **Test gap:** nothing covers aiming separately from steering.

### Proposed fix

Options, with my recommendation first:

1. **Tap a ship to target it (recommended).** Tapping an enemy ship selects it as the target; it gets a marker,
   and TORPEDO and PHASER fire at it until it's destroyed, out of sight, or another ship is tapped. Tapping empty
   space only steers. If nothing is targeted, weapons fire straight ahead. Natural on a touch screen, and steering
   stays one tap.
2. **Aim pad:** drag a thumb on the fire button, like a small joystick, to choose the firing direction.
3. **Hold to aim:** a tap steers; pressing and holding on the map aims there instead.

For option 1, one balance choice:

- **Aim at where the target is**, like a mouse click on Windows, so torpedoes can miss a moving ship.
- **Or lead the target** (aim where it will be, as skilled bots do), which makes phone players more accurate than
  Windows players.

**Decided by the owner (2026-12-04):** option 1, tap a ship to target it, and **lead the target**: "Their onboard
computers would do that anyway." Torpedoes still miss often, since they take time to arrive and ships turn and
dodge, which the owner wants to keep ("part of the fun is how many times you miss before hitting"). Phasers hit
instantly, so with a target lock they'll rarely miss in range; to be tuned after the owner tries it if they're too
reliable.

### Acceptance

- A phone player can steer in one direction while firing in another.
- Tests in ``GameSessionTests`` for whichever targeting rules are chosen (for example: a tapped enemy becomes the
  target; firing aims at it; the target clears when it's destroyed or can no longer be seen).
- The owner finds it comfortable on the iPhone.

### Resolution

Implemented 2026-12-04:

- **``GameSession``** (shared core): ``Tap(x, y, reach)`` targets the nearest visible enemy ship within reach, or
  clears the target if it's tapped again; a tap anywhere else steers and keeps the target. ``FireTorpedo()`` aims
  where the target will be (``Geo.LeadAngle``, the same calculation skilled bots use); ``FirePhaser()`` aims
  straight at it. With no target, both fire straight ahead. The target is dropped when it's destroyed or can no
  longer be seen (for example, when it cloaks out of detection range). Allies can't be targeted.
- **``Snapshot``** format version 2 adds the target ship's id to the header.
- **Phone page:** a tap within about 30 screen pixels of an enemy ship targets it; the targeted ship gets white
  corner brackets, and the status panel shows "TARGET K1" or "NO TARGET: FIRING AHEAD". A tap on empty space shows
  a brief ring where the ship is steering. The old aim crosshair is gone.
- **New tests** (``GameSessionTests``, 9): tapping an enemy targets it without steering; tapping it again clears it;
  tapping empty space steers and keeps the target; allies are never targeted; torpedoes lead a moving target;
  phasers hit the target; without a target, weapons fire straight ahead; the target is dropped when destroyed or
  out of sight; the snapshot reports the target. All 286 tests pass.
- **Checked** in the built-in browser with simulated taps: tapping an enemy targeted it and the status panel showed
  it; a tap on empty space then steered north and kept the target; torpedoes fired at it.

---

## ISS-011: On the phone, a new game opens on the last game's Win/Lose screen

- **Type:** Bug
- **Status:** Closed 2026-12-05, verified by the owner ("Both fixed."). Approved and fixed 2026-12-05.
- **Reported:** 2026-12-05 by the owner, playing stage 3 part 1 of ISS-008 on the iPhone: "when a game finishes and you
  try to start a new game, you get the same Win/Lose screen immediately. If you start again after that, it plays
  normally."
- **Related:** ISS-008 stage 3 (setup screen, added 2026-12-04).

### Problem

After a game ends, tapping NEW GAME on the VICTORY/DEFEAT screen opens the setup screen, but tapping ENGAGE shows
the same VICTORY/DEFEAT screen again instead of the new game. Tapping NEW GAME and ENGAGE a second time works.

### Cause

In `src/PlatoEmpire.Web/wwwroot/js/game.js`:

1. `updateHud` shows the VICTORY/DEFEAT screen on every frame where the game has a result and the screen is hidden
   (`if (result !== 0 && el('gameover').hidden)`).
2. NEW GAME (`openSetup`) hides that screen and opens the setup screen, but the finished game stays the current game
   until ENGAGE is tapped. The page keeps drawing frames behind the setup screen, the finished game still reports
   its result, so the next frame shows the VICTORY/DEFEAT screen again, hidden behind the setup screen.
3. ENGAGE (`startGame`) starts the new game and closes the setup screen but never hides the VICTORY/DEFEAT screen,
   which is then in front of the new game.

The second attempt works because by then the current game is the new one, which has no result, so the screen isn't
shown again while setup is open.

This came in with the setup screen (stage 3 part 1). Before that, NEW GAME started the new game immediately.

### Affected

- `src/PlatoEmpire.Web/wwwroot/js/game.js`: `updateHud`, `startGame`.
- Not the Windows version, which has its own game-over handling.

### Tests

- **No test fails.** **Test gap:** the page's own logic (which screen is showing) has no automated tests; the C#
  tests cover only the game session. Stage 3 checks in the built-in browser didn't play a game to the end, because
  there's no quick way to finish one.

### Proposed fix

1. **Show the VICTORY/DEFEAT screen once per game:** remember that it has been shown for the current game, and reset
   that when a new game starts, instead of re-showing it whenever it's hidden. Never show it while the setup screen
   is open.
2. **ENGAGE also hides the VICTORY/DEFEAT screen** (and the pause menu), so a new game always starts with a clear
   screen.
3. **A way to finish a game quickly for checking:** a development-only command (`ForceResult`, present only in
   Debug builds, never in the published site) that ends the current game as a victory or defeat. Used to reproduce
   the bug in the built-in browser before the fix and confirm it's gone after: finish a game, NEW GAME, ENGAGE, and
   check the new game is playing; repeat for both victory and defeat, and for NEW GAME from the pause menu.

### Acceptance

- After a victory or a defeat, NEW GAME then ENGAGE starts the new game on the first try, on the owner's iPhone.
- The VICTORY/DEFEAT screen still appears when a game ends, and only then.

### Resolution

Fixed 2026-12-05:

- **`game.js`:** the VICTORY/DEFEAT screen is shown once per game (a flag reset when ENGAGE starts the next game)
  and never while the setup screen is open; ENGAGE also hides it, and the pause menu, before the new game starts.
- **`ForceResult(victory)`** in `GameInterop.cs`, compiled only in Debug builds (`#if DEBUG`), ends the current game
  at once. To reach the game's end-of-game code, `GameWorld.End` is now `internal` (was `private`) and the core lets
  the web project see its internals, as it already did for the tests. Checked that the published (Release) build
  doesn't contain it.
- **Reproduced first** in the built-in browser: after a forced victory, NEW GAME then ENGAGE left the VICTORY screen
  in front of the new game (which was running, with no result). A second, forced defeat still said "VICTORY": the old
  screen had never been hidden, so it was never updated.
- **Checked after the fix:** forced victory, then two forced defeats in a row, then NEW GAME from the pause menu.
  Each time the end screen showed the right result, nothing was hidden behind the setup screen, and after ENGAGE the
  new game was running with no end screen or pause menu showing. All 296 tests pass.
- **Test gap remains:** there are still no automated tests for the page's own screen logic; the browser check above
  is manual.

---

## ISS-012: On Windows, orbiting at speed just says "too fast"

- **Type:** Change request
- **Status:** Closed 2026-12-05, verified by the owner ("Both fixed."). Approved and implemented 2026-12-05. The
  Windows part was released in v1.3.0.
- **Reported:** 2026-12-05 by the owner, after playing the phone version: "I notice that the player can orbit
  regardless of the speed their travelling. This is probably a pretty good idea for the phone version because speed
  can be a bit hard to control. I wonder if it should be added to the PC version."
- **Related:** ISS-008 stage 3 (the phone's ORBIT button).

### Problem

On the phone, ORBIT works at any speed: if the ship is too fast or not yet close enough, it heads for the planet,
slows to warp 2 and enters orbit on arrival. On Windows, pressing O (or typing `orbit`) when faster than warp 3 only
posts "Too fast to orbit - slow to warp 3 or less", and outside orbit range "No planet close enough to orbit", so the
player has to slow down by hand, often in the middle of a fight. The two versions behave differently for the same
command.

### Cause

The approach was written for the phone only, in `GameSession` (`src/PlatoEmpire.Core/Play`), which the Windows game
doesn't use. Windows calls `GameWorld.EnterOrbit` directly, which enforces the rule but doesn't help reach it.

### Affected

- `src/PlatoEmpire.Core/Game/GameWorld.cs`, `Entities.cs`: the approach moves into the game rules, for any ship.
- `src/PlatoEmpire.Core/Play/GameSession.cs`: uses the shared approach instead of its own.
- `src/PlatoEmpire/MainWindow.xaml.cs`: the O key and the `orbit` command; the status line; help text.
- Not affected: bots (they slow down and orbit on their own and don't use the approach), so seeded results and
  balance are unchanged.

### Tests

- **No test fails.** The phone's approach is tested through `GameSessionTests`; nothing tests it for the Windows
  game, since it doesn't exist there.

### Proposed fix (approved)

1. **Move the approach into the game rules** (`GameWorld.RequestOrbit`): if the ship is close enough (280) and at warp
   3 or less, it enters orbit at once, exactly as now. If a planet is within twice orbit range (560), the ship turns
   toward it, slows to warp 2, and enters orbit when it arrives, with a message ("Heading in to orbit Vulcan.").
   Otherwise the game explains, as now, that no planet is close enough. **The orbit rule itself is unchanged:** a
   ship still enters orbit only within 280 and at warp 3 or less.
2. **Cancelling:** changing warp or course (keys, typed commands, clicking the map) cancels the approach, as on the
   phone; so does the ship being destroyed.
3. **Windows:** the O key and the `orbit` command use it. The status line says "NEAR VULCAN - PRESS O TO ORBIT"
   within 560 and "HEADING IN TO ORBIT VULCAN" during the approach. Help text updated.
4. **Phone:** `GameSession` uses the same code, so both versions behave identically.

### Acceptance

- On Windows, pressing O near a planet at any speed ends in orbit without touching the warp keys.
- Pressing O when already close and slow enters orbit at once, as before.
- Changing warp or course during the approach cancels it.
- Bots, seeded self-test results and all existing tests are unchanged; new tests cover the approach in the game rules.

### Resolution

Implemented 2026-12-05:

- **Game rules** (`GameWorld`): `RequestOrbit(ship)` and `OrbitCandidate(ship)`, with `OrbitApproachRange` (560) and
  `OrbitApproachWarp` (2); each ship records the planet it's heading in to (`Ship.OrbitApproach`), continued once per
  game step. `SetCourse` and `SetWarp` cancel it, and so does the ship being destroyed or entering orbit.
  `EnterOrbit` and its rule (within 280, warp 3 or less) are unchanged.
- **Windows:** the O key and the `orbit` command call `RequestOrbit`. The status line says "NEAR VULCAN - PRESS O TO
  ORBIT" within 560 and "HEADING IN TO ORBIT VULCAN" during the approach; the game posts "Heading in to orbit
  Vulcan." Help: "O works at any speed near a planet: the ship heads in at warp 2 and enters orbit."
- **Phone:** `GameSession.Orbit`, `OrbitCandidate` and `OrbitRequested` now use the shared code instead of their
  own copy, so both versions behave the same; the phone also shows the "Heading in to orbit" message now.
- **Docs:** `original-vs-recreation.md` lists the orbit assist among the additions.
- **New tests** (`OrbitTests`, 8): close and slow enters at once; heading in and arriving from three starting
  situations (in range but at warp 8, stopped at 500, at warp 6 from 540); no planet near explains and changes
  nothing; changing course or warp cancels; being destroyed cancels; bots never use it (a 60-second game with 3
  rival empires and allies). The existing phone orbit tests in `GameSessionTests` pass unchanged. All 304 tests pass.
- **Bots unchanged:** the seeded `--races` (6.4 / 6.3 / 6.6 / 4.8 worlds) and `--difficulty` (rival wins 0, 2, 6, 11,
  13 of 16) runs reproduce the earlier results exactly.

---

## ISS-013: On Windows, you can't click a ship to target it as on the phone

- **Type:** Change request
- **Status:** Closed 2026-12-05, verified by the owner on Windows ("It's fixed"), with the owner's revision to the
  torpedo controls (below); released in v1.3.0. Approved 2026-12-05 ("approve ISS-013 and make the change. after the
  change, check game balance."); implemented 2026-12-05.
- **Reported:** 2026-12-05 by the owner: "Allow the same rules for navigating and targeting enemy ships for the player in
  the app as in the web app version."
- **Related:** ISS-010 (targeting on the phone), ISS-012 (orbit assist shared by both versions).

### Problem

The two versions handle navigating and targeting differently:

| | Phone (ISS-010) | Windows today |
|---|---|---|
| Tap / left click on an enemy ship | Targets it (again: stops targeting); doesn't steer | Steers toward it |
| Tap / left click elsewhere | Steers there (warp 4 if stopped); keeps the target | Same, but there's no target |
| Torpedo | At the target, **leading it**; straight ahead with no target | Toward the mouse pointer (SPACE, T, right click); the player leads by hand |
| Phaser | At the target; straight ahead with no target | Toward the mouse pointer (P, Shift+click) |
| Target shown | White corner brackets; "TARGET K1" in the status panel | — |
| Target dropped | When destroyed, or no longer visible (cloaked out of detection range) | — |

### Cause

The targeting rules were written for the phone only, in `GameSession` (`src/PlatoEmpire.Core/Play`), which the
Windows game doesn't use. The Windows game calls the game rules directly from `MainWindow.xaml.cs`.

### Affected

- `src/PlatoEmpire.Core/Play`: the targeting rules move out of `GameSession` into a small shared class used by both
  versions.
- `src/PlatoEmpire/MainWindow.xaml.cs`: mouse and key handling, typed commands (unchanged), the status panel, help
  text.
- `src/PlatoEmpire/UI/TacticalView.cs`: the target brackets.
- `docs/original-vs-recreation.md`: targeting is an addition (PLATO had no mouse).
- Not affected: bots and the game rules (seeded results unchanged).

### Tests

- **No test fails.** The phone's targeting is tested through `GameSessionTests`; nothing tests targeting in the
  Windows game, since it doesn't exist there.

### Proposed fix

1. **Shared targeting** (`src/PlatoEmpire.Core/Play/Targeting.cs`): the phone's rules, moved out of `GameSession`
   unchanged, so both versions use one copy: click or tap an enemy ship (within about 30 screen pixels) to target
   it, again to stop; anywhere else steers and keeps the target; torpedoes lead the target, phasers aim straight at
   it; the target is dropped when destroyed or out of sight; allies can't be targeted.
2. **Windows controls** (recommended):
   - **Left click** on an enemy ship targets it (or stops targeting); elsewhere it steers, as now.
   - **SPACE / T** fire a torpedo, and **P** fires phasers, **at the target** if there is one (torpedoes leading
     it), otherwise **toward the mouse pointer, as now**. Keeping the mouse aim when there's no target is the one
     difference from the phone, where "no target" means straight ahead; on a computer the pointer is a better aim
     than straight ahead, and it keeps today's way of playing.
   - **Right click** (torpedo) and **Shift+click** (phaser) **always fire toward the mouse pointer**, so aiming by
     hand stays available, for example at a second ship or ahead of a dodging one.
   - Typed commands (`t 45`, `p 90`) are unchanged.
3. **Display:** the same white corner brackets on the targeted ship, and "TARGET K1" (or "NO TARGET") in the side
   panel. Help text updated.
4. **Balance note:** Windows players who use a target become more accurate with torpedoes than before, since the
   lead is automatic, as accepted for the phone ("Their onboard computers would do that anyway"). Torpedoes still
   miss ships that turn or change speed.

### Acceptance

- On Windows, clicking an enemy ship targets it, and SPACE/T/P fire at it, torpedoes leading it.
- Aiming at the mouse pointer still works (with no target, and always with right click and Shift+click).
- The phone behaves exactly as before; both versions use the same targeting code.
- Tests: the existing phone targeting tests pass against the shared code; new tests for the Windows fallback rule
  (no target: fire toward the given point).

### Resolution

Implemented 2026-12-05, as proposed:

- **Shared rules** (`src/PlatoEmpire.Core/Play/Targeting.cs`): `Select(point, reach)` targets or un-targets the
  nearest visible enemy ship within reach; `FireTorpedo(noTargetAngle)` leads the target, `FirePhaser(noTargetAngle)`
  aims straight at it; with no target they fire at the given angle, or not at all if it's null. `GameSession` (phone)
  now uses this class instead of its own copy, passing the ship's heading; its tests pass unchanged.
- **Windows** (`MainWindow.xaml.cs`): left click on an enemy ship (within 30 pixels, never less than 42 galaxy units)
  targets it or stops targeting it; elsewhere it steers. As first built, SPACE/T and P fired at the target (otherwise
  toward the mouse pointer) and right click and Shift+click always fired toward the pointer; see the owner's revision
  below for the torpedo controls now. The
  side panel shows "TARGET K3 ..." or "NO TARGET - CLICK AN ENEMY SHIP"; the map (`TacticalView.Target`) draws white
  corner brackets, as on the phone. Help text updated (the help panel already scrolls on short windows).
- **Docs:** `original-vs-recreation.md` lists target lock among the additions.
- **New tests** (`TargetingTests`, 6): with no target, weapons fire at the given angle; with no angle, nothing is
  fired; with a target the angle is ignored and torpedoes lead it; phasers fire straight at the target; selecting
  empty space keeps the target and doesn't steer; the Windows help explains targeting. All 310 tests pass.
- **Checked visually:** `--snapshot` (which now gives the main map a target) shows the brackets around the targeted
  ship.

### Balance check (2026-12-05)

A new self-test, `PlatoEmpire.exe --aim [report.txt]`, measures torpedo hit rates by way of aiming: the player's ship
fires every 2/3 second at one enemy bot that flies and dodges under its own brain, in deep space; neither ship can be
destroyed, so each duel runs its full 2 minutes; 8 duels per cell, races rotated.

| Aim | vs Cadet | Ensign | Lieutenant | Commander | Admiral | All |
|---|---|---|---|---|---|---|
| **Target lock** (lead, no error) | 55% | 47% | 42% | 40% | 40% | **45%** |
| By hand, straight at the ship (no lead) | 11% | 9% | 8% | 8% | 9% | 9% |
| Cadet bot gunnery | 18% | 18% | 14% | 14% | 14% | 16% |
| Ensign bot gunnery | 19% | 14% | 14% | 15% | 15% | 15% |
| Lieutenant bot gunnery | 34% | 22% | 22% | 23% | 22% | 25% |
| Commander bot gunnery | 45% | 33% | 30% | 31% | 29% | 34% |
| Admiral bot gunnery | 56% | 44% | 37% | 37% | 38% | 42% |

Findings:

- **Target lock shoots about as well as an Admiral bot** (45% against 42% overall): it has the same lead and none of
  the Admiral's 2 degrees of aim error.
- **It still misses more than half the time**, and more against Commanders and Admirals, who dodge (40%). Torpedoes
  are slow enough that turning and changing speed beat them, as the owner wanted.
- **Aiming straight at a ship by hand hits only 9%**, less than even Cadet bots, because a moving ship has left by the
  time the torpedo arrives. Before this change that was the easy way to aim on Windows; a player who learned to lead by
  hand could do better, but rarely as well as the lock.
- **Bots are unchanged:** the seeded `--races` (6.4 / 6.3 / 6.6 / 4.8 worlds) and `--difficulty` (rival wins 0, 2, 6,
  11, 13 of 16) runs reproduce the earlier results exactly.
- **What it means for play:** a player using the lock out-shoots bots at Lieutenant and below by a wide margin (about
  1.8 times the hits of Lieutenant bots, 3 times those of Ensign bots), and matches Admirals. Difficulty still comes
  from what the higher levels add besides gunnery: dodging, ganging up, coordinated invasions. **If games feel too easy,**
  the lock could be given a small aim error (for example the Commander's 5 degrees), which this check can measure.

### Owner's revision (2026-12-05)

Trying the Windows build, the owner reported "Torpedos do not fire to lock, even when target lock is on." Checked first
on the phone version in the built-in browser: with a target locked, two torpedoes went 23-26 degrees away from the
line to the target ship, toward where it was heading (the lead), not straight ahead; so the lock works there, but the
lead is easy to mistake for a miss-aim. On Windows the cause was the controls as built: **right click always fired
toward the mouse pointer**, even with a target. The owner chose: "I would prefer that right click fires toward the
target and Space and T straight ahead."

- **Right click:** a torpedo at the target, aimed where it will be; with no target, toward the mouse pointer.
- **SPACE / T:** a torpedo straight ahead, always.
- **Unchanged:** P fires phasers at the target (toward the pointer with no target); Shift+click fires phasers toward
  the pointer; left click targets or steers. Help text and README updated; the help test checks the new lines.

