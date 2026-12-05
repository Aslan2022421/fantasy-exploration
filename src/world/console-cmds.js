// 測試控制台的七條指令：說明（照 DFHack 的 Command／Usage 排版）、參數驗證、執行。
// 執行只把結果寫成一筆紀錄（ctx.inject），狀態由 console-apply.js 照紀錄套；這裡不碰畫面、不碰瀏覽器，
// 所以 Node 裡可以用同一套指令測。數字都是暫定：等級上限照 STAT_CAP、一次生成 10 隻、一次跳 30 天

import { chestKey } from './console-chest.js';
import { foeStats } from './foes.js';
import { STAT_CAP } from './growth.js';
import { clockOf, TICKS_PER_DAY, TICKS_PER_HOUR } from './rules.js';

const ATTRS = ['str', 'dex', 'int', 'per', 'wil', 'cha'];
const ATTR_NAMES = { str: '力量', dex: '敏捷', int: '智力', per: '感知', wil: '意志', cha: '魅力' };
const MAX_XP = 100000;
const MAX_SPAWN = 10;
const MAX_DIST = 10;
const CONFIRM_XP = 10000;
const CONFIRM_SPAWN = 5;
const MAX_WAIT = TICKS_PER_DAY * 30;
const MINUTE = TICKS_PER_HOUR / 60;

const err = (code, message) => ({ error: { code, message } });
const int = (token, name, lo, hi) => {
  if (token == null) return err('usage', `少了${name}。`);
  if (!/^-?\d+$/.test(token)) return err('usage', `${name}要是整數，收到「${token}」。`);
  const n = Number(token);
  if (n < lo || n > hi) return err('range', `${name}要在 ${lo}～${hi} 之間，收到 ${n}。`);
  return { n };
};
const num = (token, fallback, name, lo, hi) => (token == null ? { n: fallback } : int(token, name, lo, hi));

// 離冒險者剛好 dist 格的那一圈裡，能站的格子：可以走、沒有生物。（起點在聚落廣場，若再排除聚落就沒地方放，
// 所以不排除聚落與據點的圖樣）
function freeRing(ctx, dist) {
  const { player } = ctx.state;
  const out = [];
  for (let dy = -dist; dy <= dist; dy++)
    for (let dx = -dist; dx <= dist; dx++) {
      if (Math.max(Math.abs(dx), Math.abs(dy)) !== dist) continue;
      const x = player.x + dx;
      const y = player.y + dy;
      if (!ctx.world.inside(x, y) || !ctx.world.groundPassable(x, y)) continue;
      if (ctx.world.creatureAt(x, y)) continue;
      out.push({ x, y });
    }
  return out.sort((a, b) => a.y - b.y || a.x - b.x);
}

// 從 dist 格開始一圈一圈往外找，湊到 count 格空地
function freeCells(ctx, dist, count) {
  const out = [];
  for (let d = dist; d <= MAX_DIST + 2 && out.length < count; d++) out.push(...freeRing(ctx, d));
  return out.slice(0, count);
}

function nextSpawnId(ctx) {
  let max = 0;
  for (const id of Object.keys(ctx.state.spawned)) {
    const n = Number(id.split(':')[1]);
    if (Number.isFinite(n) && n > max) max = n;
  }
  return max + 1;
}

// 寶箱內容照據點寶箱的抽法抽一次（拿第一份有寶箱表的據點種類），抽到什麼寫進紀錄
function rollLoot(ctx) {
  const defs = Object.values(ctx.data.nests).filter((d) => d.chest?.length);
  const def = defs[0];
  const dice = ctx.dice('chest');
  const roll = dice.getUniformInt(1, 12);
  const row = def.chest.find((r) => roll <= r.upTo) ?? def.chest[def.chest.length - 1];
  const option = row.options[dice.getUniformInt(0, row.options.length - 1)];
  if (option.item) return { got: {}, item: option.item };
  const wood = Object.values(ctx.data.materials).find((m) => m.category === 'wood')?.id;
  const material = option.wood ? wood : option.material;
  return { got: { [material]: dice.getUniformInt(option.count[0], option.count[1]) }, item: null };
}

