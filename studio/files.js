'use strict';
// Reading and writing mods: plain JSON, folders on disk, zips, and the SantaKit app when it is running.

/// JSON with // comments and spare commas, like the game reads it.
function parseJson(text) {
  let out = '', i = 0;
  while (i < text.length) {
    const c = text[i];
    if (c === '"') {
      let k = i + 1;
      while (k < text.length && text[k] !== '"') k += text[k] === '\\' ? 2 : 1;
      out += text.slice(i, k + 1);
      i = k + 1;
    } else if (c === '/' && text[i + 1] === '/') while (i < text.length && text[i] !== '\n') i++;
    else if (c === '/' && text[i + 1] === '*') { const e = text.indexOf('*/', i + 2); i = e < 0 ? text.length : e + 2; }
    else { out += c; i++; }
  }
  return JSON.parse(out.replace(/^\uFEFF/, '').replace(/,(\s*[\]}])/g, '$1'));
}

/// Tidy JSON: anything short stays on one line.
function writeJson(v, pad = '') {
  const flat = x => Array.isArray(x) ? '[' + x.map(flat).join(', ') + ']'
    : x && typeof x === 'object' ? '{ ' + Object.keys(x).map(k => JSON.stringify(k) + ': ' + flat(x[k])).join(', ') + ' }' : JSON.stringify(x);
  const one = flat(v), into = pad + '  ';
  if (v === null || typeof v !== 'object' || (pad && one.length + pad.length < 130) || (Array.isArray(v) && v.every(x => typeof x !== 'object'))) return one;
  if (Array.isArray(v)) return '[\n' + v.map(x => into + writeJson(x, into)).join(',\n') + '\n' + pad + ']';
  return '{\n' + Object.keys(v).filter(k => v[k] !== undefined).map(k => into + JSON.stringify(k) + ': ' + writeJson(v[k], into)).join(',\n') + '\n' + pad + '}';
}

const tidy = n => Math.round(n * 1000) / 1000 + 0;
const toId = s => s.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40) || 'my-mod';

const CRC = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xEDB88320 ^ (n >>> 1) : n >>> 1; return n >>> 0; });
const crc = b => { let c = ~0; for (const x of b) c = CRC[(c ^ x) & 255] ^ (c >>> 8); return ~c >>> 0; };

/// files: { 'my-mod/mod.json': text or bytes }
function zip(files) {
  const parts = [], list = [], enc = new TextEncoder();
  let at = 0;
  const head = (sig, name, data, extra) => {
    const b = new DataView(new ArrayBuffer(sig === 0x04034b50 ? 30 : 46)), k = sig === 0x04034b50 ? 4 : 6;
    b.setUint32(0, sig, true);
    if (k === 6) b.setUint16(4, 20, true);
    b.setUint16(k, 20, true);
    b.setUint16(k + 2, 0x800, true);
    b.setUint16(k + 8, 0x5C21, true);
    b.setUint32(k + 10, crc(data), true);
    b.setUint32(k + 14, data.length, true);
    b.setUint32(k + 18, data.length, true);
    b.setUint16(k + 22, name.length, true);
    if (extra !== undefined) b.setUint32(42, extra, true);
    return new Uint8Array(b.buffer);
  };
  for (const n in files) {
    const name = enc.encode(n), data = typeof files[n] === 'string' ? enc.encode(files[n]) : files[n];
    list.push(head(0x02014b50, name, data, at), name);
    const h = head(0x04034b50, name, data);
    parts.push(h, name, data);
    at += h.length + name.length + data.length;
  }
  const size = list.reduce((s, x) => s + x.length, 0), end = new DataView(new ArrayBuffer(22));
  end.setUint32(0, 0x06054b50, true);
  end.setUint16(8, list.length / 2, true);
  end.setUint16(10, list.length / 2, true);
  end.setUint32(12, size, true);
  end.setUint32(16, at, true);
  return new Blob([...parts, ...list, end.buffer], { type: 'application/zip' });
}

async function unzip(buffer) {
  const v = new DataView(buffer), dec = new TextDecoder(), out = {};
  let e = buffer.byteLength - 22;
  while (e >= 0 && v.getUint32(e, true) !== 0x06054b50) e--;
  if (e < 0) throw new Error('That is not a zip file');
  let at = v.getUint32(e + 16, true);
  for (let i = v.getUint16(e + 10, true); i > 0; i--) {
    const how = v.getUint16(at + 10, true), size = v.getUint32(at + 20, true), n = v.getUint16(at + 28, true), from = v.getUint32(at + 42, true);
    const name = dec.decode(new Uint8Array(buffer, at + 46, n)).replace(/\\/g, '/');
    at += 46 + n + v.getUint16(at + 30, true) + v.getUint16(at + 32, true);
    if (name.endsWith('/')) continue;
    const data = new Uint8Array(buffer, from + 30 + v.getUint16(from + 26, true) + v.getUint16(from + 28, true), size);
    out[name] = how === 0 ? data.slice() : new Uint8Array(await new Response(new Blob([data]).stream().pipeThrough(new DecompressionStream('deflate-raw'))).arrayBuffer());
  }
  return out;
}

/// The SantaKit app serves this page itself, and can write straight into the game's Mods folder.
const App = {
  key: new URLSearchParams(location.search).get('app'),
  async call(path, body) {
    const r = await fetch('/api/' + path, { method: body === undefined ? 'GET' : 'POST', headers: { 'X-SantaKit': App.key }, body });
    if (!r.ok) throw new Error(await r.text() || 'The SantaKit app did not answer');
    return r;
  },
  list: async () => (await App.call('mods')).json(),
  open: async id => unzip(await (await App.call('mod?id=' + encodeURIComponent(id))).arrayBuffer()),
  save: (id, files, isNew) => App.call('mod?id=' + encodeURIComponent(id) + (isNew ? '&new=1' : ''), zip(files)),
};

// On the SantaKit website a mod can be shared straight from here.
const Site = {
  me: null,
  async look() {
    if (App.key || !location.protocol.startsWith('http')) return;
    try { const r = await fetch('/api/me'), j = r.ok ? await r.json() : null; if (j && j.site) Site.me = j; } catch (e) { /* not the website */ }
  },
  async post(path, body) {
    const r = await fetch(path, { method: 'POST', body }), j = await r.json();
    if (!r.ok) throw new Error(j.error);
    return j;
  },
  async share(files, picture) {
    const j = await Site.post('/api/upload', zip(files));
    if (picture) await Site.post('/api/image/' + j.id, picture);
    return j.message;
  },
};

const Folder = {
  can: 'showDirectoryPicker' in window,
  async read(dir, prefix = '', out = {}) {
    for await (const [name, h] of dir.entries()) {
      if (name.startsWith('.') || name === 'src') continue;
      if (h.kind === 'directory') await Folder.read(h, prefix + name + '/', out);
      else out[prefix + name] = new Uint8Array(await (await h.getFile()).arrayBuffer());
    }
    return out;
  },
  async write(dir, files) {
    for (const path in files) {
      const steps = path.split('/');
      let d = dir;
      for (const s of steps.slice(0, -1)) d = await d.getDirectoryHandle(s, { create: true });
      const w = await (await d.getFileHandle(steps[steps.length - 1], { create: true })).createWritable();
      await w.write(files[path]);
      await w.close();
    }
  },
};

function download(blob, name) {
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 5000);
}
