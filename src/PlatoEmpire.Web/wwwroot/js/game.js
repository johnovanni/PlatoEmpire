// Phone version of Empire (ISS-008): draws the game on a canvas and turns touches into commands.
// The game itself runs in C# (GameInterop.cs). Each frame it returns a flat list of numbers describing what to draw;
// the layout is documented in src/PlatoEmpire.Core/Play/Snapshot.cs and mirrored by readSnapshot() below.
// Drawing follows the Windows version's map (src/PlatoEmpire/UI/TacticalView.cs).

const PLASMA = '#FF9A1F', PLASMA_DIM = '#7A4A10', PLASMA_FAINT = '#2A1A06';
const TEAM_COLORS = ['#FFD24A', '#FF4B3E', '#52E36A', '#4CC9FF', '#8C8C8C'];   // Federation, Klingon, Romulan, Orion, independent
const TEAM_PLURALS = ['Federation', 'Klingons', 'Romulans', 'Orions', 'Independents'];
const FONT = 'ui-monospace, Menlo, Consolas, monospace';

// Snapshot header indexes (Snapshot.cs).
const H = {
    version: 0, tick: 1, result: 2, paused: 3, alive: 4, x: 5, y: 6, heading: 7, desiredHeading: 8, warp: 9,
    desiredWarp: 10, maxWarp: 11, energy: 12, hull: 13, shield: 14, shieldsUp: 15, respawn: 16, playerTeam: 17,
    conquestLeader: 18, conquestSeconds: 19, armies: 20, armyCap: 21, torpsFree: 22, torpsMax: 23,
    phaserReady: 24, cloaked: 25, orbiting: 26, target: 27, action: 28, orbitCandidate: 29, orbitRequested: 30,
    canCloak: 31, length: 32,
};
const FORMAT_VERSION = 3;

// Game constants used for drawing (GameWorld.cs).
const ORBIT_RADIUS = 130;
const TORPEDO_HIT_RADIUS = 28;   // ships are drawn this size so a shot that looks like a hit is one
const MIN_SHIP_PX = 5, GLYPH_EXTENT = 11;
const MIN_VIEW = 500, MAX_VIEW = 3500;   // zoom limits (viewRadius)
const TAP_SLOP_PX = 14;          // a touch that moves further than this is not a tap
const TAP_REACH_PX = 30;         // how close to a ship (on screen) a tap must land to target it

let game;                         // exports.PlatoEmpire.Web.GameInterop
let canvas, ctx, dpr = 1, width = 0, height = 0;
let viewRadius = 900;             // galaxy units from the centre to the nearer screen edge
let center = { x: 5000, y: 5000 };
let tapMark = null;               // { x, y, until }: where the last steering tap landed
let planetNames = [], shipLabels = [], galaxySize = 10000, maxWarpSeen = 0;
let lastTime = null, paused = false, warpDragging = false;
const messages = [];              // { text, color, until }
const stars = [];
const el = id => document.getElementById(id);

export function start() {
    init().catch(err => {
        console.error(err);
        el('loading').innerHTML = `E M P I R E<span>Couldn't start: ${err.message ?? err}</span>`;
    });
}

async function init() {
    const { getAssemblyExports } = await globalThis.getDotnetRuntime(0);
    const exports = await getAssemblyExports('PlatoEmpire.Web.dll');
    game = exports.PlatoEmpire.Web.GameInterop;

    galaxySize = game.GalaxySize();
    loadNames();
    makeStars();

    canvas = el('map');
    ctx = canvas.getContext('2d');
    resize();
    window.addEventListener('resize', resize);
    preventPageZoom();

    wireControls();
    buildSetup();
    el('loading').hidden = true;
    el('hud').hidden = false;
    openSetup();
    requestAnimationFrame(frame);
}

function loadNames() {
    planetNames = game.PlanetNames();
    shipLabels = game.ShipLabels();
}