// 跳時間的參數：「+30m」「+6h」「+3d」或「09:00」→ 幾刻
export function parseDuration(token, now) {
  if (token == null) return err('usage', '少了要跳多久。');
  const rel = /^\+?(\d+)([mhd])$/.exec(token);
  if (rel) {
    const n = Number(rel[1]);
    if (!n) return err('range', '要跳的時間要大於 0。');
    const ticks = n * { m: MINUTE, h: TICKS_PER_HOUR, d: TICKS_PER_DAY }[rel[2]];
    return ticks > MAX_WAIT ? err('range', `一次最多跳 30 天，收到 ${token}。`) : { n: ticks };
  }
  const abs = /^(\d{1,2}):(\d{2})$/.exec(token);
  if (!abs) return err('usage', '時間寫成 +3d、+6h、+30m 或 09:00。');
  const h = Number(abs[1]);
  const m = Number(abs[2]);
  if (h > 23 || m > 59) return err('range', `沒有這個時間：${token}。`);
  const [nh, nm] = clockOf(now).split(':').map(Number);
  const delta = (((h * 60 + m - (nh * 60 + nm)) % 1440) + 1440) % 1440 || 1440;
  const ticks = delta * MINUTE;
  return ticks > MAX_WAIT ? err('range', '一次最多跳 30 天。') : { n: ticks };
}

