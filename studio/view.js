'use strict';
// Draws the 3D view. A scene is a list of things: { shape, m (matrix), color [r,g,b], glow, pick, ghost, chosen }.

const SHAPES = {};
{
  const flat = tris => {
    const p = [], n = [];
    for (const [a, b, c] of tris) {
      const k = V.unit(V.cross(V.sub(b, a), V.sub(c, a)));
      for (const q of [a, b, c]) { p.push(...q); n.push(...k); }
    }
    return { p, n };
  };
  const quad = (a, b, c, d) => [[a, b, c], [a, c, d]];

  const box = [];
  for (let i = 0; i < 3; i++)
    for (const s of [-.5, .5]) {
      const c = (u, v) => { const p = [0, 0, 0]; p[i] = s; p[(i + 1) % 3] = u; p[(i + 2) % 3] = v; return p; };
      const q = [c(-.5, -.5), c(.5, -.5), c(.5, .5), c(-.5, .5)];
      box.push(...(s > 0 ? quad(...q) : quad(q[3], q[2], q[1], q[0])));
    }
  SHAPES.box = flat(box);

  // Rounded shapes: a profile (radius, height, normal) spun around y.
  const spin = (profile, steps) => {
    const p = [], n = [];
    for (let i = 0; i < steps; i++)
      for (let k = 0; k + 1 < profile.length; k++) {
        const at = (j, a) => {
          const [r, y, nr, ny] = profile[j], x = Math.cos(a * 2 * Math.PI / steps), z = Math.sin(a * 2 * Math.PI / steps);
          return [[x * r, y, z * r], [x * nr, ny, z * nr]];
        };
        const q = [at(k, i), at(k + 1, i), at(k + 1, i + 1), at(k, i + 1)];
        for (const j of [0, 1, 2, 0, 2, 3]) { p.push(...q[j][0]); n.push(...q[j][1]); }
      }
    return { p, n };
  };
  const arc = (from, to, r, up, steps) => Array.from({ length: steps + 1 }, (_, i) => {
    const a = (from + (to - from) * i / steps) * RAD;
    return [Math.cos(a) * r, Math.sin(a) * r + up, Math.cos(a), Math.sin(a)];
  });
  SHAPES.ball = spin(arc(-90, 90, .5, 0, 16), 24);
  SHAPES.capsule = spin([...arc(-90, 0, .5, -.5, 8), ...arc(0, 90, .5, .5, 8)], 24);
  // The game's own cylinder is 2 high. Here it is 1, so that sizes are what you type.
  SHAPES.cylinder = spin([[0, -.5, 0, -1], [.5, -.5, 0, -1], [.5, -.5, 1, 0], [.5, .5, 1, 0], [.5, .5, 0, 1], [0, .5, 0, 1]], 24);

  // A ramp of 1 x 1 x 1 that starts at z = 0.
  const a = [-.5, 0, 0], b = [.5, 0, 0], c = [-.5, 0, 1], d = [.5, 0, 1], e = [-.5, 1, 1], f = [.5, 1, 1];
  SHAPES.ramp = flat([[a, e, f], [a, f, b], [a, b, d], [a, d, c], [c, d, f], [c, f, e], [a, c, e], [b, f, d]]);
}

