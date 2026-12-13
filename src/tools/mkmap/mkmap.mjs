// mkmap: buduje map\europe.bin dla nawigacji ETSNavi (format: docs/map-format.md).
//
// Wejscie:
//   --geojson <plik>  GeoJSON z generatora truckermudgeon/maps uruchomionego z ETSNAVI_RAW_COORDS=1
//                     (wspolrzedne gry: [x, z], z = poludnie)
//   --parsed <dir>    wyjscie parsera (europe-cities.json, europe-pois.json, europe-companies.json, europe-companyDefs.json)
//   --out <plik>      plik wynikowy
//
// node src/tools/mkmap/mkmap.mjs --geojson data/geojson/europe.geojson --parsed data/parsed --out data/map/europe.bin
import fs from 'node:fs';
import path from 'node:path';

const args = Object.fromEntries(
  process.argv.slice(2).reduce((acc, a, i, all) => (a.startsWith('--') ? [...acc, [a.slice(2), all[i + 1]]] : acc), []),
);
const T = 2048;               // rozmiar kafelka [m]
const SIMPLIFY = 1.5;         // tolerancja upraszczania [m]
const MAX_CHUNK = 1500;       // maksymalna dlugosc kawalka linii [m]

// ---------------- geometria ----------------
const toNav = ([x, z]) => [x, -z];   // nawigacja: y = polnoc

function simplify(pts, tol) {
  if (pts.length < 3) return pts;
  const keep = new Uint8Array(pts.length);
  keep[0] = keep[pts.length - 1] = 1;
  const stack = [[0, pts.length - 1]];
  const t2 = tol * tol;
  while (stack.length) {
    const [a, b] = stack.pop();
    const [ax, ay] = pts[a], [bx, by] = pts[b];
    const dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
    let best = -1, bestD = t2;
    for (let i = a + 1; i < b; i++) {
      const [px, py] = pts[i];
      let t = len2 > 0 ? ((px - ax) * dx + (py - ay) * dy) / len2 : 0;
      t = Math.max(0, Math.min(1, t));
      const ex = ax + t * dx - px, ey = ay + t * dy - py, d = ex * ex + ey * ey;
      if (d > bestD) { bestD = d; best = i; }
    }
    if (best >= 0) { keep[best] = 1; stack.push([a, best], [best, b]); }
  }
  return pts.filter((_, i) => keep[i]);
}

// tnie linie na kawalki krotsze niz MAX_CHUNK (zeby zmiescily sie w int16 wzgledem kafelka)
function chunks(pts) {
  const out = [];
  let cur = [pts[0]], len = 0;
  for (let i = 1; i < pts.length; i++) {
    const [ax, ay] = pts[i - 1], [bx, by] = pts[i];
    const seg = Math.hypot(bx - ax, by - ay);
    if (len + seg > MAX_CHUNK && cur.length > 1) { out.push(cur); cur = [pts[i - 1]]; len = 0; }
    if (seg > MAX_CHUNK) {
      // bardzo dlugi odcinek: dziel go
      const n = Math.ceil(seg / MAX_CHUNK);
      for (let k = 1; k <= n; k++) {
        const p = [ax + (bx - ax) * k / n, ay + (by - ay) * k / n];
        cur.push(p);
        if (k < n) { out.push(cur); cur = [p]; }
      }
      len = 0;
      continue;
    }
    cur.push(pts[i]);
    len += seg;
  }
  if (cur.length > 1) out.push(cur);
  return out;
}

// ---------------- kafelki ----------------
const tiles = new Map();
const tileOf = (x, y) => [Math.floor(x / T), Math.floor(y / T)];
function tile(tx, ty) {
  const k = `${tx},${ty}`;
  let t = tiles.get(k);
  if (!t) { t = { tx, ty, lines: [], labels: [] }; tiles.set(k, t); }
  return t;
}
const stats = { lines: 0, points: 0, labels: 0, skipped: {} };

