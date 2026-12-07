// 查看一隻生物（design/FREEBUFF.md 定稿第 10、18 題；第二輪第 1 題改成數字一律顯示）：第一次見到某個物種時，
// 查看要花一個動作——生命與戰鬥數字本來就看得到，花動作是為了學識那一層（會掉什麼、弱點，20% + 4%×等級）
// 與洞察的強弱判斷（共用檢定 12／16／20）。
// 看懂了就記進狀態的 know（物種 → { lore, judge }），之後看同一個物種不用再花時間。
// 純函式：擲骰的 rng 由呼叫端給（fight.js 用「主種子＋紀錄編號」開），回傳要寫進 observe 紀錄的 data

import { checkChance } from './rules.js';
import { INSIGHT_DC, loreChance } from './skill-effects.js';

const SIZE_DC = { tiny: 0, small: 0, human: 0, large: 4, huge: 8 };

// 這個物種看過了沒：{ lore 看得懂數字, judge 上次判斷出來的強弱 }
export const knowOf = (state, species) => state.know?.[species] ?? null;

// info 是 world.creatureById 的結果、hero 是 heroStats；看透了回 { refused: 'known' }
export function planObserve(data, hero, state, info, rng) {
  const sp = data.species[info.species];
  const known = knowOf(state, sp.id);
  // 看懂數字就不用再看（強弱只判第一次：沒看出來就是沒看出來），免得反覆查看刷判斷
  if (known?.lore) return { refused: 'known' };
  const skills = state.hero?.skills ?? {};
  const lore = rng.getUniform() < loreChance(skills.lore ?? 0);
  const dc = INSIGHT_DC.base + (SIZE_DC[sp.answers.size] ?? 0);
  const insight = checkChance(50, 3, skills.insight ?? 0, hero.mods.per, dc);
  const judged = rng.getUniformInt(1, 100) <= insight;
  const hp = info.hp ?? 0;
  // 強弱是跟自己的生命上限比，看出來才有（生命高的寫強、差一倍以上的寫弱）
  const judge = !judged ? null : hp > hero.hpMax ? 'strong' : hp * 2 < hero.hpMax ? 'weak' : 'even';
  return { species: sp.id, lore, judge, chance: insight };
}
