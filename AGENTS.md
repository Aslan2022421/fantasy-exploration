# 給 Codex 與其他外部代理

工作規則的正本是 `CLAUDE.md`，先讀完並照做，裡面寫給 Claude 的也適用。這份只補外部代理不會自動知道的事，兩邊不一樣時以 `CLAUDE.md` 為準。

## 開工前

- 讀 `design/PLAN.md` 裡使用者指定的那一節；改程式或資料之前讀 `.claude/skills/fe-recipes/SKILL.md`。
- 使用者定過的事與談法在 `C:\Users\User\.claude\projects\C--Users-User--claude\memory\` 的 `project-fantasy-exploration.md`、`feedback-fantasy-exploration.md`；本機參考遊戲的資料位置在 `reference-fe-local-games.md`。只讀不改；讀不到就告訴使用者，不要猜。
- 用 `git status` 看有沒有別人還沒提交的改動；有就先問，不要覆蓋。

## 跟使用者合作

- 用繁體中文、台灣用語，回報寫短：改了什麼、在哪裡看、什麼沒做或沒驗到。
- 問句只要回答，不當成修改指令。牽涉玩法、介面、規則的改動，先用一兩句講你的理解，使用者點頭再動手。
- 數值和行為要有出處：先查 Qud，再查矮人要塞與紫色晶石（Stoneshard）。查不到就跳過並寫進回報，不自己訂。
- 新的台詞與名字給使用者看過。

## 提交與界線

- 每做完一項跑相關測試，提交在本機。全部做完跑一次全部測試，開遊戲截圖看過。
- 合併與推送先問使用者。不刪檔案、分支或標籤，除非使用者要求。
- 不動使用者的 Qud 存檔與矮人要塞的 `region1`。不讀 `C:\Users\User\.claude\.credentials.json`。
