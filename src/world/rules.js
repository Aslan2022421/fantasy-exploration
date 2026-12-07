// 判定的基本規則：屬性修正、時間、一次攻擊。製造等非戰鬥的判定照 checkChance 的成功率（v0.1-combat 起不用 D12）。
// 純函式；rng 是 ROT.js 的 RNG（getUniformInt、getUniform）

// 屬性值 → 屬性修正值：1 是 −5、2～3 是 −4，每 2 點一級，10～11 是 0，20 是 +5
export const attrMod = (v) => Math.floor((v - 10) / 2);

// 非戰鬥的成功率（v0.1-combat 定稿，取代 D12）：基礎＋每級＋屬性修正−難度懲罰，夾在 5～95%。
// 製造用 base 45、技能每級 5；其他（開鎖、談判、開箱、對抗）用 base 50、每級 3（見 design/FREEBUFF.md）
export const checkChance = (base, per, level, mod, dc) =>
  Math.max(5, Math.min(95, base + per * (level ?? 0) + 3 * (mod ?? 0) - 5 * (dc - 12)));

// 時間：1 刻＝0.25 秒，1 回合（6 秒）＝24 刻
export const TICKS_PER_HOUR = 4 * 60 * 60;
export const TICKS_PER_DAY = 24 * TICKS_PER_HOUR;
const START_TICKS = 8 * TICKS_PER_HOUR; // 開局是第 1 天早上 8 點

// 第幾天（從 0 起）與時鐘「08:00:06」
export const dayOf = (ticks) => Math.floor((ticks + START_TICKS) / TICKS_PER_DAY);
// 一天裡的哪一分鐘（0～1440，有小數）：村民的作息照這個算
export const MINUTE_TICKS = TICKS_PER_HOUR / 60;
export const minuteOfDay = (ticks) => ((((ticks + START_TICKS) / MINUTE_TICKS) % 1440) + 1440) % 1440;
export function clockOf(ticks) {
  const s = Math.floor((ticks + START_TICKS) / 4) % (24 * 3600);
  const two = (n) => String(n).padStart(2, '0');
  return `${two(Math.floor(s / 3600))}:${two(Math.floor(s / 60) % 60)}:${two(s % 60)}`;
}

// ---- 一次攻擊（v0.1.7 起；使用者定改用一般遊戲的數值）----
// 命中照 Dungeon Crawl Stone Soup：攻方擲 0～命中，守方擲兩次 0～(2×閃避−1) 取平均，攻方不比守方小就命中；
// 另有 2.5% 必失手、2.5% 必中（必中算暴擊）。命中率照兩邊的比例平滑變化，加值一直疊都有用。
// 傷害照 Caves of Qud 的穿透：每一輪擲 3 顆穿透骰（−1～8，擲到 8 再加一顆），加破甲 PV、減護甲 AV 到 5 算成功；
// 一顆都沒成功就停，有成功記一次穿透；3 顆全成功再來一輪、PV 少 2。每穿透一次擲一次傷害骰，沒穿透沒有傷害。
// 命中裡有 5% 是暴擊，多一次穿透。extra 是另外多幾次穿透（背襲）
const MISS = 0.025;
const SURE = 0.025;
const CRIT = 0.05;
const PEN_TARGET = 5;

function penDie(rng) {
  let r = rng.getUniformInt(-1, 8);
  let total = r;
  while (r === 8) {
    r = rng.getUniformInt(-1, 8);
    total += r;
  }
  return total;
}

export function penetrations(rng, pv, av) {
  let n = 0;
  for (let p = pv; ; p -= 2) {
    let ok = 0;
    for (let i = 0; i < 3; i++) if (penDie(rng) + p - av >= PEN_TARGET) ok++;
    if (!ok) return n;
    n++;
    if (ok < 3) return n;
  }
}

// 命中率（0～1）：照上面的擲法算出來的確切機率，畫面上顯示用
const chanceCache = new Map();
export function hitChance(acc, ev) {
  const key = `${acc},${ev}`;
  if (chanceCache.has(key)) return chanceCache.get(key);
  const a = Math.max(0, acc);
  const span = Math.max(1, 2 * ev); // 守方每顆 0～span−1
  let p = 0;
  for (let d1 = 0; d1 < span; d1++)
    for (let d2 = 0; d2 < span; d2++) {
      const need = Math.ceil((d1 + d2) / 2);
      p += Math.max(0, Math.min(1, (a + 1 - need) / (a + 1)));
    }
  const chance = SURE + (1 - MISS - SURE) * (p / (span * span));
  chanceCache.set(key, chance);
  return chance;
}

// 攻擊方 { acc, pv, dice: [幾顆, 幾面], bonus 每次穿透的傷害加減 }、防守方 { ev, av }
export function resolveAttack(rng, { acc, ev, pv, av, dice, bonus = 0, extra = 0 }) {
  const chance = Math.round(hitChance(acc, ev) * 100);
  const u = rng.getUniform();
  let hit;
  let crit = false;
  if (u < MISS) hit = false;
  else if (u < MISS + SURE) hit = crit = true;
  else {
    const a = rng.getUniformInt(0, Math.max(0, acc));
    const span = Math.max(1, 2 * ev) - 1;
    const d = (rng.getUniformInt(0, span) + rng.getUniformInt(0, span)) / 2;
    hit = a >= d;
    crit = hit && rng.getUniform() < CRIT;
  }
  if (!hit) return { chance, hit, crit: false, pens: 0, rolls: [], damage: 0 };
  const pens = penetrations(rng, pv, av) + (crit ? 1 : 0) + extra;
  const rolls = [];
  for (let i = 0; i < pens; i++) {
    let r = 0;
    for (let k = 0; k < dice[0]; k++) r += rng.getUniformInt(1, dice[1]);
    rolls.push(Math.max(1, r + bonus));
  }
  return { chance, hit, crit, pens, rolls, damage: rolls.reduce((s, x) => s + x, 0) };
}

// ---- 速度（v0.1.7，照 Caves of Qud；冒險者、生物、村民同一套）----
// 速度 QN 管所有動作、移動速度 MS 只管走路。QN 100 時一個動作 9 刻；走一格是一個動作再乘 100÷MS。
// 每次實際花的刻數照 Qud 浮動 ±10%（paced）
export const BASE_ACTION_TICKS = 9;
export const actTicks = (qn) => (BASE_ACTION_TICKS * 100) / qn;
export const stepTicks = (qn, ms) => actTicks(qn) * (100 / ms);
export const paced = (ticks, rng) => Math.max(1, Math.round(ticks * (0.9 + rng.getUniform() * 0.2)));

export const diceText = (dice, bonus = 0) => `${dice[0]}d${dice[1]}${bonus ? (bonus > 0 ? `+${bonus}` : bonus) : ''}`;
