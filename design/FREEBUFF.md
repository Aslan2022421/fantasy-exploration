# 交給 Freebuff 的任務（2026-12-05 起）

你在這個專案代替 Claude 工作約兩天，之後 Claude 會逐筆檢查你的提交。先讀 `CLAUDE.md`，再讀 `design/PLAN.md` 的「成長（v0.1.7）」與「技能作用、換掉 D12、測試控制台」兩節。規則以那兩份為準，這份只補交辦範圍與安全規定。

## 安全規定（違反任何一條，整批改動會整個丟掉）

- 只在分支 `v0.1-freebuff` 上工作。不切到別的分支，不 merge、rebase、reset、`push`、`--force`，不刪或改任何標籤（尤其 `pre-freebuff-20261205`）。
- 一個檢查清單項目一個提交以上；每次提交前 `npm run check` 必須通過，看它自己的結束代碼，過了才另外下 `git commit`。提交訊息用繁體中文，寫做了什麼。
- 不改：`CLAUDE.md`、`package.json`、`package-lock.json`、`biome.json`、`vite.config.*`、`src/core/store.js` 的介面、地形生成（`src/world/landform.js`、`terrain.js`、`data/terrain`、`data/biome`、`data/object`）。不裝新套件。
- `design/PLAN.md` 只准把做完的項目打勾，以及在該項下面加一行「（Freebuff：……）」說明；不改其他文字。
- 改了紀錄或狀態的資料形狀，`src/world/game.js` 的 `SAVE_FORMAT` 加一。
- 一個檔案超過 300 行就拆；測試放在被測檔旁邊。
- 參考的本機遊戲資料夾（`G:\LDE3`、`G:\SteamLibrary\...`、`G:\Tools\...`）只讀，不執行裡面的 .exe、.bat、.reg，不寫入。
- 驗畫面用 `npm run play` 開 `http://127.0.0.1:8765/?nosave`，或 `node tools/shot.mjs`；不碰使用者的存檔。

## 使用者的規則

- 使用者給的數字是假設時不要當定案；你列的數字一律標「暫定」。
- 不懂就問，一次只問一題；回報寫短。
- 只借做法，不抄別的遊戲的文字、資料表、數字。

## 這次做的（照順序）

1. 技能效果規格草稿：20 項技能各寫「作用、公式、暫定數字、參考了哪款遊戲的哪個做法」。以本機遊戲為主（路徑見下），網路只當框架。寫在本檔最下面的「規格草稿」一節，不改程式。交給使用者確認；使用者沒確認的，不實作。
2. 測試控制台：照 PLAN 那一節寫的（設經驗、技能、屬性，傳送，生成生物與寶箱，跳時間；參考 DFHack launcher 的指令說明格式與參數驗證、FantasyMapSimulator 的兩段式確認）。指令要能在瀏覽器開發者工具或網址參數下用，Claude 之後驗證會用同一套。每條指令附測試。
3. 只有使用者在對話裡確認了第 1 項的規格之後才做：D12 四處換掉（製造、補給品回血、寶箱、據點人口對抗）；動物掉肉與皮、追蹤提高掉落率、皮甲配方。機率與每級加成放在同一個資料檔或常數檔、標暫定。
4. 介面照 Caves of Qud 重排：這次只交畫面樣子（截圖或文字示意），不改程式。常用資訊（戰鬥數字、圖例、耐久、每項技能的投入條）不能拿掉。

## 參考資料路徑

- LDE3：`G:\LDE3`；手冊 `hlp\*.html` 是 Big5，先轉 UTF-8 才讀得到（h0304 寫各能力與技能影響什麼）；逆向成果 `re\docs\`。
- Stoneshard：資料字串已抽成 `G:\Tools\UndertaleModTool\out\Stoneshard\exe_strings.txt`。
- DFHack：說明文件 `G:\SteamLibrary\steamapps\common\DFHack\hack\docs\docs\tools\`（launcher、gm-editor、sandbox 最相關）。
- Dwarf Fortress raws：`G:\SteamLibrary\steamapps\common\Dwarf Fortress\data\vanilla`。
- FantasyMapSimulator：`G:\SteamLibrary\steamapps\common\FantasyMapSimulator\v2\resources\app.asar`（JS 明文可 grep）。

## 收工時

在本檔最下面的「Freebuff 回報」一節寫：每個提交做了什麼、哪些照規格做不到或改了做法、還沒做的、使用者確認過的事項（照他的原話一句）。提交這份回報。

## 規格草稿

（Freebuff 寫在這裡）

## Freebuff 回報

（Freebuff 寫在這裡）
