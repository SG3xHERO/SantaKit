'use strict';
// Builds the input fields from the same schemas that check the files.

function el(tag, props, ...kids) {
  const e = document.createElement(tag);
  for (const k in props || {}) {
    if (k === 'class') e.className = props[k];
    else if (k.startsWith('on')) e.addEventListener(k.slice(2), props[k]);
    else if (k in e && k !== 'list') e[k] = props[k];
    else e.setAttribute(k, props[k]);
  }
  e.append(...kids.flat().filter(k => k !== null && k !== undefined && k !== false));
  return e;
}

const words = k => { const s = k.replace(/([A-Z])/g, ' $1').toLowerCase(); return s[0].toUpperCase() + s.slice(1); };

const Form = {
  /// Number you can type, or drag sideways on its label.
  number(value, step, set, props) {
    const i = el('input', { type: 'number', step: 'any', value: value === undefined ? '' : tidy(value), ...props });
    i.addEventListener('change', () => set(i.value === '' ? undefined : +i.value));
    i.addEventListener('keydown', e => {
      if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
      e.preventDefault();
      i.value = tidy((+i.value || 0) + (e.key === 'ArrowUp' ? 1 : -1) * step * (e.shiftKey ? 10 : 1));
      set(+i.value);
    });
    return i;
  },

  vector(value, step, set, label) {
    const v = typeof value === 'number' ? [value, value, value] : (value || [0, 0, 0]).slice(); // the game takes one number for all three
    return el('div', { class: 'three' }, [0, 1, 2].map(k => Form.number(v[k], step, n => { v[k] = n || 0; set(v.slice()); }, { 'aria-label': label + ' ' + 'xyz'[k], title: 'xyz'[k] })));
  },

  color(value, set) {
    const hex = toHex(toColor(value));
    return el('div', { class: 'paint' },
      Object.keys(PALETTE).map(n => el('button', { type: 'button', title: n, 'aria-label': n, class: value === n ? 'on' : '', style: 'background:' + toHex(PALETTE[n]), onclick: () => set(n) })),
      el('input', { type: 'color', value: hex, title: 'Any colour', 'aria-label': 'Any colour', onchange: e => set(e.target.value) }));
  },

  choice(value, options, set) {
    return el('select', { onchange: e => set(e.target.value || undefined) }, options.map(o => el('option', { value: o, selected: o === (value || '') }, o === '' ? 'Default' : words(o))));
  },

  field(name, input, help) {
    const id = 'f' + (Form.n = (Form.n || 0) + 1);
    if (input.matches('input, select, textarea')) input.id = id;
    return el('div', { class: 'field' }, el('label', { htmlFor: id, title: help || '' }, name), input);
  },

  /// One field of a schema.
  of(schema, key, value, set) {
    const help = schema.description || '', name = words(key);
    let input;
    if (/colour name|or a name/.test(help) || key === 'color') input = Form.color(value, set);
    else if (key === 'sound') input = Form.choice(value, [...new Set(['', ...(value ? [value] : []), 'shot', 'pop', 'boom', 'wind', 'sparkle', 'land'])], set);
    else if (schema.enum) input = Form.choice(value, [...(value === undefined ? [''] : []), ...schema.enum], set);
    else if (schema.type === 'boolean') input = el('input', { type: 'checkbox', checked: value === undefined ? /True if left out|False keeps/.test(help) : value, onchange: e => set(e.target.checked) });
    else if (schema.type === 'number' || schema.type === 'integer') input = Form.number(value, schema.type === 'integer' ? 1 : .1, n => set(n === undefined ? n : schema.type === 'integer' ? Math.round(n) : n), { placeholder: 'default' });
    else if (schema.type === 'array') input = Form.vector(value, .1, set, name);
    else if (schema.type === 'string') input = el('input', { value: value || '', onchange: e => set(e.target.value || undefined) });
    else return null;
    return Form.field(name, input, help.replace(/^[a-z, ]+: ?/, ''));
  },

  /// Which kinds a field is for. The schema says so before a colon: "gun, projectile: ..."
  fits(schema, kind, kinds) {
    const m = /^([a-z, ]+?)(?:[:.]|$)/.exec(schema.description || '');
    if (!m) return true;
    const list = m[1].split(',').map(s => s.trim());
    return !list.every(s => kinds.includes(s)) || list.includes(kind);
  },
};
