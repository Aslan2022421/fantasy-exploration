// 委託（聚落）：店主給「清掉附近某個據點」或「送口信到另一座聚落」，限期內回同一間店領錢與好感。
// 只存現在的這一筆（state.quest）與各店完成的次數（state.quests）；目標、報酬由「種子＋店家＋第幾天＋完成次數」算出來，
// 不另外存清單。清據點看據點現在的人口，送口信看有沒有走進目標聚落（questdone）。

import { hash01 } from './noise.js';
import { clampRegard, regardOf } from './regard.js';
import { dayOf, TICKS_PER_DAY } from './rules.js';
import { shopAccess } from './shopkeeper.js';
import { errandAccess } from './villager-quest.js';

export const QUEST = {
  nestRadius: 160, // 附近這麼多格內的據點可以當目標
  settleRadius: 320, // 送口信可以送到這麼多格內的聚落（聚落彼此隔得遠）
  picks: 4, // 從最近的幾個裡挑
  clear: { days: 3, regard: 2 }, // 期限幾天、好感度加多少（暫定）
  deliver: { days: 2, regard: 1 },
  clearShare: 0.6, // 附近有據點也有聚落時，六成給清據點
};

// 一筆委託在做什麼（視窗與訊息欄共用）
export function questWhat(q) {
  if (q.kind === 'deliver') return `把口信送到${q.targetName}`;
  if (q.kind === 'errand') return `把${q.what}帶給${q.targetName}`;
  return `清掉${q.targetName}的怪物`;
}

const center = (n) => ({ x: n.x0 + n.w / 2, y: n.y0 + n.h / 2 });
const far = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
const byDistance = (c) => (a, b) => far(center(a), c) - far(center(b), c);
const pickOne = (list, r) => list[Math.min(list.length - 1, Math.floor(r * list.length))];

// 這座聚落的店主現在會給的委託；沒有店、附近沒有目標回 null
export function offerOf(world, data, s, state) {
  if (!s.layout.shops?.length) return null;
  const done = state.quests?.[s.id] ?? 0;
  const roll = hash01(world.seed, s.x0, s.y0, 9500 + dayOf(state.time) * 7 + done * 13);
  const c = s.plaza;
  const nests = world
    .nestsNear(c.x, c.y, QUEST.nestRadius)
    .filter((n) => (world.nestState(n.id).pop ?? 0) > 0)
    .sort(byDistance(c))
    .slice(0, QUEST.picks);
  const settles = world
    .settlesNear(c.x, c.y, QUEST.settleRadius)
    .filter((o) => o.id !== s.id)
    .sort(byDistance(c))
    .slice(0, QUEST.picks);
  const kind =
    nests.length && (!settles.length || roll < QUEST.clearShare)
      ? 'clear'
      : settles.length
        ? 'deliver'
        : nests.length
          ? 'clear'
          : null;
  if (!kind) return null;
  const r = hash01(world.seed, s.x0, s.y0, 9520 + done * 11 + dayOf(state.time));
  if (kind === 'clear') {
    const n = pickOne(nests, r);
    const def = data.nests[n.kind];
    const d = far(center(n), c);
    return {
      kind,
      settle: s.id,
      settleName: s.name,
      target: n.id,
      targetName: def?.name ?? '據點',
      due: state.time + QUEST.clear.days * TICKS_PER_DAY,
      reward: 25 + Math.round((def?.popMax ?? 20) / 10) + Math.round(d / 20),
      regard: QUEST.clear.regard,
      done: false,
    };
  }
  const t = pickOne(settles, r);
  return {
    kind,
    settle: s.id,
    settleName: s.name,
    target: t.id,
    targetName: t.name,
    due: state.time + QUEST.deliver.days * TICKS_PER_DAY,
    reward: 15 + Math.round(far({ x: t.x0 + t.w / 2, y: t.y0 + t.h / 2 }, c) / 20),
    regard: QUEST.deliver.regard,
    done: false,
  };
}

// 委託的目標達成了嗎：清據點看有沒有清光的紀錄（clearAt；人口是隱藏人口，清光後不一定變成 0），送口信看 done；
// 村民小委託送到就當場結清，不會停在「已完成、待領取」
export function questMet(world, q) {
  if (!q) return false;
  if (q.kind === 'deliver') return !!q.done;
  if (q.kind === 'errand') return !!q.done;
  const n = world.nestById(q.target);
  if (!n) return false;
  const st = world.nestState(q.target);
  return st.clearedAt != null || st.pop <= 0;
}

