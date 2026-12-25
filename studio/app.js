'use strict';
// SantaKit Studio. One mod is open at a time, and one of its files is on screen.

const $ = id => document.getElementById(id);
const FOLDERS = { weapons: 'Weapon', cosmetics: 'Outfit', maps: 'Map', emotes: 'Dance', rules: 'Rules' };
const KINDS = ['melee', 'gun', 'projectile', 'ride'], SLOTS = ['suit', 'trim', 'hat', 'face', 'back', 'trail'];
const POSE = ['seat', 'handLeft', 'handRight', 'footLeft', 'footRight', 'head'];
const JOINTS = ['root', 'body', 'head', 'handLeft', 'handRight', 'footLeft', 'footRight'];

const S = { info: null, files: {}, docs: {}, path: null, picked: null, mode: 'move', shot: false, snap: .05, undo: [], redo: [], dir: null, changed: false,
  beat: 0, playing: false, showSanta: true };
let view, hot = null, drag = null, lastTime = 0, dirty = true;

const doc = () => S.docs[S.path];
const folder = () => S.path ? S.path.split('/')[0] : '';
const kind = () => folder() === 'weapons' ? doc().type : folder() === 'cosmetics' ? doc().slot : folder();
const model = () => S.shot ? doc().shot : doc().model;
const hasModel = () => folder() === 'weapons' || ['hat', 'face', 'back'].includes(kind());

// ---- messages, undo ----
function say(text, bad) {
  $('status').textContent = text;
  $('status').className = bad ? 'bad' : '';
}

function remember() {
  S.undo.push(JSON.stringify([S.info, S.docs, S.path, S.picked]));
  if (S.undo.length > 200) S.undo.shift();
  S.redo = [];
  S.changed = true;
}

function change(f) {
  remember();
  f();
  refresh();
}

function step(from, to) {
  if (!from.length) return;
  to.push(JSON.stringify([S.info, S.docs, S.path, S.picked]));
  [S.info, S.docs, S.path, S.picked] = JSON.parse(from.pop());
  S.changed = true;
  refresh();
}

// ---- opening and starting ----
function load(files, message) {
  const text = {}, docs = {};
  const roots = Object.keys(files).filter(p => /(^|\/)mod\.json$/.test(p)).sort((a, b) => a.length - b.length);
  if (!roots.length) throw new Error('There is no mod.json in there, so it is not a SantaKit mod');
  const root = roots[0].slice(0, -8), read = b => typeof b === 'string' ? b : new TextDecoder().decode(b);
  let info;
  for (const p in files) {
    if (!p.startsWith(root)) continue;
    const name = p.slice(root.length);
    try {
      if (name === 'mod.json') info = parseJson(read(files[p]));
      else if (/^(weapons|cosmetics|maps|emotes|rules)\/[^/]+\.json$/.test(name)) docs[name] = parseJson(read(files[p]));
      else text[name] = files[p];
    } catch (e) { throw new Error(name + ': ' + e.message); }
  }
  Object.assign(S, { info, docs, files: text, undo: [], redo: [], dir: null, changed: false });
  show(Object.keys(docs)[0] || null);
  say(message || 'Opened ' + info.name + (info.entry ? '. Its C# parts stay as they are' : ''));
}

function show(path) {
  Object.assign(S, { path, picked: null, shot: false, beat: 0, playing: false });
  view.lights = [];
  if (path) frameCamera();
  refresh();
}

function frameCamera() {
  const k = kind(), c = view.camera;
  const set = (target, yaw, pitch, distance) => Object.assign(c, { target, yaw, pitch, distance });
  if (folder() === 'maps') set([0, 0, 0], 215, 32, 85);
  else if (k === 'melee' || k === 'gun' || k === 'projectile') set([1, 2, 1.4], 250, 14, 8);
  else if (k === 'ride') set([0, 1.6, 0], 235, 14, 11);
  else if (['hat', 'face', 'suit', 'trim', 'trail'].includes(k)) set([0, 2.4, 0], 205, 8, 7.5);
  else if (k === 'back') set([0, 1.8, 0], 25, 12, 8);
  else set([0, 1.7, 0], 195, 8, 10);
}

const copy = v => JSON.parse(JSON.stringify(v));

function startNew(name, folderName, content, category) {
  const id = toId(name), file = folderName + '/' + id + '.json';
  const info = { id, name, version: '1.0.0', author: '', description: '', category, kit: STUDIO.kit };
  const d = copy(content);
  if ('id' in d) d.id = id;
  d.name = name;
  Object.assign(S, { info, docs: { [file]: d }, files: {}, undo: [], redo: [], dir: null, changed: true });
  show(file);
  say('Made ' + name + '. Drag things around, then press Save');
}

function dialog(...content) {
  const d = $('dialog');
  d.replaceChildren(...content);
  if (!d.open) d.showModal();
  return d;
}

const attempt = f => async (...a) => { try { await f(...a); } catch (e) { if (e.name !== 'AbortError') say(e.message, true); } };

function welcome() {
  const close = () => $('dialog').close();
  const card = (title, text, go) => el('button', { onclick: attempt(async () => { await go(); close(); }) }, el('b', {}, title), el('span', {}, text));
  const pick = el('input', { type: 'file', accept: '.zip', hidden: true, onchange: attempt(async e => { load(await unzip(await e.target.files[0].arrayBuffer())); close(); }) });
  const mine = el('div', { class: 'cards' });
  if (App.key) App.list().then(l => mine.append(...l.map(m => card(m.name, m.id, async () => { load(await App.open(m.id)); S.known = m.id; })))).catch(e => say(e.message, true));
  dialog(
    el('h1', {}, 'What do you want to make?'),
    el('p', {}, 'Pick one, change it, save it. No code needed.'),
    el('div', { class: 'cards' }, STUDIO.starts.map(s => card(s.title, s.text, () => startNew('My ' + s.title.toLowerCase(), s.folder, s.content, s.category)))),
    el('h2', {}, 'Start from something in the game'),
    el('div', { class: 'cards' }, STUDIO.examples.map(x => card(x.name, x.text, () => startNew('My ' + x.name, x.folder, x.content, x.category)))),
    el('h2', {}, 'Open a mod'),
    App.key ? mine : null,
    el('div', { class: 'row', style: 'margin-top:8px' },
      Folder.can ? el('button', { onclick: attempt(async () => { const d = await showDirectoryPicker({ mode: 'readwrite' }); load(await Folder.read(d)); S.dir = d; close(); }) }, 'Open a mod folder') : null,
      el('button', { onclick: () => pick.click() }, 'Open a .zip'), pick, S.info ? el('button', { onclick: close }, 'Back') : null));
}

