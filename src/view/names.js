// 介面上共用的名稱與一行說明：屬性、技能等級、武器、護甲

export const ATTR_NAMES = { str: '力量', dex: '敏捷', int: '智力', per: '感知', wil: '意志', cha: '魅力' };
export const ATTR_ORDER = ['str', 'dex', 'int', 'per', 'wil', 'cha'];
export const RANKS = ['無訓練', '初學', '專家', '大師'];
const TYPES = { slash: '斬', pierce: '刺', blunt: '鈍' };

export const signed = (n) => (n < 0 ? `-${-n}` : `+${n}`);
export const skillName = (data, id) => data.skills[data.skillIndex.get(id)]?.name ?? id;
export const weaponOf = (data, id) => data.weapons[data.weaponIndex.get(id)] ?? null;
export const armorOf = (data, id) => data.armors[data.armorIndex.get(id)] ?? null;

// 「傷害 1d8，斬，命中 +2，破甲 +1，射程 20 格，雙手」
export function weaponText(w) {
  const parts = [`傷害 ${w.dice[0]}d${w.dice[1]}`, TYPES[w.type]];
  if (w.acc) parts.push(`命中 ${signed(w.acc)}`);
  if (w.pv) parts.push(`破甲 ${signed(w.pv)}`);
  if (w.range) parts.push(`射程 ${w.range} 格`);
  if (w.twoHanded) parts.push('雙手');
  if (w.finesse) parts.push('靈巧');
  return parts.join('，');
}

// 「護甲 4，閃避 -2，潛行 -1」或盾牌「護甲 1，閃避 +3」
export function armorText(data, a) {
  const pen = Object.entries(a.penalties).map(([id, v]) => `${skillName(data, id)} ${signed(v)}`);
  return [`護甲 ${a.av}`, ...(a.ev ? [`閃避 ${signed(a.ev)}`] : []), ...pen].join('，');
}

// 一件裝備的名稱與說明（武器或護甲）
export function itemText(data, id) {
  const w = weaponOf(data, id);
  if (w) return { name: w.name, kind: 'weapon', text: weaponText(w) };
  const a = armorOf(data, id);
  if (a) return { name: a.name, kind: a.kind, text: armorText(data, a) };
  return { name: id, kind: null, text: '' };
}