function makeStars() {
    let seed = 1973;
    const rnd = () => ((seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648);
    for (let i = 0; i < 2600; i++) stars.push({ x: rnd() * 13000 - 1500, y: rnd() * 13000 - 1500 });
}

function resize() {
    dpr = window.devicePixelRatio || 1;
    // The layout viewport: on iPhone, innerWidth shrinks while the page is zoomed, which would shrink the map too.
    width = document.documentElement.clientWidth || window.innerWidth;
    height = document.documentElement.clientHeight || window.innerHeight;
    canvas.width = Math.round(width * dpr);
    canvas.height = Math.round(height * dpr);
}

// ------------------------------------------------------------------ coordinates

const scale = () => Math.min(width, height) / 2 / viewRadius;
const toScreen = (x, y) => { const s = scale(); return { x: width / 2 + (x - center.x) * s, y: height / 2 + (y - center.y) * s }; };
const toWorld = (sx, sy) => { const s = scale(); return { x: center.x + (sx - width / 2) / s, y: center.y + (sy - height / 2) / s }; };
const dir = deg => { const r = deg * Math.PI / 180; return { x: Math.sin(r), y: -Math.cos(r) }; };   // 0 = up, clockwise

// ------------------------------------------------------------------ controls

function wireControls() {
    wireMap();

    holdToRepeat(el('torp'), () => { if (!paused) game.FireTorpedo(); }, 220);
    holdToRepeat(el('phaser'), () => { if (!paused) game.FirePhaser(); }, 300);

    el('shields').addEventListener('pointerdown', e => { e.preventDefault(); game.ToggleShields(); });
    for (const [id, command] of [['orbit', 'Orbit'], ['bomb', 'Bomb'], ['beamUp', 'BeamUp'], ['beamDown', 'BeamDown'], ['cloak', 'ToggleCloak']])
        el(id).addEventListener('pointerdown', e => { e.preventDefault(); if (!paused) game[command](); });

    const warp = el('warp');
    warp.addEventListener('input', () => { warpDragging = true; game.SetWarp(Number(warp.value)); });
    warp.addEventListener('change', () => { warpDragging = false; });
    warp.addEventListener('pointerup', () => { warpDragging = false; });

    el('zoomIn').addEventListener('pointerdown', e => { e.preventDefault(); zoomTo(viewRadius / 1.25); });
    el('zoomOut').addEventListener('pointerdown', e => { e.preventDefault(); zoomTo(viewRadius * 1.25); });
    el('pause').addEventListener('pointerdown', e => { e.preventDefault(); setPaused(!paused); });
    el('resume').addEventListener('click', () => setPaused(false));
    el('newgameFromPause').addEventListener('click', openSetup);
    el('newgame').addEventListener('click', openSetup);

    // Switching apps pauses the game; it stays paused until the pause button is tapped.
    document.addEventListener('visibilitychange', () => { if (document.hidden) setPaused(true); });
}

const zoomTo = radius => { viewRadius = Math.min(MAX_VIEW, Math.max(MIN_VIEW, radius)); };

/**
 * The map (ISS-009, ISS-010): a tap on an enemy ship targets it (tap it again to stop targeting); a tap anywhere
 * else steers there. Two fingers pinch to zoom. Taps act when the finger lifts, so a pinch never steers.
 */
function wireMap() {
    const pointers = new Map();   // pointerId -> { x, y }
    let gesture = null;           // { kind: 'tap', x, y } | { kind: 'pinch', spread, radius } | { kind: 'none' }
    const spread = () => { const [a, b] = [...pointers.values()]; return Math.hypot(a.x - b.x, a.y - b.y); };

    canvas.addEventListener('pointerdown', e => {
        e.preventDefault();
        capture(canvas, e);
        pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
        if (pointers.size === 1) gesture = { kind: 'tap', x: e.clientX, y: e.clientY };
        else if (pointers.size === 2) gesture = { kind: 'pinch', spread: Math.max(1, spread()), radius: viewRadius };
        else gesture = { kind: 'none' };
    });
    canvas.addEventListener('pointermove', e => {
        if (!pointers.has(e.pointerId)) return;
        e.preventDefault();
        pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
        if (gesture?.kind === 'pinch' && pointers.size === 2) zoomTo(gesture.radius * gesture.spread / Math.max(1, spread()));
        else if (gesture?.kind === 'tap' && Math.hypot(e.clientX - gesture.x, e.clientY - gesture.y) > TAP_SLOP_PX) gesture = { kind: 'none' };
    });
    const lift = (e, cancelled) => {
        if (!pointers.delete(e.pointerId)) return;
        if (!cancelled && gesture?.kind === 'tap' && pointers.size === 0) tapAt(gesture.x, gesture.y);
        if (gesture?.kind === 'pinch') gesture = { kind: 'none' };   // lifting one finger of a pinch does nothing
    };
    canvas.addEventListener('pointerup', e => lift(e, false));
    canvas.addEventListener('pointercancel', e => lift(e, true));

    // Mouse wheel zoom, for trying the page on a computer.
    canvas.addEventListener('wheel', e => { e.preventDefault(); zoomTo(viewRadius * Math.exp(e.deltaY * 0.001)); }, { passive: false });
}

function tapAt(sx, sy) {
    if (paused) return;
    const p = toWorld(sx, sy);
    const reach = Math.max(TAP_REACH_PX / scale(), TORPEDO_HIT_RADIUS * 1.5);
    if (!game.Tap(p.x, p.y, reach)) tapMark = { x: p.x, y: p.y, until: performance.now() + 600 };
}

/**
 * Keeps the browser from zooming the page (ISS-009). iPhone Safari ignores "user-scalable=no", and a quick second
 * tap on a button can zoom the page in, leaving the controls off screen with no way back. So double taps, pinches
 * and Safari's gesture events are cancelled everywhere except on the warp slider, and if the page does end up
 * zoomed the controls are kept on screen and the zoom is undone.
 */
function preventPageZoom() {
    // The warp slider drags, and the setup screen scrolls (its own CSS stops zooming there).
    const exempt = e => e.target instanceof Element && e.target.closest('#warp, #setup');
    const block = e => { if (!exempt(e)) e.preventDefault(); };
    const opts = { passive: false };
    document.addEventListener('touchstart', e => { if (e.touches.length > 1) e.preventDefault(); }, opts);
    document.addEventListener('touchmove', block, opts);
    let lastEnd = 0;
    document.addEventListener('touchend', e => {
        const now = performance.now();
        if (now - lastEnd < 400) block(e);   // the second tap of a double tap
        lastEnd = now;
    }, opts);
    for (const type of ['gesturestart', 'gesturechange', 'gestureend']) document.addEventListener(type, e => e.preventDefault(), opts);   // pinches
    document.addEventListener('dblclick', e => e.preventDefault(), opts);

    const vv = window.visualViewport;
    if (!vv) return;
    const meta = document.querySelector('meta[name=viewport]');
    const content = meta.content;
    let resetting = false;
    const follow = () => {
        const zoomed = Math.abs(vv.scale - 1) > 0.01;
        // Scale the controls back down and move them to the part of the page that's showing.
        el('hud').style.transform = zoomed ? `translate(${vv.offsetLeft}px, ${vv.offsetTop}px) scale(${1 / vv.scale})` : '';
        if (zoomed && !resetting) {
            // Changing the viewport tag makes Safari re-apply initial-scale=1.
            resetting = true;
            meta.content = content.replace('initial-scale=1', 'initial-scale=1.0001');
            setTimeout(() => { meta.content = content; resetting = false; }, 50);
        }
    };
    vv.addEventListener('resize', follow);
    vv.addEventListener('scroll', follow);
}

function setPaused(value) {
    paused = value;
    game.SetPaused(value);
    el('pause').classList.toggle('on', value);
    el('pause').textContent = value ? 'RESUME' : 'PAUSE';
    el('pauseMenu').hidden = !value || !el('setup').hidden || !el('gameover').hidden;
}

// ------------------------------------------------------------------ setup screen (ISS-008 stage 3)

const SETUP_KEY = 'empire.setup';
// The phone's defaults (GameSession.PhoneDefaults): one rival empire, at Ensign. Race values are team numbers.
const choice = { race: 0, rivals: 1, ships: 4, allies: 3, conquest: 60, fleet: 0, difficulty: 2 };
let raceInfo = {}, difficultyInfo = [];

function buildSetup() {
    try { Object.assign(choice, JSON.parse(localStorage.getItem(SETUP_KEY)) ?? {}); } catch { /* no saved choices */ }

    const races = game.RaceInfo(), levels = game.DifficultyInfo();
    const range = (from, to) => Array.from({ length: to - from + 1 }, (_, i) => ({ value: from + i, label: String(from + i) }));
    const raceOptions = [];
    for (let k = 0; k < races.length; k += 4) {
        const team = Number(races[k]);
        raceInfo[team] = { name: races[k + 1], description: races[k + 2], maxWarp: races[k + 3] };
        raceOptions.push({ value: team, label: races[k + 1].toUpperCase(), color: TEAM_COLORS[team] });
    }
    for (let k = 0; k < levels.length; k += 2) difficultyInfo.push({ name: levels[k], description: levels[k + 1] });

    const options = {
        race: raceOptions,
        rivals: range(1, 3),
        ships: range(1, 8),
        allies: range(0, 7),
        conquest: [{ value: 60, label: '60%' }, { value: 75, label: '75%' }, { value: 90, label: '90%' }, { value: 0, label: 'OFF: DESTROY ALL' }],
        fleet: [{ value: 0, label: 'FIXED (ORIGINAL)' }, { value: 1, label: 'GROW & SHRINK' }],
        difficulty: difficultyInfo.map((d, i) => ({ value: i + 1, label: `${i + 1} ${d.name.toUpperCase()}` })),
    };
    for (const box of document.querySelectorAll('#setup .choices')) {
        const key = box.dataset.key;
        for (const o of options[key]) {
            const b = document.createElement('button');
            b.textContent = o.label;
            b.dataset.value = String(o.value);
            if (o.color) b.style.setProperty('--c', o.color);
            b.addEventListener('click', () => { choice[key] = o.value; showChoices(); });
            box.append(b);
        }
    }
    el('engage').addEventListener('click', startGame);
}

function showChoices() {
    for (const box of document.querySelectorAll('#setup .choices'))
        for (const b of box.children) b.classList.toggle('on', Number(b.dataset.value) === choice[box.dataset.key]);
    const race = raceInfo[choice.race] ?? raceInfo[0];
    el('raceDesc').textContent = `${race.description}  (Top speed: warp ${race.maxWarp}.)`;
    el('raceDesc').style.color = TEAM_COLORS[choice.race] ?? PLASMA;
    el('difficultyDesc').textContent = (difficultyInfo[choice.difficulty - 1] ?? difficultyInfo[0]).description;
}

function openSetup() {
    el('gameover').hidden = true;
    el('setup').hidden = false;
    setPaused(true);
    showChoices();
}

let gameOverShown = false;   // the VICTORY/DEFEAT screen has been shown for the current game

function startGame() {
    try { localStorage.setItem(SETUP_KEY, JSON.stringify(choice)); } catch { /* not saved; fine */ }
    game.NewGame(choice.race, choice.rivals, choice.ships, choice.allies, choice.conquest, choice.fleet, choice.difficulty);
    loadNames();
    tapMark = null;
    maxWarpSeen = 0;
    messages.length = 0;
    gameOverShown = false;
    el('gameover').hidden = true;
    el('setup').hidden = true;
    setPaused(false);   // also hides the pause menu
}

/** Keeps a touch's events coming to the element it started on, even if the finger slides off. */
function capture(element, e) {
    try { element.setPointerCapture(e.pointerId); } catch { /* the pointer is already gone */ }
}

/** Runs action on press and then repeatedly while held. */
function holdToRepeat(button, action, everyMs) {
    let timer = null;
    const stop = () => { clearInterval(timer); timer = null; button.classList.remove('on'); };
    button.addEventListener('pointerdown', e => {
        e.preventDefault();
        capture(button, e);
        button.classList.add('on');
        action();
        clearInterval(timer);
        timer = setInterval(action, everyMs);
    });
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) button.addEventListener(type, stop);
}