class View {
  constructor(canvas) {
    this.canvas = canvas;
    const gl = this.gl = canvas.getContext('webgl2', { antialias: true, preserveDrawingBuffer: true });
    if (!gl) throw new Error('This browser has no WebGL 2. Try a current Edge, Chrome or Firefox.');
    this.camera = { target: [0, 1.5, 0], yaw: 215, pitch: 18, distance: 9, fov: 45 };
    this.sky = View.workshop;
    this.lights = [];
    this.buffers = {};
    this.solid = this.program(`#version 300 es
      in vec3 at; in vec3 normal; uniform mat4 model, view, lens, sunView; uniform mat3 turn;
      out vec3 n, world; out vec4 shade;
      void main() { vec4 w = model * vec4(at, 1.); world = w.xyz; n = turn * normal; shade = sunView * w; gl_Position = lens * view * w; }`,
    `#version 300 es
      precision highp float; precision highp sampler2DShadow;
      in vec3 n, world; in vec4 shade; out vec4 o;
      uniform vec3 color, ambient, sun, sunWay, fog, eye; uniform float fogAmount, glow, alpha, chosen; uniform sampler2DShadow shadows;
      uniform int count; uniform vec4 lampAt[8]; uniform vec3 lampColor[8];
      void main() {
        if (glow > 0.) { o = vec4(color * (1. + glow * .35), alpha); return; }
        vec3 k = normalize(n);
        float d = dot(k, -sunWay), lit = 0.;
        vec3 s = shade.xyz * .5 + .5;
        if (s.x > 0. && s.x < 1. && s.y > 0. && s.y < 1. && s.z < 1.) {
          for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            lit += texture(shadows, vec3(s.xy + vec2(x, y) / 2048., s.z - .0016)) / 9.;
        } else lit = 1.;
        // A soft step, like the game's toon look
        float t = smoothstep(-.05, .35, d) * .75 + max(d, 0.) * .25;
        vec3 c = ambient * (1.15 + .35 * k.y) + sun * t * lit;
        for (int i = 0; i < count; i++) {
          vec3 to = lampAt[i].xyz - world; float r = length(to) / lampAt[i].w;
          c += lampColor[i] * max(0., dot(k, normalize(to)) * .7 + .3) * pow(max(0., 1. - r * r), 2.);
        }
        c *= color;
        c += vec3(1., .62, .15) * chosen;
        o = vec4(mix(c, fog, 1. - exp(-pow(length(world - eye) * fogAmount, 2.))), alpha);
      }`);
    this.depth = this.program(`#version 300 es
      in vec3 at; uniform mat4 model, sunView; void main() { gl_Position = sunView * model * vec4(at, 1.); }`,
    `#version 300 es
      precision highp float; void main() {}`);
    this.line = this.program(`#version 300 es
      in vec3 at; in vec4 tint; uniform mat4 view, lens; out vec4 c; void main() { c = tint; gl_Position = lens * view * vec4(at, 1.); }`,
    `#version 300 es
      precision highp float; in vec4 c; out vec4 o; void main() { o = c; }`);
    this.back = this.program(`#version 300 es
      in vec2 at; out vec2 p; void main() { p = at; gl_Position = vec4(at, .9999, 1.); }`,
    `#version 300 es
      precision highp float; in vec2 p; out vec4 o; uniform mat4 inv; uniform vec3 top, middle, horizon, below; uniform float stars;
      float h(vec3 q) { return fract(sin(dot(q, vec3(12.99, 78.23, 37.72))) * 43758.5); }
      void main() {
        vec4 f = inv * vec4(p, 1., 1.), e = inv * vec4(p, -1., 1.); vec3 d = normalize(f.xyz / f.w - e.xyz / e.w);
        vec3 c = d.y < 0. ? mix(horizon, below, smoothstep(0., -.25, d.y)) : d.y < .3 ? mix(horizon, middle, d.y / .3) : mix(middle, top, smoothstep(.3, .9, d.y));
        if (stars > 0. && d.y > .05 && h(floor(d * 160.)) > .9985) c += .7;
        o = vec4(c, 1.);
      }`);
    this.quad = this.buffer(new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]));
    this.lineBuffer = gl.createBuffer();
    this.shadowMap = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, this.shadowMap);
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, 2048, 2048);
    for (const [k, v] of [[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE],
      [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE], [gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE]]) gl.texParameteri(gl.TEXTURE_2D, k, v);
    this.shadowBuffer = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.shadowBuffer);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, this.shadowMap, 0);
    gl.drawBuffers([gl.NONE]);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  program(vertex, fragment) {
    const gl = this.gl, p = gl.createProgram();
    for (const [type, text] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
      const s = gl.createShader(type);
      gl.shaderSource(s, text);
      gl.compileShader(s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s));
      gl.attachShader(p, s);
    }
    gl.bindAttribLocation(p, 0, 'at');
    gl.linkProgram(p);
    const u = {};
    for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) {
      const name = gl.getActiveUniform(p, i).name;
      u[name.replace('[0]', '')] = gl.getUniformLocation(p, name);
    }
    return { p, u, normal: gl.getAttribLocation(p, 'normal'), tint: gl.getAttribLocation(p, 'tint') };
  }

  buffer(data) {
    const b = this.gl.createBuffer();
    this.gl.bindBuffer(this.gl.ARRAY_BUFFER, b);
    this.gl.bufferData(this.gl.ARRAY_BUFFER, data, this.gl.STATIC_DRAW);
    return b;
  }

  shape(name) {
    if (!this.buffers[name]) {
      const s = SHAPES[name];
      this.buffers[name] = { p: this.buffer(new Float32Array(s.p)), n: this.buffer(new Float32Array(s.n)), count: s.p.length / 3 };
    }
    return this.buffers[name];
  }

  // ---- camera ----
  get way() {
    const c = this.camera, a = c.yaw * RAD, b = c.pitch * RAD;
    return [Math.sin(a) * Math.cos(b), -Math.sin(b), Math.cos(a) * Math.cos(b)];
  }

  get eye() { return V.sub(this.camera.target, V.mul(this.way, this.camera.distance)); }

  prepare() {
    const c = this.canvas, k = window.devicePixelRatio || 1, w = Math.round(c.clientWidth * k), h = Math.round(c.clientHeight * k);
    if (c.width !== w || c.height !== h) { c.width = w; c.height = h; }
    this.view = M.look(this.eye, this.camera.target);
    this.lens = M.lens(this.camera.fov, w / Math.max(1, h), Math.max(.03, this.camera.distance / 100), 1200 + this.camera.distance * 4);
    this.all = M.mul(this.lens, this.view);
  }

  /// Where a point is on the page, or null if it is behind you.
  screen(p) {
    const m = this.all, w = m[3] * p[0] + m[7] * p[1] + m[11] * p[2] + m[15];
    if (w <= 0) return null;
    const q = M.point(m, p);
    return [(q[0] / w * .5 + .5) * this.canvas.clientWidth, (.5 - q[1] / w * .5) * this.canvas.clientHeight];
  }

  /// The line from the eye through a point on the page.
  ray(x, y) {
    const i = M.invert(this.all), p = [x / this.canvas.clientWidth * 2 - 1, 1 - y / this.canvas.clientHeight * 2];
    const at = z => { const w = i[3] * p[0] + i[7] * p[1] + i[11] * z + i[15]; return V.mul(M.point(i, [p[0], p[1], z]), 1 / w); };
    const from = at(-1);
    return { from, way: V.unit(V.sub(at(1), from)) };
  }

  /// The nearest thing under the mouse that can be picked: { thing, distance, point, normal }.
  pick(things, x, y) {
    const r = this.ray(x, y);
    let best = null;
    for (const t of things) {
      if (t.pick === undefined) continue;
      const hit = View.hit(t, r);
      if (hit && (!best || hit.distance < best.distance)) best = { thing: t, ...hit };
    }
    return best;
  }

  static hit(t, r) {
    const s = t.solid || SHAPES[t.shape], i = M.invert(t.m), from = M.point(i, r.from), way = M.way(i, r.way);
    let best = Infinity, normal = null;
    if (t.shape === 'box') {
      let near = -Infinity, far = Infinity, side = 0;
      for (let k = 0; k < 3; k++) {
        const a = (-.5 - from[k]) / way[k], b = (.5 - from[k]) / way[k];
        if (Math.min(a, b) > near) { near = Math.min(a, b); side = k; }
        far = Math.min(far, Math.max(a, b));
      }
      if (near <= far && near > 0) { best = near; normal = [0, 0, 0]; normal[side] = -Math.sign(way[side]); }
    } else
      for (let k = 0; k < s.p.length; k += 9) {
        const a = s.p.slice(k, k + 3), e = V.sub(s.p.slice(k + 3, k + 6), a), f = V.sub(s.p.slice(k + 6, k + 9), a);
        const q = V.cross(way, f), d = V.dot(e, q);
        if (Math.abs(d) < 1e-9) continue;
        const o = V.sub(from, a), u = V.dot(o, q) / d, c = V.cross(o, e), v = V.dot(way, c) / d, z = V.dot(f, c) / d;
        if (u >= 0 && v >= 0 && u + v <= 1 && z > 0 && z < best) { best = z; normal = s.n.slice(k, k + 3); }
      }
    if (best === Infinity) return null;
    // Normals go through the turned-over matrix, so stretched shapes stay right.
    const n = V.unit([i[0] * normal[0] + i[1] * normal[1] + i[2] * normal[2], i[4] * normal[0] + i[5] * normal[1] + i[6] * normal[2],
      i[8] * normal[0] + i[9] * normal[1] + i[10] * normal[2]]);
    return { distance: best, point: V.add(r.from, V.mul(r.way, best)), normal: n };
  }

  // ---- drawing ----
  things(list, u, shadows) {
    const gl = this.gl;
    let last = null;
    for (const t of list) {
      const s = this.shape(t.shape);
      if (last !== s) {
        gl.bindBuffer(gl.ARRAY_BUFFER, s.p);
        gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
        if (!shadows) {
          gl.bindBuffer(gl.ARRAY_BUFFER, s.n);
          gl.vertexAttribPointer(this.solid.normal, 3, gl.FLOAT, false, 0, 0);
        }
        last = s;
      }
      gl.uniformMatrix4fv(u.model, false, t.m);
      if (!shadows) {
        const i = M.invert(t.m);
        gl.uniformMatrix3fv(u.turn, false, [i[0], i[4], i[8], i[1], i[5], i[9], i[2], i[6], i[10]]);
        gl.uniform3fv(u.color, t.color);
        gl.uniform1f(u.glow, t.glow ? 1 : 0);
        gl.uniform1f(u.alpha, t.ghost || (t.glow ? .8 : 1));
        gl.uniform1f(u.chosen, t.chosen ? .16 : 0);
      }
      gl.drawArrays(gl.TRIANGLES, 0, s.count);
    }
  }

  draw(list, lines, top) {
    const gl = this.gl, k = this.sky;
    this.prepare();
    const sunWay = M.way(M.turn(k.sunAngle), [0, 0, 1]);
    const size = Math.min(150, Math.max(9, this.camera.distance * 2.4)), middle = this.camera.target;
    const sunView = M.mul(M.box(size, size, 400), M.look(middle, V.add(middle, V.add(sunWay, [1e-4, 0, 1e-4]))));
    const real = list.filter(t => !t.glow && !t.ghost), through = list.filter(t => t.glow || t.ghost);

    gl.enableVertexAttribArray(0);
    gl.enable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.shadowBuffer);
    gl.viewport(0, 0, 2048, 2048);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    gl.useProgram(this.depth.p);
    gl.uniformMatrix4fv(this.depth.u.sunView, false, sunView);
    this.things(real, this.depth.u, true);

    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, this.canvas.width, this.canvas.height);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.useProgram(this.back.p);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.quad);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    gl.uniformMatrix4fv(this.back.u.inv, false, M.invert(this.all));
    for (const n of ['top', 'middle', 'horizon', 'below']) gl.uniform3fv(this.back.u[n], k[n]);
    gl.uniform1f(this.back.u.stars, k.stars ? 1 : 0);
    gl.depthMask(false);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    gl.depthMask(true);

    const u = this.solid.u;
    gl.useProgram(this.solid.p);
    gl.enableVertexAttribArray(this.solid.normal);
    gl.bindTexture(gl.TEXTURE_2D, this.shadowMap);
    gl.uniformMatrix4fv(u.view, false, this.view);
    gl.uniformMatrix4fv(u.lens, false, this.lens);
    gl.uniformMatrix4fv(u.sunView, false, sunView);
    gl.uniform3fv(u.ambient, k.ambient);
    gl.uniform3fv(u.sun, V.mul(k.sun, k.sunStrength * 1.25));
    gl.uniform3fv(u.sunWay, sunWay);
    gl.uniform3fv(u.fog, k.fog);
    gl.uniform3fv(u.eye, this.eye);
    gl.uniform1f(u.fogAmount, k.fogAmount);
    const lamps = this.lights.slice().sort((a, b) => V.length(V.sub(a.at, middle)) - V.length(V.sub(b.at, middle))).slice(0, 8);
    gl.uniform1i(u.count, lamps.length);
    if (lamps.length) {
      gl.uniform4fv(u.lampAt, lamps.flatMap(l => [...l.at, l.range]));
      gl.uniform3fv(u.lampColor, lamps.flatMap(l => V.mul(l.color, l.strength)));
    }
    this.things(real, u);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthMask(false);
    this.things(through, u);
    gl.depthMask(true);
    gl.disableVertexAttribArray(this.solid.normal);
    this.strokes(lines);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    this.strokes(top);
    gl.disable(gl.BLEND);
  }

  // Lines are { a, b, color, alpha, width }. They are drawn as thin strips, because WebGL lines are always one pixel wide.
  strokes(lines) {
    if (!lines.length) return;
    const gl = this.gl, data = [], eye = this.eye, unit = Math.tan(this.camera.fov * RAD / 2) * 2 / Math.max(1, this.canvas.clientHeight);
    for (const l of lines) {
      const c = [...l.color, l.alpha === undefined ? 1 : l.alpha], way = V.sub(l.b, l.a);
      const side = (p, w) => V.mul(V.unit(V.cross(way, V.sub(p, eye))), V.length(V.sub(p, eye)) * unit * w / 2);
      const s = side(l.a, l.width || 1), t = side(l.b, l.tip === undefined ? l.width || 1 : l.tip);
      const q = [V.add(l.a, s), V.sub(l.a, s), V.sub(l.b, t), V.add(l.b, t)];
      for (const i of [0, 1, 2, 0, 2, 3]) data.push(...q[i], ...c);
    }
    gl.useProgram(this.line.p);
    gl.uniformMatrix4fv(this.line.u.view, false, this.view);
    gl.uniformMatrix4fv(this.line.u.lens, false, this.lens);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.lineBuffer);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(data), gl.STREAM_DRAW);
    gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 28, 0);
    gl.enableVertexAttribArray(this.line.tint);
    gl.vertexAttribPointer(this.line.tint, 4, gl.FLOAT, false, 28, 12);
    gl.drawArrays(gl.TRIANGLES, 0, data.length / 7);
    gl.disableVertexAttribArray(this.line.tint);
  }
}

View.workshop = { top: [.10, .12, .19], middle: [.15, .18, .27], horizon: [.24, .28, .38], below: [.11, .13, .19], ambient: [.5, .53, .62],
  sun: [1, .96, .9], sunStrength: .5, sunAngle: [48, 200, 0], fog: [.15, .18, .27], fogAmount: 0, stars: false };
