'use strict';
// Santa and the things the game builds by itself, made of boxes. Sizes and joints are the game's.

const PALETTE = { red: [.86, .04, .08], white: [.96, .95, .95], green: [.1, .5, .2], gold: [1, .78, .15], brown: [.4, .22, .1], ginger: [.72, .42, .17],
  black: [.09, .09, .1], grey: [.45, .47, .5], skin: [1, .78, .66], ice: [.66, .86, .97], pink: [1, .45, .7], blue: [.15, .4, .9], purple: [.5, .2, .8],
  orange: [1, .5, .1], snow: [.84, .88, .93], cyan: [.1, .9, 1] };

function toColor(c, fallback) {
  if (typeof c === 'string') {
    if (PALETTE[c.toLowerCase()]) return PALETTE[c.toLowerCase()];
    const m = /^#?([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(c);
    if (m) return [1, 2, 3].map(i => parseInt(m[i], 16) / 255);
  }
  return fallback || PALETTE.white;
}
const toHex = c => '#' + c.map(v => Math.round(Math.max(0, Math.min(1, v)) * 255).toString(16).padStart(2, '0')).join('');

const REST = { root: [0, 0, 0], turn: [0, 0, 0], body: [0, 0, 0], bodyTurn: [0, 0, 0], headTurn: [0, 0, 0],
  handLeft: [-1.1, .4, .4], handRight: [1.1, .4, .4], footLeft: [0, 0, 0], footRight: [0, 0, 0] };

/// What a ride gets when it does not say where the rider sits.
function sitting(h) {
  return { seat: [0, h, 0], bodyTurn: [0, 0, 0], headTurn: [0, 0, 0], handLeft: [-.6, h + .75, .8], handRight: [.6, h + .75, .8],
    footLeft: [-.35, h, .75], footRight: [.35, h, .75], footLeftTurn: [-30, -8, 0], footRightTurn: [-30, 8, 0] };
}

/// Where every joint is for a standing or dancing Santa.
function danceJoints(pose) {
  const p = { ...REST, ...pose }, q = M.turn(p.turn), at = h => M.mul(M.move(V.add(p.root, M.point(q, [0, h, 0]))), q);
  const upper = at(.96), legs = at(.55);
  const body = M.mul(upper, M.mul(M.move(V.add([0, .06, 0], p.body)), M.turn(p.bodyTurn)));
  return { upper, legs, body, head: M.mul(body, M.mul(M.move([0, .92, .1]), M.turn(p.headTurn))),
    handLeft: M.mul(upper, M.move(p.handLeft)), handRight: M.mul(upper, M.move(p.handRight)),
    footLeft: M.mul(legs, M.move(V.add([-.33, -.15, 0], p.footLeft))), footRight: M.mul(legs, M.move(V.add([.33, -.15, 0], p.footRight))) };
}

/// Where every joint is for a Santa on a ride.
function rideJoints(p) {
  const turn = M.turn(p.bodyTurn), body = M.mul(M.move(p.seat), M.mul(turn, M.move([0, .4, 0])));
  const foot = (under, t) => M.mul(M.move(under), M.mul(M.turn(t), M.move([0, .4, 0])));
  return { upper: M.one(), body, head: M.mul(body, M.mul(M.move([0, .92, .1]), M.mul(M.invert(turn), M.turn(p.headTurn)))),
    handLeft: M.move(p.handLeft), handRight: M.move(p.handRight), footLeft: foot(p.footLeft, p.footLeftTurn), footRight: foot(p.footRight, p.footRightTurn) };
}

/// Boxes for a Santa. pick(name) says what a click on that part means.
function santaThings(j, pick, colors) {
  const suit = (colors && colors.suit) || PALETTE.red, trim = (colors && colors.trim) || PALETTE.white, out = [];
  const add = (joint, name, at, size, color, turn) => {
    const t = { shape: 'box', m: M.mul(j[joint], M.place(at, turn, size)), color };
    const p = pick && pick(name);
    if (p !== undefined && p !== null) t.pick = p;
    out.push(t);
  };
  add('body', 'body', [0, .22, .02], [1.36, 1.15, .98], suit);
  add('body', 'body', [0, -.34, .02], [1.44, .2, 1.06], trim);
  add('body', 'body', [0, .02, .02], [1.4, .2, 1.02], PALETTE.black);
  add('body', 'body', [0, .02, .54], [.34, .26, .06], PALETTE.gold);
  add('head', 'head', [0, .5, .05], [1.06, .98, .96], PALETTE.skin);
  for (const s of [-1, 1]) add('head', 'head', [s * .25, .7, .54], [.15, .2, .04], PALETTE.black);
  add('head', 'head', [0, .5, .58], [.24, .2, .16], [1, .62, .5]);
  add('head', 'head', [0, .3, .56], [.84, .18, .14], trim);
  add('head', 'head', [0, -.04, .5], [1.16, .56, .3], trim);
  add('head', 'head', [0, -.42, .48], [.76, .3, .26], trim);
  add('head', 'head', [0, 1.08, .05], [1.24, .28, 1.14], trim);
  if (!colors || !colors.noHat) {
    add('head', 'head', [0, 1.38, .02], [1, .38, .92], suit);
    add('head', 'head', [.16, 1.66, 0], [.7, .32, .66], suit, [0, 0, -14]);
    add('head', 'head', [.6, 1.68, 0], [.34, .34, .34], trim);
  }
  for (const s of ['Left', 'Right']) {
    add('hand' + s, 'hand' + s, [0, 0, 0], [.52, .56, .52], PALETTE.black);
    add('foot' + s, 'foot' + s, [0, -.2, .08], [.38, .4, .74], PALETTE.black);
  }
  return out;
}

