// 聚落跟著冒險者的動作變（見 design/PLAN.md「聚落」）：
// - 採光一處來源前後，附近聚落的經濟標籤變了就各記一筆（不改狀態，訊息欄寫一行）
// - 跟村民說話：要貼著，記一筆（不花時間、不改狀態），寫下聽到哪幾則傳聞
// 人口只在據點的對抗裡變（nest-watch.js）

import { ECON_TAGS, SETTLE } from './settlements.js';
import { planBuy, planSell } from './trade.js';

// env：{ world, state()（現在的狀態）, record(entry), news(聚落, 村民 id) 這個人現在會講的傳聞 }
export function createSettleWatch(env) {
  const { world, data } = env;
  return {
    // 採集之前：附近聚落現在的經濟標籤
    econBefore(at) {
      return world
        .settlesNear(at.x, at.y, SETTLE.sources + 1)
        .map((s) => ({ s, tag: world.settleEcon(s, env.state().cells).tag }));
    },
    // 採集之後：跟之前比，變了的記一筆
    econAfter(before, cause) {
      for (const { s, tag } of before) {
        const now = world.settleEcon(s, env.state().cells).tag;
        if (now === tag) continue;
        env.record({
          verb: 'settletag',
          target: { ...s.plaza },
          data: { settle: s.id, name: s.name, what: 'econ', from: ECON_TAGS[tag], to: ECON_TAGS[now] },
          cause,
        });
      }
    },
    talk(id, cause) {
      const v = world.npcById(id);
      const p = env.state().player;
      if (!v || Math.max(Math.abs(v.member.x - p.x), Math.abs(v.member.y - p.y)) > 1) return null;
      // heard：這次聽到的傳聞（事件的紀錄編號），地圖照這個標出聽過的地方
      const heard = (env.news?.(v.settle, id) ?? []).map((n) => n.id);
      return env.record({
        verb: 'talk',
        target: { ...v.member },
        data: { npc: id, name: v.villager.name, settle: v.settle.id, settleName: v.settle.name, heard },
        cause,
      });
    },
    // 買賣：玩家要站在聚落裡才能交易；kind 是 'buy' 或 'sell'，item 是材料 id 或 stockOf 的 entry
    trade(kind, item, cause) {
      const p = env.state().player;
      const at = world.cell?.(p.x, p.y)?.settle ?? null;
      if (!at?.settle) return null;
      const settle = at.settle;
      const plan = kind === 'buy' ? planBuy(data, env.state(), item) : planSell(data, env.state(), item);
      if (plan.refused)
        return env.record({
          verb: 'trade',
          data: { kind, settle: settle.id, settleName: settle.name, ...plan },
          cause,
        });
      // refused 的 plan 仍帶 refused 欄位；上一行會把 refused 寫進紀錄？apply 不處理 refused → 安全
      return env.record({ verb: 'trade', data: { kind, settle: settle.id, settleName: settle.name, ...plan }, cause });
    },
  };
}
