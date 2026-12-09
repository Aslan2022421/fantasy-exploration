// 步態（照 DF 冒險模式）：走、慢跑、跑、衝刺。冒險者與生物同一套。
// 走路大家一樣快（一個動作走一格，一格 BASE_ACTION_TICKS 刻）；慢跑以上一個動作走不只一格，
// 速度看「走路快慢的等級」（物種的 moveTicks：快 6、普通 9、慢 12；冒險者照普通，再乘移動速度 MS÷100）。
// 跑、衝刺起步只有慢跑的速度，連續跑幾格才到全速（DF 的 build up）；換步態、停下、出手就重來。
// 每跑一格扣體力，走路一格回一點；體力用完就累了，只能走，回到一半才能再跑。
// 數字是暫定值：速度的比例照 DF raws 的步態（慢跑約走路的 1.3 倍、跑 2 倍、衝刺 4 倍，快的動物再快一截），
// 加速格數與耗體力照 DF 的步態範本（跑 5 格、衝刺 10 格；慢跑 5、跑 10、衝刺 50）

export const GAITS = ['walk', 'jog', 'run', 'sprint'];
export const GAIT_NAMES = { walk: '走', jog: '慢跑', run: '跑', sprint: '衝刺' };

// 一個動作走幾格（全速），照走路快慢的等級
const TOP = {
  6: { jog: 2, run: 3, sprint: 6 },
  9: { jog: 1.33, run: 2, sprint: 4 },
  12: { jog: 1.2, run: 1.5, sprint: 2 },
};
const BUILD = { run: 5, sprint: 10 };
const DRAIN = { walk: 0, jog: 5, run: 10, sprint: 50 };
export const STAMINA = { max: 500, recover: 10, rested: 250 };

export const freshRun = () => ({ gait: 'walk', stride: 0, stamina: STAMINA.max, tired: false, carry: 0 });

const top = (cls, gait, mult) => (gait === 'walk' ? 1 : Math.max(1, (TOP[cls] ?? TOP[9])[gait] * mult));

// 這一格的速度（一個動作幾格）：跑、衝刺照已經連續跑了幾格（stride）從慢跑加速到全速
export function speedOf(cls, gait, stride, mult = 1) {
  const full = top(cls, gait, mult);
  if (!BUILD[gait]) return full;
  const start = top(cls, 'jog', mult);
  return start + (full - start) * Math.min(1, stride / BUILD[gait]);
}

// 想用 want 走一格：回傳 { gait 實際的步態, speed, run 走完這一格之後的狀態 }。
// run：{ gait 上一格的步態, stride 連續幾格, stamina 體力, tired 累了, carry 生物累積的零頭 }
export function stepWith(run, want, cls, mult = 1) {
  const cur = run ?? freshRun();
  const gait = cur.tired ? 'walk' : want;
  const stride = gait === cur.gait ? cur.stride + 1 : 1;
  const speed = speedOf(cls, gait, stride - 1, mult);
  const stamina =
    gait === 'walk' ? Math.min(STAMINA.max, cur.stamina + STAMINA.recover) : Math.max(0, cur.stamina - DRAIN[gait]);
  const tired = stamina <= 0 || (cur.tired && stamina < STAMINA.rested);
  return { gait, speed, run: { ...cur, gait, stride, stamina, tired } };
}

// 停下、出手：加速重來，體力照走路回一點
export function pause(run) {
  const cur = run ?? freshRun();
  const stamina = Math.min(STAMINA.max, cur.stamina + STAMINA.recover);
  return { ...cur, gait: 'walk', stride: 0, carry: 0, stamina, tired: cur.tired && stamina < STAMINA.rested };
}

// 下一個步態（G 鍵依序換）
export const nextGait = (gait) => GAITS[(GAITS.indexOf(gait) + 1) % GAITS.length];

// 生物的走路快慢等級（物種資料的 moveTicks）
export const gaitClass = (sp) => sp.moveTicks ?? 9;