// ------------------------------------------------------------------ snapshot

let last = null;

function readSnapshot(d) {
    if (d[H.version] !== FORMAT_VERSION) throw new Error(`snapshot format ${d[H.version]}, expected ${FORMAT_VERSION}`);
    let i = H.length;
    const take = (fields, make) => {
        const n = d[i++], list = [];
        for (let k = 0; k < n; k++, i += fields) list.push(make(i));
        return list;
    };
    return {
        h: d,
        planets: take(5, j => ({ x: d[j], y: d[j + 1], owner: d[j + 2], armies: d[j + 3], home: d[j + 4] === 1, index: (j - H.length - 1) / 5 })),
        ships: take(9, j => ({ id: d[j], x: d[j + 1], y: d[j + 2], heading: d[j + 3], team: d[j + 4], flags: d[j + 5], shield: d[j + 6], damage: d[j + 7], armies: d[j + 8] })),
        torps: take(5, j => ({ x: d[j], y: d[j + 1], vx: d[j + 2], vy: d[j + 3], team: d[j + 4] })),
        beams: take(7, j => ({ x1: d[j], y1: d[j + 1], x2: d[j + 2], y2: d[j + 3], team: d[j + 4], life: d[j + 5], planet: d[j + 6] === 1 })),
        explosions: take(5, j => ({ x: d[j], y: d[j + 1], age: d[j + 2], radius: d[j + 3], team: d[j + 4] })),
    };
}

