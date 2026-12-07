// 打倒動物掉肉與皮（v0.1-combat）：每一種動物各一種肉、一種皮，不分品質（資料在 data/material/animal.json）。
// 機率照追蹤（使用者定，暫定值見 design/FREEBUFF.md）：肉 50＋3×等級＋2×感知修正（上限 100）、
// 皮 25＋2.5×等級＋1×感知修正（上限 95）。怪物沒有肉皮資料，所以自然不掉。
// 骰子由呼叫的人給，結果整筆寫進 loot 紀錄，重放時只照紀錄套

import { effLevel } from './body.js';
import { regardAt } from './regard.js';
import { attrMod } from './rules.js';

export const DROP_RATE = {
  meat: { base: 50, perLevel: 3, perPer: 2, cap: 100 },
  pelt: { base: 25, perLevel: 2.5, perPer: 1, cap: 95 },
};

// 現在這兩種各掉幾 %：{ meat, pelt }（追蹤照飢餓打折；沒給 food 的呼叫照全額）
export function dropChances(hero, food = 100) {
  const level = effLevel(food, hero?.skills?.tracking ?? 0);
  const per = attrMod(hero?.attrs?.per ?? 10);
  return Object.fromEntries(
    Object.entries(DROP_RATE).map(([kind, r]) => [kind, Math.min(r.cap, r.base + r.perLevel * level + r.perPer * per)]),
  );
}

// 打倒 species 掉什麼：{ species, meat: { chance, roll }, pelt: {...}, got: { 材料: 幾個 } }；
// 沒有肉皮資料（怪物）回傳 null
export function planDrops(data, state, species, rng) {
  const ids = { meat: `meat-${species}`, pelt: `pelt-${species}` };
  if (!data.materialIndex.has(ids.meat) || !data.materialIndex.has(ids.pelt)) return null;
  const chances = dropChances(state.hero, state.food ?? 100);
  const out = { species, got: {} };
  for (const kind of ['meat', 'pelt']) {
    const chance = chances[kind];
    const roll = Math.round(rng.getUniform() * 100);
    out[kind] = { chance, roll };
    if (roll < chance) out.got[ids[kind]] = 1;
  }
  return out;
}

// 遊戲每記完一筆就問一次（game.js）：打倒動物就寫一筆 loot；打倒會攻擊人的生物讓附近聚落好感度 +1
// （第二輪 B1：好感度只從紀錄來）。骰子由呼叫的人給（主種子＋紀錄編號）
// env：{ world, data, state(), record(entry), dice() }
export function createDrops(env) {
  return {
    afterAttack(rec) {
      if (rec.verb !== 'attack' || rec.data?.hp > 0 || rec.actor !== 'player') return;
      const plan = planDrops(env.data, env.state(), rec.data.species, env.dice());
      if (plan) env.record({ verb: 'loot', target: rec.target, data: plan, cause: rec.id });
      const sp = env.data.species[env.data.speciesIndex.get(rec.data.species)];
      if (sp && sp.diet !== 'herbivore') {
        const at = rec.data.cells?.[0] ?? env.state().player;
        for (const r of regardAt(env.world, env.state(), at, 'kill')) env.record({ ...r, cause: rec.id });
      }
    },
  };
}

// 掉下來的東西進背包與現存數量
export function applyLoot(state, rec) {
  if (rec.verb !== 'loot') return null;
  const bag = { ...state.bag };
  const stock = { ...state.stock };
  for (const [id, n] of Object.entries(rec.data.got ?? {})) {
    bag[id] = (bag[id] ?? 0) + n;
    stock[id] = (stock[id] ?? 0) + n;
  }
  return { ...state, bag, stock };
}