/// Where a model is held or worn.
function holdFrame(kind, joints) {
  if (kind === 'melee') return M.mul(joints.handRight, M.turn([-30, 0, 0]));
  if (kind === 'gun' || kind === 'projectile') return M.mul(joints.upper, M.mul(M.move([1.4, 1.05, 1.2]), M.scale([1.3, 1.3, 1.3])));
  if (kind === 'hat') return M.mul(joints.head, M.move([0, 1.12, 0]));
  if (kind === 'face') return M.mul(joints.head, M.move([0, .72, .62]));
  if (kind === 'back') return joints.body;
  return M.one();
}

const partSize = p => typeof p.size === 'number' ? [p.size, p.size, p.size] : p.size || [1, 1, 1];
const modelFrame = m => M.place(m.offset || [0, 0, 0], m.turn, [m.scale || 1, m.scale || 1, m.scale || 1]);

function partThings(model, frame, pick) {
  const f = M.mul(frame, modelFrame(model));
  return (model.parts || []).map((p, i) => ({ shape: p.shape || 'box', m: M.mul(f, M.place(p.at || [0, 0, 0], p.turn, partSize(p))),
    color: toColor(p.color), glow: !!p.glow, pick: pick ? pick(i) : undefined }));
}

/// The boxes of one map object, before "repeat".
function objectThings(o, at, yaw, turn) {
  const c = toColor(o.color, o.type === 'gift' ? PALETTE.red : o.type === 'neon' ? PALETTE.cyan : o.type === 'light' ? PALETTE.gold : PALETTE.snow), out = [];
  const box = (m, x, y, z, w, h, d, color, rx, ry, rz) =>
    out.push({ shape: 'box', m: M.mul(m, M.place([x, y, z], [rx || 0, ry || 0, rz || 0], [w, h, d])), color });
  switch (o.type || 'box') {
    case 'box': return [{ shape: 'box', m: M.place(at, [turn[0], turn[1] + yaw, turn[2]], partSize(o)), color: c }];
    case 'neon': return [{ shape: 'box', m: M.place(at, [0, yaw, 0], o.size || [.2, .2, 10]), color: c, glow: true }];
    case 'cylinder': return [{ shape: 'cylinder', m: M.place(at, turn, [o.width || 4, o.height || 4, o.width || 4]), color: c }];
    case 'ball': { const s = o.size || 4; return [{ shape: 'ball', m: M.place(at, null, [s, s, s]), color: c }]; }
    case 'ramp': return [{ shape: 'ramp', m: M.place(at, [0, yaw, 0], [o.width || 6, o.height || 3, o.length || 8]), color: c }];
    case 'light': return [{ shape: 'ball', m: M.place(at, null, [.7, .7, .7]), color: c, glow: true, helper: true }];
    case 'decor': return partThings(o.model || {}, M.place(at, [0, yaw, 0]));
    case 'obj': return [{ shape: 'box', m: M.place(V.add(at, [0, 1, 0]), [0, yaw, 0], [2, 2, 2]), color: PALETTE.grey, ghost: .5 }];
    case 'gift': {
      const s = o.size || 3, m = M.move(at), r = toColor(o.ribbon, PALETTE.gold);
      box(m, 0, s / 2, 0, s, s, s, c);
      box(m, 0, s / 2, 0, s * 1.02, s * 1.02, s * .2, r);
      box(m, 0, s / 2, 0, s * .2, s * 1.02, s * 1.02, r);
      box(m, -s * .14, s + .3, 0, s * .36, .35, .35, r, 0, 0, 25);
      box(m, s * .14, s + .3, 0, s * .36, .35, .35, r, 0, 0, -25);
      return out;
    }
    case 'tree': {
      const k = (o.height || 12) / 18, m = M.mul(M.move(at), M.scale([k, k, k])), lamp = [PALETTE.red, PALETTE.gold, PALETTE.pink, PALETTE.ice];
      box(m, 0, 1.5, 0, 2, 3, 2, PALETTE.brown);
      for (let i = 0; i < 6; i++) {
        const w = 9 - i * 1.4, y = 4 + i * 2.4;
        box(m, 0, y, 0, w, 1.6, w, PALETTE.green);
        box(m, 0, y + 1, 0, w * .92, .5, w * .92, PALETTE.white);
        for (let s = 0; s < 4; s++) box(m, s < 2 ? (s * 2 - 1) * w / 2 : 0, y, s > 1 ? (s * 2 - 5) * w / 2 : 0, .6, .6, .6, lamp[(i + s) % 4]);
      }
      box(m, 0, 19, 0, 1.6, 1.6, .5, PALETTE.gold, 0, 0, 45);
      return out;
    }
    case 'candycane': {
      const k = (o.height || 20) / 22, m = M.mul(M.place(at, [0, yaw, 0]), M.scale([k, k, k]));
      for (let i = 0; i < 12; i++) box(m, 0, .8 + i * 1.6, 0, 2.4, 1.6, 2.4, i % 2 ? PALETTE.white : PALETTE.red, 0, i * 7);
      for (let i = 0; i < 4; i++) box(m, (i + .5) * 1.6, 19.8 + (i === 1 || i === 2 ? .7 : 0), 0, 1.7, 2.2, 2.2, i % 2 ? PALETTE.red : PALETTE.white);
      return out;
    }
  }
  return out;
}