// ------------------------------------------------------------------ main loop

function frame(t) {
    const seconds = lastTime === null ? 0 : (t - lastTime) / 1000;
    lastTime = t;

    last = readSnapshot(game.Frame(seconds));
    if (last.ships.some(s => s.id >= shipLabels.length)) shipLabels = game.ShipLabels();   // shipyards built more
    takeMessages();
    draw(last);
    updateHud(last);
    requestAnimationFrame(frame);
}

function takeMessages() {
    const pairs = game.TakeMessages();
    for (let k = 0; k < pairs.length; k += 2) {
        const team = Number(pairs[k + 1]);
        messages.push({ text: pairs[k], color: team >= 0 ? TEAM_COLORS[team] : PLASMA, until: performance.now() + 8000 });
    }
    while (messages.length > 3) messages.shift();
}

// ------------------------------------------------------------------ drawing

function text(s, x, y, color, size, align = 'left', baseline = 'top') {
    ctx.font = `${size}px ${FONT}`;
    ctx.fillStyle = color;
    ctx.textAlign = align;
    ctx.textBaseline = baseline;
    ctx.fillText(s, x, y);
}

function line(x1, y1, x2, y2, color, lineWidth = 1, dash = null) {
    ctx.strokeStyle = color;
    ctx.lineWidth = lineWidth;
    ctx.setLineDash(dash ?? []);
    ctx.beginPath();
    ctx.moveTo(x1, y1);
    ctx.lineTo(x2, y2);
    ctx.stroke();
}

