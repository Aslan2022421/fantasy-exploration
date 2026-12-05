// 測試控制台的瀏覽器入口：開發者工具打 fe('adv-xp 500')、fe.help()，或網址加 ?cmd=…
// 網址的多條指令用 ; 分隔（?cmd=adv-tp 100,200;adv-spawn wolf 2），依序執行；main.js 有 cmd 時自動用記憶體存檔
// 成功的指令自己會寫一筆紀錄、訊息欄就看得到；這裡只把錯誤印到 console

import { createConsole } from '../world/console.js';

export function bindConsole({ game, data, onResult }) {
  const console_ = createConsole({ game, data });
  const fe = (line) => {
    const r = console_.run(line);
    if (!r.ok) console.warn(`[測試控制台] ${line}：${r.error.message}`, r.error);
    else console.info(`[測試控制台] ${line}：${r.text}`);
    onResult?.(r);
    return r;
  };
  fe.help = (name) => console_.help(name).text;
  window.fe = fe;
  const cmds = new URLSearchParams(location.search).getAll('cmd').join(';');
  for (const line of cmds.split(';')) if (line.trim()) fe(line.trim());
  return fe;
}