// 現在這個人能不能跟給委託的店主說話：在店裡（或貼著店主）而且店開著
export function questAccess(world, data, state, q) {
  const access = shopAccess(world, data, state);
  return q && access.canTrade && access.settle?.id === q.settle ? access : null;
}

// env：{ world, data, state(), record(entry) }；動作都寫紀錄，UI 只負責問與顯示
export function createQuest(env) {
  const { world, data } = env;
  const active = () => env.state().quest ?? null;
  // 過了期限就記一筆失敗、清掉委託（開視窗或領取時看）
  function expire() {
    const q = active();
    if (!q || env.state().time <= q.due) return null;
    return env.record({ verb: 'questfail', data: { settle: q.settle, kind: q.kind, target: q.target } });
  }
  return {
    get active() {
      return active();
    },
    offer() {
      // 站在田裡或攤位旁時，村民的小委託優先於店主的委託
      const errand = errandAccess(world, data, env.state());
      if (errand) return errand.offer;
      const access = shopAccess(world, data, env.state());
      if (!access.canTrade) return null;
      return offerOf(world, data, access.settle, env.state());
    },
    // 接下現在這一筆（村民小委託或店主的）；已經有一筆、沒有委託、不在給委託的人旁邊都回 { refused }
    take() {
      if (active()) return { refused: 'active' };
      const errand = errandAccess(world, data, env.state());
      const access = shopAccess(world, data, env.state());
      const q = errand ? errand.offer : access.canTrade ? offerOf(world, data, access.settle, env.state()) : null;
      if (!q) {
        if (errand) return { refused: 'none' };
        if (!access.settle) return { refused: 'giver' };
        if (!access.open) return { refused: 'closed' };
        return { refused: access.canTrade ? 'none' : 'giver' };
      }
      const rec = env.record({ verb: 'questtake', data: { quest: q } });
      return { rec, quest: q };
    },
    check() {
      return expire();
    },
    met() {
      return questMet(world, active());
    },
    // 回原店領錢與好感；期限過了、沒完成、不在店裡都回 { refused }
    claim() {
      if (expire()) return { refused: 'expired' };
      const q = active();
      if (!q) return { refused: 'none' };
      if (q.kind === 'errand') return { refused: 'errand' };
      const access = questAccess(world, data, env.state(), q);
      if (!access) {
        const here = shopAccess(world, data, env.state());
        return { refused: !here.settle ? 'giver' : !here.open ? 'closed' : 'giver' };
      }
      if (!questMet(world, q)) return { refused: 'unmet' };
      const regard = { ...env.state().regard, [q.settle]: clampRegard(regardOf(env.state(), q.settle) + q.regard) };
      const rec = env.record({
        verb: 'questclaim',
        data: { settle: q.settle, kind: q.kind, target: q.target, reward: q.reward, regard },
      });
      return { rec, quest: q };
    },
    // 村民小委託：跟收件人說到話就結清，由對方給謝禮（不另記完成狀態）
    deliver(id) {
      if (expire()) return null;
      const q = active();
      if (q?.kind !== 'errand' || q.done || q.target !== id) return null;
      const regard = { ...env.state().regard, [q.settle]: clampRegard(regardOf(env.state(), q.settle) + q.regard) };
      return env.record({
        verb: 'questclaim',
        data: {
          settle: q.settle,
          kind: q.kind,
          target: q.target,
          giver: q.giver,
          reward: q.reward,
          regard,
          count: false, // 村民小委託不算店主那一筆
        },
      });
    },
    // 走進送口信的目標聚落：記一筆（不花時間）；清據點不用記，領的時候看人口
    arrive(to) {
      const q = active();
      if (q?.kind !== 'deliver' || q.done) return null;
      const at = world.settleAt?.(to.x, to.y);
      if (!at?.inside || at.settle.id !== q.target) return null;
      return env.record({ verb: 'questdone', data: { settle: q.target, quest: q.target } });
    },
  };
}

// 紀錄 → 狀態；不是委託的動詞回 null（game-state.js 接著往下試）
export function applyQuest(state, rec) {
  switch (rec.verb) {
    case 'questtake':
      return { ...state, quest: rec.data.quest };
    case 'questdone':
      return state.quest ? { ...state, quest: { ...state.quest, done: true } } : null;
    case 'questclaim': {
      const d = rec.data;
      return {
        ...state,
        quest: null,
        money: (state.money ?? 0) + d.reward,
        regard: d.regard,
        quests: d.count === false ? state.quests : { ...state.quests, [d.settle]: (state.quests?.[d.settle] ?? 0) + 1 },
      };
    }
    case 'questfail':
      return state.quest ? { ...state, quest: null } : null;
    default:
      return null;
  }
}
