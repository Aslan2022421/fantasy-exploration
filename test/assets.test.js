// 隨遊戲附帶的素材都在、授權檔都在
import { existsSync } from 'node:fs';
import { expect, test } from 'vitest';

const root = new URL('../', import.meta.url);
const at = (p) => new URL(p, root);

test('字型與授權檔都在', () => {
  for (const p of [
    'assets/fonts/fusion-pixel-12px-proportional-zh_tw.ttf',
    'assets/fonts/OFL-fusion-pixel.txt',
    'CREDITS.md',
  ]) {
    expect(existsSync(at(p)), p).toBe(true);
  }
});