// ---- saving ----
function problems() {
  const out = [];
  if (!/^[a-z0-9][a-z0-9-]*$/.test(S.info.id || '')) out.push('The mod id can only have small letters, numbers and dashes');
  for (const p in S.docs) {
    const d = S.docs[p], f = p.split('/')[0];
    if (f === 'rules') continue;
    if (!d.name) out.push(p + ' needs a name');
    if (f === 'emotes' && (d.frames || []).length < 2) out.push(d.name + ' needs at least 2 poses');
    if (f === 'maps') {
      const n = l => (l || []).reduce((s, x) => s + (Array.isArray(x) ? 1 : x.circle || 0), 0);
      if (n(d.spawns) < 2) out.push(d.name + ' needs at least 2 places where Santas start');
      if (n(d.presents) < 3) out.push(d.name + ' needs at least 3 places where presents land');
    }
    for (const [m, what] of [[d.model, 'model'], [d.shot, 'shot']])
      if (m && !m.obj && !(m.parts || []).length) out.push(d.name + ': the ' + what + ' has no blocks');
  }
  return out;
}

function output(prefix) {
  const out = {};
  for (const p in S.files) out[prefix + p] = S.files[p];
  out[prefix + 'mod.json'] = writeJson(S.info) + '\n';
  for (const p in S.docs) out[prefix + p] = writeJson(S.docs[p]) + '\n';
  return out;
}

async function save() {
  if (!S.info) return;
  const bad = problems();
  if (bad.length) return say(bad[0], true);
  if (App.key) {
    await App.save(S.info.id, output(S.info.id + '/'), S.known !== S.info.id);
    S.known = S.info.id;
    S.changed = false;
    return say('Saved into the game');
  }
  if (S.dir) {
    await Folder.write(S.dir, output(''));
    S.changed = false;
    return say('Saved');
  }
  const name = el('input', { value: S.info.name, onchange: e => { S.info.name = e.target.value; id.value = S.info.id = toId(e.target.value); } });
  const id = el('input', { value: S.info.id, onchange: e => S.info.id = e.target.value = toId(e.target.value) });
  const done = m => { S.changed = false; $('dialog').close(); refresh(); say(m); };
  dialog(el('h1', {}, 'Save your mod'),
    Form.field('Name', name), Form.field('Id', id), Form.field('Made by', el('input', { value: S.info.author || '', onchange: e => S.info.author = e.target.value })),
    Form.field('What is it?', el('input', { value: S.info.description || '', onchange: e => S.info.description = e.target.value })),
    el('p', {}, Folder.can ? 'Choose the Mods folder inside the game\'s folder and it is ready to play. If the game is running it loads by itself.'
      : 'Unpack the zip into the Mods folder inside the game\'s folder.'),
    el('div', { class: 'row' },
      Folder.can ? el('button', { class: 'main', onclick: attempt(async () => {
        const top = await showDirectoryPicker({ mode: 'readwrite', id: 'mods' });
        S.dir = await top.getDirectoryHandle(S.info.id, { create: true });
        await Folder.write(S.dir, output(''));
        done('Saved into ' + top.name + '/' + S.info.id);
      }) }, 'Choose the Mods folder') : null,
      el('button', { class: Folder.can ? '' : 'main', onclick: () => { download(zip(output(S.info.id + '/')), S.info.id + '-' + S.info.version + '.zip'); done('Downloaded. You can share this zip'); } }, 'Download a .zip'),
      Site.me ? el('button', { onclick: attempt(async () => {
        await Site.look();
        if (!Site.me.name) { open('/login?next=/account'); return say('Sign in in the new tab, then press this again', true); }
        const picture = await new Promise(r => $('view').toBlob(r, 'image/jpeg', .9));
        done(await Site.share(output(S.info.id + '/'), picture));
      }) }, 'Put it on the website') : null,
      el('button', { onclick: () => $('dialog').close() }, 'Cancel')));
}

// ---- dances ----
const EASE = t => t * t * (3 - 2 * t);
const danceLength = d => d.beats || Math.ceil(d.frames[d.frames.length - 1].beat + .01);

function poseAt(d, beat) {
  const f = d.frames, len = danceLength(d), b = ((beat % len) + len) % len;
  let i = f.length - 1;
  while (i > 0 && f[i].beat > b) i--;
  const a = { ...REST, ...f[i] }, next = f[i + 1] || { ...f[0], beat: len }, c = { ...REST, ...next }, t = EASE((b - f[i].beat) / Math.max(.001, next.beat - f[i].beat)), out = {};
  for (const k in REST) out[k] = V.mix(a[k], c[k], t);
  return out;
}

const frameHere = d => d.frames.findIndex(f => Math.abs(f.beat - S.beat) < .02);

/// The pose under the red line. Makes one if there is none yet.
function poseHere(d) {
  let i = frameHere(d);
  if (i < 0) {
    const p = poseAt(d, S.beat), f = { beat: tidy(S.beat) };
    for (const k in REST) if (V.length(V.sub(p[k], REST[k])) > .001) f[k] = p[k].map(tidy);
    d.frames.push(f);
    d.frames.sort((a, b) => a.beat - b.beat);
    i = d.frames.indexOf(f);
  }
  return d.frames[i];
}

const POSE_KEY = { root: ['root', 'turn'], body: ['body', 'bodyTurn'], head: [null, 'headTurn'], handLeft: ['handLeft', null], handRight: ['handRight', null],
  footLeft: ['footLeft', null], footRight: ['footRight', null] };

// ---- what is on screen ----
function joints() {
  const f = folder();
  if (f === 'emotes') return danceJoints(poseAt(doc(), S.beat));
  if (kind() === 'ride') return rideJoints({ ...sitting(doc().seatHeight === undefined ? 1 : doc().seatHeight), ...doc().pose });
  return danceJoints(kind() === 'melee' ? { handRight: [1.1, .8, .7] } : kind() === 'gun' || kind() === 'projectile' ? { handRight: [1.35, .8, .9], handLeft: [.75, .95, 1.9], bodyTurn: [0, 18, 0] } : {});
}

const shotFrame = () => M.mul(M.move([1.6, 2, 4]), M.one());

