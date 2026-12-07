# Freebuff 改動總覽（待 Claude 確認）

範圍：`pre-freebuff-20261205` 標籤之後、分支 `v0.1-freebuff` 上的全部提交，共 24 筆。
下面的數字與檔案都對過 `git diff --stat pre-freebuff-20261205..HEAD` 與 `design/FREEBUFF.md` 的分批回報。

- 合計：96 個檔案，+5259 / −321 行。
- 存檔格式：17 → 27（每一步都有加 `src/world/game.js` 的 `SAVE_FORMAT`）。
- 世界版本：43 → 45（只在動到地圖內容時加；`f5fcffc` 的田、`f422c02` 的店面各加一次）。
- 沒有刪除任何檔案；沒有新增套件；`package.json`、`package-lock.json`、`biome.json`、`vite.config.*`、`src/core/store.js` 介面、地形生成（`landform.js`、`terrain.js`、`data/terrain`、`data/biome`、`data/object`）都沒動。
- 提交訊息都是繁體中文、結尾有 Codebuff footer；`design/PLAN.md` 只打勾＋在該項下加一行「（Freebuff：……）」。

## 一、分批內容

| 批          | 提交                 | 做了什麼                                                                        | 存檔／世界版本 | 測試                         |
| ----------- | -------------------- | ------------------------------------------------------------------------------- | -------------- | ---------------------------- |
| 規格        | `a4fa876`、`aed4b4f` | 20 項技能效果規格草稿與七題定稿（只寫文件）                                     | —              | —                            |
| 規格        | `1bed0a3`            | `design/FREEBUFF.md` 交辦範圍與安全規定                                         | —              | —                            |
| 測試台      | `37ca9b5`            | 七條 `adv-` 指令、參數驗證與錯誤碼、兩段式確認、`?cmd=` 與 `fe()`；六個紀錄動詞 | 18             | console 兩檔                 |
| D12 換掉    | `4eea91b`            | 製造／補給品／寶箱／據點對抗改成成功率；27 種動物掉肉與皮；皮甲配方             | 19             | craft、drops                 |
| 技能一      | `5a17ec6`            | 察覺視野、機動只加 MS、靈巧縮短動作                                             | —              | skill-effects                |
| 技能二      | `b16572f`            | 潛行、生存（休息次數、採集多 1 份）、學識經驗                                   | 20             | skill-effects                |
| 技能三      | `a87ebaa`            | 查看（學識／洞察）、馴養、威嚇、祈禱                                            | 21             | observe、skill-effects       |
| 修正        | `e2fbbcc`            | 威嚇過的群要跑遠才脫戰                                                          | —              | sight                        |
| 經濟一      | `961e412`            | 錢幣、雜貨鋪、T 視窗、價格表                                                    | 22             | trade                        |
| 食物傷勢    | `69ac2c6`            | 飽食、傷勢、吃肉、包紮、倒下補滿                                                | 23             | body                         |
| 技能收尾    | `49e1c42`            | 運動地形、機動脫離、醫療休息、修理／熔煉係數、追蹤、盜竊門鎖與陷阱              | 24             | doors、tracks、craft         |
| 經濟二      | `a52d3ed`            | 好感度、談價（H）、表演（P）、價格照聚落                                        | 25             | regard                       |
| 聚落 NPC 一 | `f5fcffc`            | 村民每日作息與場所錨點；田放不下改放小田                                        | 44             | villagers                    |
| 聚落 NPC 二 | `f422c02`            | 每座聚落一間雜貨鋪、店主 NPC、營業時間、T 的條件                                | 45             | shopkeeper                   |
| 委託        | `15b62e9`            | 店主委託（清據點／送口信）、J 視窗、期限、領賞                                  | 26             | quest、quest-window          |
| 修正        | `265a9d1`            | 店內未完成時的文字改成「先完成才能領取」，抽出 `questLines`                     | —              | quest-window                 |
| 修正        | `1eb1a52`            | 清據點改看 `clearedAt`，不再看隱藏人口                                          | —              | quest                        |
| 村民委託    | `afe133f`            | 村民在上工場所給小委託，送到收件人當場結清                                      | 27             | villager-quest、quest-window |

## 二、新增的狀態欄位（`src/world/game-state.js`）

`rests`、`know`（物種 → `{ lore, judge }`）、`prayDay`、`money`、`food`、`starve`、`wounds`（`[{ sev 1～3, part }]`）、`doors`、`regard`（聚落 → −5～10）、`haggle`（聚落 → `{ day, n, off }`）、`perform`（聚落 → `{ day }`）、`quest`（`null` 或一筆）、`quests`（聚落 → 完成筆數）。

最後一批的 `state.quest` 欄位：

- `kind`：`clear`／`letter`／`errand`。
- `settle`、`name`：給委託的聚落與店名。
- `giver`、`giverName`、`giverAt`：村民小委託的 NPC id、名字、田裡或攤位。
- `target`、`targetName`：收件人的 NPC id 與名字。
- `what`：一籃菜／一句口信／一把工具。
- `deadline`、`reward`、`regard`：期限、報酬、好感度。

## 三、新增的紀錄動詞

`setstat`、`teleport`、`spawn`、`chest`、`openchest`、`wait`（測試台）、`loot`、`observe`、`intimidate`、`pray`、`trade`（買／賣）、`eat`、`treat`、`unlock`、`haggle`、`perform`、`questtake`、`questdone`、`questclaim`、`questfail`。

