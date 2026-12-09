// 自動走：照一條路線每隔一拍走一步，走完的下一拍才做「走到之後的事」（採集、攻擊、說話…）。
// 每一步都經 act 走冒險者的回合（輪到才動、寫紀錄）；擋住、生物撲上來或被打斷就停

import { stepDirection } from '../world/path.js';

const STEP_MS = 70; // 自動走每一步間隔

// act(fn)：做一個花時間的動作（actions.js），回傳紀錄或 null；note(fn)：做一件不花時間的事並存檔；
// busy()：生物的回合還在播放
export function createWalker({ game, turns, act, note, busy, player, redraw }) {
  let steps = []; // 剩下的路線
  let plan = null; // 這次自動走是哪一筆「決定」引起的
  let timer = null;
  let onArrive = null; // 走到了之後要做的事

  function stop() {
    clearInterval(timer);
    timer = null;
    steps = [];
    plan = null;
    onArrive = null;
  }

  // retarget()：目標會移動時（生物、村民）每一步前照牠現在的位置重算剩下的路；回傳 null＝目標不見或走不到，停下
  function walk(route, to, arrive = null, retarget = null) {
    stop();
    note(() => {
      plan = game.plan(to, route.length).id;
    });
    steps = route.slice();
    onArrive = arrive;
    // 每一拍走一步；走完的下一拍（又輪到冒險者時）才做走到之後的事
    timer = setInterval(() => {
      if (!turns.playersTurn || busy()) return; // 還沒輪到或還在播放，下一拍再走
      if (retarget) {
        const now = retarget();
        if (now === null) {
          stop();
          redraw();
          return;
        }
        steps = now;
      }
      if (!steps.length) {
        const then = onArrive;
        const cause = plan;
        stop();
        then?.(cause);
      } else {
        const fighting = !!game.state.combat;
        const cause = plan;
        const rec = act(() => game.move(stepDirection(player(), steps[0]), cause));
        if (rec) {
          steps.shift();
          if (!fighting && game.state.combat) stop(); // 生物撲上來了
        } else {
          note(() => game.blocked(cause));
          stop();
        }
      }
      redraw();
    }, STEP_MS);
  }

  return {
    stop,
    walk,
    get steps() {
      return steps;
    },
  };
}
