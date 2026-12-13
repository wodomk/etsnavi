// Wypakowuje glos AutoMapy (*.voice) do nazwanych plikow WAV.
// Format: u32 LE dlugosc pola nazwy (64), u32 LE przesuniecie spisu;
// spis: u32 liczba wpisow, potem wpisy: u32 przesuniecie, u32 rozmiar, nazwa[64] (cp1250, z zerami).
// Nazwy plikow: spacje -> '_' (np. "trzymaj sie lewego.wav" -> trzymaj_sie_lewego.wav).
//
// node extract_automapa.mjs <plik.voice> <katalog wyjsciowy>
import fs from 'node:fs';
import path from 'node:path';

const [src, out] = process.argv.slice(2);
const b = fs.readFileSync(src);
const nameLen = b.readUInt32LE(0);
const idx = b.readUInt32LE(4);
const count = b.readUInt32LE(idx);
fs.mkdirSync(out, { recursive: true });
const names = [];
let p = idx + 4;
for (let i = 0; i < count; i++) {
  const off = b.readUInt32LE(p), size = b.readUInt32LE(p + 4);
  let name = b.subarray(p + 8, p + 8 + nameLen).toString('latin1');
  name = name.slice(0, name.indexOf('\0') >= 0 ? name.indexOf('\0') : undefined);
  p += 8 + nameLen;
  if (!name || off + size > b.length) continue;
  const slug = name.replace(/\.wav$/i, '').replace(/\s+/g, '_').toLowerCase();
  fs.writeFileSync(path.join(out, slug + '.wav'), b.subarray(off, off + size));
  names.push(slug);
}
const wav = b.subarray(8, 44);
console.log(`${path.basename(src)}: ${names.length} nagran, ${wav.readUInt16LE(14)} kan., ${wav.readUInt32LE(16)} Hz, ${wav.readUInt16LE(26)} bit`);
fs.writeFileSync(path.join(out, 'names.txt'), names.join('\n'));