村民小委託沒有新的動詞，沿用 `questclaim`，`data` 多帶 `giver` 與 `count: false`（不計入店主的完成筆數）。

## 四、新增檔案（44 個，其中 15 個是測試；全部有對應測試或只放資料）

- 資料：`data/material/animal.json`（27 種動物的肉與皮）。
- 測試台：`src/world/console.js`、`console-cmds.js`、`console-apply.js`、`console-chest.js`、`src/app/console-url.js`、`src/app/debug-globals.js`（與 3 個測試檔）。
- 技能：`src/world/skill-effects.js`、`observe.js`、`combat-acts.js`、`tracks.js`、`doors.js`、`rest.js`、`award.js`。
- 生存與掉落：`src/world/body.js`、`drops.js`、`chest.js`。
- 經濟：`src/world/prices.js`、`trade.js`、`regard.js`、`src/view/shop.js`、`src/app/shop-window.js`。
- 聚落 NPC 與委託：`src/world/settle-shop.js`、`shopkeeper.js`、`quest.js`、`villager-quest.js`、`talk-extra.js`、`src/app/quest-window.js`（與 4 個測試檔）。
- 文件：`design/FREEBUFF.md`。

每個新檔都在 300 行以內。`game.js` 在最後兩批動完委託後長到 307 行，`biome check` 給了一條 `noExcessiveLinesPerFile` 警告；這一輪把 `talkExtra` 抽成 `src/world/talk-extra.js`，`game.js` 回到 299 行。`quest.js` 沒用到的 `const giver` 也直接刪掉了。現在這兩個檔案都沒有警告。

## 五、驗證狀況

- 最後一批：`npm run check` 62 個測試檔／361 個測試通過；`npm run build` 成功（10,304.25 kB）。
- 前幾批的通過數依序是 299 → 306 → 314 → 323 → 333 → 342 → 346 → 351 → 357 → 361。
- 實際開畫面看過（開發伺服器或打包檔）：K 技能視窗、製作頁、動作列威嚇暗掉、委託視窗接與領、走一趟送口信、實際清光一座堡壘、店主 T 的三種擋門、村民作息（09:30 田裡、12:30 廣場、03:00 室內）。
- 只用測試覆蓋、沒開畫面看的：
  - 村民小委託在瀏覽器裡按 J 接、走到收件人說話、道謝句與視窗文字（預覽分頁停在背景，`requestAnimationFrame` 被暫停，卡在「生成世界中」）。
  - 墓室石門走路與 Q 撬鎖的訊息、吃肉與包紮的視窗操作、雜貨鋪 H 談價與 P 表演的實際點選。
- 沒有用打包檔重看的批次：第十二批之後的畫面只跑開發伺服器。

## 六、跟規格不同、或我先改了做法的地方（請確認）

1. 對抗的「自然 12」改成「擲到 1～5 或 96～100 加倍」；寶箱失敗拿倒數第二列。
2. 皮甲材料可混皮（`pickCategory` 改成 `pickSpread`），既有配方也能混材質。
3. 馴養只做「掠食撲擊半徑每 5 級 −1 格」；草食動物本來就不逃，沒有行為可改。
4. 盜竊只做墓室石門，沒有上鎖寶箱與偷村民；運動沒有「脫離用共用檢定」，脫離照舊跑遠就結束、只有距離照機動縮短。
5. 奧術、交涉、欺瞞、表演的規格在經濟第二批才接（談價與表演）；奧術仍沒做（沒有魔法物件與遺跡資料）。
6. 學識的「查看看得到數字」改成第一次見到那個物種要花一個動作，記進 `know`，之後免費；洞察的強弱只在第一次判。
7. 委託的「清據點」改看 `clearedAt`（`nestclear`），因為實際清光六隻守衛後人口仍留 52。
8. 村民小委託不新增狀態、不新增動詞；`questclaim` 帶 `count: false`，一次仍只接一筆（與店主共用 `state.quest`）。
9. 村民小委託的收件人從同聚落其他人挑，只有一人時改用店主。
10. 村民小委託在上工時段（07:00～12:00、13:00～18:00）且工作在田或攤位時才給；期限一天、報酬 4～8 枚錢、好感 +1（暫定）。

## 七、沒做（照使用者指示或沒有可接的系統）

- 守衛與犯法、寺院與酒店服務（使用者說先不做）。
- 多筆委託同時進行、放棄委託、委託劇情（人名、物品、分支）、村民個人好感度、村民委託的物品真的進背包。
- 村民的職業、城市第二間店、店裡庫存、打烊後店主回家、偷店裡的東西。
- 食物腐敗與烹調、傷勢的部位效果、流血與感染。
- 介面照 Qud 重排（使用者說跳過）。

## 八、需要 Claude 確認的點

1. 上面第六節 1～10 的做法是否都接受（尤其第 6、7 條改變了原本規格的判定方式）。
2. 委託仍是一筆共用 `state.quest`、村民委託不計入 `quests` 筆數，是否就是要的語意。
3. 田與小委託的條件綁在「工作場所是田或攤位」，村莊沒有攤位時那個人不給委託，這樣可以嗎。
4. 要不要把這份報告併進 `design/FREEBUFF.md`，或保持獨立檔案。

（這份報告已經跟這次修正一起提交；Claude 確認後再決定要不要併進 `design/FREEBUFF.md`、或把 `talk-extra.js` 再拆細。）
