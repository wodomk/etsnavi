// Generuje label.html: odsluch nagran jednego glosu i pola do wpisania frazy (zapis w localStorage).
// node mklabel.mjs <katalog glosu z NN.ogg> <glos porownawczy> <wyjscie.html>
import fs from 'node:fs';
import path from 'node:path';

const [dir, dir2, out] = process.argv.slice(2);
const files = fs.readdirSync(dir).filter(f => f.endsWith('.ogg')).sort();
const b64 = (d, f) => (fs.existsSync(path.join(d, f)) ? 'data:audio/ogg;base64,' + fs.readFileSync(path.join(d, f)).toString('base64') : '');

const phrases = [
  'Za', 'Następnie', 'Natychmiast', 'metrów', 'kilometr', 'kilometrów', '50', '80', '100', '150', '200', '250', '300',
  '400', '500', '600', '700', '800', '1 km', '2 km', 'Skręć w lewo', 'Skręć w prawo', 'Lekko w lewo', 'Lekko w prawo',
  'Ostro w lewo', 'Ostro w prawo', 'Trzymaj się lewej', 'Trzymaj się prawej', 'Jedź prosto', 'Zawróć', 'Zawróć gdy to możliwe',
  'Zjedź', 'Zjedź z autostrady', 'Wjedź na autostradę', 'Na rondzie', 'Wjedź na rondo', 'pierwszy zjazd', 'drugi zjazd',
  'trzeci zjazd', 'czwarty zjazd', 'piąty zjazd', 'szósty zjazd', 'siódmy zjazd', 'ósmy zjazd', 'Dotarłeś do celu',
  'Cel jest po lewej', 'Cel jest po prawej', 'Przelicz trasę', 'Prom', 'Ograniczenie prędkości', 'Fotoradar', 'Uwaga',
  'Sygnał', 'Cisza', 'i', 'w', 'na',
];

const rows = files.map((f, i) => {
  const n = path.basename(f, '.ogg');
  return `<tr><td class="n">${n}</td>
<td><button onclick="play('a${n}')">▶ Katarzyna</button><audio id="a${n}" src="${b64(dir, f)}"></audio>
${dir2 ? `<button onclick="play('b${n}')">▶ 2.</button><audio id="b${n}" src="${b64(dir2, f)}"></audio>` : ''}</td>
<td><input list="ph" data-n="${n}" oninput="save()" placeholder="co słychać?"></td></tr>`;
}).join('\n');

fs.writeFileSync(out, `<!DOCTYPE html><html lang="pl"><head><meta charset="utf-8"><title>Opis nagrań głosu</title>
<style>
body{font:15px system-ui,sans-serif;margin:16px;background:#1c2026;color:#e8e8ea}
h1{font-size:18px;margin:0 0 6px} p{color:#aab;margin:0 0 12px}
table{border-collapse:collapse} td{padding:3px 8px;border-bottom:1px solid #333a44}
td.n{font-family:monospace;color:#8ab}
button{background:#2b6;border:0;color:#fff;border-radius:4px;padding:4px 10px;cursor:pointer;margin-right:4px}
input{width:280px;padding:4px;background:#111418;color:#fff;border:1px solid #445}
#st{position:fixed;top:12px;right:16px;color:#6c8}
</style></head><body>
<h1>Opis nagrań głosu TomTom</h1>
<p>Odsłuchaj każde nagranie i wpisz, co mówi (podpowiedzi pojawiają się przy pisaniu). Zapisuje się samo.</p>
<div id="st"></div>
<datalist id="ph">${phrases.map(p => `<option value="${p}">`).join('')}</datalist>
<table>${rows}</table>
<script>
function play(id){document.querySelectorAll('audio').forEach(a=>{a.pause();a.currentTime=0});document.getElementById(id).play()}
function save(){const o={};document.querySelectorAll('input[data-n]').forEach(i=>{if(i.value.trim())o[i.dataset.n]=i.value.trim()});
localStorage.setItem('etsnavi-voice-labels',JSON.stringify(o));document.getElementById('st').textContent='zapisano: '+Object.keys(o).length+' / ${files.length}'}
const s=JSON.parse(localStorage.getItem('etsnavi-voice-labels')||'{}');
document.querySelectorAll('input[data-n]').forEach(i=>{if(s[i.dataset.n])i.value=s[i.dataset.n]});save();
</script></body></html>`);
console.log('zapisano', out, files.length, 'nagran');