function circle(x, y, r, stroke, lineWidth = 1, fill = null, dash = null) {
    ctx.beginPath();
    ctx.arc(x, y, Math.max(0, r), 0, Math.PI * 2);
    if (fill) { ctx.fillStyle = fill; ctx.fill(); }
    if (stroke) { ctx.strokeStyle = stroke; ctx.lineWidth = lineWidth; ctx.setLineDash(dash ?? []); ctx.stroke(); }
}

function withAlpha(hex, alpha) {
    const n = parseInt(hex.slice(1), 16);
    return `rgba(${n >> 16}, ${(n >> 8) & 255}, ${n & 255}, ${alpha})`;
}

function draw(s) {
    const h = s.h;
    if (h[H.alive] === 1) center = { x: h[H.x], y: h[H.y] };
    const sc = scale();

    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = '#000';
    ctx.fillRect(0, 0, width, height);

    const margin = 200 / sc;
    const tl = toWorld(0, 0), br = toWorld(width, height);
    const visible = (x, y) => x > tl.x - margin && x < br.x + margin && y > tl.y - margin && y < br.y + margin;

    ctx.fillStyle = '#5A4A38';
    for (const st of stars) {
        if (!visible(st.x, st.y)) continue;
        const p = toScreen(st.x, st.y);
        ctx.fillRect(p.x, p.y, 1.5, 1.5);
    }

    const g0 = toScreen(0, 0), g1 = toScreen(galaxySize, galaxySize);
    ctx.strokeStyle = PLASMA_DIM;
    ctx.lineWidth = 2;
    ctx.setLineDash([8, 6]);
    ctx.strokeRect(g0.x, g0.y, g1.x - g0.x, g1.y - g0.y);

    for (const p of s.planets) {
        if (!visible(p.x, p.y)) continue;
        const c = toScreen(p.x, p.y), color = TEAM_COLORS[p.owner] ?? PLASMA;
        const r = Math.max(6, 45 * sc);
        circle(c.x, c.y, ORBIT_RADIUS * sc, PLASMA_FAINT, 1, null, [2, 4]);
        circle(c.x, c.y, r, color, 2, withAlpha(color, 0.12));
        if (p.home) circle(c.x, c.y, r + 4, color, 1);
        text(String(p.armies), c.x, c.y, color, 13, 'center', 'middle');
        text((planetNames[p.index] ?? '').toUpperCase(), c.x, c.y + r + 4, color, 11, 'center');
    }

    for (const t of s.torps) {
        if (!visible(t.x, t.y)) continue;
        const p = toScreen(t.x, t.y), tail = toScreen(t.x - t.vx * 1.5, t.y - t.vy * 1.5);
        const color = TEAM_COLORS[t.team];
        line(tail.x, tail.y, p.x, p.y, color, 1);
        circle(p.x, p.y, 2.5, null, 1, color);
    }

    for (const b of s.beams) {
        const p1 = toScreen(b.x1, b.y1), p2 = toScreen(b.x2, b.y2);
        line(p1.x, p1.y, p2.x, p2.y, withAlpha(TEAM_COLORS[b.team], b.life), b.planet ? 1 : 2, b.planet ? [5, 4] : null);
    }

    for (const ship of s.ships) if (visible(ship.x, ship.y)) drawShip(ship, sc);

    for (const e of s.explosions) {
        if (!visible(e.x, e.y)) continue;
        const p = toScreen(e.x, e.y);
        const color = withAlpha(Math.floor(e.age * 20) % 2 === 0 ? '#FFFFFF' : TEAM_COLORS[e.team], 1 - e.age);
        const r = Math.max(3, e.radius * sc * (0.2 + e.age));
        circle(p.x, p.y, r, color, 2);
        if (e.radius > 100)
            for (let k = 0; k < 8; k++) {
                const d = dir(k * 45 + e.age * 120);
                line(p.x + d.x * r * 0.5, p.y + d.y * r * 0.5, p.x + d.x * r * 1.2, p.y + d.y * r * 1.2, color, 2);
            }
    }

    if (h[H.alive] === 1) {
        const p = toScreen(h[H.x], h[H.y]), d = dir(h[H.desiredHeading]);
        line(p.x, p.y, p.x + d.x * 70, p.y + d.y * 70, PLASMA_DIM, 1, [2, 3]);
    }

    const target = s.ships.find(ship => ship.id === h[H.target]);
    if (target) drawTargetBrackets(target, sc);

    if (tapMark) {
        const left = (tapMark.until - performance.now()) / 600;
        if (left <= 0) tapMark = null;
        else {
            const m = toScreen(tapMark.x, tapMark.y);
            circle(m.x, m.y, 6 + (1 - left) * 14, withAlpha(PLASMA, left), 1.5);
        }
    }

    drawBanners(h);
}

