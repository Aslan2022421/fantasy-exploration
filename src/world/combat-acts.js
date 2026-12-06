// 戰鬥裡三個「花一個動作」的指令（design/FREEBUFF.md 定稿第 10、16、18、20 題）：查看生物、威嚇、祈禱。
// 從 fight.js 拆出來，讓那個檔留得下戰鬥本身；fight 把內部的 foe、advance、record 與骰子傳進來

import { hpCap } from './body.js';
import { planObserve } from './observe.js';
import { checkChance, dayOf, paced, TICKS_PER_HOUR } from './rules.js';
import { INTIMIDATE_DC, prayShare } from './skill-effects.js';

const SIZE_DC = { tiny: 0, small: 0, human: 0, large: 4, huge: 8 };

// env：{ data, world, st(), hero(), foe(id), record, dice(tag), advance(cause) }
export function createCombatActs({ data, world, st, hero, foe, record, dice, advance }) {
  const skills = () => st().hero?.skills ?? {};
  const sizeDc = (id) => SIZE_DC[data.species[foe(id).species].answers.size] ?? 0;
  return {
    // 查看生物：第一次見到這個物種才花時間（observe.js 擲骰）；看過的回 refused: known 交給普通的查看
    observe(id, cause) {
      const f = foe(id);
      if (!f) return { refused: 'gone' };
      const plan = planObserve(data, hero(), st(), f, dice('observe'));
      if (plan.refused) return plan;
      const rec = record({
        verb: 'observe',
        target: id,
        data: { ...plan, duration: paced(hero().ticks, dice('pace')) },
        cause,
      });
      advance(rec.id);
      return rec;
    },
    // 威嚇：每場戰鬥一次，成功時那一群轉頭逃跑（共用檢定，體型越大越難）
    intimidate(cause) {
      const s = st();
      if (!s.combat) return { refused: 'combat' };
      if (s.combat.intimidated) return { refused: 'once' };
      const h = hero();
      const ids = s.combat.foes.filter((id) => foe(id));
      if (!ids.length) return { refused: 'gone' };
      const dc = INTIMIDATE_DC.base + Math.max(...ids.map(sizeDc));
      const chance = checkChance(50, 3, skills().intimidation ?? 0, Math.max(h.mods.cha, h.mods.str), dc);
      const ok = dice('intimidate').getUniformInt(1, 100) <= chance;
      const foes = ids.map((id) => ({ id, species: data.species[foe(id).species].id }));
      const rec = record({
        verb: 'intimidate',
        data: { chance, ok, foes, duration: paced(h.ticks, dice('pace')) },
        cause,
      });
      advance(rec.id);
      return rec;
    },
    // 祈禱：每天一次，回 10% + 1%×信仰，聚落裡再 +5%；戰鬥中不能
    pray(cause) {
      const s = st();
      if (s.combat) return { refused: 'combat' };
      const day = dayOf(s.time);
      if (s.prayDay === day) return { refused: 'today' };
      const h = hero();
      const temple = !!world.inSettleArea?.(s.player.x, s.player.y);
      const cap = hpCap(h.hpMax, s.wounds);
      const hp = Math.min(cap, s.hp + Math.ceil(h.hpMax * prayShare(skills().religion ?? 0, temple)));
      return record({
        verb: 'pray',
        data: { heal: hp - s.hp, hp, day, temple, duration: TICKS_PER_HOUR / 4 },
        cause,
      });
    },
  };
}