function addLine(cls, flags, pts) {
  pts = pts.map(toNav);
  if (flags === 0) pts = simplify(pts, SIMPLIFY);
  const parts = flags === 0 ? chunks(pts) : [pts];
  for (const p of parts) {
    if (p.length < 2) continue;
    if (p.length > 65000) continue;
    const [tx, ty] = tileOf(p[0][0], p[0][1]);
    const ox = tx * T, oy = ty * T;
    const rel = p.map(([x, y]) => [Math.round(x - ox), Math.round(y - oy)]);
    if (rel.some(([x, y]) => x < -32768 || x > 32767 || y < -32768 || y > 32767)) { stats.skipped.range = (stats.skipped.range || 0) + 1; continue; }
    tile(tx, ty).lines.push({ cls, flags, pts: rel });
    stats.lines++; stats.points += rel.length;
  }
}

function addLabel(kind, rank, x, y, text) {
  [x, y] = toNav([x, y]);
  const [tx, ty] = tileOf(x, y);
  let bytes = Buffer.from(text ?? '', 'utf8');
  if (bytes.length > 255) bytes = bytes.subarray(0, 255);
  tile(tx, ty).labels.push({ kind, rank, x: Math.round(x - tx * T), y: Math.round(y - ty * T), bytes });
  stats.labels++;
}

// ---------------- drogi z GeoJSON ----------------
const roadCls = { freeway: 1, divided: 2, local: 3, unknown: 3, train: 6, tram: 6 };
const geo = JSON.parse(fs.readFileSync(args.geojson, 'utf8'));
const typeCount = {};
for (const f of geo.features) {
  const p = f.properties ?? {};
  const g = f.geometry;
  typeCount[p.type] = (typeCount[p.type] || 0) + 1;
  if (!g || p.secret) continue;
  let cls = 0, poly = false;
  switch (p.type) {
    case 'road':
      if (p.hidden) continue;
      cls = roadCls[p.roadType] ?? 0;
      break;
    case 'prefab': cls = 4; poly = true; break;
    case 'mapArea': cls = 7; poly = true; break;
    case 'ferry': case 'train': cls = 5; break;
    default: continue;
  }
  if (!cls) { stats.skipped[p.type + ':' + p.roadType] = (stats.skipped[p.type + ':' + p.roadType] || 0) + 1; continue; }

  if (g.type === 'LineString') addLine(cls, 0, g.coordinates);
  else if (g.type === 'MultiLineString') g.coordinates.forEach(l => addLine(cls, 0, l));
  else if (g.type === 'Polygon') g.coordinates.forEach((ring, i) => addLine(cls, i === 0 ? 1 : 2, ring));
  else if (g.type === 'MultiPolygon') g.coordinates.forEach(pg => pg.forEach((ring, i) => addLine(cls, i === 0 ? 1 : 2, ring)));
  else if (poly === false && g.type === 'Point') continue;
}
console.log('typy obiektow w GeoJSON:', typeCount);

// ---------------- miasta, POI, firmy z wyjscia parsera ----------------
const readJson = n => JSON.parse(fs.readFileSync(path.join(args.parsed, n), 'utf8'));
const companies = readJson('europe-companies.json');
for (const c of readJson('europe-cities.json')) {
  // punkt miasta z gry bywa obok zabudowy: uzyj srodka firm w miescie, jesli sa
  const own = companies.filter(k => k.cityToken === c.token);
  let x = c.x, y = c.y;
  if (own.length) {
    x = own.reduce((s, k) => s + k.x, 0) / own.length;
    y = own.reduce((s, k) => s + k.y, 0) / own.length;
  }
  addLabel(0, Math.min(255, Math.round(Math.log10(Math.max(1, c.population)) * 20)), x, y, c.name);
}