function drawShip(ship, sc) {
    const c = toScreen(ship.x, ship.y);
    const r = Math.max(MIN_SHIP_PX, TORPEDO_HIT_RADIUS * sc), k = r / GLYPH_EXTENT;
    const a = ship.heading * Math.PI / 180, cos = Math.cos(a), sin = Math.sin(a);
    const P = (x, y) => [c.x + (x * cos - y * sin) * k, c.y + (x * sin + y * cos) * k];
    const isPlayer = (ship.flags & 1) !== 0, shields = (ship.flags & 2) !== 0, cloaked = (ship.flags & 4) !== 0;
    const color = TEAM_COLORS[ship.team];

    ctx.strokeStyle = cloaked ? withAlpha(color, 0.35) : color;
    ctx.lineWidth = isPlayer ? 2 : 1.5;
    ctx.setLineDash([]);
    const seg = (p, q) => { ctx.beginPath(); ctx.moveTo(...p); ctx.lineTo(...q); ctx.stroke(); };
    const poly = (closed, ...pts) => {
        ctx.beginPath();
        ctx.moveTo(...pts[0]);
        for (const p of pts.slice(1)) ctx.lineTo(...p);
        if (closed) ctx.closePath();
        ctx.stroke();
    };
    const ring = (p, radius) => { ctx.beginPath(); ctx.arc(p[0], p[1], radius, 0, Math.PI * 2); ctx.stroke(); };

    switch (ship.team) {
        case 0:   // Federation
            ring(P(0, -5), 5 * k);
            seg(P(0, 0), P(0, 5));
            seg(P(-6, 5), P(6, 5));
            seg(P(-6, 2), P(-6, 11));
            seg(P(6, 2), P(6, 11));
            break;
        case 1:   // Klingon
            ring(P(0, -10), 2.5 * k);
            seg(P(0, -7.5), P(0, 0));
            poly(false, P(-11, 8), P(-8, 2), P(0, 0), P(8, 2), P(11, 8));
            break;
        case 2:   // Romulan
            poly(true, P(0, -10), P(11, 4), P(5, 8), P(0, 3), P(-5, 8), P(-11, 4));
            break;
        default:  // Orion
            poly(true, P(0, -11), P(6, 0), P(0, 9), P(-6, 0));
            seg(P(-6, 0), P(-9, 7));
            seg(P(6, 0), P(9, 7));
    }

    if (shields) circle(c.x, c.y, Math.max(r * 1.45, r + 4), withAlpha(color, 0.25 + 0.6 * ship.shield), 1);

    const callsign = (shipLabels[ship.id] ?? '').split(' ')[0];
    text(ship.armies > 0 ? `${callsign} +${ship.armies}` : callsign, c.x + r + 3, c.y - r - 12, color, 11);

    if (ship.damage > 0.05 && !isPlayer) {
        const w = 22, x = c.x - w / 2, y = c.y + r + 4;
        ctx.fillStyle = PLASMA_FAINT;
        ctx.fillRect(x, y, w, 2);
        ctx.fillStyle = color;
        ctx.fillRect(x, y, w * (1 - ship.damage), 2);
    }
}

