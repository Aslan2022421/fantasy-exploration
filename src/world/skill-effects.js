// 技能接到現有行為（design/FREEBUFF.md 定稿第 3、4、6 題）：公式集中在一處，測試放旁邊。
// 察覺只管視野半徑、機動只加移動速度 MS（不動 QN）、靈巧只縮短手工動作的刻數。數字都是暫定。

// 視野半徑 = 9 + 每 2 級 +1 + 感知修正，夾在 6～20（建角後察覺 4 級、人類感知 9 剛好 10 格）
export const SIGHT = { base: 9, perLevels: 2, min: 6, max: 20 };
export const sightRange = (level = 0, perMod = 0) =>
  Math.max(SIGHT.min, Math.min(SIGHT.max, SIGHT.base + Math.floor(level / SIGHT.perLevels) + perMod));

// 機動每級 +1 MS，上限 +20；QN 不動（QN 一動是全動作變快，太強）
export const MOBILITY_CAP = 20;
export const mobilityMs = (level = 0) => Math.min(MOBILITY_CAP, Math.max(0, level));

// 靈巧每級 −2% 手工動作的刻數，最低 0.6（製造、修理、熔煉、用補給品、換裝備）
export const DEFT = { perLevel: 0.02, min: 0.6 };
export const deftnessFactor = (level = 0) => Math.max(DEFT.min, 1 - DEFT.perLevel * Math.max(0, level));
export const handTicks = (ticks, level = 0) => Math.max(1, Math.round(ticks * deftnessFactor(level)));
