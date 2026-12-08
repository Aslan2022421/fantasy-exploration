// 冒險者整理自己的四個動作：換上裝備、脫下、把可用經驗投進技能或屬性、拿回投的經驗。
// 換裝花一個動作的刻數（戰鬥中生物接著動），投經驗不花時間

import { effLevel, hungerFactor } from './body.js';
import {
  equip as equipSheet,
  heroStats,
  train as trainSheet,
  unequip as unequipSheet,
  untrain as untrainSheet,
} from './hero.js';
import { paced } from './rules.js';
import { handTicks } from './skill-effects.js';

// env：{ data, state()、record(entry)、paceDice()（這個動作花的刻數浮動多少）、afterMove(id)（戰鬥中讓生物接著動）、after(rec)（據點看一次） }
export function createHeroActs(env) {
  const { data, state } = env;

  // 換上或脫下：紀錄寫好換完的裝備欄、背包與耐久，花一個動作的刻數
  function swapGear(next, what, cause) {
    if (next.refused) return next;
    const { gear, items, wear, itemWear } = next;
    const hunger = hungerFactor(state().food);
    const duration = paced(
      handTicks(heroStats(data, state().hero, hunger).ticks, effLevel(state().food, state().hero.skills.deftness ?? 0)),
      env.paceDice(),
    );
    const rec = env.record({ verb: 'equip', data: { ...what, gear, items, wear, itemWear, duration }, cause });
    env.afterMove(rec.id);
    return env.after(rec);
  }

  return {
    // 換上背包裡的一件裝備；不能換回傳 { refused }
    equip: (item, cause = null) => swapGear(equipSheet(data, state().hero, item), { item }, cause),
    // 脫下身上那一格（weapon、shield、armor）放回背包，一樣花一個動作；記成 equip（data 帶 off：脫下的那件）
    unequip: (slot, cause = null) =>
      swapGear(unequipSheet(state().hero, slot), { item: null, off: state().hero.gear[slot] }, cause),
    // 把可用經驗投進一項技能或屬性（可以只投一部分，滿一級就升；不花時間）；沒有可用經驗或到上限回傳 { refused }
    train(kind, id) {
      const s = state();
      const r = trainSheet(s.hero, kind, id, s.growth.total - s.growth.spent);
      if (r.refused) return r;
      const { attrs, skills, xpIn } = r.sheet;
      return env.record({ verb: 'train', data: { kind, id, cost: r.cost, leveled: r.leveled, attrs, skills, xpIn } });
    },
    // 把這一級投進去、還沒滿的經驗拿回來，變回可用經驗；沒投過回傳 { refused }
    untrain(kind, id) {
      const r = untrainSheet(state().hero, kind, id);
      if (r.refused) return r;
      return env.record({ verb: 'untrain', data: { kind, id, refund: r.refund, xpIn: r.sheet.xpIn } });
    },
  };
}
