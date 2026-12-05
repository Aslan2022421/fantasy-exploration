// 測試控制台：把一行字拆成指令、驗證參數、寫成一筆紀錄，回一句結果。說明照 DFHack 的 Command／Usage 排版。
// 純邏輯，不碰畫面也不碰瀏覽器（瀏覽器端由 app/console-url.js 接 window.fe 與 ?cmd=），所以 Node 裡測同一套。
// 會改很多東西的指令要第二次確認：第一次回 { code: 'confirm', token }，10 秒內帶 --yes <token> 再下一次才做

import { RNG } from 'rot-js';
import { diceSeed } from '../core/rng.js';
import { COMMANDS, parseDuration } from './console-cmds.js';
import { levelOf } from './growth.js';
import { classOf } from './hero.js';
import { dayOf } from './rules.js';

export const CONFIRM_MS = 10000;

const byName = new Map(COMMANDS.map((c) => [c.name, c]));

// 空白分隔，雙引號或單引號可以包住有空白的參數
export function tokenize(line) {
  return (String(line ?? '').match(/"[^"]*"|'[^']*'|\S+/g) ?? []).map((t) => (/^["']/.test(t) ? t.slice(1, -1) : t));
}

const fail = (code, message) => ({ ok: false, error: { code, message } });

// 全部指令一行一條；給了名字就印那一條的完整說明（找不到回 unknown）
export function helpText(name) {
  if (name == null) {
    const lines = ['測試控制台（指令名稱、一句說明）', ''];
    for (const c of COMMANDS) lines.push(`  ${c.name.padEnd(11)}${c.summary}`);
    lines.push('', '看一條指令的細節：help <指令>');
    return { ok: true, text: lines.join('\n') };
  }
  const c = byName.get(name);
  if (!c) return fail('unknown', `沒有這條指令：${name}。`);
  return { ok: true, text: c.doc };
}

// game：world/game.js 的遊戲（要 state、world、seed、log、command(entry)，以及採集用的 sourceAt）
export function createConsole({ game, data, now = () => Date.now() }) {
  const pending = new Map(); // token → { key, expires }

  const ctx = {
    data,
    get state() {
      return game.state;
    },
    get world() {
      return game.world;
    },
    sourceAt: (x, y) => game.sourceAt({ x, y }),
    day: () => dayOf(game.state.time),
    help: (name) => helpText(name),
    nameOfSkill: (id) => data.skills[data.skillIndex.get(id)]?.name ?? id,
    inject: (entry) => game.command(entry),
    // 這一筆指令的骰子照「主種子＋紀錄編號」開，寫進紀錄的結果重放時一樣
    dice: (tag) => RNG.clone().setSeed(diceSeed(game.seed, `console:${tag}:${game.log.size}`)),
    // 給經驗兼升級（照 award 的做法：xp 紀錄加上門檻過了就補 levelup）
    xp(amount, reason) {
      const before = game.state.hero.level;
      game.command({ verb: 'xp', data: { gains: [{ amount, reason }] } });
      const level = levelOf(game.state.growth.total);
      if (level > before) {
        const per = classOf(data, game.state.hero.cls).hpPerLevel;
        game.command({ verb: 'levelup', data: { level, hp: per * (level - before) } });
      }
      return { leveled: level > before, level };
    },
  };

  // 確認碼綁住「指令＋參數」，換了參數要重新確認；過期就當沒給
  const keyOf = (name, args) => `${name} ${args.join(' ')}`;
  function issue(key) {
    const token = `c${now().toString(36)}${Math.abs(hash(key)) % 9973}`;
    pending.set(token, { key, expires: now() + CONFIRM_MS });
    if (pending.size > 64) pending.clear();
    return token;
  }
  function accept(token, key) {
    const p = token && pending.get(token);
    if (!p || p.expires < now() || p.key !== key) return false;
    pending.delete(token);
    return true;
  }

  function run(line) {
    const tokens = tokenize(line);
    if (!tokens.length) return fail('usage', '沒有指令；打 help 看有哪些。');
    const [name, ...rest] = tokens;
    const cmd = byName.get(name);
    if (!cmd) return fail('unknown', `沒有這條指令：${name}；打 help 看有哪些。`);
    // --yes <token> 收在參數外面，其餘照原樣交給指令
    const args = [];
    let token = null;
    for (let i = 0; i < rest.length; i++) {
      if (rest[i] === '--yes') token = rest[++i] ?? null;
      else args.push(rest[i]);
    }
    const parsed = cmd.parse(args, ctx);
    if (parsed.error) return { ok: false, error: { ...parsed.error, usage: cmd.usage } };
    const key = keyOf(name, args);
    const why = cmd.confirm?.(parsed.value, ctx);
    if (why && !accept(token, key)) {
      return {
        ok: false,
        error: {
          code: 'confirm',
          message: `${why}（10 秒內用 --yes <token> 再下一次）`,
          token: issue(key),
          usage: cmd.usage,
        },
      };
    }
    const out = cmd.run(parsed.value, ctx) ?? {};
    if (out.error) return { ok: false, error: { ...out.error, usage: cmd.usage } };
    return { ok: true, command: name, text: out.text ?? '完成。' };
  }

  return { run, help: helpText, ctx };
}

// 確認碼用的短雜湊：只需要在這一台瀏覽器裡分辨不同的指令字串
function hash(s) {
  let h = 0;
  for (let i = 0; i < s.length; i++) h = (h * 31 + s.charCodeAt(i)) | 0;
  return h;
}

export { parseDuration };
