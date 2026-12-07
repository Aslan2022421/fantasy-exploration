// 把紀錄寫成給玩家看的一行字。連續、同方向、同起因的移動併成一行；戰鬥的在 describe-fight.js

import { DATA } from '../data/load.js';
import { describeCraft } from './describe-craft.js';
import { describeFight } from './describe-fight.js';
import { describeNest } from './describe-nest.js';
import { trainCost, xpText } from './growth.js';

const UNITS = { mineral: '塊', wood: '段', plant: '株', animal: '份' };

// 採集：「挖金屬礦，挖到 2 塊鐵礦。」「砍倒闊葉樹，得到 3 段闊葉木。」「採下矮叢，得到 1 株寒地漿果。」
function gatherText(d) {
  const obj = DATA.objects[DATA.objectIndex.get(d.object)]?.name ?? d.object;
  const verb = { mine: d.done ? '挖空' : '挖', chop: '砍倒', pick: '採下' }[d.action];
  if (!d.got) return `${verb}${obj}，什麼都沒${d.action === 'mine' ? '挖到' : '得到'}。`;
  const m = DATA.materials[DATA.materialIndex.get(d.got.material)];
  const got = `${d.got.amount} ${UNITS[m?.category] ?? '個'}${m?.name ?? d.got.material}${d.bonus ? '（生存多 1 份）' : ''}`;
  return `${verb}${obj}，${d.action === 'mine' ? '挖到' : '得到'} ${got}。`;
}

const speciesName = (id) => DATA.species[DATA.speciesIndex.get(id)]?.name ?? id;

const ATTR_NAMES = { str: '力量', dex: '敏捷', int: '智力', per: '感知', wil: '意志', cha: '魅力' };
const itemName = (id) =>
  DATA.weapons[DATA.weaponIndex.get(id)]?.name ??
  DATA.armors[DATA.armorIndex.get(id)]?.name ??
  DATA.materials[DATA.materialIndex.get(id)]?.name ??
  id;

const DIR_NAMES = { n: '北', ne: '東北', e: '東', se: '東南', s: '南', sw: '西南', w: '西', nw: '西北' };

const trainName = (d) =>
  d.kind === 'attr' ? ATTR_NAMES[d.id] : (DATA.skills[DATA.skillIndex.get(d.id)]?.name ?? d.id);

