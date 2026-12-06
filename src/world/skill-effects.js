// 技能接到現有行為（design/FREEBUFF.md 定稿第 3、4、5、6、7、10 題）：公式集中在一處，測試放旁邊。
// 察覺只管視野半徑、機動只加移動速度 MS（不動 QN）、靈巧只縮短手工動作的刻數、潛行只縮短生物發現你的距離、
// 生存只管野外休息的回血與次數、學識只加成探索經驗。數字都是暫定。

// 視野半徑 = 9 + 每 2 級 +1 + 感知修正，夾在 6～20（建角後察覺 4 級、人類感知 9 剛好 10 格）
export const SIGHT = { base: 9, perLevels: 2, min: 6, max: 20 };
export const sightRange = (level = 0, perMod = 0) =>
  Math.max(SIGHT.min, Math.min(SIGHT.max, SIGHT.base + Math.floor(level / SIGHT.perLevels) + perMod));

// 機動每級 +1 MS，上限 +20；QN 不動（QN 一動是全動作變快，太強）。
// 脫離戰鬥的距離 20 − floor(L/2)：跑得快的人不用跑那麼遠就甩得掉
const MOBILITY_CAP = 20;
export const mobilityMs = (level = 0) => Math.min(MOBILITY_CAP, Math.max(0, level));
export const mobilityEscape = (level = 0) => 20 - Math.floor(Math.max(0, level) / 2);

// 運動：地形多花的刻數（涉水 5 成、穿越高草與蘆葦 2 成半、上坡 2 成半），每級少 3%，最低一半
export const TERRAIN = { water: 0.5, cover: 0.25, uphill: 0.25, perLevel: 0.03, min: 0.5 };
export const terrainFactor = (level = 0) => Math.max(TERRAIN.min, 1 - TERRAIN.perLevel * Math.max(0, level));
export function travelTicks(base, level = 0, { water = false, cover = false, uphill = false } = {}) {
  const extra = (water ? TERRAIN.water : 0) + (cover ? TERRAIN.cover : 0) + (uphill ? TERRAIN.uphill : 0);
  return base * (1 + extra * terrainFactor(level));
}

// 靈巧每級 −2% 手工動作的刻數，最低 0.6（製造、修理、熔煉、用補給品、換裝備）
export const DEFT = { perLevel: 0.02, min: 0.6 };
export const deftnessFactor = (level = 0) => Math.max(DEFT.min, 1 - DEFT.perLevel * Math.max(0, level));
export const handTicks = (ticks, level = 0) => Math.max(1, Math.round(ticks * deftnessFactor(level)));

// 潛行：生物發現你的距離 ×(1 − 0.04L)，最低 50%；伏擊時對方防護 −(2 + floor(L/5))，最多 −6
export const STEALTH = { perLevel: 0.04, min: 0.5, avBase: 2, avPer: 5, avMax: 6 };
export const noticeRange = (range = 0, level = 0) =>
  Math.max(1, Math.round(range * Math.max(STEALTH.min, 1 - STEALTH.perLevel * Math.max(0, level))));
export const ambushAv = (level = 0) =>
  Math.min(STEALTH.avMax, STEALTH.avBase + Math.floor(Math.max(0, level) / STEALTH.avPer));

// 醫療：休息回血每級再多 1%（跟生存的野外加成相加；聚落裡只加醫療這一段）
export const MEDICINE_REST = 0.01;
export const medicineRest = (level = 0) => MEDICINE_REST * Math.max(0, level);

// 生存：野外休息回 25% + 1%×L；8 級每天兩次、16 級三次；採集同一處多 1 份的機率 2%×L
export const SURVIVAL = { base: 0.25, perLevel: 0.01, two: 8, three: 16, gatherPer: 0.02 };
export const restShare = (level = 0, wild = true) =>
  wild ? SURVIVAL.base + SURVIVAL.perLevel * Math.max(0, level) : SURVIVAL.base;
export const restsPerDay = (level = 0) => (level >= SURVIVAL.three ? 3 : level >= SURVIVAL.two ? 2 : 1);
export const gatherBonus = (level = 0) => SURVIVAL.gatherPer * Math.max(0, level);

// 學識：探索經驗（第一次看到生物、走進新的一區、找到聚落與據點）× (1 + 0.03L)，不加擊殺
export const LORE_PER_LEVEL = 0.03;
export const loreFactor = (level = 0) => 1 + LORE_PER_LEVEL * Math.max(0, level);
// 學識：查看生物時看得懂生命與戰鬥數字，機率 20% + 4%×等級（20 級一定看得懂）
export const loreChance = (level = 0) => Math.min(1, 0.2 + 0.04 * Math.max(0, level));

// 洞察：查看時判斷對方強弱的共用檢定難度，體型越大越難看清（大 +4、巨大 +8）
export const INSIGHT_DC = { base: 12, large: 4, huge: 8 };

// 馴養：掠食者撲上來的距離每 5 級 −1 格；4 級起草食動物不因為你靠近而逃
export const TAME = { calm: 4, perLevels: 5 };
export const tameRange = (level = 0) => Math.floor(Math.max(0, level) / TAME.perLevels);

// 威嚇：共用檢定的難度 12，體型大的加（大 +4、巨大 +8）；每場戰鬥一次
export const INTIMIDATE_DC = { base: 12, large: 4, huge: 8 };

// 信仰：每天祈禱一次，回 10% + 1%×等級，在聚落裡再 +5%（神殿還沒有資料，聚落裡就算）
export const prayShare = (level = 0, temple = false) => 0.1 + 0.01 * Math.max(0, level) + (temple ? 0.05 : 0);
