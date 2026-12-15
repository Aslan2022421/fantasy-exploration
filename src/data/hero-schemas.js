// 冒險者用的資料規格：技能、武器、護甲、種族、職業（規則草案的第二～七章）

import { z } from 'zod';

const Id = z.string().regex(/^[a-z][a-z0-9-]*$/, 'id 只能用小寫英文、數字與連字號');
export const ATTRS = ['str', 'dex', 'int', 'per', 'wil', 'cha'];
const Attr = z.enum(ATTRS);

export const SkillSchema = z.object({ id: Id, name: z.string().min(1), attrs: z.array(Attr).min(1) });

export const WeaponSchema = z.object({
  id: Id,
  name: z.string().min(1),
  category: Id, // 戰士的武器訓練選的類別
  dice: z.tuple([z.number().int().min(1), z.number().int().min(2)]), // 傷害骰（每穿透一次擲一次）：[幾顆, 幾面]
  acc: z.number().int().default(0), // 命中加值
  pv: z.number().int().min(0).default(0), // 破甲加值（加在基本破甲 4 上）
  type: z.enum(['slash', 'pierce', 'blunt']),
  finesse: z.boolean().default(false), // 靈巧：命中與破甲可以用敏捷代替力量
  twoHanded: z.boolean().default(false),
  range: z.number().int().positive().optional(), // 有射程的是遠程武器（格）
  traits: z.array(z.string()).default([]),
});

export const ArmorSchema = z.object({
  id: Id,
  name: z.string().min(1),
  kind: z.enum(['armor', 'shield']),
  av: z.number().int().min(0), // 護甲 AV（對方的破甲要過它才有傷害）
  ev: z.number().int().default(0), // 閃避加減（重甲是負的，盾牌是正的）
  penalties: z.record(Id, z.number().int().max(0)).default({}), // 技能 → 修正（潛行 −1 等）
});

// 種族：屬性、生命基礎值、速度與移動速度（v0.1.7 起不再擲身高體格）
export const RaceSchema = z.object({
  id: Id,
  name: z.string().min(1),
  icon: z.string().length(1), // 介面上的代表字元
  attrs: z.record(Attr, z.number().int().min(1).max(20)), // 初始屬性，六項總和 60（使用者定）
  hp: z.number().int().positive(), // 生命的種族基礎值（加上職業的 1 級生命）
  qn: z.number().int().positive(), // 速度（管所有動作，100 是一個動作 9 刻）
  ms: z.number().int().positive(), // 移動速度（只管走路）
  extraSkill: z.boolean().default(false), // 人類的多才
  ev: z.number().int().default(0), // 閃避加成（半身人個子小）
  description: z.string().default(''),
  abilities: z.array(z.string()).default([]),
  // 聚落裡的村民：地圖上的字與顏色（照 DF，文明種族都是青色）；名字從兩組字各挑一個接起來
  villager: z
    .object({
      glyph: z.string().length(1),
      color: z.string().regex(/^#[0-9a-f]{6}$/),
      names: z.tuple([z.array(z.string().min(1)).min(1), z.array(z.string().min(1)).min(1)]),
    })
    .optional(),
});

export const ClassSchema = z.object({
  id: Id,
  name: z.string().min(1),
  icon: z.string().length(1),
  hp: z.number().int().positive(), // 1 級的職業生命（加上種族基礎值）
  hpPerLevel: z.number().int().positive(),
  qn: z.number().int().default(0), // 速度加減
  ms: z.number().int().default(0), // 移動速度加減
  mainAttrs: z.array(Attr).length(2), // 建角時職業的 2 點只能加在這兩項
  skillChoices: z.array(Id).min(2),
  training: Id.optional(), // 戰士的武器訓練：類別
  sneak: z.number().int().positive().optional(), // 盜賊的背襲：對方沒察覺時多幾次穿透
  // 起始裝備（規則草案第十一章的職業裝備建議）：pick one 是武器擇一，all 是全部都給（第一把拿在手上、其餘放背包）；
  // armors 擇一；shield 是可以選帶盾牌
  kit: z.object({
    weapons: z.array(Id).min(1),
    pick: z.enum(['one', 'all']),
    armors: z.array(Id).min(1),
    shield: z.boolean(),
  }),
  abilities: z.array(z.string()).default([]),
});

export const BackgroundSchema = z.object({
  id: Id,
  name: z.string().min(1),
  skills: z.array(Id).min(1).max(2), // 初學技能（背景重做前，流浪者暫時只有一項）
  feature: z.string().min(1), // 背景特性
  gear: z.array(z.string()), // 背景裝備或人脈（這一版只是描述，遊戲裡還沒有這些物品）
});