const trimmed = (args) => args.join(' ').replace(/^["']|["']$/g, '');

export const COMMANDS = [
  {
    name: 'help',
    summary: '列出指令，或看一條指令的用法。',
    usage: 'help [指令]',
    doc: 'help\n====\nCommand: "help"\n列出所有指令與一句說明；給了指令名就印那一條的完整說明。\n\nUsage\n   help [指令]',
    parse(args) {
      return { value: args[0] ?? null };
    },
    run(value, ctx) {
      return ctx.help(value);
    },
  },
  {
    name: 'adv-xp',
    summary: '給冒險者經驗（會照門檻升級）。',
    usage: 'adv-xp <數量> [理由]',
    doc: 'adv-xp\n======\nCommand: "adv-xp"\n給冒險者經驗，升級照一般的門檻與每級生命。給超過 10000 要第二次確認。\n\nUsage\n   adv-xp <數量> [理由]\n\nOptions\n   <數量>   1～100000 的整數\n   [理由]   寫進訊息欄與經驗紀錄，預設「測試控制台」',
    parse(args) {
      const a = int(args[0], '數量', 1, MAX_XP);
      if (a.error) return a;
      const reason = args.length > 1 ? trimmed(args.slice(1)) : '測試控制台';
      return { value: { amount: a.n, reason } };
    },
    confirm: (v) => (v.amount > CONFIRM_XP ? `一次給 ${v.amount} 經驗會直接跳很多級，確定嗎？` : null),
    run(v, ctx) {
      const rec = ctx.xp(v.amount, v.reason);
      return { text: `經驗 +${v.amount}（${v.reason}）${rec.leveled ? `，升到 ${rec.level} 級` : ''}。` };
    },
  },
  {
    name: 'adv-skill',
    summary: '把一項技能設成指定等級。',
    usage: 'adv-skill <技能 id> <0-20>',
    doc: 'adv-skill\n=========\nCommand: "adv-skill"\n把一項技能直接設成指定等級（0～20），不扣經驗，這一級投進去的經驗歸零。\n技能 id 見 data/skill/skills.json，例如 precision、tracking、craft。\n\nUsage\n   adv-skill <技能 id> <0-20>',
    parse(args, ctx) {
      const id = args[0];
      if (!id) return err('usage', '少了技能 id。');
      if (!ctx.data.skillIndex.has(id)) return err('unknown', `沒有這項技能：${id}。`);
      const a = int(args[1], '等級', 0, STAT_CAP);
      return a.error ? a : { value: { id, level: a.n } };
    },
    run(v, ctx) {
      const hero = ctx.state.hero;
      ctx.inject({
        verb: 'setstat',
        data: {
          kind: 'skill',
          id: v.id,
          skills: { ...hero.skills, [v.id]: v.level },
          xpIn: { ...(hero.xpIn ?? {}), [`skill:${v.id}`]: 0 },
        },
      });
      return { text: `${ctx.nameOfSkill(v.id)}設為 ${v.level} 級。` };
    },
  },
  {
    name: 'adv-attr',
    summary: '把一項屬性設成指定數值。',
    usage: 'adv-attr <屬性> <1-20>',
    doc: 'adv-attr\n========\nCommand: "adv-attr"\n把一項屬性直接設成指定數值（1～20），戰鬥數字照一般的公式重算。\n屬性寫 str（力量）、dex（敏捷）、int（智力）、per（感知）、wil（意志）、cha（魅力）。\n\nUsage\n   adv-attr <屬性> <1-20>',
    parse(args, ctx) {
      const id = args[0];
      if (!ATTRS.includes(id)) return err('unknown', `沒有這項屬性：${id ?? '（沒給）'}。`);
      if (!ctx.state.hero?.attrs?.[id]) return err('state', '冒險者沒有這項屬性。');
      const a = int(args[1], '數值', 1, STAT_CAP);
      return a.error ? a : { value: { id, value: a.n } };
    },
    run(v, ctx) {
      const hero = ctx.state.hero;
      ctx.inject({
        verb: 'setstat',
        data: {
          kind: 'attr',
          id: v.id,
          attrs: { ...hero.attrs, [v.id]: v.value },
          xpIn: { ...(hero.xpIn ?? {}), [`attr:${v.id}`]: 0 },
        },
      });
      return { text: `${ATTR_NAMES[v.id]}設為 ${v.value}（修正值跟著重算）。` };
    },
  },
  {
    name: 'adv-tp',
    summary: '把冒險者傳送到座標或據點。',
    usage: 'adv-tp <x> <y>｜adv-tp nest <據點 id>',
    doc: 'adv-tp\n======\nCommand: "adv-tp"\n把冒險者傳送到 (x, y)，或傳到某個據點的中心。目標要能站、不能有生物、戰鬥中不能傳。\n傳送不給經驗（不算走進這一區）。\n\nUsage\n   adv-tp <x> <y>\n   adv-tp nest <據點 id>\n\nOptions\n   <x> <y>   世界座標（整數）\n   nest      據點 id，例如 nest 12',
    parse(args, ctx) {
      let to = null;
      if (args[0] === 'nest') {
        const n = ctx.world.nestById?.(args[1]);
        if (!n) return err('unknown', `沒有這個據點：${args[1] ?? '（沒給）'}。`);
        to = { x: n.x0 + (n.w >> 1), y: n.y0 + (n.h >> 1) };
      } else {
        const x = int(args[0], 'x', 0, ctx.world.width - 1);
        if (x.error) return x;
        const y = int(args[1], 'y', 0, ctx.world.height - 1);
        if (y.error) return y;
        to = { x: x.n, y: y.n };
      }
      if (!ctx.world.inside(to.x, to.y)) return err('range', `(${to.x}, ${to.y}) 在世界外。`);
      if (!ctx.world.groundPassable(to.x, to.y)) return err('state', `(${to.x}, ${to.y}) 站不了。`);
      if (ctx.world.creatureAt(to.x, to.y)) return err('state', `(${to.x}, ${to.y}) 有生物站在那裡。`);
      return { value: to };
    },
    run(to, ctx) {
      const from = ctx.state.player;
      ctx.inject({ verb: 'teleport', data: { from, to } });
      return { text: `從 (${from.x}, ${from.y}) 傳送到 (${to.x}, ${to.y})。` };
    },
  },
  {
    name: 'adv-spawn',
    summary: '在冒險者附近生成一群生物。',
    usage: 'adv-spawn <物種 id> [數量=1] [距離=3]',
    doc: 'adv-spawn\n=========\nCommand: "adv-spawn"\n在離冒險者指定距離的圈圈裡找可以站、沒有生物的空地，生成指定數量的生物。\n生成的生物不屬於任何一群，不會遊蕩、倒下後也不會重生（重新生成請再下一次指令）。數量超過 5 要第二次確認。\n物種 id 見 data/species/：deer、wolf、goblin、troll。\n\nUsage\n   adv-spawn <物種 id> [數量=1] [距離=3]\n\nOptions\n   <數量>   1～10\n   [距離]   1～10 格',
    parse(args, ctx) {
      const id = args[0];
      if (!id) return err('usage', '少了物種 id。');
      if (!ctx.data.speciesIndex.has(id)) return err('unknown', `沒有這個物種：${id}。`);
      const c = num(args[1], 1, '數量', 1, MAX_SPAWN);
      if (c.error) return c;
      const d = num(args[2], 3, '距離', 1, MAX_DIST);
      if (d.error) return d;
      return { value: { id, count: c.n, dist: d.n } };
    },
    confirm: (v) => (v.count > CONFIRM_SPAWN ? `一次生成 ${v.count} 隻，確定嗎？` : null),
    run(v, ctx) {
      const cells = freeCells(ctx, v.dist, v.count);
      if (!cells.length) return { error: { code: 'state', message: `離 ${v.dist} 格內沒有可以站的地方。` } };
      const sp = ctx.data.species[ctx.data.speciesIndex.get(v.id)];
      const hp = foeStats(sp).hp;
      let id = nextSpawnId(ctx);
      const spawned = cells.map((c) => ({ id: `spawn:${id++}`, species: v.id, x: c.x, y: c.y, hp, dead: false }));
      ctx.inject({ verb: 'spawn', data: { spawned } });
      const at = cells.map((c) => `(${c.x}, ${c.y})`).join('、');
      return { text: `生成 ${spawned.length} 隻${sp.name}：${at}。` };
    },
  },
  {
    name: 'adv-chest',
    summary: '在冒險者旁邊放一個寶箱。',
    usage: 'adv-chest [距離=1]',
    doc: 'adv-chest\n=========\nCommand: "adv-chest"\n在離冒險者指定距離的空地放一個寶箱，內容照據點寶箱的抽法抽一次（抽到什麼寫進紀錄）。\n寶箱用 Q 打開，跟據點寶箱一樣要貼著、不在戰鬥中。\n\nUsage\n   adv-chest [距離=1]\n\nOptions\n   [距離]   1～10 格',
    parse(args, ctx) {
      const d = num(args[0], 1, '距離', 1, MAX_DIST);
      if (d.error) return d;
      if (ctx.state.combat) return err('state', '戰鬥中不能放寶箱。');
      return { value: { dist: d.n } };
    },
    run(v, ctx) {
      const cells = freeCells(ctx, v.dist, 8).filter(
        (c) => !ctx.state.chests[chestKey(c.x, c.y)] && !ctx.sourceAt(c.x, c.y),
      );
      if (!cells.length) return { error: { code: 'state', message: `離 ${v.dist} 格內沒有可以放寶箱的空地。` } };
      const [at] = cells;
      const loot = rollLoot(ctx);
      ctx.inject({ verb: 'chest', data: { key: chestKey(at.x, at.y), x: at.x, y: at.y, ...loot } });
      return { text: `在 (${at.x}, ${at.y}) 放了一個寶箱。` };
    },
  },
  {
    name: 'adv-time',
    summary: '把時間往前跳（分鐘、小時、天、或跳到某個時刻）。',
    usage: 'adv-time <+30m｜+6h｜+3d｜09:00>',
    doc: 'adv-time\n========\nCommand: "adv-time"\n把時間往前跳，不能往回；戰鬥中不能跳；一次最多 30 天，超過 1 天要第二次確認。\n只推時間（生物的再生、據點的重生照時間算），不會讓生物走動或出手。\n\nUsage\n   adv-time <+30m｜+6h｜+3d｜09:00>\n\nOptions\n   +30m   幾分鐘\n   +6h    幾小時\n   +3d    幾天\n   09:00  今天的這個時刻（已經過了就跳到明天）',
    parse(args, ctx) {
      if (ctx.state.combat) return err('state', '戰鬥中不能跳時間。');
      const d = parseDuration(args[0], ctx.state.time);
      return d.error ? d : { value: { duration: d.n } };
    },
    confirm: (v) =>
      v.duration > TICKS_PER_DAY
        ? `跳 ${Math.round(v.duration / TICKS_PER_DAY)} 天，據點與再生都會往前推，確定嗎？`
        : null,
    run(v, ctx) {
      ctx.inject({ verb: 'wait', data: { duration: v.duration } });
      const mins = Math.round(v.duration / MINUTE);
      const text =
        mins >= 1440 ? `${Math.round(mins / 1440)} 天` : mins >= 60 ? `${Math.round(mins / 60)} 小時` : `${mins} 分鐘`;
      return { text: `時間往前跳 ${text}，現在是第 ${ctx.day() + 1} 天 ${clockOf(ctx.state.time)}。` };
    },
  },
];

export { ATTR_NAMES, ATTRS, MAX_WAIT };
