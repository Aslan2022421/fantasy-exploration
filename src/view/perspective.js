// 相機的平滑捲動，與山地一圈一圈的亮度。這裡只算數字，不碰畫布

import { LAND } from '../world/landform.js';

// 相機平滑捲動：每過 tau 毫秒，離目標的距離剩約 37%；離 snap 格以上直接跳過去
export const LERP = { tau: 90, snap: 8, settle: 0.01 };

// 山地一圈一圈往上變亮：山腳那圈 foot，第 full 圈以上全亮
export const RING = { foot: 0.75, full: 10 };

// 高度 height（0～255）在山地的第幾圈（山腳是 0）；不是山地也是 0
export function mountainRing(height) {
  const h = height / 127.5 - 1;
  return Math.max(0, Math.floor((h - LAND.mountain) / LAND.mountainStep));
}

// 高度 height（0～255）的山地格，字色乘多少
export function mountainRingFactor(height) {
  return RING.foot + (1 - RING.foot) * Math.min(1, mountainRing(height) / RING.full);
}

// 往目標靠近一步：dt 毫秒過去後的新值；離目標夠近或太遠就直接到位
export function approach(cur, target, dt) {
  const d = target - cur;
  if (Math.abs(d) <= LERP.settle || Math.abs(d) >= LERP.snap) return target;
  return cur + d * (1 - Math.exp(-dt / LERP.tau));
}
