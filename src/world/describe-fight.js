// 戰鬥的紀錄寫成給玩家看的一行字：命中率、穿透幾次、每次的傷害都寫出來

import { DATA } from '../data/load.js';
import { woundText } from './body.js';

const sp = (id) => DATA.species[DATA.speciesIndex.get(id)];
const nameOf = (id) => sp(id)?.name ?? id;

const REFUSE = {
  range: '搆不到。近戰要貼著對方，遠程要看得到、在射程內。',
  combat: '戰鬥中不能休息。',
  twohand: '拿著雙手武器，不能用盾牌。',
  today: '今天的休息次數用完了。',
  performed: '今天已經在這座聚落表演過了。',
  gone: '對方已經不在了。',
  // 製造（craft.js）
  busy: '戰鬥中做不了這件事。',
  anvil: '要貼著鐵砧才能做（城鎮、城市的鐵匠舖，堡壘、要塞的工坊）。',
  materials: '材料不夠。',
  norecipe: '這件還做不出來，也修不了。',
  nodoor: '這裡沒有上鎖的門。',
  open: '這扇門已經開了。',
  nometal: '這件不是金屬做的，熔不了。',
  fine: '這件不用修。',
  full: '生命是滿的，用不著。',
  'food-full': '吃飽了，吃不下。',
  nowound: '身上沒有傷口。',
  once: '這場戰鬥已經威嚇過了。',
  // 店主（shopkeeper.js）
  shop: '這裡沒有店。',
  closed: '店打烊了（營業時間 08:00～18:00）。',
  far: '要貼著店主或走進店裡才能交易。',
};

// 「命中率 72%，命中，穿透 2 次（4＋6）」：命中率與每次穿透擲出的傷害都寫出來，看得出為什麼痛、為什麼不痛
function attackText(rec) {
  const d = rec.data;
  const player = rec.actor === 'player';
  const foe = nameOf(d.species);
  const form = sp(d.species)?.answers.attack.form ?? '攻擊';
  // 生物打生物（混食的怪物）：被打的那隻叫 victim
  const victim = d.victim ? nameOf(d.victim) : null;
  const head = player ? `你攻擊${foe}` : victim ? `${foe}${form}${victim}` : `${foe}${form}你`;
  if (!d.hit) return `${head}：命中率 ${d.chance}%，沒打中。`;
  const crit = d.crit ? '暴擊！' : '';
  const sneak = d.sneak ? '（背襲）' : '';
  const ambush = d.ambush ? `（伏擊：防護少 ${d.ambush}）` : '';
  const hurt = victim ?? (player ? foe : null);
  const left = hurt ? (d.hp <= 0 ? `${hurt}倒下了。` : `${hurt}剩 ${d.hp} 生命。`) : `你剩 ${d.hp} 生命。`;
  if (!d.pens) return `${head}：命中率 ${d.chance}%，命中，${crit}${ambush}但沒穿透護甲，沒有傷害。`;
  const parts = d.rolls.length > 1 ? `（${d.rolls.join('＋')}）` : '';
  const wound = d.wound ? `你受了${woundText(d.wound.sev)}（${d.wound.part}）。` : '';
  return `${head}：命中率 ${d.chance}%，命中，${crit}${ambush}穿透 ${d.pens} 次${sneak}，傷害 ${d.damage}${parts}，${left}${wound}`;
}

function engageText(d) {
  if (d.brawl) {
    // 怪物撲向別的生物（spot），或被怪物打的那一群還手、逃開（answer）
    const n = d.foes.length;
    const who = `${nameOf(d.foes[0].species)}${n > 1 ? `（${n} 隻）` : ''}`;
    const aim = [...new Set(d.foes.map((f) => nameOf(f.aimSpecies)))].join('、');
    const fled = d.flee?.length ? `其他 ${d.flee.length} 隻${nameOf(d.flee[0].species)}四散逃開。` : '';
    return d.answer ? `${who}轉身反擊${aim}！${fled}` : `${who}撲向${aim}！`;
  }
  const names = d.foes.map((f) => nameOf(f.species));
  const who = [...new Set(names)].join('、');
  const fled = d.flee?.length ? `其他 ${d.flee.length} 隻${nameOf(d.flee[0].species)}四散逃開。` : '';
  if (d.ambush) return `你趁${who}沒察覺先出手！${fled}`;
  if (d.join && d.foes.length === 1 && !d.flee?.length) return `${who}被惹火了，轉頭攻擊你！`;
  if (d.join) return `又有${who}（${names.length} 隻）加入了！${fled}`;
  return `${who}（${names.length} 隻）撲了上來！${fled}`;
}

// 不是戰鬥的動詞回傳 undefined；生物移動不寫（回傳 null）
export function describeFight(rec) {
  const d = rec.data ?? {};
  switch (rec.verb) {
    case 'engage':
      return engageText(d);
    case 'attack':
      return attackText(rec);
    case 'cmove':
      return null;
    case 'leave':
      // unseen、done：生物打生物時看不到了、或對手倒下了，不寫
      if (d.reason === 'unseen' || d.reason === 'done') return null;
      return d.reason === 'fled' ? `${nameOf(d.species)}逃遠了。` : `${nameOf(d.species)}跟丟了你。`;
    case 'victory':
      return '戰鬥結束，敵人都倒下了。';
    case 'escape':
      return d.quiet ? null : '你甩開了敵人，脫離戰鬥。';
    case 'down':
      return '你倒下了……醒來時回到了起點。';
    // 查看生物（observe.js）：看得懂數字、只看出強弱、或什麼都看不出
    case 'observe': {
      const judge = { strong: '牠比你強', even: '牠跟你差不多', weak: '牠比你弱' }[d.judge];
      const what = d.lore ? '你看懂了牠的生命與戰鬥數字。' : judge ? `你只看得出${judge}。` : '你看不出什麼。';
      return `你看了${nameOf(d.species)}一會兒：${what}`;
    }
    // 威嚇（combat-acts.js）：過了整群轉頭就跑
    case 'intimidate': {
      const names = [...new Set(d.foes.map((f) => nameOf(f.species)))].join('、');
      return d.ok ? `你大吼一聲，${names}轉頭就跑（${d.chance}%）。` : `你大吼一聲，${names}沒被嚇退（${d.chance}%）。`;
    }
    // 信仰（combat-acts.js）：每天一次，回 10% + 1%×等級，聚落裡再 +5%
    case 'pray':
      return `你低頭祈禱，${d.heal ? `回復 ${d.heal} 生命` : '生命是滿的'}，現在 ${d.hp} 生命。`;
    case 'rest':
      // 滿血時休息只推進時間（生物重生、天色），寫「回覆 0 生命」看起來像壞掉
      if (d.hungry) return `肚子餓，${d.wild ? '在野外' : ''}休息 1 小時也回不了生命，現在 ${d.hp} 生命。`;
      return `${d.wild ? '在野外' : ''}休息 1 小時，${d.heal ? `回復 ${d.heal} 生命` : '生命是滿的'}，現在 ${d.hp} 生命。`;
    case 'refuse':
      return REFUSE[d.reason] ?? '做不到。';
    default:
      return undefined;
  }
}
