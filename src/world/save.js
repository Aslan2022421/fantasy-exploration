// 存檔的形狀（game.js 用；拆出來讓那個檔不超過 300 行）
// 存檔格式：3 起每動一次形狀加一版。23 食物與傷勢、24 門鎖與陷阱、25 好感度、26 委託、27 村民小委託；
// 28 好感度改由紀錄來（新的 regard 動詞）；29 拿掉不再用的 starve；各版差異見 design/FREEBUFF.md

import { z } from 'zod';
import { RecordSchema } from '../core/records.js';
import { StateSchema } from './game-state.js';
import { WORLD_VERSION } from './world.js';

export const SAVE_FORMAT = 29;
// 每隔幾筆記錄一次檢查點（狀態＋亂數）
export const CHECKPOINT_EVERY = 100;

export const SaveSchema = z.object({
  format: z.literal(SAVE_FORMAT),
  world: z.literal(WORLD_VERSION),
  seed: z.number(),
  records: z.array(RecordSchema),
  checkpoint: z
    .object({ at: z.number(), state: StateSchema, rng: z.record(z.string(), z.array(z.number())) })
    .nullable(),
});
