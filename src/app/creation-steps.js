// 建角每一步的選項清單與 R 隨機（creation-model.js 用）。
// env：{ data, c（目前的選擇）, rng, next(), kit(), spent(), skillNeed(), setClass(id), finish() }
// 一行選項：{ key, label, icon, group, on（選中）, off（不能選）, attr / skill / item, next（下一步那一行）, act(), add(), sub() }

import { ATTR_NAMES } from '../view/names.js';
import { CLASS_POINTS, classOf } from '../world/hero.js';

const pickOne = (rng, list) => list[Math.floor(rng.getUniform() * list.length)];

// 種族清單最後一行是混血：選了之後下一步挑兩個種族
export const MIXED = 'mixed';
const race = ({ data, c, next }) =>
  [...data.races, { id: MIXED, icon: '', name: '混血（兩個種族）' }].map((r) => ({
    key: r.id,
    icon: r.icon,
    label: r.name,
    on: c.race === r.id,
    act() {
      if (c.race !== r.id) {
        c.race = r.id;
        c.blood = [];
        c.skills = []; // 人類多一項技能，換種族要重選
      }
      next();
    },
  }));

// 混血：從種族裡挑兩個（點一下選、再點一下取消）
function blood({ data, c, next }) {
  return [
    ...data.races.map((r) => ({
      key: r.id,
      icon: r.icon,
      label: r.name,
      on: c.blood.includes(r.id),
      off: !c.blood.includes(r.id) && c.blood.length >= 2,
      act() {
        if (c.blood.includes(r.id)) c.blood = c.blood.filter((x) => x !== r.id);
        else if (c.blood.length < 2) c.blood = [...c.blood, r.id];
        c.skills = [];
      },
    })),
    {
      key: 'next',
      next: true,
      label: c.blood.length < 2 ? `已選 ${c.blood.length}／2` : '下一步',
      off: c.blood.length < 2,
      act: () => c.blood.length === 2 && next(),
    },
  ];
}

const cls = ({ data, c, setClass, next }) =>
  data.classes.map((k) => ({
    key: k.id,
    icon: k.icon,
    label: k.name,
    on: c.cls === k.id,
    act() {
      setClass(k.id);
      next();
    },
  }));

function points({ data, c, spent, next }) {
  const left = CLASS_POINTS - spent();
  return [
    ...classOf(data, c.cls).mainAttrs.map((a) => ({
      key: a,
      attr: a,
      label: ATTR_NAMES[a],
      plus: left > 0,
      minus: (c.bonus[a] ?? 0) > 0,
      add() {
        if (CLASS_POINTS - spent() > 0) c.bonus = { ...c.bonus, [a]: (c.bonus[a] ?? 0) + 1 };
      },
      sub() {
        if ((c.bonus[a] ?? 0) > 0) c.bonus = { ...c.bonus, [a]: c.bonus[a] - 1 };
      },
      act() {
        this.add();
      },
    })),
    { key: 'next', next: true, label: left ? `還有 ${left} 點` : '下一步', off: left > 0, act: () => left || next() },
  ];
}

const background = ({ data, c, next }) =>
  data.backgrounds.map((b) => ({
    key: b.id,
    label: b.name,
    on: c.background === b.id,
    act() {
      if (c.background !== b.id) {
        c.background = b.id;
        c.skills = c.skills.filter((s) => !b.skills.includes(s));
      }
      next();
    },
  }));

function skills({ data, c, skillNeed, next }) {
  const { need, options } = skillNeed();
  return [
    ...options.map((s) => ({
      key: s,
      skill: s,
      label: data.skills[data.skillIndex.get(s)].name,
      on: c.skills.includes(s),
      off: !c.skills.includes(s) && c.skills.length >= need,
      act() {
        if (c.skills.includes(s)) c.skills = c.skills.filter((x) => x !== s);
        else if (c.skills.length < need) c.skills = [...c.skills, s];
      },
    })),
    {
      key: 'next',
      next: true,
      label: c.skills.length < need ? `已選 ${c.skills.length}／${need}` : '下一步',
      off: c.skills.length < need,
      act: () => c.skills.length === need && next(),
    },
  ];
}

function gear({ data, c, kit, next }) {
  const k = kit();
  const out = k.weapons.map((w) => ({
    key: `w:${w}`,
    item: w,
    group: k.pick === 'all' ? '拿在手上（其餘放背包）' : '主手武器',
    label: data.weapons[data.weaponIndex.get(w)].name,
    on: c.weapon === w,
    act() {
      c.weapon = w;
    },
  }));
  for (const a of k.armors)
    out.push({
      key: `a:${a}`,
      item: a,
      group: '護甲',
      label: data.armors[data.armorIndex.get(a)].name,
      on: c.armor === a,
      act() {
        c.armor = a;
      },
    });
  if (k.shield)
    out.push({
      key: 'shield',
      item: data.armors.find((a) => a.kind === 'shield').id,
      group: '盾牌',
      label: c.shield ? '帶盾牌' : '不帶盾牌',
      on: c.shield,
      act() {
        c.shield = !c.shield;
      },
    });
  out.push({ key: 'next', next: true, label: '下一步', act: next });
  return out;
}

const summary = ({ finish }) => [{ key: 'start', next: true, label: '開始冒險', act: finish }];

export const STEP_ROWS = { race, blood, class: cls, points, background, skills, gear, summary };

// R：這一步隨機選；回傳要把游標移到哪一行（null 不動）
export function stepRandom(id, env) {
  const { data, c, rng } = env;
  if (id === 'summary') return null;
  if (id === 'blood') {
    const pool = data.races.map((r) => r.id);
    c.blood = [];
    while (c.blood.length < 2) c.blood.push(pool.splice(Math.floor(rng.getUniform() * pool.length), 1)[0]);
    c.skills = [];
    return null;
  }
  if (id === 'points') {
    c.bonus = {};
    const main = classOf(data, c.cls).mainAttrs;
    for (let i = 0; i < CLASS_POINTS; i++) {
      const a = pickOne(rng, main);
      c.bonus = { ...c.bonus, [a]: (c.bonus[a] ?? 0) + 1 };
    }
    return null;
  }
  if (id === 'skills') {
    const { need, options } = env.skillNeed();
    const pool = [...options];
    c.skills = [];
    while (c.skills.length < need && pool.length)
      c.skills.push(pool.splice(Math.floor(rng.getUniform() * pool.length), 1)[0]);
    return null;
  }
  if (id === 'gear') {
    const k = env.kit();
    c.weapon = pickOne(rng, k.weapons);
    c.armor = pickOne(rng, k.armors);
    c.shield = k.shield && rng.getUniform() < 0.5;
    return null;
  }
  const list = STEP_ROWS[id](env);
  const pick = Math.floor(rng.getUniform() * list.length);
  list[pick].act();
  return pick;
}
