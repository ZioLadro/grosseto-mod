// Writes the real shops, bars and restaurants inside the walls into src/GrossetoMod/Data/map.json, without touching the rest of the plan.
//   node tools/osm-shops.mjs            downloads the data
//   node tools/osm-shops.mjs file.json  uses an Overpass export (with "out center tags")
// Big chains are left out: their names are trademarks. Each name needs its sign, see tools/Ads/ads.html and Ads.RealShops.
// Data © OpenStreetMap contributors, ODbL.
import { readFileSync, writeFileSync } from 'node:fs';

const BOX = '42.7552,11.1075,42.7650,11.1203';
// The Canapone monument, the origin of the map.
const LAT = 42.759561, LON = 11.1137457;
const CHAINS = /^(BNL|UniCredit|Monte dei Paschi|Poste|OVS|United Colors|Libreria Mondadori|Carrefour|InCoop|Flying Tiger|Istambul)/i;
const query = `[out:json][timeout:50];(${[
  'nwr["shop"]', 'nwr["amenity"~"^(bar|cafe|pub|restaurant|fast_food|ice_cream|pharmacy|nightclub|theatre)$"]', 'nwr["tourism"="hotel"]',
].map(what => `${what}["name"](${BOX});`).join('')});out center tags;`;

async function load() {
  if (process.argv[2]) return JSON.parse(readFileSync(process.argv[2], 'utf8'));
  const answer = await fetch('https://overpass-api.de/api/interpreter', { method: 'POST', headers: { 'User-Agent': 'map-script/1.0' }, body: new URLSearchParams({ data: query }) });
  if (!answer.ok) throw new Error(`Overpass answered ${answer.status}`);
  return answer.json();
}

const wanted = t => t.shop || /^(bar|cafe|pub|restaurant|fast_food|ice_cream|pharmacy|nightclub|theatre)$/.test(t.amenity ?? '') || t.tourism === 'hotel';
const file = new URL('../src/GrossetoMod/Data/map.json', import.meta.url);
const text = readFileSync(file, 'utf8');
const wall = JSON.parse(text).walls.inner;
const inside = ([x, y]) => wall.reduce((odd, [x1, y1], i) => {
  const [x0, y0] = wall[(i + wall.length - 1) % wall.length];
  return y1 > y !== y0 > y && x < (x0 - x1) * (y - y1) / (y0 - y1) + x1 ? !odd : odd;
}, false);
const shops = (await load()).elements.filter(e => wanted(e.tags) && !CHAINS.test(e.tags.name)).map(e => ({
  name: e.tags.name.replace(/\s+/g, ' ').trim(),
  at: [((e.lon ?? e.center.lon) - LON) * 111320 * Math.cos(LAT * Math.PI / 180), ((e.lat ?? e.center.lat) - LAT) * 111320].map(v => Math.round(v * 100) / 100),
})).filter(s => inside(s.at)).sort((a, b) => a.name.localeCompare(b.name, 'it'));
const lines = `  "shops": [\n${shops.map(s => '    ' + JSON.stringify(s)).join(',\n')}\n  ],\n`;
const clean = text.replace(/  "shops": \[\r?\n[\s\S]*?\r?\n  \],\r?\n/, '');
writeFileSync(file, clean.replace('  "buildings": [', () => lines + '  "buildings": ['));
console.log(shops.map(s => s.name).join('\n'));
