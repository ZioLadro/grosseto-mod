// Turns OpenStreetMap data into the layout used by the map module.
//   node tools/osm-layout.mjs            downloads the data
//   node tools/osm-layout.mjs file.json  uses an Overpass export (with "out body geom")
// Output: src/GrossetoMod/Data/map.json, in real metres, x east and y north of the Canapone monument.
// Data © OpenStreetMap contributors, ODbL.
import { readFileSync, writeFileSync } from 'node:fs';

const BOX = '42.7552,11.1075,42.7650,11.1203';
const MONUMENT = 1394704419;
// How far outside the walls buildings are kept, as a backdrop.
const BACKDROP = 75;
const query = `[out:json][timeout:50];(${[
  'way["building"]', 'relation["building"]', 'way["barrier"]', 'way["highway"]', 'way["place"="square"]', 'way["leisure"]',
  'way["landuse"]', 'way["natural"]', 'way["man_made"]', 'node["historic"]', 'node["natural"="tree"]',
].map(what => `${what}(${BOX});`).join('')});out body geom;`;

// The ring of the walls is drawn in many pieces. Both lists go counter-clockwise from Porta Vecchia;
// a pair of numbers is a point added by hand, where the map has a gap.
const OUTER = [972560777, 972560785, 1396000410, 976133781, 976133780, 976133779, 976779440, 976807843, 976768385, 976807849, 976807850, 976807846,
  977071670, 977071669, 977071668, 315469896, 976768383, 974154139, 974154138, 974154134, 123144390, 974154133, 972560786, 972560778];
const INNER = [976774387, 976774386, [240, 141], [244, 152], 976774382, 795789471, 976774379, [30, 349], [-34, 351], [-62, 343], [-78, 337], [-116, 324],
  976774394, 976774393, 976774392, 976774391, [2, -90], [20, -100], [36, -104], [57, -115], [82, -106], [93, -99]];
// Stray corners of the inner ring: narrow spikes where two pieces meet.
const SPIKES = [[260, 31], [261, 36], [255, 36], [228, 210], [230, 266]];
// Where a street goes through: from outside to inside.
const GATES = [
  { name: 'Porta Vecchia', from: [97, -124], to: [80, -92] },
  { name: 'Porta alla Fortezza', from: [301, 181], to: [240, 145] },
  // The walls were pulled down here: a wide gap, in real metres.
  { name: 'Porta Nuova', from: [-45, 372], to: [-36, 322], gap: 78 },
  { name: 'Porta Corsica', from: [-141, -37], to: [-101, 25] },
];

async function load() {
  if (process.argv[2]) return JSON.parse(readFileSync(process.argv[2], 'utf8'));
  const answer = await fetch('https://overpass-api.de/api/interpreter', {
    method: 'POST',
    headers: { 'User-Agent': 'map-script/1.0' },
    body: new URLSearchParams({ data: query }),
  });
  if (!answer.ok) throw new Error(`Overpass answered ${answer.status}`);
  return answer.json();
}

const data = await load();
const origin = data.elements.find(e => e.id === MONUMENT);
if (!origin) throw new Error('The monument is missing from the data');
const metres = 111320;
const place = p => [(p.lon - origin.lon) * metres * Math.cos(origin.lat * Math.PI / 180), (p.lat - origin.lat) * metres].map(v => Math.round(v * 100) / 100);
const away = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1]);
const area = p => p.reduce((sum, a, i) => { const b = p[(i + 1) % p.length]; return sum + a[0] * b[1] - b[0] * a[1]; }, 0) / 2;
const center = p => [0, 1].map(k => p.reduce((sum, a) => sum + a[k], 0) / p.length);
const contains = (p, [x, y]) => p.reduce((inside, a, i) => {
  const b = p[(i + p.length - 1) % p.length];
  return a[1] > y !== b[1] > y && x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0] ? !inside : inside;
}, false);

// Ways that share a corner are joined; closed ways repeat the first point. Counter-clockwise, seen from above.
function outline(e) {
  let points;
  if (e.type === 'way') points = e.geometry.map(place);
  else {
    const parts = e.members.filter(m => m.role === 'outer' && m.geometry).map(m => m.geometry.map(place));
    points = parts.shift() ?? [];
    while (parts.length) {
      const last = points.at(-1);
      const i = parts.findIndex(p => away(p[0], last) < 0.1 || away(p.at(-1), last) < 0.1);
      if (i < 0) break;
      const [next] = parts.splice(i, 1);
      points = points.concat(away(next[0], last) < 0.1 ? next.slice(1) : next.reverse().slice(1));
    }
  }
  if (points.length > 1 && away(points[0], points.at(-1)) < 0.1) points = points.slice(0, -1);
  return area(points) < 0 ? points.reverse() : points;
}

const ways = data.elements.filter(e => e.type === 'way' && e.geometry?.length > 1);
const byId = new Map(ways.map(e => [e.id, e.geometry.map(place)]));

