// 製造、修理、熔煉、用掉補給品、吃東西、包紮（craft.js 算內容）：做不到回傳 { refused }，做了記一筆

import { nearAnvil, planCraft, planEat, planRepair, planSmelt, planTreat, planUse } from './craft.js';

// env：{ world, data, state()、record(entry)、after(rec)（花時間的動作做完後據點看一次）、dice()（製造與包紮的骰子） }
export function createCraftActs(env) {
  const { world, data, state } = env;
  const anvil = () => nearAnvil(world, data, state().player);
  const act = (verb, plan, cause) => (plan.refused ? plan : env.after(env.record({ verb, data: plan, cause })));
  return {
    nearAnvil: anvil,
    craft: (id, cause = null) => act('craft', planCraft(data, state(), id, anvil(), env.dice()), cause),
    repair: (slot, cause = null) => act('repair', planRepair(data, state(), slot, anvil()), cause),
    smelt: (index, cause = null) => act('smelt', planSmelt(data, state(), index, anvil()), cause),
    use: (material, cause = null) => act('use', planUse(data, state(), material), cause),
    eat: (material, cause = null) => act('eat', planEat(data, state(), material), cause),
    treat: (material, cause = null) => act('treat', planTreat(data, state(), material, env.dice()), cause),
  };
}
