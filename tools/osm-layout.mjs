// Turns OpenStreetMap data into the layout used by the map module.
//   node tools/osm-layout.mjs            downloads the data
//   node tools/osm-layout.mjs file.json  uses an Overpass export (with "out body geom")
// Output: src/GrossetoMod/Data/map.json, in real metres, x east and y north of the Canapone monument.
// Data © OpenStreetMap contributors, ODbL.
import { readFileSync, writeFileSync } from 'node:fs';

const CENTER = { lat: 42.7603, lon: 11.1136 };
const RADIUS = 110; // Grows with the area we build.
const MONUMENT = 1394704419;
const query = `[out:json][timeout:25];(way(around:${RADIUS},${CENTER.lat},${CENTER.lon})["building"];way(around:${RADIUS},${CENTER.lat},${CENTER.lon})["highway"]["area"];node(around:${RADIUS},${CENTER.lat},${CENTER.lon})["historic"];);out body geom;`;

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
const area = p => p.reduce((sum, a, i) => { const b = p[(i + 1) % p.length]; return sum + a[0] * b[1] - b[0] * a[1]; }, 0) / 2;

// Closed ways repeat the first point. Counter-clockwise, seen from above.
function outline(way) {
  const points = way.geometry.slice(0, -1).map(place);
  return area(points) < 0 ? points.reverse() : points;
}

const ways = data.elements.filter(e => e.type === 'way' && e.geometry?.length > 3);
const item = e => ({ id: e.id, name: e.tags.name ?? '', levels: Number(e.tags['building:levels'] ?? 0), outline: outline(e) });
const layout = {
  source: '© OpenStreetMap contributors, ODbL',
  date: data.osm3s?.timestamp_osm_base ?? '',
  buildings: ways.filter(e => e.tags.building).map(item),
  squares: ways.filter(e => !e.tags.building && e.tags.area === 'yes').map(item),
  points: data.elements.filter(e => e.type === 'node' && e.tags?.historic).map(e => ({ id: e.id, name: e.tags.name ?? '', at: place(e) })),
};
const lines = list => '[\n    ' + list.map(x => JSON.stringify(x)).join(',\n    ') + '\n  ]';
writeFileSync(new URL('../src/GrossetoMod/Data/map.json', import.meta.url),
  `{\n  "source": ${JSON.stringify(layout.source)},\n  "date": ${JSON.stringify(layout.date)},\n  "buildings": ${lines(layout.buildings)},\n  "squares": ${lines(layout.squares)},\n  "points": ${lines(layout.points)}\n}\n`);
console.log(`${layout.buildings.length} buildings, ${layout.squares.length} squares, ${layout.points.length} points`);
