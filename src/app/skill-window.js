// K 技能視窗的按鍵與滑鼠（windows.js 的 skills、skillsKey、skillsClick、skillsScroll）：
// ↑↓ 選、Enter 升 1 級（花經驗，actions.train），點一下選、點兩下升級
import { drawSkills } from '../view/skill-view.js';
import { inside } from '../view/ui-kit.js';

const REASONS = { xp: '經驗不夠。', max: '已經練到上限 20。', gone: '這一項不能練。' };

export function skillWindow({ panels, game, data, actions }) {
  const ui = { cursor: 0, message: null };
  let hits = { rows: [], count: 1 };
  const rows = () => hits.count;
  const trainAt = (i) => {
    const kind = i < 6 ? 'attr' : 'skill';
    const id = kind === 'attr' ? ['str', 'dex', 'int', 'per', 'wil', 'cha'][i] : data.skills[i - 6]?.id;
    const r = actions().train(kind, id);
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
      if (code === 'ArrowUp' || code === 'ArrowDown') {
        ui.cursor = (ui.cursor + (code === 'ArrowUp' ? -1 : 1) + rows()) % rows();
        ui.message = null;
      } else if (code === 'Enter' || code === 'NumpadEnter' || code === 'Space') trainAt(ui.cursor);
      else return false;
      return true;
    },
    skillsClick(x, y, double) {
      const row = hits.rows.find((r) => inside(r.rect, x, y));
      if (!row) return;
      if (double && row.i === ui.cursor) trainAt(row.i);
      ui.cursor = row.i;
    },
  };
}