// Chains the pieces of a ring, turning each one so that it goes on from the previous.
function ring(pieces) {
  const parts = pieces.map(p => {
    if (Array.isArray(p)) return [p];
    if (!byId.has(p)) throw new Error(`Way ${p} is missing from the data`);
    return byId.get(p);
  });
  const result = [];
  parts.forEach((part, i) => {
    const other = result.at(-1) ?? parts[1][0];
    const [start, end] = [away(part[0], other), away(part.at(-1), other)];
    const turned = result.length ? end < start : start < end;
    for (const p of turned ? [...part].reverse() : part)
      if (!result.length || away(p, result.at(-1)) > 0.8) result.push(p);
  });
  if (away(result[0], result.at(-1)) < 0.8) result.pop();
  return result;
}
const outer = ring(OUTER), inner = ring(INNER).filter(p => !SPIKES.some(s => away(s, p) < 1));
if (area(outer) < 0 || area(inner) < 0) throw new Error('A ring of the walls goes the wrong way');

const item = e => ({ id: e.id, name: e.tags.name ?? '', levels: Number(e.tags['building:levels'] ?? 0), outline: outline(e) });
const closed = e => e.type === 'relation' || (e.geometry?.length > 3 && away(place(e.geometry[0]), place(e.geometry.at(-1))) < 0.1);
const lots = data.elements.filter(e => closed(e) && e.tags?.building && e.tags.historic !== 'castle' && e.tags.building !== 'roof').map(item).filter(b => b.outline.length > 2 && area(b.outline) > 14);
const inTown = b => contains(outer, center(b.outline));
const toWalls = p => Math.min(...outer.map((a, i) => {
  const c = outer[(i + 1) % outer.length], l = away(a, c) ** 2;
  const t = Math.max(0, Math.min(1, ((p[0] - a[0]) * (c[0] - a[0]) + (p[1] - a[1]) * (c[1] - a[1])) / l));
  return away(p, [a[0] + (c[0] - a[0]) * t, a[1] + (c[1] - a[1]) * t]);
}));

const WIDTHS = { pedestrian: 6, residential: 6.5, tertiary: 7, unclassified: 6, living_street: 6, service: 4.5, footway: 2.6, path: 2, steps: 2.4, cycleway: 2.5, secondary: 9, primary: 10 };
const line = e => ({ id: e.id, name: e.tags.name ?? '', width: Number(e.tags.width) || WIDTHS[e.tags.highway] || 3, line: e.geometry.map(place) });
const touches = e => e.geometry.some(p => contains(outer, place(p)));
const spread = (points, step) => points.slice(1).flatMap((b, i) => {
  const a = points[i], n = Math.max(1, Math.round(away(a, b) / step));
  return Array.from({ length: n }, (_, k) => [a[0] + (b[0] - a[0]) * (k + 0.5) / n, a[1] + (b[1] - a[1]) * (k + 0.5) / n].map(v => Math.round(v * 100) / 100));
});
const layout = {
  source: '© OpenStreetMap contributors, ODbL',
  date: data.osm3s?.timestamp_osm_base ?? '',
  buildings: lots.filter(inTown),
  backdrop: lots.filter(b => !inTown(b) && toWalls(center(b.outline)) < BACKDROP && !b.outline.some(p => contains(outer, p))),
  squares: ways.filter(e => closed(e) && !e.tags.building && (e.tags.place === 'square' || e.tags.highway && e.tags.area === 'yes') && touches(e)).map(item),
  greens: ways.filter(e => closed(e) && (e.tags.leisure === 'garden' || e.tags.leisure === 'park' || e.tags.landuse === 'grass') && touches(e)).map(item),
  streets: ways.filter(e => e.tags.highway && e.tags.area !== 'yes' && !['corridor', 'proposed', 'construction'].includes(e.tags.highway) && !(e.tags.layer < 0) && e.geometry.some(p => contains(outer, place(p)) || toWalls(place(p)) < BACKDROP)).map(e => ({ ...line(e), foot: ['footway', 'path', 'steps', 'cycleway'].includes(e.tags.highway) })),
  fences: ways.filter(e => e.tags.barrier === 'wall' && !closed(e) && touches(e)).map(line).map(({ id, line }) => ({ id, line })),
  trees: [
    ...data.elements.filter(e => e.type === 'node' && e.tags?.natural === 'tree').map(place),
    ...ways.filter(e => e.tags.natural === 'tree_row').flatMap(e => spread(e.geometry.map(place), 10)),
  ],
  points: data.elements.filter(e => e.type === 'node' && e.tags?.historic && e.tags.name && contains(outer, place(e))).map(e => ({ id: e.id, name: e.tags.name, at: place(e) })),
};
const lines = list => '[\n    ' + list.map(x => JSON.stringify(x)).join(',\n    ') + '\n  ]';
const body = Object.entries(layout).map(([key, v]) => `  ${JSON.stringify(key)}: ${Array.isArray(v) ? lines(v) : JSON.stringify(v)}`);
body.push(`  "walls": {\n    "outer": ${JSON.stringify(outer)},\n    "inner": ${JSON.stringify(inner)},\n    "gates": ${JSON.stringify(GATES)}\n  }`);
writeFileSync(new URL('../src/GrossetoMod/Data/map.json', import.meta.url), `{\n${body.join(',\n')}\n}\n`);
console.log(Object.entries(layout).filter(([, v]) => Array.isArray(v)).map(([k, v]) => `${v.length} ${k}`).join(', ') + `, walls ${outer.length}+${inner.length} corners`);