/// All copies of a map object. The first copy is what you drag.
function repeated(o) {
  const at = o.at || [0, 0, 0], turn = o.turn || [0, 0, 0], yaw = o.yaw || 0, r = o.repeat;
  if (!r) return [objectThings(o, at, yaw, turn)];
  const step = r.step || [0, 0, 0], t = r.turnStep || 0;
  return Array.from({ length: Math.max(1, Math.min(500, r.count || 2)) }, (_, i) =>
    objectThings(o, V.add(at, V.mul(step, i)), yaw + t * i, V.add(turn, [0, t * i, 0])));
}

const SKIES = {
  night: { top: [.02, .03, .14], middle: [.12, .11, .38], horizon: [.45, .16, .5], below: [.09, .07, .24], ambient: [.22, .23, .36], sun: [.66, .76, 1],
    fog: [.13, .11, .3], sunStrength: .55, fogAmount: .0042, sunAngle: [42, -35, 0], stars: true, moon: true, aurora: false, snow: false },
  day: { top: [.2, .45, .85], middle: [.42, .68, .95], horizon: [.82, .91, 1], below: [.75, .82, .9], ambient: [.4, .45, .55], sun: [1, .96, .86],
    fog: [.8, .88, .97], sunStrength: .5, fogAmount: .0025, sunAngle: [50, -30, 0], stars: false, moon: false, aurora: false, snow: false },
  sunset: { top: [.14, .13, .38], middle: [.62, .28, .46], horizon: [1, .56, .28], below: [.5, .25, .3], ambient: [.42, .32, .42], sun: [1, .66, .4],
    fog: [.72, .38, .38], sunStrength: .8, fogAmount: .003, sunAngle: [18, -60, 0], stars: true, moon: false, aurora: false, snow: false },
};
function skyOf(s) {
  const o = { ...SKIES[(s && s.preset) || 'night'] };
  for (const k in s || {}) if (k !== 'preset') o[k] = Array.isArray(o[k]) && typeof s[k] === 'string' ? toColor(s[k], o[k]) : s[k];
  // The game's camera brightens dark skies, and so does this.
  const dark = V.dot(o.ambient, [.33, .33, .33]) < .35;
  return { ...o, ambient: V.mul(o.ambient, dark ? 1.55 : 1.1), sunStrength: o.sunStrength * (dark ? 1.3 : .8) };
}

/// Two flat faces in the same place flicker in the game. Finds them.
function overlaps(objects) {
  const boxes = [];
  objects.forEach((o, i) => {
    if ((o.type || 'box') !== 'box' || (o.yaw || 0) % 90 || (o.turn || []).some(t => t)) return;
    const s = partSize(o).slice(), r = o.repeat, n = r ? Math.min(500, r.count || 2) : 1;
    if ((o.yaw || 0) % 180) [s[0], s[2]] = [s[2], s[0]];
    if (r && (r.turnStep || 0) % 180) return;
    for (let k = 0; k < n; k++) {
      const at = V.add(o.at || [0, 0, 0], V.mul((r && r.step) || [0, 0, 0], k));
      boxes.push({ i, lo: V.sub(at, V.mul(s, .5)), hi: V.add(at, V.mul(s, .5)), color: toHex(toColor(o.color, PALETTE.snow)) });
    }
  });
  const found = new Map();
  for (let a = 0; a < boxes.length; a++)
    for (let b = a + 1; b < boxes.length; b++) {
      const p = boxes[a], q = boxes[b];
      if (p.color === q.color || p.i === q.i) continue;
      for (let k = 0; k < 3; k++) {
        const o = [0, 1, 2].filter(d => d !== k);
        if (o.some(d => Math.min(p.hi[d], q.hi[d]) - Math.max(p.lo[d], q.lo[d]) < .02)) continue;
        if (Math.abs(p.hi[k] - q.hi[k]) < .012 || (k !== 1 && Math.abs(p.lo[k] - q.lo[k]) < .012)) found.set(p.i + ',' + q.i, [p.i, q.i]);
      }
    }
  return [...found.values()];
}