function scene() {
  const d = doc(), f = folder(), things = [], lights = [];
  if (!d) return { things, lights };
  if (f === 'maps') {
    (d.objects || []).forEach((o, i) => {
      repeated(o).forEach((copyOf, n) => copyOf.forEach(t => things.push({ ...t, pick: 'objects/' + i, chosen: S.picked === 'objects/' + i })));
      if (o.type === 'light') lights.push({ at: o.at || [0, 0, 0], color: toColor(o.color, PALETTE.gold), range: o.range || 30, strength: (o.strength || 1) * 1.2 });
    });
    const mark = (list, name, color, make) => (d[list] || []).forEach((s, i) => {
      if (Array.isArray(s)) things.push(...make(s).map(t => ({ ...t, pick: list + '/' + i, chosen: S.picked === list + '/' + i })));
      else for (let k = 0; k < (s.circle || (list === 'spawns' ? 20 : 9)); k++) {
        const a = k * Math.PI * 2 / (s.circle || (list === 'spawns' ? 20 : 9)) + (list === 'presents' ? .4 : 0), r = s.radius || (list === 'spawns' ? 30 : 20);
        const x = Math.cos(a) * r, z = Math.sin(a) * r;
        things.push(...make([x, ground(d, x, z), z]).map(t => ({ ...t, pick: list + '/' + i, chosen: S.picked === list + '/' + i })));
      }
    });
    if (S.showSanta) mark('spawns', 'Start', PALETTE.red, p => santaThings(danceJoints({ root: p, turn: [0, Math.atan2(-p[0], -p[2]) / RAD, 0] })));
    const gift = p => [{ shape: 'box', m: M.place(V.add(p, [0, .7, 0]), null, [1.4, 1.4, 1.4]), color: PALETTE.gold, ghost: .55 }];
    mark('presents', 'Present', PALETTE.gold, gift);
    things.push(...gift(d.centrePresent || [0, 0, 0]).map(t => ({ ...t, color: PALETTE.red, pick: 'centrePresent', chosen: S.picked === 'centrePresent' })));
    return { things, lights };
  }
  things.push({ shape: 'cylinder', m: M.place([0, -.06, 0], null, [9, .1, 9]), color: [.2, .24, .35] });
  const j = joints(), k = kind(), dance = f === 'emotes';
  if (S.showSanta || dance) {
    const part = n => dance ? 'joint/' + n : k === 'ride' && (POSE.includes(n) || n === 'body') ? 'pose/' + (n === 'body' ? 'seat' : n) : undefined;
    const colors = k === 'suit' ? { suit: toColor(d.color) } : k === 'trim' ? { trim: toColor(d.color) } : k === 'hat' ? { noHat: true } : null;
    things.push(...santaThings(j, part, colors).map(t => ({ ...t, chosen: t.pick !== undefined && t.pick === S.picked })));
  }
  if (k === 'trail') for (let i = 0; i < 9; i++) {
    const s = (d.size || .6) * (1 - i / 12), c = d.rainbow ? hue(i / 9) : toColor(d.color, PALETTE.gold);
    things.push({ shape: 'ball', m: M.place([Math.sin(i * 2) * .4, .4 + (d.rise || .8) * i * .16, -.6 - i * .5], null, [s, s, s]), color: c, glow: true });
  }
  if (hasModel()) {
    const show = (m, frame, name) => { if (m) things.push(...partThings(m, frame, i => name + '/' + i).map(t => ({ ...t, chosen: t.pick === S.picked }))); };
    show(d.model, holdFrame(k, j), S.shot ? 'other' : 'parts');
    if (k === 'projectile') show(d.shot, shotFrame(), S.shot ? 'parts' : 'other');
  }
  return { things, lights };
}

const hue = t => [0, 1, 2].map(i => Math.max(0, Math.min(1, Math.abs(((t * 6 + i * 4) % 6) - 3) - 1)));

/// How high the ground is, looking down from the sky like the game does.
function ground(d, x, z) {
  let top = 0;
  for (const o of d.objects || []) {
    if ((o.type || 'box') !== 'box' && o.type !== 'cylinder' && o.type !== 'ramp') continue;
    for (const list of repeated(o)) for (const t of list) {
      const h = View.hit(t, { from: [x, 60, z], way: [0, -1, 0] });
      if (h) top = Math.max(top, h.point[1]);
    }
  }
  return top;
}

// ---- the picked thing, with one way to read and change it ----
function picked() {
  if (!S.picked || !doc()) return null;
  const [what, n] = S.picked.split('/'), d = doc(), v = x => x.map(tidy);
  if (what === 'parts') {
    const p = (model().parts || [])[n];
    if (!p) return null;
    const frame = M.mul(S.shot ? shotFrame() : holdFrame(kind(), joints()), modelFrame(model()));
    return { item: p, frame, at: p.at || [0, 0, 0], turn: p.turn || [0, 0, 0], size: partSize(p), name: words(p.shape || 'box'),
      setAt: a => p.at = v(a), setTurn: t => p.turn = v(t), setSize: s => p.size = v(s), centre: true };
  }
  if (what === 'pose') {
    const now = { ...sitting(d.seatHeight === undefined ? 1 : d.seatHeight), ...d.pose }, write = (k, a) => { d.pose = { ...now, ...d.pose, [k]: v(a) }; };
    const turn = { seat: 'bodyTurn', footLeft: 'footLeftTurn', footRight: 'footRightTurn', head: 'headTurn' }[n];
    const j = joints(), at = n === 'head' ? null : now[n];
    return { item: null, frame: n === 'head' ? j.head : M.one(), at: at || [0, .5, 0], turn: turn ? now[turn] : null, name: n === 'seat' ? 'Body' : words(n),
      setAt: at ? a => write(n, a) : null, setTurn: turn ? t => write(turn, t) : null, free: n === 'head' };
  }
  if (what === 'joint') {
    const p = poseAt(d, S.beat), [ak, tk] = POSE_KEY[n], j = joints();
    const base = { root: M.move([0, .96, 0]), body: M.mul(j.upper, M.move([0, .06, 0])), head: j.head, handLeft: j.upper, handRight: j.upper,
      footLeft: M.mul(j.legs, M.move([-.33, -.15, 0])), footRight: M.mul(j.legs, M.move([.33, -.15, 0])) }[n];
    return { item: null, frame: base, at: ak ? p[ak] : [0, .5, 0], turn: tk ? p[tk] : null, name: n === 'root' ? 'Whole Santa' : words(n),
      setAt: ak ? a => poseHere(d)[ak] = v(a) : null, setTurn: tk ? t => poseHere(d)[tk] = v(t) : null, free: n === 'head' };
  }
  if (what === 'centrePresent') return { item: null, frame: M.one(), at: d.centrePresent || [0, 0, 0], name: 'First present', setAt: a => d.centrePresent = v(a) };
  if (what === 'spawns' || what === 'presents') {
    const s = (d[what] || [])[n];
    if (!s) return null;
    if (Array.isArray(s)) return { item: null, frame: M.one(), at: s, name: what === 'spawns' ? 'Start' : 'Present', setAt: a => d[what][n] = v(a) };
    return { item: s, frame: M.one(), at: [0, 0, 0], name: 'Ring of ' + (what === 'spawns' ? 'starts' : 'presents') };
  }
  const o = (d.objects || [])[n];
  if (!o) return null;
  const type = o.type || 'box', yawed = ['ramp', 'neon', 'candycane', 'decor', 'obj'].includes(type), free = type === 'box' || type === 'cylinder';
  const tall = { tree: 12, candycane: 20 }[type];
  const size = type === 'box' ? partSize(o) : type === 'neon' ? o.size || [.2, .2, 10] : type === 'cylinder' ? [o.width || 4, o.height || 4, o.width || 4]
    : type === 'ramp' ? [o.width || 6, o.height || 3, o.length || 8] : type === 'ball' ? [1, 1, 1].map(() => o.size || 4) : type === 'gift' ? [1, 1, 1].map(() => o.size || 3)
    : tall ? [tall * .5, o.height || tall, tall * .5] : null;
  const one = s => { const i = [0, 1, 2].sort((a, b) => Math.abs(s[b] - size[b]) - Math.abs(s[a] - size[a]))[0]; return tidy(s[i]); };
  return { item: o, frame: M.one(), at: o.at || [0, 0, 0], size, name: words(type), centre: ['box', 'neon', 'cylinder', 'ball'].includes(type), ramp: type === 'ramp',
    turn: free ? [(o.turn || [0, 0, 0])[0], (o.turn || [0, 0, 0])[1] + (type === 'box' ? o.yaw || 0 : 0), (o.turn || [0, 0, 0])[2]] : yawed ? [0, o.yaw || 0, 0] : null, yawOnly: yawed,
    setAt: a => o.at = v(a),
    setTurn: free ? t => { delete o.yaw; if (t.some(x => Math.abs(x) > .01)) o.turn = v(t); else delete o.turn; } : yawed ? t => o.yaw = tidy(t[1]) : null,
    setSize: !size ? null : type === 'box' || type === 'neon' ? s => o.size = v(s) : type === 'ramp' ? s => { [o.width, o.height, o.length] = v(s); }
      : type === 'cylinder' ? s => { const w = Math.abs(s[0] - size[0]) > Math.abs(s[2] - size[2]) ? s[0] : s[2]; o.width = tidy(w); o.height = tidy(s[1]); }
      : tall ? s => o.height = tidy(s[1]) : s => o.size = one(s) };
}

