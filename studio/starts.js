'use strict';
// Puts data.js together: the schemas, simple things to start from, and the mods in the game as examples.

const STUDIO = (() => {
  const files = {}, schemas = {};
  for (const p in STUDIO_FILES) files[p] = parseJson(STUDIO_FILES[p]);
  for (const p in files) {
    const m = /^schemas\/(\w+)\.schema\.json$/.exec(p);
    if (m) schemas[m[1]] = files[p];
  }
  const parts = (...l) => ({ parts: l.map(([at, size, color, more]) => ({ ...more, at, size, color })) });
  const start = (title, text, folder, category, content) => ({ title, text, folder, category, content: { $schema: undefined, ...content } });
  const bare = (o, title, text, folder, category) => { const c = { ...o }; delete c.$schema; delete c.id; return start(title, text, folder, category, c); };

  const starts = [
    start('Sword', 'Something to swing', 'weapons', 'Weapons', { type: 'melee', name: '', rarity: 'rare', damage: 55, reach: 6, delay: .7, model: parts(
      [[0, 0, .1], [.16, .16, .6], 'brown'], [[0, 0, .45], [.6, .16, .14], 'gold'], [[0, 0, 1.4], [.1, .3, 1.8], 'ice'], [[0, 0, 2.38], [.08, .18, .2], 'white']) }),
    bare(files['templates/weapon/weapons/__id__.json'], 'Blaster', 'Hits where you aim', 'weapons', 'Weapons'),
    start('Launcher', 'Shoots something that flies', 'weapons', 'Weapons', { type: 'projectile', name: '', rarity: 'epic', ammo: 6, delay: 1, speed: 45, gravity: 20, blastRadius: 5, blastDamage: 50, blastPush: 18, sound: 'boom', model: parts(
      [[0, .15, .5], [.6, 1.6, .6], 'green', { shape: 'cylinder', turn: [90, 0, 0] }], [[0, .15, 1.35], [.76, .2, .76], 'gold', { shape: 'cylinder', turn: [90, 0, 0] }], [[0, -.4, .2], [.22, .6, .28], 'brown', { turn: [14, 0, 0] }]),
      shot: parts([[0, 0, 0], [.7, .7, .7], 'red', { shape: 'ball' }], [[0, .4, 0], [.2, .16, .2], 'gold', { shape: 'cylinder' }]) }),
    start('Ride', 'Sit on it and run people over', 'weapons', 'Rides', { type: 'ride', name: '', rarity: 'rare', moveSpeed: 1.5, seatHeight: 1.1, jumpSpeed: 16, ramDamage: 60, model: parts(
      [[0, .8, 0], [1.3, .3, 3], 'red'], [[0, 1.4, -1.35], [1.3, 1, .25], 'red'], [[-.6, .2, 0], [.16, .16, 3.4], 'gold'], [[.6, .2, 0], [.16, .16, 3.4], 'gold'],
      ...[-1, 1].flatMap(z => [-.6, .6].map(x => [[x, .45, z], [.12, .5, .12], 'gold']))) }),
    bare(files['templates/cosmetic/cosmetics/__id__.json'], 'Hat', 'Goes on Santa\'s head', 'cosmetics', 'Cosmetics'),
    start('Glasses', 'Goes on the face', 'cosmetics', 'Cosmetics', { slot: 'face', name: '', model: parts([[-.27, 0, .02], [.42, .34, .08], 'black'], [[.27, 0, .02], [.42, .34, .08], 'black'], [[0, .1, .02], [1.12, .07, .1], 'gold']) }),
    start('Backpack', 'Goes on the back', 'cosmetics', 'Cosmetics', { slot: 'back', name: '', model: parts([[0, .4, -.85], [1.1, 1.2, .6], 'green'], [[0, .2, -1.2], [.7, .5, .2], 'brown'], [[0, 1.06, -.85], [1.14, .16, .64], 'gold']) }),
    bare(files['templates/map/maps/__id__.json'], 'Map', 'Somewhere new to fight', 'maps', 'Maps'),
    bare(files['templates/emote/emotes/__id__.json'], 'Dance', 'Pose Santa to a beat', 'emotes', 'Cosmetics'),
  ];
  const category = { weapons: 'Weapons', cosmetics: 'Cosmetics', maps: 'Maps', emotes: 'Cosmetics' }, label = { ride: 'Ride', hat: 'Hat', face: 'Face', back: 'Back' };
  const example = (folder, content) => ({ folder, name: content.name, content, category: content.type === 'ride' ? 'Rides' : category[folder],
    text: label[content.type || content.slot] || { weapons: 'Weapon', maps: 'Map', emotes: 'Dance' }[folder] });
  const examples = [];
  for (const p in files) {
    const m = /^mods\/[^/]+\/(weapons|maps)\//.exec(p);
    if (m) { const c = { ...files[p] }; delete c.$schema; delete c.id; examples.push(example(m[1], c)); }
  }
  for (const x of files['studio/examples.json']) examples.push(example(x.folder, x.content));
  const order = ['Weapon', 'Ride', 'Map', 'Hat', 'Face', 'Back', 'Dance'];
  const seen = new Set();
  for (let i = examples.length - 1; i >= 0; i--) if (seen.has(examples[i].name)) examples.splice(i, 1); else seen.add(examples[i].name);
  examples.sort((a, b) => order.indexOf(a.text) - order.indexOf(b.text));
  return { schemas, starts, examples, kit: 2 };
})();
