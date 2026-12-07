// 聚落跟著冒險者的動作變（見 design/PLAN.md「聚落」）：
// - 採光一處來源前後，附近聚落的經濟標籤變了就各記一筆（不改狀態，訊息欄寫一行）
// - 跟村民說話：要貼著，記一筆（不花時間、不改狀態），寫下聽到哪幾則傳聞
// - 雜貨鋪：買、賣（第一批）；談價（交涉）與表演換錢、累積好感度（第二批）
// 人口只在據點的對抗裡變（nest-watch.js）

import { createQuest } from './quest.js';
import {
  clampRegard,
  haggleChance,
  haggleOff,
  hagglesToday,
  PERFORM,
  performedToday,
  performIncome,
  performRegard,
  regardOf,
} from './regard.js';
import { dayOf } from './rules.js';
import { ECON_TAGS, SETTLE } from './settlements.js';
import { shopAccess } from './shopkeeper.js';
import { planBuy, planSell } from './trade.js';

// env：{ world, state()（現在的狀態）, record(entry), news(聚落, 村民 id) 這個人現在會講的傳聞, dice() 談價的骰子 }
export function createSettleWatch(env) {
  const { world, data } = env;
  // 冒險者現在站的那座聚落（不在聚落裡回 null）
  const settleHere = () => {
    const p = env.state().player;
    return world.cell?.(p.x, p.y)?.settle?.settle ?? null;
  };
  // 委託（quest.js）：店主給、限期回店領；村民在田裡或攤位給小委託
  const quest = createQuest({ world, data, state: env.state, record: env.record });
  // 買賣、談價只能找店主：打烊或離店太遠就拒絕（理由給視窗與訊息欄）
  const shopRefused = () => {
    const access = shopAccess(world, data, env.state());
    return access.canTrade ? null : { refused: access.reason ?? 'shop' };
  };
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
      const rec = env.record({
        verb: 'talk',
        target: { ...v.member },
        data: { npc: id, name: v.villager.name, settle: v.settle.id, settleName: v.settle.name, heard },
        cause,
      });
      // 跟村民小委託的收件人說到話：當場結清、對方給謝禮（quest.js）
      return quest.deliver(id) ?? rec;
    },
    // 買賣：玩家要站在聚落裡才能交易；kind 是 'buy' 或 'sell'，item 是材料 id 或 stockOf 的 entry
    trade(kind, item, cause) {
      const settle = settleHere();
      if (!settle) return null;
      const refused = shopRefused();
      if (refused) return refused;
      const plan =
        kind === 'buy' ? planBuy(data, env.state(), item, settle.id) : planSell(data, env.state(), item, settle.id);
      return env.record({
        verb: 'trade',
        data: { kind, settle: settle.id, settleName: settle.name, ...plan },
        cause,
      });
    },
    // 談價（交涉）：一天可以談好幾次，但同一天每多一次難度 +2；談成買價便宜 10%（14 級起 25%），
    // 好感度成功 +1、失敗 −1。折扣記在 state.haggle，跟好感度的折扣取高的那一項
    haggle(cause) {
      const settle = settleHere();
      if (!settle) return null;
      const refused = shopRefused();
      if (refused) return refused;
      const state = env.state();
      const day = dayOf(state.time);
      const chance = haggleChance(state, settle.id, day);
      const roll = env.dice().getUniformInt(1, 100);
      const ok = roll <= chance;
      const n = hagglesToday(state, settle.id, day) + 1;
      const off = ok ? haggleOff(state) : (state.haggle?.[settle.id]?.off ?? 0);
      const regard = { ...state.regard, [settle.id]: clampRegard(regardOf(state, settle.id) + (ok ? 1 : -1)) };
      return env.record({
        verb: 'haggle',
        target: { ...settle.plaza },
        data: {
          settle: settle.id,
          settleName: settle.name,
          chance,
          roll,
          ok,
          off,
          n,
          day,
          regard,
          regardNow: regard[settle.id],
        },
        cause,
      });
    },
    // 表演：一天在同一座聚落一次，花半小時；拿到錢、每 5 級好感度 +1
    quest,
    perform(cause) {
      const settle = settleHere();
      if (!settle) return null;
      const state = env.state();
      const day = dayOf(state.time);
      if (performedToday(state, settle.id, day)) return { refused: 'performed' };
      const income = performIncome(state, settle.kind);
      const gain = performRegard(state.hero?.skills?.performance ?? 0);
      const regard = { ...state.regard, [settle.id]: clampRegard(regardOf(state, settle.id) + gain) };
      return env.record({
        verb: 'perform',
        target: { ...settle.plaza },
        data: {
          settle: settle.id,
          settleName: settle.name,
          income,
          money: (state.money ?? 0) + income,
          gain,
          regard,
          regardNow: regard[settle.id],
          day,
          duration: PERFORM.ticks,
        },
        cause,
      });
    },
  };
}