const mode = p => p && (S.mode === 'turn' && p.setTurn ? 'turn' : S.mode === 'size' && p.setSize ? 'size' : p.setAt ? 'move' : p.setTurn ? 'turn' : null);

// ---- handles ----
const HUES = [[1, .33, .36], [.45, .9, .35], [.35, .6, 1]];
const YELLOW = [1, .85, .25];

function handles() {
  const p = picked(), m = mode(p), out = [];
  if (!m) return out;
  const middle = M.point(p.frame, p.at), far = V.length(V.sub(middle, view.eye)), k = far * Math.tan(view.camera.fov * RAD / 2) * .2;
  const turned = p.free ? p.frame : M.mul(p.frame, M.mul(M.move(p.at), M.turn(p.turn || [0, 0, 0])));
  const axis = (frame, i) => V.unit(M.way(frame, AXES[i]));
  for (let i = 0; i < 3; i++) {
    if (m === 'move') {
      const w = axis(p.frame, i), end = V.add(middle, V.mul(w, k));
      out.push({ i, m, way: w, from: middle, lines: [[middle, end, 4, 4], [end, V.add(end, V.mul(w, k * .26)), 15, 0]] });
    } else if (m === 'turn') {
      if (p.yawOnly && i !== 1) continue;
      const w = axis(turned, i), a = axis(turned, (i + 1) % 3), b = axis(turned, (i + 2) % 3), ring = [];
      const pt = t => V.add(middle, V.add(V.mul(a, Math.cos(t) * k * 1.1), V.mul(b, Math.sin(t) * k * 1.1)));
      for (let s = 0; s < 40; s++) ring.push([pt(s * Math.PI / 20), pt((s + 1) * Math.PI / 20), 4, 4]);
      out.push({ i, m, way: w, from: middle, lines: ring });
    } else for (const side of [1, -1]) {
      if (p.ramp && (i > 0 && side < 0)) continue;
      const w = V.mul(axis(turned, i), side), scale = V.length(M.way(p.frame, AXES[i]));
      let base = M.point(turned, [0, 0, 0]);
      if (!p.centre) base = V.add(base, M.way(turned, [0, p.size[1] / 2, p.ramp ? p.size[2] / 2 : 0]));
      const a = V.add(base, V.mul(w, p.size[i] * scale / 2)), b = V.add(a, V.mul(w, k * .4)), c = V.add(b, V.mul(w, k * .13));
      out.push({ i, m, side, way: w, scale, from: a, lines: [[a, b, 3, 3], [b, c, 13, 13]] });
    }
  }
  return out;
}

const near = (p, a, b) => {
  if (!a || !b) return 1e9;
  const d = [b[0] - a[0], b[1] - a[1]], t = Math.max(0, Math.min(1, ((p[0] - a[0]) * d[0] + (p[1] - a[1]) * d[1]) / (d[0] * d[0] + d[1] * d[1] || 1)));
  return Math.hypot(p[0] - a[0] - d[0] * t, p[1] - a[1] - d[1] * t);
};

function handleAt(x, y) {
  let best = null, d = 12;
  for (const h of handles()) for (const [a, b] of h.lines) {
    const n = near([x, y], view.screen(a), view.screen(b));
    if (n < d) { d = n; best = h; }
  }
  return best;
}

/// How far along a line the mouse is.
function along(h, x, y) {
  const r = view.ray(x, y), w = V.sub(h.from, r.from), b = V.dot(h.way, r.way), d = V.dot(h.way, w), e = V.dot(r.way, w), k = 1 - b * b;
  return k < 1e-5 ? 0 : (b * e - d) / k;
}

function onPlane(point, normal, x, y) {
  const r = view.ray(x, y), k = V.dot(normal, r.way);
  if (Math.abs(k) < .02) return null;
  const t = V.dot(normal, V.sub(point, r.from)) / k;
  return t > 0 ? V.add(r.from, V.mul(r.way, t)) : null;
}

const snapped = (v, e) => e.altKey ? v : Math.round(v / S.snap) * S.snap;

function pointerDown(e) {
  const x = e.offsetX, y = e.offsetY;
  $('view').setPointerCapture(e.pointerId);
  $('view').focus();
  if (e.button !== 0) return drag = { what: e.button === 1 || e.shiftKey ? 'pan' : 'orbit', x, y };
  const h = handleAt(x, y);
  if (h) return beginHandle(h, x, y);
  const hit = view.pick(scene().things.filter(t => !String(t.pick).startsWith('other')), x, y);
  drag = { what: e.shiftKey ? 'pan' : 'orbit', x, y, click: hit ? hit.thing.pick : null };
  // Drag the picked thing itself: over the ground in a map, facing you anywhere else.
  if (hit && hit.thing.pick === S.picked && S.mode !== 'turn') {
    const p = picked(), n = folder() === 'maps' ? [0, 1, 0] : V.mul(view.way, -1);
    if (p.setAt) drag = { what: 'body', point: hit.point, normal: n, start: p.at.slice(), inv: M.invert(p.frame), x, y, click: hit.thing.pick };
  }
}

function beginHandle(h, x, y) {
  const p = picked();
  drag = { what: 'handle', h, at: p.at.slice(), size: p.size && p.size.slice(), turn: p.turn && p.turn.slice(), t: along(h, x, y), p };
  if (h.m === 'turn') drag.angle = ringAngle(h, x, y);
}