/** Corner brackets around the targeted ship (ISS-010). */
function drawTargetBrackets(ship, sc) {
    const c = toScreen(ship.x, ship.y);
    const r = Math.max(MIN_SHIP_PX, TORPEDO_HIT_RADIUS * sc) * 1.6 + 6, arm = r * 0.45;
    ctx.strokeStyle = '#FFFFFF';
    ctx.lineWidth = 2;
    ctx.setLineDash([]);
    for (const [sx, sy] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) {
        const x = c.x + sx * r, y = c.y + sy * r;
        ctx.beginPath();
        ctx.moveTo(x - sx * arm, y);
        ctx.lineTo(x, y);
        ctx.lineTo(x, y - sy * arm);
        ctx.stroke();
    }
}

function drawBanners(h) {
    const leader = h[H.conquestLeader];
    if (leader >= 0) {
        const mine = leader === h[H.playerTeam];
        const msg = mine
            ? `CONQUEST IN ${h[H.conquestSeconds]}s - HOLD YOUR WORLDS`
            : `${TEAM_PLURALS[leader].toUpperCase()} CONQUER THE GALAXY IN ${h[H.conquestSeconds]}s`;
        text(msg, width / 2, height * 0.22, TEAM_COLORS[leader], 15, 'center');
    }
    if (h[H.alive] !== 1 && h[H.result] === 0) {
        const msg = h[H.respawn] < 0 ? 'SHIP DESTROYED - NO WORLDS LEFT' : `SHIP DESTROYED - NEW SHIP IN ${h[H.respawn]}`;
        text(msg, width / 2, height / 2 - 40, PLASMA, 18, 'center');
    }
}

// ------------------------------------------------------------------ HUD

let shownMessages = '';

