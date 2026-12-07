// 製造、修理、熔煉、用掉補給品、裝備壞掉的紀錄寫成給玩家看的一行字；不是這幾種回傳 undefined

import { DATA } from '../data/load.js';
import { woundText } from './body.js';

const SLOT_NAMES = { weapon: '主手', shield: '副手', armor: '身上' };
const UNITS = {
  mineral: '塊',
  wood: '段',
  plant: '株',
  animal: '份',
  meat: '份',
  pelt: '張',
  leather: '張',
  metal: '個',
  supply: '份',
};
const _signed = (n) => (n < 0 ? `-${-n}` : `+${n}`);

export const itemName = (id) =>
  DATA.weapons[DATA.weaponIndex.get(id)]?.name ?? DATA.armors[DATA.armorIndex.get(id)]?.name ?? id;
export const materialName = (id) => DATA.materials[DATA.materialIndex.get(id)]?.name ?? id;

// { 鐵錠: 3, 松木: 1 } →「3 個鐵錠、1 段松木」
export function amounts(map) {
  return Object.entries(map ?? {})
    .filter(([, n]) => n > 0)
    .map(([id, n]) => `${n} ${UNITS[DATA.materials[DATA.materialIndex.get(id)]?.category] ?? '個'}${materialName(id)}`)
    .join('、');
}
// 材料的單位照它自己的分類（金屬錠是「個」、皮革是「張」）
const unitOf = (id) => UNITS[DATA.materials[DATA.materialIndex.get(id)]?.category] ?? '個';
export const madeName = (m) => (m.item ? itemName(m.item) : `${m.n} ${unitOf(m.material)}${materialName(m.material)}`);
const recipeName = (id) => {
  const r = DATA.recipes[DATA.recipeIndex.get(id)];
  return r ? (r.makes.item ? itemName(r.makes.item) : materialName(r.makes.material)) : id;
};

export function describeCraft(rec) {
  const d = rec.data ?? {};
  switch (rec.verb) {
    case 'craft': {
      const roll = `（成功率 ${d.chance}%，擲 ${d.roll}）`;
      if (d.ok)
        return `做出${d.made.item ? '' : ' '}${madeName(d.made)}${roll}，用掉${amounts({ ...d.spent, ...d.burned })}。`;
      if (d.lost) return `做${recipeName(d.recipe)}失敗了${roll}，弄壞了${amounts(d.spent)}。`;
      return `做${recipeName(d.recipe)}沒做成${roll}，白花了一倍的時間，材料還在。`;
    }
    case 'repair':
      return `修好了${itemName(d.item)}，用掉${amounts(d.spent)}。`;
    case 'smelt':
      return `把${itemName(d.item)}熔掉，拿回${amounts(d.got) || '一點渣，什麼都沒剩'}。`;
    case 'use':
      return `用了一份${materialName(d.material)}，回 ${d.heal} 點生命，現在 ${d.hp}。`;
    // 吃東西（body.js）
    case 'eat':
      return `吃了一份${materialName(d.material)}，飽食回到 ${d.food}。`;
    // 包紮（醫療，craft.js 的 planTreat）：成功降一級，降到 0 就癒合
    case 'treat': {
      const roll = `成功率 ${d.chance}%，擲 ${d.roll}`;
      if (!d.ok) return `包紮${d.part}的${woundText(d.sev)}沒成（${roll}），白花了一份${materialName(d.material)}。`;
      const after = d.sevAfter ? `好轉成${woundText(d.sevAfter)}` : '傷口癒合了';
      return `包紮${d.part}的${woundText(d.sev)}（${roll}）：${after}，回 ${d.heal} 點生命，現在 ${d.hp}。`;
    }
    case 'break':
      return `${SLOT_NAMES[d.slot] ?? ''}的${itemName(d.item)}壞掉了。`;
    case 'loot':
      return Object.keys(d.got).length ? `割下${amounts(d.got)}。` : null;
    default:
      return undefined;
  }
}
