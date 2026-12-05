// 寶箱抽東西（v0.1-combat 定稿，取代 D12）：開箱檢定成功拿表上最好的一列、失敗拿普通的一列，
// 再由骰子挑那一列的其中一種。據點寶箱與測試控制台放的寶箱共用（nest-watch.js、console-cmds.js）
// 寶箱表的列由差到好排（upTo 越小越差），最後一列最好

export const chestBest = (def) => def.chest.length - 1;

// ok 是這次開箱檢定過不過：過了好的一列，沒過普通的一列（只有一列的話就是那一列）
export function chestRow(def, ok) {
  const rows = def.chest;
  const index = ok ? rows.length - 1 : Math.max(0, rows.length - 2);
  return { index, row: rows[index] };
}

export const chestOption = (dice, row) => row.options[dice.getUniformInt(0, row.options.length - 1)];
