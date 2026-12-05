// 成長（v0.1.7，使用者定的設計，數字是他點頭的暫定值；見 design/PLAN.md「成長」）：
// - 各種探索行為結算經驗；累積的總量決定等級（各職業共用），同一筆經驗也拿去買技能與屬性，花掉不扣等級
// - 屬性與技能同一把尺、上限 20；升等級只給生命（照職業的每級生命）
// - 校準：打完一個典型世界的自然生物（約 3.5 萬隻、每隻平均生命 27，不含怪物與其他探索經驗）剛好 20 級 ≈ 9.5 萬
// 純函式：經驗從哪一筆紀錄來、給多少，都照紀錄與當時的狀態算（game.js 寫成 xp、levelup 紀錄，重放一樣）

import { foeStats } from './foes.js';
import { loreFactor } from './skill-effects.js';

export const LEVEL_CAP = 20;
export const STAT_CAP = 20; // 屬性與技能的上限
export const START_SKILL = 4; // 建角學到的技能從幾級開始（命中、閃避等於原本的初學）
const TOTAL_AT_CAP = 95000;

// 升到第 n 級要累積多少經驗（照 Caves of Qud 的三次方曲線縮放到 20 級 9.5 萬）：2 級 83、5 級 1,473、10 級 11,865
export const levelNeed = (n) => (n <= 1 ? 0 : Math.round((TOTAL_AT_CAP * (n ** 3 - 1)) / (LEVEL_CAP ** 3 - 1)));

export function levelOf(total) {
  let n = 1;
  while (n < LEVEL_CAP && total >= levelNeed(n + 1)) n++;
  return n;
}

// 技能或屬性從 k 級升到 k+1 級的價格（兩者共用）：4→5 是 100、10→11 是 484、19→20 是 1,600
export const trainCost = (k) => 40 * (k + 1) ** 2;
// 經驗會有小數（打倒生物是生命÷20），加總會留下浮點尾數：畫面上一律到小數一位
export const xpText = (n) => String(Math.round(n * 10) / 10);

// 技能的階段名稱
export function rankName(level) {
  if (!level) return '無訓練';
  if (level < 8) return '初學';
  if (level < 14) return '專家';
  return '大師';
}

// 製造、醫療這類還照規則草案擲 D12 的判定，技能換回原本的四階（0～3）
export const skillTier = (level) => Math.min(3, Math.floor((level ?? 0) / START_SKILL));

export const emptyGrowth = () => ({ total: 0, spent: 0, firsts: {} });

// 一筆紀錄帶來的經驗：[{ amount, reason, key }]（key 是「第一次」的記號，套進狀態後不會再給）。
// state 是這筆紀錄套用之前的狀態；world 用來看走進的是哪一區、附近有沒有聚落或據點
export function xpFrom(rec, state, world, data) {
  const firsts = state.growth?.firsts ?? {};
  const first = (key, amount, reason) => (firsts[key] ? [] : [{ amount, reason, key }]);
  const d = rec.data ?? {};
  // 學識：只加探索的經驗（看到生物、走進新的一區、找到聚落與據點），打倒的不加（skill-effects.js）
  const explore = (list) => {
    const f = loreFactor(state.hero?.skills?.lore ?? 0);
    return f === 1 ? list : list.map((x) => ({ ...x, amount: Math.round(x.amount * f * 10) / 10 }));
  };
  switch (rec.verb) {
    case 'spot':
      return explore([{ amount: 25, reason: `第一次看到${nameOf(data, d.species)}` }]);
    case 'move': {
      if (rec.actor && rec.actor !== 'player') return [];
      const out = [];
      const zx = Math.floor(d.to.x / world.zoneSize);
      const zy = Math.floor(d.to.y / world.zoneSize);
      out.push(...first(`zone:${zx},${zy}`, 10, '第一次走進這一區'));
      for (const s of world.settlesNear?.(d.to.x, d.to.y, 6) ?? [])
        out.push(...first(`settle:${s.id}`, 30, `找到${s.name}`));
      for (const n of world.nestsNear?.(d.to.x, d.to.y, 6) ?? [])
        out.push(...first(`nest:${n.id}`, 40, `找到${data.nests[n.kind]?.name ?? '據點'}`));
      return explore(out);
    }
    case 'attack': {
      if (rec.actor !== 'player' || !(d.hp <= 0)) return [];
      const sp = data.species[data.speciesIndex.get(d.species)];
      return sp ? [{ amount: foeStats(sp).hp / 20, reason: `打倒${sp.name}` }] : [];
    }
    case 'nestclear':
      return [{ amount: 150, reason: '清光一處據點' }];
    case 'gather': {
      const m = d.got?.material;
      if (!m) return [];
      const n = firsts[`mat:${m}`] ?? 0; // 這種材料已經採過幾次
      const amount = n === 0 ? 20 : Math.max(1, 6 - n); // 第一次 20，之後 5、4、3、2、1
      return [{ amount, reason: n === 0 ? `第一次採到${matName(data, m)}` : '採集', key: `mat:${m}`, count: true }];
    }
    case 'craft': {
      if (!d.ok) return [];
      const r = data.recipes?.[data.recipeIndex?.get(d.recipe)];
      const tier = Math.max(1, Math.round(((r?.dc ?? 8) - 6) / 2));
      return [
        { amount: 5 + 5 * tier, reason: '製造成功' },
        ...first(`craft:${d.recipe}`, 30, `第一次做出${r?.name ?? '這樣東西'}`),
      ];
    }
    case 'repair':
    case 'smelt':
      return [{ amount: 3, reason: rec.verb === 'repair' ? '修理' : '熔煉' }];
    case 'talk':
      return [
        ...first(`npc:${d.npc}`, 5, `第一次跟${d.name ?? '村民'}說話`),
        ...(d.heard ?? []).flatMap((id) => first(`rumor:${id}`, 10, '聽到新的傳聞')),
      ];
    default:
      return [];
  }
}

const nameOf = (data, id) => data.species[data.speciesIndex.get(id)]?.name ?? id;
const matName = (data, id) => data.materials?.[data.materialIndex?.get(id)]?.name ?? id;

// 經驗套進狀態：加總、記下「第一次」（採集記次數）
export function applyXp(growth, gains) {
  const g = growth ?? emptyGrowth();
  const firsts = { ...g.firsts };
  let total = g.total;
  for (const x of gains) {
    total += x.amount;
    if (x.key) firsts[x.key] = x.count ? (firsts[x.key] ?? 0) + 1 : 1;
  }
  return { ...g, total, firsts };
}