const companyNames = new Map(readJson('europe-companyDefs.json').map(d => [d.token, d.name]));
for (const c of companies) {
  addLabel(1, 0, c.x, c.y, companyNames.get(c.token) ?? c.token);
}

const poiKind = {
  gas_ico: 2, parking_ico: 3, service_ico: 4, dealer_ico: 5, garage_large_ico: 6,
  weigh_station_ico: 7, recruitment_ico: 8, viewpoint: 9, photo_sight_captured: 9,
};
const seen = [];   // usuwanie duplikatow (np. kilka miejsc parkingowych jednego parkingu)
for (const p of readJson('europe-pois.json')) {
  if (p.secret || p.type === 'company') continue;
  let kind = poiKind[p.icon];
  if (p.type === 'ferry' || p.type === 'train') kind = 10;
  if (p.type === 'landmark' || p.type === 'viewpoint') kind = 9;
  if (!kind) continue;
  if (seen.some(s => s.kind === kind && Math.abs(s.x - p.x) < 80 && Math.abs(s.y - p.y) < 80)) continue;
  seen.push({ kind, x: p.x, y: p.y });
  addLabel(kind, 0, p.x, p.y, p.label ?? '');
}

// ---------------- zapis ----------------
const sorted = [...tiles.values()].sort((a, b) => a.tx - b.tx || a.ty - b.ty);
const blobs = sorted.map(t => {
  // kolejnosc: obszary, potem drogi wg klasy (rysowanie i tak filtruje po klasie)
  t.lines.sort((a, b) => a.cls - b.cls);
  let size = 2 + 2;
  for (const l of t.lines) size += 4 + l.pts.length * 4;
  for (const lb of t.labels) size += 7 + lb.bytes.length;
  const b = Buffer.alloc(size);
  let o = 0;
  b.writeUInt16LE(Math.min(65535, t.lines.length), o); o += 2;
  for (const l of t.lines.slice(0, 65535)) {
    b.writeUInt8(l.cls, o++); b.writeUInt8(l.flags, o++);
    b.writeUInt16LE(l.pts.length, o); o += 2;
    for (const [x, y] of l.pts) { b.writeInt16LE(x, o); o += 2; b.writeInt16LE(y, o); o += 2; }
  }
  b.writeUInt16LE(Math.min(65535, t.labels.length), o); o += 2;
  for (const lb of t.labels) {
    b.writeUInt8(lb.kind, o++); b.writeUInt8(lb.rank, o++);
    b.writeInt16LE(lb.x, o); o += 2; b.writeInt16LE(lb.y, o); o += 2;
    b.writeUInt8(lb.bytes.length, o++); lb.bytes.copy(b, o); o += lb.bytes.length;
  }
  return b.subarray(0, o);
});

const headerSize = 4 + 2 + 2 + 4 + sorted.length * 12;
const header = Buffer.alloc(headerSize);
header.write('ETNM', 0, 'ascii');
header.writeUInt16LE(1, 4);
header.writeUInt16LE(T, 6);
header.writeUInt32LE(sorted.length, 8);
let off = headerSize;
sorted.forEach((t, i) => {
  const h = 12 + i * 12;
  header.writeInt16LE(t.tx, h); header.writeInt16LE(t.ty, h + 2);
  header.writeUInt32LE(off, h + 4); header.writeUInt32LE(blobs[i].length, h + 8);
  off += blobs[i].length;
});
fs.mkdirSync(path.dirname(args.out), { recursive: true });
fs.writeFileSync(args.out, Buffer.concat([header, ...blobs]));

const biggest = blobs.reduce((m, b) => Math.max(m, b.length), 0);
console.log(`kafelkow ${sorted.length}, linii ${stats.lines}, punktow ${stats.points}, etykiet ${stats.labels}`);
console.log(`rozmiar ${(off / 1048576).toFixed(1)} MB, najwiekszy kafelek ${(biggest / 1024).toFixed(0)} KB`);
console.log('pominiete:', stats.skipped);