function updateHud(s) {
    const h = s.h;
    el('energy').style.width = `${h[H.energy] * 100}%`;
    el('hull').style.width = `${h[H.hull] * 100}%`;
    el('shield').style.width = `${h[H.shield] * 100}%`;
    el('shield').style.opacity = h[H.shieldsUp] === 1 ? '1' : '0.35';
    const target = h[H.target] >= 0 ? (shipLabels[h[H.target]] ?? '').split(' ')[0] : null;
    el('readout').textContent = `TORPS ${h[H.torpsFree]}/${h[H.torpsMax]}  ARMIES ${h[H.armies]}/${h[H.armyCap]}\n`
        + (target ? `TARGET ${target}` : 'NO TARGET: FIRING AHEAD');
    el('shields').classList.toggle('on', h[H.shieldsUp] === 1);
    updateActions(s);

    // Warp: the slider's top is the ship's top speed; it follows the game unless being dragged.
    // (The game reports a lower top speed when the ship is damaged; the slider keeps the undamaged one.)
    maxWarpSeen = Math.max(maxWarpSeen, Math.round(h[H.maxWarp]));
    const warp = el('warp');
    if (Number(warp.max) !== maxWarpSeen) warp.max = String(maxWarpSeen);
    if (!warpDragging && Number(warp.value) !== Math.round(h[H.desiredWarp])) warp.value = String(Math.round(h[H.desiredWarp]));
    el('warpLabel').textContent = `WARP ${h[H.warp].toFixed(1)} → ${Math.round(h[H.desiredWarp])}`;

    const now = performance.now();
    const live = messages.filter(m => m.until > now);
    const html = live.map(m => `<div style="color:${m.color}">${escapeHtml(m.text)}</div>`).join('');
    if (html !== shownMessages) { el('messages').innerHTML = html; shownMessages = html; }

    const result = h[H.result];
    // Shown once when a game ends, never over the setup screen (ISS-011: the finished game keeps reporting its
    // result while the setup screen is open, which used to bring this screen back in front of the next game).
    if (result !== 0 && !gameOverShown && el('setup').hidden) {
        gameOverShown = true;
        el('gameoverTitle').textContent = result === 1 ? 'VICTORY' : 'DEFEAT';
        el('gameoverText').textContent = result === 1 ? 'The galaxy is yours.' : 'Your empire has fallen.';
        el('gameover').hidden = false;
    }
}

/** Shows the context buttons that apply right now, lit while their operation is under way. */
function updateActions(s) {
    const h = s.h, alive = h[H.alive] === 1, orbiting = h[H.orbiting];
    const planet = orbiting >= 0 ? s.planets[orbiting] : null, mine = planet && planet.owner === h[H.playerTeam];
    const action = h[H.action];   // 0 none, 1 bomb, 2 beam up, 3 beam down
    const show = (id, visible, on) => {
        const b = el(id);
        if (b.hidden !== !visible) b.hidden = !visible;
        b.classList.toggle('on', visible && on);
    };
    show('orbit', alive && h[H.orbitCandidate] >= 0, h[H.orbitRequested] === 1);
    show('bomb', alive && planet && !mine, action === 1);
    show('beamUp', alive && mine, action === 2);
    show('beamDown', alive && planet && (h[H.armies] > 0 || action === 3), action === 3);
    show('cloak', alive && h[H.canCloak] === 1, h[H.cloaked] === 1);
}

function escapeHtml(s) {
    return s.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
}

// ------------------------------------------------------------------ layout check (ISS-009)

/**
 * For testing on different screen sizes: fills the message area with long sample messages, then reports any control
 * that is off screen or overlaps another part of the HUD, and how much of the screen the map keeps clear.
 */
window.empireLayoutCheck = () => {
    const w = document.documentElement.clientWidth, h = document.documentElement.clientHeight;
    const sample = 'Klingon ship K2 destroyed by torpedo from F1 Enterprise near Rigel';
    el('messages').innerHTML = [1, 2, 3].map(() => `<div>${sample}</div>`).join('');
    shownMessages = '';   // the next frame puts the real messages back
    // The most context buttons shown at once (in orbit of an enemy world, with armies aboard, in a Romulan ship).
    for (const id of ['orbit', 'bomb', 'beamUp', 'beamDown', 'cloak']) el(id).hidden = !['bomb', 'beamDown', 'cloak'].includes(id);

    const problems = [];
    for (const c of document.querySelectorAll('#hud button:not(#newgame), #warp, #status, #messages')) {
        const r = c.getBoundingClientRect();
        if (r.left < 0 || r.top < 0 || r.right > w + 0.5 || r.bottom > h + 0.5) problems.push(`${c.id} is off screen`);
    }
    const parts = ['status', 'messages', 'topright', 'left', 'right', 'actions'].map(id => ({ id, r: el(id).getBoundingClientRect() }));
    for (let i = 0; i < parts.length; i++)
        for (let j = i + 1; j < parts.length; j++) {
            const a = parts[i].r, b = parts[j].r;
            if (a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom) problems.push(`${parts[i].id} overlaps ${parts[j].id}`);
        }
    const covered = parts.reduce((sum, p) => sum + p.r.width * p.r.height, 0) / (w * h);
    return { size: `${w}x${h}`, problems, mapClear: `${Math.round((1 - covered) * 100)}%` };
};
