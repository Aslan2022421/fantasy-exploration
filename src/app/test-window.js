// 測試視窗（右上「測試」按鈕或 ` 鍵）：一排排一樣寬的按鈕，點一下就跑對應的測試控制台指令，不用打字。
// 每列右邊寫現在的數值，下面列最近幾次做了什麼；會跳很多級、跳很久的指令，點按鈕本身就算確認

import { COLORS } from '../view/colors.js';
import { ATTR_NAMES, ATTR_ORDER } from '../view/names.js';
import { inside } from '../view/ui-kit.js';
import { ATTRS } from '../world/console-cmds.js';
import { xpText } from '../world/growth.js';
import { clockOf, dayOf } from '../world/rules.js';

const RECENT = 6; // 「剛才做了」列幾筆

const skillAvg = (state) => {
  const v = Object.values(state.hero?.skills ?? {});
  return v.length ? Math.round(v.reduce((a, b) => a + b, 0) / v.length) : 0;
};

// 每一列：標題、幾顆按鈕（lines(data) 回傳按下去要依序跑的指令）、now(state) 現在的數值
export const TEST_ROWS = [
  {
    title: '經驗',
    buttons: [100, 1000, 10000].map((n) => ({ label: `+${n}`, lines: () => [`adv-xp ${n}`] })),
    now: (st) => `${st.hero.level} 級，可用 ${xpText(st.growth.total - st.growth.spent)}`,
  },
  {
    title: '技能',
    buttons: [4, 10, 20].map((n) => ({
      label: `全部 ${n} 級`,
      lines: (data) => data.skills.map((s) => `adv-skill ${s.id} ${n}`),
    })),
    now: (st) => `平均 ${skillAvg(st)} 級`,
  },
  {
    title: '屬性',
    buttons: [10, 14, 18].map((n) => ({ label: `全部 ${n}`, lines: () => ATTRS.map((a) => `adv-attr ${a} ${n}`) })),
    now: (st) => ATTR_ORDER.map((a) => `${ATTR_NAMES[a][0]} ${st.hero.attrs[a]}`).join(' '),
  },
  {
    title: '時間',
    buttons: [
      { label: '+1 小時', lines: () => ['adv-time +1h'] },
      { label: '+8 小時', lines: () => ['adv-time +8h'] },
      { label: '+1 天', lines: () => ['adv-time +24h'] },
    ],
    now: (st) => `第 ${dayOf(st.time) + 1} 天 ${clockOf(st.time).slice(0, 5)}`,
  },
  {
    title: '生成',
    buttons: [
      ['鹿', 'deer'],
      ['狼', 'wolf'],
      ['哥布林', 'goblin'],
      ['巨魔', 'troll'],
    ].map(([label, id]) => ({ label, lines: () => [`adv-spawn ${id} 1`] })),
    now: () => '生在你旁邊 3 格內',
  },
  { title: '其他', buttons: [{ label: '旁邊放一個寶箱', lines: () => ['adv-chest'] }], now: () => '' },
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

export function testWindow({ panels, game, data, console: con }) {
  const ui = { hits: [], recent: [] };
  return {
    test(c, s, body) {
      ui.hits = [];
      const L = s.lineHeight;
      const labelW = panels.measure('經驗　　', s);
      const most = Math.max(...TEST_ROWS.map((r) => r.buttons.length));
      const btnW = Math.floor((body.w * 0.62 - labelW) / most) - s.pad * 2;
      const btnH = Math.round(L * 2);
      let y = body.y;
      for (const [r, row] of TEST_ROWS.entries()) {
        const mid = y + Math.round((btnH - L) / 2);
        panels.text(c, s, row.title, body.x, mid, COLORS.head);
        row.buttons.forEach((b, i) => {
          const rect = { x: body.x + labelW + i * (btnW + s.pad * 2), y, w: btnW, h: btnH };
          panels.box(c, rect, COLORS.panel2, COLORS.line2);
          panels.text(c, s, b.label, rect.x + Math.round((btnW - panels.measure(b.label, s)) / 2), mid, COLORS.text);
          ui.hits.push({ rect, row: r, i });
        });
        const nowX = body.x + labelW + most * (btnW + s.pad * 2) + s.pad * 4;
        panels.text(c, s, row.now(game.state), nowX, mid, COLORS.dim);
        y += btnH + s.pad * 3;
      }
      y += L;
      panels.text(c, s, '剛才做了', body.x, y, COLORS.head);
      y += L * 1.5;
      if (!ui.recent.length) panels.text(c, s, '　點上面的按鈕，結果會列在這裡。', body.x, y, COLORS.dim);
      for (const r of ui.recent) {
        panels.text(c, s, `　${r.text}`, body.x, y, r.ok ? COLORS.good : COLORS.bad);
        y += L * 1.3;
      }
    },
    testClick(x, y) {
      const hit = ui.hits.find((h) => inside(h.rect, x, y));
      if (!hit) return;
      const row = TEST_ROWS[hit.row];
      const b = row.buttons[hit.i];
      const r = runTestLines(con, b.lines(data));
      const text = r.ok ? `${row.title} ${b.label}：${r.text}` : `${row.title} ${b.label} 沒做成：${r.text}`;
      ui.recent = [{ ok: r.ok, text }, ...ui.recent].slice(0, RECENT);
    },
  };
}