function ringAngle(h, x, y) {
  const q = onPlane(h.from, h.way, x, y);
  if (!q) return null;
  const a = V.unit(V.cross(Math.abs(h.way[1]) > .9 ? [1, 0, 0] : [0, 1, 0], h.way)), b = V.cross(h.way, a), d = V.sub(q, h.from);
  return Math.atan2(V.dot(d, b), V.dot(d, a)) / RAD;
}

function pointerMove(e) {
  const x = e.offsetX, y = e.offsetY;
  if (!drag) {
    const h = handleAt(x, y), was = hot;
    hot = h ? h.m + h.i + (h.side || '') : null;
    if (hot !== was) dirty = true;
    $('view').style.cursor = h ? 'grab' : '';
    return;
  }
  const c = view.camera, dx = x - drag.x, dy = y - drag.y;
  if (drag.what === 'orbit' || drag.what === 'pan') {
    if (Math.hypot(dx, dy) > 3) drag.moved = true;
    if (!drag.moved) return;
    if (drag.what === 'orbit') {
      c.yaw += dx * .35;
      c.pitch = Math.max(-85, Math.min(89, c.pitch + dy * .3));
    } else {
      const k = c.distance * Math.tan(c.fov * RAD / 2) * 2 / view.canvas.clientHeight, r = V.unit(V.cross([0, 1, 0], view.way)), u = V.cross(view.way, r);
      c.target = V.add(c.target, V.add(V.mul(r, -dx * k), V.mul(u, dy * k)));
    }
    drag.x = x;
    drag.y = y;
    dirty = true;
    return;
  }
  if (!drag.saved) {
    if (drag.what === 'body' && Math.hypot(dx, dy) < 4) return;
    remember();
    drag.saved = true;
  }
  if (drag.what === 'body') {
    const q = onPlane(drag.point, drag.normal, x, y);
    if (q) {
      const move = M.way(drag.inv, V.sub(q, drag.point));
      picked().setAt(drag.start.map((v, i) => Math.abs(move[i]) < 1e-6 ? v : snapped(v + move[i], e)));
    }
  } else {
    const { h, p } = drag, t = along(h, x, y) - drag.t;
    if (h.m === 'move') {
      const move = M.way(M.invert(p.frame), V.mul(h.way, t)), at = drag.at.slice();
      at[h.i] = snapped(at[h.i] + move[h.i], e);
      picked().setAt(at);
    } else if (h.m === 'turn') {
      const a = ringAngle(h, x, y);
      if (a === null || drag.angle === null) return;
      let by = a - drag.angle;
      if (!e.altKey) by = Math.round(by / 5) * 5;
      if (p.yawOnly) picked().setTurn([0, ((drag.turn[1] + by) % 360 + 360) % 360, 0]);
      else picked().setTurn(M.angles(M.mul(M.turn(drag.turn), M.around(AXES[h.i], by))));
    } else {
      const size = drag.size.slice(), grow = Math.max(.02, snapped(size[h.i] + t / h.scale, e)) - size[h.i], now = picked();
      size[h.i] += grow;
      now.setSize(size);
      // The other side stays where it is.
      if (p.centre) {
        const after = picked().size, by = (after[h.i] - drag.size[h.i]) / 2 * h.side;
        picked().setAt(V.add(drag.at, V.mul(M.way(M.turn(p.turn || [0, 0, 0]), AXES[h.i]), by)));
      } else if (h.side < 0 && h.i !== 1) picked().setAt(V.add(drag.at, V.mul(M.way(M.turn(p.turn || [0, 0, 0]), AXES[h.i]), -grow / 2)));
    }
  }
  dirty = true;
  if (folder() === 'emotes') drawTime();
}

function pointerUp() {
  if (!drag) return;
  if (drag.saved) refresh();
  else if (drag.click !== undefined && !drag.moved) {
    S.picked = drag.click;
    refresh();
  }
  drag = null;
}

// ---- adding and removing ----
const NEW_OBJECT = {
  box: { size: [6, 3, 6], color: 'white' }, ramp: { width: 6, length: 8, height: 3, color: 'red' }, cylinder: { width: 4, height: 4, color: 'ice' }, ball: { size: 4, color: 'snow' },
  tree: { height: 12 }, candycane: { height: 14 }, gift: { size: 3, color: 'green', ribbon: 'gold' }, light: { color: 'gold', range: 24, strength: 1 }, neon: { size: [.2, .2, 8], color: 'cyan' },
  decor: { model: { parts: [{ at: [0, 1, 0], size: [2, 2, 2], color: 'red' }] } },
};

function addPart(shape) {
  change(() => {
    const m = model() || (doc()[S.shot ? 'shot' : 'model'] = { parts: [] }), p = picked();
    m.parts = m.parts || [];
    const s = kind() === 'ride' ? .8 : .4, at = p && S.picked.startsWith('parts') ? V.add(p.at, [0, p.size[1] / 2 + s / 2, 0]) : [0, s / 2, kind() === 'gun' ? .6 : 0];
    m.parts.push({ ...(shape === 'box' ? {} : { shape }), at: at.map(tidy), size: shape === 'capsule' ? [s, s / 2, s] : [s, s, s], color: 'red' });
    S.picked = 'parts/' + (m.parts.length - 1);
  });
}

function addObject(type) {
  change(() => {
    const d = doc(), t = view.camera.target, x = Math.round(t[0]), z = Math.round(t[2]), y = ground(d, x, z), n = copy(NEW_OBJECT[type]);
    const up = type === 'box' ? n.size[1] / 2 : type === 'cylinder' ? n.height / 2 : type === 'ball' ? n.size / 2 : type === 'light' ? 6 : type === 'neon' ? 1 : 0;
    (d.objects = d.objects || []).push({ type, at: [x, tidy(y + up), z], ...n });
    S.picked = 'objects/' + (d.objects.length - 1);
  });
}

function addPlace(list) {
  change(() => {
    const d = doc(), t = view.camera.target, x = Math.round(t[0]), z = Math.round(t[2]);
    (d[list] = d[list] || []).push([x, tidy(ground(d, x, z)), z]);
    S.picked = list + '/' + (d[list].length - 1);
  });
}

function listOf(pickedPath) {
  const [what, n] = (pickedPath || '').split('/');
  return what === 'parts' ? [model().parts, +n, what] : ['objects', 'spawns', 'presents'].includes(what) ? [doc()[what], +n, what] : null;
}

function remove() {
  const l = listOf(S.picked);
  if (l) change(() => { l[0].splice(l[1], 1); S.picked = null; });
}

function duplicate() {
  const l = listOf(S.picked);
  if (!l) return;
  change(() => {
    const c = copy(l[0][l[1]]), by = l[2] === 'parts' ? .2 : 3;
    if (Array.isArray(c)) c[0] += by;
    else if (c.at) c.at = [tidy(c.at[0] + by), c.at[1], c.at[2]];
    l[0].splice(l[1] + 1, 0, c);
    S.picked = l[2] + '/' + (l[1] + 1);
  });
}

