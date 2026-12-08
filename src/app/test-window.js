// 測試視窗（右上「測試」按鈕或 ` 鍵）：一排排按鈕，點一下就跑對應的測試控制台指令，不用打字。
// 指令照舊寫成紀錄，訊息欄看得到；會跳很多級、跳很久的指令原本要第二次確認，這裡點按鈕本身就算確認

import { COLORS } from '../view/colors.js';
import { drawButtons, inside } from '../view/ui-kit.js';
import { ATTRS } from '../world/console-cmds.js';

// 每一列：標題＋幾顆按鈕；lines(data) 回傳按下去要依序跑的指令
export const TEST_ROWS = [
  {
    title: '經驗',
    buttons: [100, 1000, 10000].map((n) => ({ label: `+${n}`, lines: () => [`adv-xp ${n}`] })),
  },
  {
    title: '技能',
    buttons: [4, 10, 20].map((n) => ({
      label: `全部 ${n} 級`,
      lines: (data) => data.skills.map((s) => `adv-skill ${s.id} ${n}`),
    })),
  },
  {
    title: '屬性',
    buttons: [10, 14, 18].map((n) => ({ label: `全部 ${n}`, lines: () => ATTRS.map((a) => `adv-attr ${a} ${n}`) })),
  },
  {
    title: '時間',
    buttons: [
      { label: '+1 小時', lines: () => ['adv-time +1h'] },
      { label: '+8 小時', lines: () => ['adv-time +8h'] },
      { label: '+1 天', lines: () => ['adv-time +24h'] },
    ],
  },
  {
    title: '生成',
    buttons: [
      ['鹿', 'deer'],
      ['狼', 'wolf'],
      ['哥布林', 'goblin'],
      ['巨魔', 'troll'],
    ].map(([label, id]) => ({ label, lines: () => [`adv-spawn ${id} 1`] })),
  },
  { title: '其他', buttons: [{ label: '旁邊放一個寶箱', lines: () => ['adv-chest'] }] },
];

// 跑一串指令：要確認的自動帶 --yes 再下一次；回傳最後一句結果與有沒有失敗
export function runTestLines(con, lines) {
  let last = { ok: true, text: '' };
  for (const line of lines) {
    let r = con.run(line);
    if (!r.ok && r.error.code === 'confirm') r = con.run(`${line} --yes ${r.error.token}`);
    if (!r.ok) return { ok: false, text: r.error.message };
    last = r;
  }
  return { ok: true, text: last.text };
}

export function testWindow({ panels, data, console: con, onRun }) {
  const ui = { hits: [], result: null };
  return {
    test(c, s, body) {
      ui.hits = [];
      const labelW = panels.measure('經驗　', s);
      let y = body.y;
      panels.text(c, s, '點按鈕直接套用，訊息欄會寫出做了什麼。', body.x, y, COLORS.dim);
      y += s.lineHeight * 2;
      TEST_ROWS.forEach((row, r) => {
        panels.text(c, s, row.title, body.x, y + Math.round(s.lineHeight * 0.2), COLORS.head);
        const t = drawButtons(
          c,
          s,
          panels,
          body.x + labelW,
          y,
          row.buttons.map((b) => b.label),
          -1,
        );
        for (const h of t.hits) ui.hits.push({ rect: h.rect, row: r, i: h.i });
        y += t.h + s.pad * 3;
      });
      if (ui.result) {
        panels.text(c, s, ui.result.text, body.x, y + s.lineHeight, ui.result.ok ? COLORS.good : COLORS.bad);
      }
    },
    testOpen() {
      ui.result = null;
    },
    testClick(x, y) {
      const hit = ui.hits.find((h) => inside(h.rect, x, y));
      if (!hit) return;
      ui.result = runTestLines(con, TEST_ROWS[hit.row].buttons[hit.i].lines(data));
      onRun?.();
    },
  };
}
