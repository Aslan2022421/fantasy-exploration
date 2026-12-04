// 流派模擬（還沒進遊戲，用來找「一個流派」的規模）：人類戰士照一個流派把經驗投進技能與屬性，
// 投到幾成時，單挑與對一整群的勝率各是多少。用遊戲本身的戰鬥規則（rules.js 的 resolveAttack、foes.js），
// 冒險者的數字在這裡照「技能 0～20 級」的提議尺度算：
// - 技能起始 4 級；武器戰鬥每級命中 +1、運動每級閃避 +0.5；屬性修正照舊（(值−10)÷2 捨去）
// - 升一級的價格：k → k+1 要 10×(k+1)（屬性與技能共用；只看比例，總量之後再定）
// - 裝備不升級：一直是建角的長劍、鱗甲、盾牌（之後有更好的裝備，需要的投入只會更少）
// - 等級跟著投入的比例長：投完整個流派是 20 級（生命照戰士每級 +8）
// 用法：node tools/sim-build.mjs [每種幾場，預設 200]

import { RNG } from 'rot-js';
import { foeStats } from '../src/world/foes.js';
import { paced, resolveAttack } from '../src/world/rules.js';
import { loadData } from './data.mjs';

const data = loadData();
const RUNS = Number(process.argv[2] ?? 200);
const rng = RNG.clone().setSeed(20261204);
const mod = (v) => Math.floor((v - 10) / 2);
const cost = (k) => 10 * (k + 1); // 從 k 升到 k+1

// 流派（提議的例子）：戰士的「劍盾」流——武器戰鬥、運動練到 20，力量、敏捷練到 20
const BUILD = ['precision', 'athletics', 'str', 'dex'];
const START = { precision: 4, athletics: 4, str: 11, dex: 11 }; // 人類戰士：屬性 10 各加職業 1 點；技能起始 4 級
const MAX = 20;
const totalCost = BUILD.reduce((s, k) => {
  let c = 0;
  for (let v = START[k]; v < MAX; v++) c += cost(v);
  return s + c;
}, 0);

// 人類戰士，長劍（1d8）、鱗甲（AV 4、閃避 −2）、盾牌（AV 1、閃避 +3），武器訓練命中 +3
function hero(lv, level) {
  return {
    hp: 10 + 20 + 8 * (level - 1),
    ticks: 9,
    acc: 20 + 3 * mod(lv.str) + lv.precision + 3,
    ev: Math.max(1, 10 + 2 * mod(lv.dex) + lv.athletics * 0.5 - 2 + 3),
    av: 5,
    pv: 4 + Math.max(0, mod(lv.str)),
    dice: [1, 8],
  };
}

// 生物一開始全部貼著，冒險者每次打血最少的；照時間輪流
function fight(h, f, count) {
  let hp = h.hp;
  let next = 0;
  const foes = Array.from({ length: count }, () => ({ hp: f.hp, next: 0 }));
  for (let guard = 0; guard < 20000; guard++) {
    const live = foes.filter((x) => x.hp > 0);
    if (!live.length) return true;
    const soon = live.reduce((a, b) => (b.next < a.next ? b : a));
    if (next <= soon.next) {
      live.sort((a, b) => a.hp - b.hp)[0].hp -= resolveAttack(rng, { ...h, ev: f.ev, av: f.av }).damage;
      next += paced(h.ticks, rng);
    } else {
      hp -= resolveAttack(rng, { ...f, ev: h.ev, av: h.av }).damage;
      soon.next += paced(f.attackTicks, rng);
      if (hp <= 0) return false;
    }
  }
  return false;
}
const rate = (h, f, n) => {
  let w = 0;
  for (let i = 0; i < RUNS; i++) if (fight(h, f, n)) w++;
  return Math.round((w / RUNS) * 100);
};

// 照輪流的順序一級一級往上投（四項輪流各升 1 級），記下每個階段
const lv = { ...START };
let spent = 0;
const checkpoints = [0, 0.25, 0.5, 0.75, 1];
const results = [];
let ci = 0;
const order = [...BUILD];
for (;;) {
  const frac = spent / totalCost;
  while (ci < checkpoints.length && frac >= checkpoints[ci] - 1e-9) {
    const level = Math.max(1, Math.round(1 + 19 * frac));
    results.push({ at: checkpoints[ci], level, lv: { ...lv }, spent });
    ci++;
  }
  const k = order.filter((x) => lv[x] < MAX).sort((a, b) => lv[a] - START[a] - (lv[b] - START[b]))[0];
  if (!k) break;
  spent += cost(lv[k]);
  lv[k]++;
}
if (ci < checkpoints.length) results.push({ at: 1, level: 20, lv: { ...lv }, spent });

const species = data.species;
const packOf = (sp) => Math.ceil((sp.count[0] + sp.count[1]) / 2);
console.log(
  `流派：${BUILD.join('、')} 從 ${JSON.stringify(START)} 練到 20，總價 ${totalCost}（價格只看比例）；每種 ${RUNS} 場\n`,
);
for (const r of results) {
  const h = hero(r.lv, r.level);
  const one = species.map((sp) => ({ name: sp.name, w: rate(h, foeStats(sp), 1) }));
  const pack = species
    .filter((sp) => sp.diet !== 'herbivore')
    .map((sp) => ({ name: sp.name, n: packOf(sp), w: rate(h, foeStats(sp), packOf(sp)) }));
  const lose = one.filter((x) => x.w < 70).map((x) => `${x.name} ${x.w}%`);
  const packLose = pack.filter((x) => x.w < 70).map((x) => `${x.name}×${x.n} ${x.w}%`);
  console.log(
    `投入 ${Math.round(r.at * 100)}%（${r.spent}）→ ${r.level} 級｜精準 ${r.lv.precision} 運動 ${r.lv.athletics} 力量 ${r.lv.str} 敏捷 ${r.lv.dex}｜生命 ${h.hp} 命中 ${h.acc} 閃避 ${h.ev} 破甲 ${h.pv}`,
  );
  console.log(
    `  單挑：${one.filter((x) => x.w >= 70).length}/30 種勝率 ≥70%；還打不贏的：${lose.join('、') || '沒有'}`,
  );
  console.log(
    `  掠食者與怪物成群：${pack.filter((x) => x.w >= 70).length}/${pack.length} 群 ≥70%；還打不贏的：${packLose.join('、') || '沒有'}\n`,
  );
}
