// 從 PxPlus IBM BIOS 字型轉出 CP437 的 8×8 字元檔（assets/glyphs/cp437/cp437.txt，格式同 glyphset.js 的字元檔）
// 做法：先用 64px 大字描，再每 8×8 取中心點縮回 8 點（直接用 8px 描會因反鋸齒變粗）
// 用法：node tools/cp437/make.mjs

import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';

// CP437 第 n 個字就是字碼 n；0、32、255 是空白，不寫進字元檔
const ROWS = [
  ' ☺☻♥♦♣♠•◘○◙♂♀♪♫☼',
  '►◄↕‼¶§▬↨↑↓→←∟↔▲▼',
  ' !"#$%&\'()*+,-./',
  '0123456789:;<=>?',
  '@ABCDEFGHIJKLMNO',
  'PQRSTUVWXYZ[\\]^_',
  '`abcdefghijklmno',
  'pqrstuvwxyz{|}~⌂',
  'ÇüéâäàåçêëèïîìÄÅ',
  'ÉæÆôöòûùÿÖÜ¢£¥₧ƒ',
  'áíóúñÑªº¿⌐¬½¼¡«»',
  '░▒▓│┤╡╢╖╕╣║╗╝╜╛┐',
  '└┴┬├─┼╞╟╚╔╩╦╠═╬╧',
  '╨╤╥╙╘╒╓╫╪┘┌█▄▌▐▀',
  'αßΓπΣσµτΦΘΩδ∞φε∩',
  '≡±≥≤⌠⌡÷≈°∙·√ⁿ²■ ',
];
const CP437 = ROWS.flatMap((r) => [...r]);

const here = dirname(fileURLToPath(import.meta.url));
const fontB64 = readFileSync(join(here, 'PxPlus_IBM_BIOS.ttf')).toString('base64');
const out = join(here, '..', '..', 'assets', 'glyphs', 'cp437', 'cp437.txt');

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
const result = await page.evaluate(
  async ({ fontB64, CP437 }) => {
    const face = new FontFace(
      'PxBios',
      Uint8Array.from(atob(fontB64), (c) => c.charCodeAt(0)),
    );
    await face.load();
    document.fonts.add(face);
    const BIG = 64;
    const hi = document.createElement('canvas');
    hi.width = hi.height = 16 * BIG;
    const h = hi.getContext('2d', { willReadFrequently: true });
    h.font = `${BIG}px "PxBios"`;
    h.fillStyle = '#fff';
    h.textBaseline = 'alphabetic';
    const asc = Math.round(h.measureText('█').actualBoundingBoxAscent);
    CP437.forEach((c, i) => {
      if (c !== ' ') h.fillText(c, (i % 16) * BIG, Math.floor(i / 16) * BIG + asc);
    });
    const hd = h.getImageData(0, 0, hi.width, hi.height).data;
    let partial = 0;
    const glyphs = CP437.map((_c, i) => {
      const rows = [];
      for (let y = 0; y < 8; y++) {
        let row = '';
        for (let x = 0; x < 8; x++) {
          const px = (i % 16) * BIG + x * 8 + 4;
          const py = Math.floor(i / 16) * BIG + y * 8 + 4;
          const a = hd[(py * hi.width + px) * 4 + 3];
          if (a > 0 && a < 255) partial++;
          row += a >= 128 ? '#' : '.';
        }
        rows.push(row);
      }
      return rows;
    });
    return { glyphs, partial };
  },
  { fontB64, CP437 },
);
await browser.close();

const blocks = [
  '// CP437 字元，8×8。由 tools/cp437/make.mjs 從 PxPlus IBM BIOS（The Ultimate Oldschool PC Font Pack，(c) VileR，CC BY-SA 4.0）轉出，',
  '// 本檔同樣以 CC BY-SA 4.0 釋出（授權全文見同資料夾的 LICENSE-oldschool-pc-font-pack.txt）。不要手改，重跑腳本。',
];
CP437.forEach((c, i) => {
  if (c === ' ') return;
  blocks.push(`${c} CP437 ${i.toString(16).toUpperCase().padStart(2, '0')}\n${result.glyphs[i].join('\n')}`);
});
writeFileSync(out, `${blocks.join('\n\n')}\n`);
console.log(`寫出 ${out}（取樣點半透明 ${result.partial} 個，0 表示對齊）`);
