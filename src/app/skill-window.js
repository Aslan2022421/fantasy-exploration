// K 技能視窗的按鍵與滑鼠（windows.js 的 skills、skillsKey、skillsClick、skillsOpen）：
// ↑↓ 選；＋（→、Enter）把可用經驗投進去（actions.train，可以只投一部分）、－（←）把這一級投的拿回來（actions.untrain）；
// 點一下選、點 ＋ 或 － 直接做
import { drawSkills } from '../view/skill-view.js';
import { inside } from '../view/ui-kit.js';

const REASONS = { xp: '沒有可用經驗。', max: '已經練到上限 20。', gone: '這一項不能練。', none: '這一級還沒投經驗。' };

export function skillWindow({ panels, game, data, actions }) {
  const ui = { cursor: 0, message: null };
  let hits = { rows: [], count: 1 };
  const trainAt = (i, back = false) => {
    const id = data.skills[i]?.id;
    if (!id) return;
    const r = back ? actions().untrain('skill', id) : actions().train('skill', id);
    ui.message = r.refused ? (REASONS[r.refused] ?? '做不到。') : null;
  };
  return {
    skills(c, s, body) {
      hits = drawSkills(c, s, panels, data, game.state, body, ui);
    },
    skillsOpen() {
      ui.message = null;
    },
    skillsKey(code) {
      const n = hits.count;
      if (code === 'ArrowUp' || code === 'ArrowDown') {
        ui.cursor = (ui.cursor + (code === 'ArrowUp' ? -1 : 1) + n) % n;
        ui.message = null;
      } else if (['Enter', 'NumpadEnter', 'Space', 'ArrowRight', 'Equal', 'NumpadAdd'].includes(code))
        trainAt(ui.cursor);
      else if (['ArrowLeft', 'Minus', 'NumpadSubtract'].includes(code)) trainAt(ui.cursor, true);
      else return false;
      return true;
    },
    skillsClick(x, y, double) {
      const row = hits.rows.find((r) => inside(r.rect, x, y));
      if (!row) return;
      ui.cursor = row.i;
      if (inside(row.plus, x, y)) trainAt(row.i);
      else if (inside(row.minus, x, y)) trainAt(row.i, true);
      else if (double) trainAt(row.i);
    },
  };
}
