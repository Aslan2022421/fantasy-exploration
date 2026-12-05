// 測試控制台寫下的紀錄怎麼改狀態（console.js 先算好結果寫成紀錄，這裡只照紀錄套，重放時不再擲骰）。
// 認得的動詞：setstat（設技能與屬性）、teleport（傳送）、spawn（生成生物）、chest（放寶箱）、
// openchest（打開控制台的寶箱）、wait（跳時間）；不是這些回傳 null，交給後面的 apply 認

export function applyConsole(state, rec) {
  const d = rec.data ?? {};
  switch (rec.verb) {
    case 'setstat': {
      const hero = { ...state.hero };
      if (d.attrs) hero.attrs = d.attrs;
      if (d.skills) hero.skills = d.skills;
      if (d.xpIn) hero.xpIn = d.xpIn;
      return { ...state, hero };
    }
    case 'teleport':
      return { ...state, player: { ...d.to } };
    case 'spawn':
      // 同名的不重複加（同一筆重放兩次結果一樣）
      return { ...state, spawned: { ...state.spawned, ...Object.fromEntries(d.spawned.map((s) => [s.id, s])) } };
    case 'chest':
      return {
        ...state,
        chests: { ...state.chests, [d.key]: { x: d.x, y: d.y, got: d.got, item: d.item, opened: false } },
      };
    case 'openchest': {
      const bag = { ...state.bag };
      const stock = { ...state.stock };
      for (const [m, n] of Object.entries(d.got ?? {})) {
        bag[m] = (bag[m] ?? 0) + n;
        stock[m] = (stock[m] ?? 0) + n;
      }
      const hero = d.item ? { ...state.hero, items: [...state.hero.items, d.item] } : state.hero;
      const chests = { ...state.chests, [d.key]: { ...state.chests[d.key], opened: true } };
      return { ...state, bag, stock, hero, chests, time: rec.time + d.duration };
    }
    case 'wait':
      return { ...state, time: rec.time + d.duration };
    default:
      return null;
  }
}
