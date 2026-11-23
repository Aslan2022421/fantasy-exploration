// 截遊戲畫面：開一個網址（開發伺服器或打包檔），1920×1080、一倍，等世界生好再截，可以只截一塊。
// 用法：node tools/shot.mjs <網址或 html 檔> <輸出.png> [x,y,w,h] [按鍵…]
// 例：node tools/shot.mjs "http://127.0.0.1:8765/?nosave&class=warrior&race=human&seed=1" out.png 0,24,800,600
// 按鍵照 Playwright 的名稱（例如 Equal 放大、KeyM 開地圖），每個按鍵之後等半秒

import { existsSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { chromium } from 'playwright';

const [target, out, clipArg, ...keys] = process.argv.slice(2);
if (!target || !out) {
  console.error('用法：node tools/shot.mjs <網址或 html 檔> <輸出.png> [x,y,w,h] [按鍵…]');
  process.exit(1);
}
// 打包檔要帶的參數（例如 ?nosave&seed=1）用環境變數 SHOT_QUERY 給；等世界生好的毫秒數用 SHOT_WAIT
const url = existsSync(target) ? pathToFileURL(resolve(target)).href + (process.env.SHOT_QUERY ?? '') : target;

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 1 });
await page.goto(url);
await page.waitForTimeout(Number(process.env.SHOT_WAIT ?? 6000)); // 生成世界要幾秒
for (const k of keys.filter((k) => k !== '-')) {
  await page.keyboard.press(k);
  await page.waitForTimeout(500);
}
const clip = clipArg && clipArg !== '-' ? clipArg.split(',').map(Number) : null;
await page.screenshot({
  path: out,
  clip: clip ? { x: clip[0], y: clip[1], width: clip[2], height: clip[3] } : undefined,
});
await browser.close();
console.log(`寫出 ${out}`);