function mirror() {
  const l = listOf(S.picked);
  if (!l || l[2] !== 'parts') return;
  change(() => {
    const c = copy(l[0][l[1]]);
    c.at = [tidy(-(c.at || [0, 0, 0])[0]), ...(c.at || [0, 0, 0]).slice(1)];
    if (c.turn) c.turn = [c.turn[0], -c.turn[1], -c.turn[2]];
    l[0].push(c);
    S.picked = 'parts/' + (l[0].length - 1);
  });
}

// ---- panels ----
const SCHEMA = f => STUDIO.schemas[{ weapons: 'weapon', cosmetics: 'cosmetic', maps: 'map', emotes: 'emote', rules: 'rules' }[f]];

function setter(o, key, after) {
  return v => change(() => {
    if (v === undefined) delete o[key]; else o[key] = v;
    if (after) after(v);
  });
}

function drawLeft() {
  const d = doc(), f = folder(), out = [];
  const item = (path, name, color) => el('li', {}, el('button', { class: S.picked === path ? 'on' : '', onclick: () => { S.picked = path; refresh(); } },
    color ? el('span', { class: 'dot', style: 'background:' + toHex(toColor(color)) }) : null, name));
  const adds = (l, go) => el('div', { class: 'adds' }, l.map(t => el('button', { onclick: () => go(t) }, '+ ' + words(t))));
  if (!d) return $('left').replaceChildren(el('p', {}, S.info ? 'This mod is made in C#. Its look and settings are in the code.' : ''));
  if (hasModel()) {
    if (kind() === 'projectile') out.push(el('div', { class: 'row', style: 'margin-bottom:10px' },
      ['The weapon', 'What it shoots'].map((t, i) => el('button', { class: S.shot === !!i ? 'on' : '', onclick: () => { S.shot = !!i; S.picked = null; refresh(); } }, t))));
    out.push(el('h2', {}, 'Add a block'), adds(['box', 'ball', 'cylinder', 'capsule'], addPart), el('h2', {}, 'Blocks'),
      el('ul', { class: 'list' }, ((model() || {}).parts || []).map((p, i) => item('parts/' + i, words(p.shape || 'box') + ' ' + (i + 1), p.color || 'white'))));
    if (kind() === 'ride') out.push(el('h2', {}, 'Rider'), el('ul', { class: 'list' }, POSE.map(p => item('pose/' + p, p === 'seat' ? 'Body' : words(p)))),
      d.pose ? el('button', { onclick: () => change(() => delete d.pose) }, 'Sit normally') : null);
  } else if (f === 'maps') {
    out.push(el('h2', {}, 'Add'), adds(Object.keys(NEW_OBJECT), addObject), el('div', { class: 'adds', style: 'margin-top:5px' },
      el('button', { onclick: () => addPlace('spawns') }, '+ Santa start'), el('button', { onclick: () => addPlace('presents') }, '+ Present')),
      el('h2', {}, 'In this map'), el('ul', { class: 'list' },
        (d.objects || []).map((o, i) => item('objects/' + i, words(o.type || 'box') + ' ' + (i + 1) + (o.repeat ? ' x' + (o.repeat.count || 2) : ''), o.color || (o.type === 'tree' ? 'green' : o.type === 'candycane' ? 'red' : 'snow'))),
        (d.spawns || []).map((s, i) => item('spawns/' + i, Array.isArray(s) ? 'Santa start ' + (i + 1) : 'Ring of starts', 'red')),
        (d.presents || []).map((s, i) => item('presents/' + i, Array.isArray(s) ? 'Present ' + (i + 1) : 'Ring of presents', 'gold')), item('centrePresent', 'First present', 'gold')));
  } else if (f === 'emotes') out.push(el('h2', {}, 'Body'), el('ul', { class: 'list' }, JOINTS.map(j => item('joint/' + j, j === 'root' ? 'Whole Santa' : words(j)))),
    el('p', { style: 'color:var(--soft)' }, 'Move the red line, then drag a hand. A new pose is made for that beat.'));
  $('left').replaceChildren(...out.filter(Boolean));
}

