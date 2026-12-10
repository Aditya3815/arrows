// Writes the play-list order: Assets/Arrows/Data/playlist.json + the identical Resources copy.
// pack1..packN in order, with the hand-made levels inserted at fixed 1-based positions chosen by their measured difficulty
// (Tools/difficulty.js: Showcase 34, Heart 85, Dog 89 against the pack's target curve 38 at level 20, ~72 at 40, ~87 at 50).
// FROZEN before the first playtest build: progress is saved per position, so after that only append.
const fs = require('fs'), path = require('path');
const root = path.resolve(__dirname, '..');
const pack = JSON.parse(fs.readFileSync(path.join(root, 'Assets/Arrows/Data/levels.json')));
const INSERT = { 20: 'showcase', 40: 'heart', 50: 'dog' };          // 1-based position in the final list
const order = []; let next = 1;
for (let pos = 1; next <= pack.length || pos <= Math.max(...Object.keys(INSERT).map(Number)); pos++) {
  if (INSERT[pos]) order.push(INSERT[pos]); else if (next <= pack.length) order.push('pack' + next++); else break;
}
const json = JSON.stringify({ version: 1, order });
for (const p of ['Assets/Arrows/Data/', 'Assets/Arrows/Game/Resources/Levels/']) fs.writeFileSync(path.join(root, p, 'playlist.json'), json);
console.log(order.length + ' levels; first 22:', order.slice(0, 22).join(' '));