export function describeRecord(rec) {
  const d = rec.data ?? {};
  switch (rec.verb) {
    case 'start':
      return '來到這片土地。';
    // 成長（growth.js）：「經驗 +25（第一次看到狼）」；採集這類小額的照樣寫，讓人看得出經驗從哪來
    case 'xp':
      return `經驗 +${xpText(d.gains.reduce((s, x) => s + x.amount, 0))}（${d.gains.map((x) => x.reason).join('、')}）`;
    case 'levelup':
      return `升到 ${d.level} 級！生命上限 +${d.hp}。`;
    case 'train':
      return d.leveled
        ? `投入 ${d.cost} 經驗，${trainName(d)}升到 ${d.kind === 'attr' ? d.attrs[d.id] : d.skills[d.id]} 級。`
        : `投入 ${d.cost} 經驗到${trainName(d)}（${d.xpIn[`${d.kind}:${d.id}`]} / ${trainCost(d.kind === 'attr' ? d.attrs[d.id] : (d.skills[d.id] ?? 0))}）。`;
    case 'untrain':
      return `從${trainName(d)}取回 ${d.refund} 經驗。`;
    case 'move':
      return `往${DIR_NAMES[d.dir] ?? '?'}走`;
    case 'plan':
      return `決定走到 (${rec.target.x}, ${rec.target.y})，共 ${d.steps} 步`;
    case 'examine':
      return `查看 (${rec.target.x}, ${rec.target.y})：${d.what}`;
    case 'blocked':
      return '有東西擋住了路，停了下來。';
    case 'gather':
      return gatherText(d);
    case 'spot':
      return `遠遠看見${speciesName(d.species)}（一群 ${d.count} 隻）。`;
    case 'equip':
      return d.item ? `換上了${itemName(d.item)}。` : `脫下了${itemName(d.off)}。`;
    case 'trade':
      if (d.refused) return null;
      return d.kind === 'buy'
        ? `在${d.settleName}的雜貨鋪買了${itemName(d.item)}，花了 ${d.price} 枚錢（剩 ${d.money}）。`
        : `在${d.settleName}的雜貨鋪賣掉 ${d.qty} 個${itemName(d.item)}，拿到 ${d.price * d.qty} 枚錢（現在 ${d.money}）。`;
    // 談價（regard.js）：成功率、擲多少、折扣（第二輪 B1 起不動好感度）
    case 'haggle': {
      const roll = `成功率 ${d.chance}%，擲 ${d.roll}`;
      return d.ok
        ? `在${d.settleName}跟商人談價（${roll}）：買價便宜 ${Math.round(d.off * 100)}%。`
        : `在${d.settleName}跟商人談價沒談成（${roll}），改天再試。`;
    }
    // 委託（quest.js）：接下、送到、交掉、過期各寫一句（原本這幾筆會顯示英文動詞名）
    case 'questtake': {
      const q = d.quest ?? {};
      const what =
        q.kind === 'errand'
          ? `把${q.what}帶給${q.targetName}`
          : q.kind === 'deliver'
            ? `送口信到${q.targetName}`
            : `清掉${q.targetName}的怪物`;
      return `接下了${q.settleName}的委託：${what}。`;
    }
    case 'questdone':
      return '口信送到了。';
    case 'questclaim':
      return `交了委託，拿到 ${d.reward} 枚錢。`;
    case 'questfail':
      return '委託過了期限，作廢了。';
    // 好感度（regard.js）：清掉附近的據點、打倒會攻擊人的生物
    case 'regard': {
      const why = d.why === 'nest' ? '清掉了附近的據點' : '打倒會攻擊人的生物';
      return `${why}，${d.settleName}的好感度 +${d.add}（${d.total}）。`;
    }
    // 表演（regard.js）：賺多少錢、好感度加多少
    case 'perform': {
      const gain = d.gain ? `，好感度 +${d.gain}（${d.regardNow}）` : `，好感度 ${d.regardNow}`;
      return `在${d.settleName}表演，賺了 ${d.income} 枚錢（現在 ${d.money}）${gain}。`;
    }
    // 測試控制台（console.js）：前面寫「（測試）」，跟玩家自己做出來的事分開
    case 'setstat':
      return d.kind === 'attr'
        ? `（測試）${ATTR_NAMES[d.id]}設為 ${d.attrs[d.id]}`
        : `（測試）${trainName(d)}設為 ${d.skills[d.id]} 級`;
    case 'teleport':
      return `（測試）傳送到 (${d.to.x}, ${d.to.y})`;
    case 'spawn':
      return `（測試）生成 ${d.spawned.length} 隻${speciesName(d.spawned[0]?.species)}`;
    case 'chest':
      return `（測試）在 (${d.x}, ${d.y}) 放了一個寶箱`;
    case 'openchest':
      return `（測試）打開寶箱${d.item ? `，得到${itemName(d.item)}` : ''}`;
    // 盜竊（doors.js）：「撬開墓室的石門」；撬不開時機關射一支箭
    case 'unlock': {
      const roll = `成功率 ${d.chance}%，擲 ${d.roll}`;
      if (d.ok) return `撬開墓室的石門（${roll}）。`;
      const trap = d.trap ? `門上的機關射出一支箭，受到 ${d.trap} 點傷害，現在 ${d.hp}。` : '';
      return `沒撬開墓室的石門（${roll}）。${trap}`;
    }
    case 'wait':
      return `（測試）時間往前跳 ${Math.round(d.duration / 240)} 分鐘`;
    default: {
      // 回傳 null 是不寫出來（生物移動），undefined 是不認得的動詞
      let text = describeFight(rec);
      if (text === undefined) text = describeNest(rec);
      if (text === undefined) text = describeCraft(rec);
      return text === undefined ? rec.verb : text;
    }
  }
}

// 紀錄 → 顯示用的行：{ time, text }；連續同方向、同起因的移動併成「往東走 3 步」
export function logLines(records) {
  const lines = [];
  let run = null;
  for (const rec of records) {
    const sameRun =
      run &&
      rec.verb === 'move' &&
      run.rec.verb === 'move' &&
      rec.data.dir === run.rec.data.dir &&
      rec.cause === run.rec.cause;
    if (sameRun) {
      run.count++;
      run.line.text = `${describeRecord(run.rec)} ${run.count} 步`;
      continue;
    }
    const text = describeRecord(rec);
    if (text === null) continue; // 不寫出來的紀錄（生物移動）
    const line = { time: rec.time, text, verb: rec.verb };
    lines.push(line);
    run = rec.verb === 'move' ? { rec, count: 1, line } : null;
  }
  return lines;
}