function drawRight() {
  const d = doc(), out = [], p = picked();
  if (!S.info) return $('right').replaceChildren();
  if (folder() === 'maps') {
    const o = overlaps(d.objects || []);
    if (o.length) out.push(el('div', { class: 'warn' }, o.length + (o.length > 1 ? ' pairs' : ' pair') + ' of surfaces in the same place. They will flicker. Move one of them a little.',
      el('br'), el('button', { onclick: () => { S.picked = 'objects/' + o[0][1]; lookAt(); refresh(); } }, 'Show me')));
  }
  if (p) {
    out.push(el('div', { class: 'row' }, el('h2', { style: 'flex:1;margin:0' }, p.name),
      listOf(S.picked) ? [el('button', { class: 'bare', title: 'Ctrl+D', onclick: duplicate }, 'Copy'), S.picked.startsWith('parts') ? el('button', { class: 'bare', title: 'Copy to the other side', onclick: mirror }, 'Mirror') : null,
        el('button', { class: 'bare', title: 'Delete', onclick: remove }, 'Delete')] : null), el('div', { style: 'height:8px' }));
    if (p.setAt) out.push(Form.field('Place', Form.vector(p.at.map(tidy), S.snap, a => change(() => picked().setAt(a)), 'Place')));
    if (p.setTurn) out.push(p.yawOnly ? Form.field('Turn', Form.number(p.turn[1], 5, a => change(() => picked().setTurn([0, a || 0, 0]))))
      : Form.field('Turn', Form.vector(p.turn.map(tidy), 5, a => change(() => picked().setTurn(a)), 'Turn')));
    if (p.setSize) out.push(Form.field('Size', Form.vector(p.size.map(tidy), S.snap, a => change(() => picked().setSize(a)), 'Size')));
    if (p.item && S.picked.startsWith('parts')) out.push(Form.field('Shape', Form.choice(p.item.shape || 'box', ['box', 'ball', 'cylinder', 'capsule'], setter(p.item, 'shape'))),
      Form.field('Colour', Form.color(p.item.color, setter(p.item, 'color'))), Form.field('Glow', el('input', { type: 'checkbox', checked: !!p.item.glow, onchange: e => setter(p.item, 'glow')(e.target.checked || undefined) })));
    if (S.picked.startsWith('objects')) {
      const o = p.item, t = o.type || 'box', has = { box: 'color ground', ramp: 'color ground', cylinder: 'color ground', ball: 'color ground', gift: 'color ribbon', light: 'color range strength', neon: 'color', obj: 'file scale solid ground' }[t] || '';
      for (const k of has.split(' ').filter(Boolean)) out.push(Form.of(SCHEMA('maps').properties.objects.items.properties[k], k, o[k], setter(o, k)));
      const r = o.repeat;
      out.push(Form.field('Repeat', el('input', { type: 'checkbox', checked: !!r, onchange: e => change(() => { if (e.target.checked) o.repeat = { count: 3, step: [tidy((p.size ? p.size[0] : 4) + 2), 0, 0] }; else delete o.repeat; }) })));
      if (r) out.push(Form.field('How many', Form.number(r.count || 2, 1, setter(r, 'count'))), Form.field('Step', Form.vector(r.step, .5, setter(r, 'step'), 'Step')), Form.field('Turn each', Form.number(r.turnStep || 0, 5, setter(r, 'turnStep'))));
    }
    if (/^(spawns|presents)/.test(S.picked) && p.item) out.push(Form.field('How many', Form.number(p.item.circle, 1, setter(p.item, 'circle'))), Form.field('Radius', Form.number(p.item.radius, 1, setter(p.item, 'radius'))));
    out.push(el('hr', { style: 'border:0;border-top:1px solid var(--line);margin:14px 0' }));
  }
  if (d) {
    const f = folder(), schema = SCHEMA(f).properties, k = kind(), skip = ['$schema', 'id', 'model', 'shot', 'objects', 'spawns', 'presents', 'centrePresent', 'frames', 'sky', 'pose', 'type', 'slot', ...(k === 'ride' ? ['delay', 'ammo', 'damage', 'sound'] : [])];
    out.push(el('h2', {}, (k === 'ride' ? 'Ride' : FOLDERS[f]) + ' settings'));
    if (f === 'weapons') out.push(Form.field('Kind', Form.choice(d.type, KINDS, t => change(() => { d.type = t; if (t === 'projectile' && !d.shot) d.shot = { parts: [{ shape: 'ball', size: [.5, .5, .5], color: 'white' }] }; S.shot = false; S.picked = null; }))));
    if (f === 'cosmetics') out.push(Form.field('Goes on', Form.choice(d.slot, SLOTS, t => change(() => { d.slot = t; if (['hat', 'face', 'back'].includes(t) && !d.model) d.model = { parts: [] }; S.picked = null; }))));
    for (const key in schema) {
      if (skip.includes(key) || (f === 'weapons' && !Form.fits(schema[key], k, KINDS)) || (f === 'cosmetics' && !Form.fits(schema[key], k, SLOTS))) continue;
      out.push(Form.of(schema[key], key, d[key], setter(d, key)));
    }
    if (f === 'maps') {
      const sky = d.sky || (d.sky = { preset: 'night' }), ss = schema.sky.properties;
      out.push(el('h2', {}, 'Sky'), Form.field('Time', Form.choice(sky.preset || 'night', ['night', 'day', 'sunset'], setter(sky, 'preset'))));
      for (const key of ['aurora', 'snow', 'stars', 'moon']) out.push(Form.of(ss[key], key, sky[key] === undefined ? SKIES[sky.preset || 'night'][key] : sky[key], setter(sky, key)));
      out.push(el('details', {}, el('summary', {}, 'Sky colours'), Object.keys(ss).filter(key => !['preset', 'aurora', 'snow', 'stars', 'moon'].includes(key)).map(key => {
        const now = sky[key] === undefined ? SKIES[sky.preset || 'night'][key] : sky[key];
        return Form.of(ss[key], key, Array.isArray(now) && key !== 'sunAngle' ? toHex(now) : now, setter(sky, key));
      })));
    }
  }
  const info = STUDIO.schemas.mod.properties;
  out.push(el('details', { open: !d }, el('summary', {}, 'About the mod'), ['name', 'id', 'version', 'author', 'description', 'category'].map(k => Form.of(info[k], k, S.info[k], setter(S.info, k))),
    el('button', { onclick: addFile }, 'Add something to this mod')));
  $('right').replaceChildren(...out.filter(Boolean));
}

function addFile() {
  dialog(el('h1', {}, 'Add to ' + S.info.name), el('p', {}, 'A mod can hold as many weapons, outfits, maps and dances as you like.'), el('div', { class: 'cards' }, STUDIO.starts.map(s => el('button', { onclick: () => {
    let n = 1, path;
    do path = s.folder + '/' + toId(s.title) + (n > 1 ? '-' + n : '') + '.json'; while (S.docs[path] && n++);
    remember();
    const d = copy(s.content);
    d.id = S.info.id + '/' + path.split('/')[1].slice(0, -5);
    d.name = s.title;
    S.docs[path] = d;
    $('dialog').close();
    show(path);
  } }, el('b', {}, s.title), el('span', {}, s.text)))), el('div', { class: 'row', style: 'margin-top:14px' }, el('button', { onclick: () => $('dialog').close() }, 'Cancel')));
}

function drawTools() {
  const m = mode(picked()), b = (id, name, key) => el('button', { class: (picked() ? m : S.mode) === id ? 'on' : '', title: key, onclick: () => { S.mode = id; refresh(); } }, name);
  $('tools').replaceChildren(...[b('move', 'Move', 'G'), b('turn', 'Turn', 'R'), b('size', 'Size', 'S'),
    el('select', { title: 'Snap. Hold Alt to turn it off for a moment', 'aria-label': 'Snap', onchange: e => { S.snap = +e.target.value; } }, [.01, .05, .1, .25, .5, 1].map(v => el('option', { value: v, selected: v === S.snap }, 'Snap ' + v))),
    el('button', { title: 'F', onclick: lookAt }, picked() ? 'Look at it' : 'Look at all'),
    folder() !== 'emotes' ? el('button', { class: S.showSanta ? 'on' : '', onclick: () => { S.showSanta = !S.showSanta; refresh(); } }, folder() === 'maps' ? 'Santas' : 'Santa') : null].filter(Boolean));
  $('tools').hidden = !doc();
  $('hint').textContent = !doc() ? '' : picked() ? 'Drag the handles or the thing itself. Alt: no snapping' : 'Click something to pick it. Drag to look around, wheel to zoom, right-drag or Shift to slide';
}

function lookAt() {
  const p = picked();
  if (!p) frameCamera();
  else {
    view.camera.target = M.point(p.frame, p.at);
    const s = p.size ? Math.max(...p.size) * V.length(M.way(p.frame, [1, 0, 0])) : 1;
    view.camera.distance = Math.max(folder() === 'maps' ? 12 : 3, s * 2.6);
  }
  dirty = true;
}

