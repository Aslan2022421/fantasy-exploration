// 生物的回合逐格播放：戰鬥的結果在紀錄裡一次算完，畫面再照紀錄一步一步演出來——
// 同一次播放裡所有生物一起走（第 n 格畫面每隻都往前一格），出手在牠走到之後才演，
// 所以等多久只看走最遠的那一隻；訊息欄也跟著播到哪一筆才顯示到哪一筆。
// 播放中不接受輸入（busy），但鍵盤與滑鼠可以先叫 skip() 把畫面直接跳到結果

const STEP_MS = 60; // 生物走一格
const HIT_MS = 80; // 出手、倒下停一下

// 從 before（播放前的生物狀態）照紀錄 fromId 之後的每一筆，排出每一格畫面：{ creatures, upTo（訊息顯示到第幾筆）, ms }
// 移動照「這隻生物這次播放走的第幾格」分輪：第 0 輪每隻走自己的第一格，第 1 輪走第二格……
// 出手排在那隻生物已經走了幾格之後（跟紀錄的順序一致），所以慢的還在走時快的已經打完
export function framesFrom(records, before) {
  let cur = before;
  const set = (id, patch) => {
    cur = { ...cur, [id]: { ...cur[id], ...patch } };
  };
  const walks = new Map(); // 每隻生物這次播放要走的格子，照紀錄的順序
  const pauses = []; // 不移動的紀錄：在那隻生物走了幾格之後演
  for (const rec of records) {
    const d = rec.data ?? {};
    if (rec.verb === 'engage')
      for (const f of [...d.foes, ...(d.flee ?? [])]) if (!cur[f.id]) set(f.id, { x: f.x, y: f.y, hp: f.hp });
    if (rec.verb === 'cmove') {
      const list = walks.get(rec.actor) ?? [];
      for (const p of d.path ?? [d.to]) list.push({ rec, at: p });
      walks.set(rec.actor, list);
      continue;
    }
    // 被打的是生物（冒險者打的，或怪物打的；怪物打的那隻可能還在遊蕩、沒進狀態，連位置一起記）。
    // 生命要等演到這一筆才改，不然會提早出現在前面幾格畫面
    const apply =
      rec.verb === 'attack' && rec.target !== 'player'
        ? () =>
            set(rec.target, {
              ...(cur[rec.target] || !d.at ? {} : d.at),
              hp: d.hp,
              ...(d.hp <= 0 ? { dead: true } : {}),
            })
        : null;
    pauses.push({ after: walks.get(rec.actor)?.length ?? 0, rec, apply });
  }

  // 訊息只往前播：同時走時紀錄的順序跟畫面的順序不一樣，已經顯示的訊息不再收回
  const frames = [];
  let upTo = 0;
  const at = (r) => {
    for (const p of pauses) {
      if (p.after !== r) continue;
      p.apply?.();
      upTo = Math.max(upTo, p.rec.id + 1);
      frames.push({ creatures: cur, upTo, ms: p.rec.verb === 'attack' ? HIT_MS : 0 });
    }
  };
  const rounds = Math.max(0, ...[...walks.values()].map((list) => list.length));
  for (let r = 0; r < rounds; r++) {
    at(r);
    for (const [id, list] of walks) {
      const step = list[r];
      if (!step) continue;
      set(id, { x: step.at.x, y: step.at.y });
      upTo = Math.max(upTo, step.rec.id);
    }
    frames.push({ creatures: cur, upTo, ms: STEP_MS });
  }
  at(rounds);
  return frames;
}

// redraw()：重畫；invalidate(ids)：那些生物移動前後佔的格子丟掉畫面快取
export function createPlayback({ game, redraw, invalidate }) {
  let timer = null;
  let upTo = null;
  let shown = {}; // 畫面上現在畫的生物（播放中途的位置）

  // 演到一半跳到結果時，中途那幾格與結果那幾格的畫面快取都要丟掉，不然會留殘影
  function finish() {
    clearTimeout(timer);
    timer = null;
    upTo = null;
    const ids = Object.keys(shown);
    invalidate(ids);
    game.showCreatures(null);
    invalidate(ids);
    shown = {};
    redraw();
  }

  return {
    get busy() {
      return timer !== null;
    },
    // 訊息欄顯示到第幾筆紀錄（不在播放時是 null＝全部）
    get upTo() {
      return upTo;
    },
    // 有生物移動才播；沒有就直接照狀態畫
    play(before, fromId) {
      const records = game.log.all().slice(fromId);
      if (!records.some((r) => r.verb === 'cmove')) return;
      const frames = framesFrom(records, before);
      let i = 0;
      shown = before;
      game.showCreatures(before);
      upTo = fromId;
      const next = () => {
        if (i >= frames.length) return finish();
        const f = frames[i++];
        const changed = Object.keys(f.creatures).filter((id) => f.creatures[id] !== shown[id]);
        invalidate(changed); // 舊位置
        game.showCreatures(f.creatures);
        invalidate(changed); // 新位置
        shown = f.creatures;
        upTo = f.upTo;
        redraw();
        timer = setTimeout(next, f.ms);
      };
      timer = setTimeout(next, 0);
    },
    // 播放中按鍵或點地圖：畫面直接跳到結果，還 play 不存在的話回傳 false
    skip() {
      if (timer === null) return false;
      finish();
      return true;
    },
  };
}
