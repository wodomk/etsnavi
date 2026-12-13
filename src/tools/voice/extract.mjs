// Rozbiera glosy TomTom (dataNN.chk + dataNN.vif) na pojedyncze nagrania.
// .chk: u32 BE liczba nagran N, potem N+1 przesuniec u32 BE (ostatnie = koniec), nagrania to Ogg Vorbis.
// Wynik: <out>/<id>/NN.ogg (do odsluchu) i NN.wav (16-bit mono PCM dla WinCE) + voices.json
//
// node extract.mjs <katalog z .vif/.chk> <katalog wyjsciowy>
import fs from 'node:fs';
import path from 'node:path';
import { OggVorbisDecoder } from '@wasm-audio-decoders/ogg-vorbis';

const [src, out] = process.argv.slice(2);
fs.mkdirSync(out, { recursive: true });

function wav(pcm, rate) {
  const b = Buffer.alloc(44 + pcm.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + pcm.length * 2, 4); b.write('WAVE', 8);
  b.write('fmt ', 12); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(rate, 24); b.writeUInt32LE(rate * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34);
  b.write('data', 36); b.writeUInt32LE(pcm.length * 2, 40);
  for (let i = 0; i < pcm.length; i++) b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(pcm[i] * 32767))), 44 + i * 2);
  return b;
}

const voices = [];
const decoder = new OggVorbisDecoder();
await decoder.ready;
for (const vif of fs.readdirSync(src).filter(f => f.endsWith('.vif')).sort()) {
  const id = path.basename(vif, '.vif');
  const lines = fs.readFileSync(path.join(src, vif), 'latin1').split(/\r?\n/).map(s => s.trim());
  const chk = path.join(src, id + '.chk');                 // .vif potrafi wskazywac zla nazwe: bierzemy ten sam numer
  if (!fs.existsSync(chk)) { console.log(id, 'brak', chk); continue; }
  const b = fs.readFileSync(chk);
  const n = b.readUInt32BE(0);
  const offs = [];
  for (let i = 0; i <= n; i++) offs.push(b.readUInt32BE(4 + i * 4));
  if (offs[n] !== b.length) console.log(id, `uwaga: koniec ${offs[n]} != rozmiar ${b.length}`);
  const dir = path.join(out, id);
  fs.mkdirSync(dir, { recursive: true });
  let rate = 0, total = 0, empty = 0;
  for (let i = 0; i < n; i++) {
    const ogg = b.subarray(offs[i], offs[i + 1]);
    const nn = String(i).padStart(2, '0');
    if (ogg.length < 20) { empty++; continue; }
    fs.writeFileSync(path.join(dir, nn + '.ogg'), ogg);
    await decoder.reset();
    const res = await decoder.decodeFile(new Uint8Array(ogg));
    const ch = res.channelData;
    const pcm = ch.length === 1 ? ch[0] : ch[0].map((v, k) => (v + ch[1][k]) / 2);
    rate = res.sampleRate;
    total += pcm.length / rate;
    fs.writeFileSync(path.join(dir, nn + '.wav'), wav(pcm, rate));
  }
  voices.push({ id, name: lines[2] || lines[0], title: lines[0], samples: n, rate, seconds: Math.round(total) });
  console.log(`${id}  ${lines[0].padEnd(34)} nagran ${n}  ${rate} Hz  ${Math.round(total)} s${empty ? `  puste ${empty}` : ''}`);
}
decoder.free();
fs.writeFileSync(path.join(out, 'voices.json'), JSON.stringify(voices, null, 2));