function drawTime() {
  const d = doc(), on = folder() === 'emotes';
  $('time').hidden = !on;
  $('stage').classList.toggle('dance', on);
  if (!on) return;
  const len = danceLength(d), here = frameHere(d), x = b => b / len * 100 + '%';
  if ($('track')) {
    $('track').replaceChildren(...marks(d, len, here, x));
    $('beat').textContent = 'Beat ' + tidy(S.beat).toFixed(2);
    $('play').textContent = S.playing ? 'Stop' : 'Play';
    $('drop').disabled = here < 1;
    return;
  }
  $('time').replaceChildren(el('div', { class: 'row' },
    el('button', { id: 'play', class: 'main', title: 'Space', onclick: () => { S.playing = !S.playing; drawTime(); } }, 'Play'),
    el('span', { id: 'beat', style: 'width:76px' }),
    el('button', { onclick: () => change(() => poseHere(doc())) }, 'Add pose'),
    el('button', { id: 'drop', onclick: () => change(() => doc().frames.splice(frameHere(doc()), 1)) }, 'Delete pose'),
    el('span', { class: 'grow' }), 'Beats', Form.number(len, 1, v => change(() => { const l = doc().frames; doc().beats = Math.max(Math.floor(l[l.length - 1].beat) + 1, v || 1); })),
    'Beats a minute', Form.number(d.bpm || 120, 1, v => change(() => doc().bpm = Math.max(30, Math.min(300, v || 120))))), el('div', { id: 'track' }));
  const t = $('track');
  t.addEventListener('pointerdown', e => {
    t.setPointerCapture(e.pointerId);
    const i = e.target.dataset.i;
    S.playing = false;
    t.hold = { i: i === undefined ? null : +i, saved: false };
    if (i !== undefined) S.beat = doc().frames[i].beat; else scrub(e);
    drawTime();
    dirty = true;
  });
  const beatAt = e => { const r = t.getBoundingClientRect(), l = danceLength(doc()); return Math.max(0, Math.min(l - .05, Math.round((e.clientX - r.left) / r.width * l * (e.altKey ? 100 : 8)) / (e.altKey ? 100 : 8))); };
  const scrub = e => { S.beat = beatAt(e); };
  t.addEventListener('pointermove', e => {
    if (!t.hold) return;
    const l = doc().frames, i = t.hold.i;
    if (i > 0) {
      const b = Math.max(l[i - 1].beat + .05, Math.min((l[i + 1] ? l[i + 1].beat : danceLength(doc())) - .05, beatAt(e)));
      if (b === l[i].beat) return;
      if (!t.hold.saved) remember();
      t.hold.saved = true;
      if (doc().beats === undefined) doc().beats = danceLength(doc());
      S.beat = l[i].beat = tidy(b);
    } else if (i === null) scrub(e);
    drawTime();
    dirty = true;
  });
  t.addEventListener('pointerup', () => { t.hold = null; refresh(); });
  drawTime();
}

const marks = (d, len, here, x) => [
  ...Array.from({ length: Math.ceil(len) }, (_, i) => el('i', { style: 'left:' + x(i) })),
  ...d.frames.map((f, i) => { const b = el('b', { class: i === here ? 'on' : '', style: 'left:' + x(f.beat), title: 'Beat ' + f.beat }); b.dataset.i = i; return b; }),
  el('u', { style: 'left:' + x(S.beat % len) })];

function refresh() {
  $('tabs').replaceChildren(...Object.keys(S.docs).map(p => el('button', { class: p === S.path ? 'on' : '', onclick: () => show(p) }, S.docs[p].name || p)));
  $('undo').disabled = !S.undo.length;
  $('redo').disabled = !S.redo.length;
  $('save').disabled = !S.info;
  $('save').textContent = App.key ? 'Save to game' : 'Save';
  document.title = (S.changed ? '* ' : '') + (S.info ? S.info.name + ' - ' : '') + 'SantaKit Studio';
  if (S.path && !doc()) S.path = Object.keys(S.docs)[0] || null;
  if ($('track') && folder() !== 'emotes') $('time').replaceChildren();
  drawLeft();
  drawRight();
  drawTools();
  drawTime();
  dirty = true;
}

function draw(now) {
  requestAnimationFrame(draw);
  const dt = Math.min(.1, (now - lastTime) / 1000);
  lastTime = now;
  if (S.playing && folder() === 'emotes') {
    S.beat = (S.beat + dt * (doc().bpm || 120) / 60) % danceLength(doc());
    drawTime();
    dirty = true;
  }
  const c = view.canvas, k = devicePixelRatio || 1;
  if (!dirty && c.width === Math.round(c.clientWidth * k) && c.height === Math.round(c.clientHeight * k)) return;
  dirty = false;
  view.prepare();
  const s = scene(), map = folder() === 'maps', lines = [], top = [];
  view.lights = s.lights;
  view.sky = map ? skyOf(doc().sky) : View.workshop;
  if (!map) for (let i = -4; i <= 4; i++) lines.push({ a: [i, 0, -4], b: [i, 0, 4], color: [1, 1, 1], alpha: .07 }, { a: [-4, 0, i], b: [4, 0, i], color: [1, 1, 1], alpha: .07 });
  for (const h of handles()) for (const [a, b, w, tip] of h.lines) top.push({ a, b, width: w, tip, color: hot === h.m + h.i + (h.side || '') ? YELLOW : HUES[h.i] });
  view.draw(s.things, lines, top);
}

// ---- keys ----
addEventListener('keydown', e => {
  const typing = /INPUT|SELECT|TEXTAREA/.test(e.target.tagName) && e.target.type !== 'checkbox', k = e.key.toLowerCase();
  if (e.ctrlKey || e.metaKey) {
    if (k === 's') { e.preventDefault(); attempt(save)(); }
    if (typing) return;
    if (k === 'z' && !e.shiftKey) { e.preventDefault(); step(S.undo, S.redo); }
    if (k === 'y' || (k === 'z' && e.shiftKey)) { e.preventDefault(); step(S.redo, S.undo); }
    if (k === 'd') { e.preventDefault(); duplicate(); }
    return;
  }
  if (typing || $('dialog').open || !doc()) return;
  if (k === 'g' || k === 'r' || k === 's') { S.mode = { g: 'move', r: 'turn', s: 'size' }[k]; refresh(); }
  if (k === 'f') lookAt();
  if (k === 'delete' || k === 'backspace') remove();
  if (k === 'escape') { S.picked = null; refresh(); }
  if (k === ' ' && folder() === 'emotes' && e.target.tagName !== 'BUTTON') { e.preventDefault(); S.playing = !S.playing; drawTime(); }
});
addEventListener('beforeunload', e => { if (S.changed) e.preventDefault(); });

// ---- start ----
try {
  view = new View($('view'));
  const c = $('view');
  c.addEventListener('pointerdown', pointerDown);
  c.addEventListener('pointermove', pointerMove);
  c.addEventListener('pointerup', pointerUp);
  c.addEventListener('contextmenu', e => e.preventDefault());
  c.addEventListener('wheel', e => { e.preventDefault(); view.camera.distance = Math.max(1, Math.min(400, view.camera.distance * Math.exp(e.deltaY * .0012))); dirty = true; }, { passive: false });
  $('undo').onclick = () => step(S.undo, S.redo);
  $('redo').onclick = () => step(S.redo, S.undo);
  $('save').onclick = attempt(save);
  $('start').onclick = welcome;
  Site.look();
  const want = new URLSearchParams(location.search).get('open');
  if (App.key && want) attempt(async () => { load(await App.open(want)); S.known = want; })(); else welcome();
  refresh();
  requestAnimationFrame(draw);
} catch (e) { say(e.message, true); }
