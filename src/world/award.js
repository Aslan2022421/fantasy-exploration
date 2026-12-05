// 每記一筆之後結算經驗（growth.js）：這一筆帶來多少經驗寫成一筆 xp；累積過了門檻就寫 levelup、生命照職業的每級生命。
// 從 game.js 拆出來（那個檔已經滿了），做法沒變：純函式在 growth.js，這裡只負責寫紀錄
// env：{ data, world, state(), record(entry) }

import { levelOf, xpFrom } from './growth.js';
import { classOf } from './hero.js';

export function createAward(env) {
  return {
    award(rec, before) {
      const state = env.state();
      if (!state.hero) return;
      const gains = xpFrom(rec, before, env.world, env.data);
      if (!gains.length) return;
      const xp = env.record({ verb: 'xp', data: { gains }, cause: rec.id });
      const level = levelOf(env.state().growth.total);
      if (level > state.hero.level) {
        const per = classOf(env.data, state.hero.cls).hpPerLevel;
        env.record({ verb: 'levelup', data: { level, hp: per * (level - state.hero.level) }, cause: xp.id });
      }
    },
  };
}
