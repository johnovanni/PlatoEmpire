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
    phaserReady: 24, cloaked: 25, orbiting: 26, length: 27,
};
const FORMAT_VERSION = 1;

// Game constants used for drawing (GameWorld.cs).
const ORBIT_RADIUS = 130;
const TORPEDO_HIT_RADIUS = 28;   // ships are drawn this size so a shot that looks like a hit is one
const MIN_SHIP_PX = 5, GLYPH_EXTENT = 11;

let game;                         // exports.PlatoEmpire.Web.GameInterop
let canvas, ctx, dpr = 1, width = 0, height = 0;
let viewRadius = 900;             // galaxy units from the centre to the nearer screen edge
let center = { x: 5000, y: 5000 };
let aim = null;                   // galaxy point the weapons fire at (the last tap)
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

    wireControls();
    el('loading').hidden = true;
    el('hud').hidden = false;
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
    width = window.innerWidth;
    height = window.innerHeight;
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
    // Tap the map: steer there, and aim the weapons there.
    canvas.addEventListener('pointerdown', e => {
        e.preventDefault();
        if (paused) return;
        const p = toWorld(e.clientX, e.clientY);
        aim = p;
        game.SteerToward(p.x, p.y);
    });

    holdToRepeat(el('torp'), () => fire(game.FireTorpedoAt), 220);
    holdToRepeat(el('phaser'), () => fire(game.FirePhaserAt), 300);

    el('shields').addEventListener('pointerdown', e => { e.preventDefault(); game.ToggleShields(); });

    const warp = el('warp');
    warp.addEventListener('input', () => { warpDragging = true; game.SetWarp(Number(warp.value)); });
    warp.addEventListener('change', () => { warpDragging = false; });
    warp.addEventListener('pointerup', () => { warpDragging = false; });

    el('zoomIn').addEventListener('pointerdown', e => { e.preventDefault(); viewRadius = Math.max(500, viewRadius / 1.25); });
    el('zoomOut').addEventListener('pointerdown', e => { e.preventDefault(); viewRadius = Math.min(3500, viewRadius * 1.25); });
    el('pause').addEventListener('pointerdown', e => { e.preventDefault(); setPaused(!paused); });
    el('newgame').addEventListener('pointerdown', e => {
        e.preventDefault();
        game.NewGame();
        loadNames();
        aim = null;
        maxWarpSeen = 0;
        messages.length = 0;
        el('gameover').hidden = true;
        setPaused(false);
    });

    // Switching apps pauses the game; it stays paused until the pause button is tapped.
    document.addEventListener('visibilitychange', () => { if (document.hidden) setPaused(true); });
}

function setPaused(value) {
    paused = value;
    game.SetPaused(value);
    el('pause').classList.toggle('on', value);
    el('pause').textContent = value ? 'RESUME' : 'PAUSE';
}

/** Fires at the aim point, or straight ahead if nothing has been tapped yet. */
function fire(fn) {
    if (paused || !last) return;
    const target = aim ?? (() => { const d = dir(last.h[H.heading]); return { x: last.h[H.x] + d.x * 1000, y: last.h[H.y] + d.y * 1000 }; })();
    fn(target.x, target.y);
}

/** Runs action on press and then repeatedly while held. */
function holdToRepeat(button, action, everyMs) {
    let timer = null;
    const stop = () => { clearInterval(timer); timer = null; button.classList.remove('on'); };
    button.addEventListener('pointerdown', e => {
        e.preventDefault();
        button.setPointerCapture?.(e.pointerId);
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

    if (aim) {
        const m = toScreen(aim.x, aim.y);
        for (const [dx, dy] of [[-1, 0], [1, 0], [0, -1], [0, 1]])
            line(m.x + dx * 4, m.y + dy * 4, m.x + dx * 10, m.y + dy * 10, PLASMA, 1.5);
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
    if (paused) text('- PAUSED -', width / 2, height / 2 - 70, PLASMA, 22, 'center');
}

// ------------------------------------------------------------------ HUD

let shownMessages = '';

function updateHud(s) {
    const h = s.h;
    el('energy').style.width = `${h[H.energy] * 100}%`;
    el('hull').style.width = `${h[H.hull] * 100}%`;
    el('shield').style.width = `${h[H.shield] * 100}%`;
    el('shield').style.opacity = h[H.shieldsUp] === 1 ? '1' : '0.35';
    el('readout').textContent =
        `TORPS ${h[H.torpsFree]}/${h[H.torpsMax]}  ARMIES ${h[H.armies]}/${h[H.armyCap]}`;
    el('shields').classList.toggle('on', h[H.shieldsUp] === 1);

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
    if (result !== 0 && el('gameover').hidden) {
        el('gameoverTitle').textContent = result === 1 ? 'VICTORY' : 'DEFEAT';
        el('gameoverText').textContent = result === 1 ? 'The galaxy is yours.' : 'Your empire has fallen.';
        el('gameover').hidden = false;
    }
}

function escapeHtml(s) {
    return s.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
}
