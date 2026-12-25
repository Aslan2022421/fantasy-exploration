# 地上的液體、兩種黏怪、疾病

FE4 第 3 塊（2026-12-25）。數字與行為照本機 Caves of Qud 2.0.213：程式用 ilspycmd 還原 `Assembly-CSharp.dll`，資料在 `CoQ_Data\StreamingAssets\Base`。名字都是暫名，候選在第 7 節。

## 1. 做了什麼

| 項目 | 怎麼運作 | Qud 的出處 | 我們的程式 |
|---|---|---|---|
| 滑倒 | 踩進會滑的一灘，擲敏捷；沒過就往隨機一個方向滑一格，那邊進不去就留在原地，滑過去的那格也滑就接著滑。不到 200 份才滑 | `BaseLiquid.ObjectEnteredCell` | `LiquidVolume.StepOn`、`GameState.Slide` |
| 滑的難度 | 5＋DiminishingReturns(份數, 0.3)，最高 24。1 份 5、30 份 9、199 份 15 | `Liquids.xml` 的 slipperySaveTarget、`GetSlipperySaveDifficulty` | `SlipDifficulty` |
| 黏住 | 踩進樹液，擲力量或敏捷（取高的），沒過就卡住 12 回合；走開或攻擊前要先掙脫（原有的卡住效果），那一灘沒了也脫困 | `ObjectEnteredCell`、`Stuck` 的 DependsOn | `StepOn`、`StuckEffect.HeldBy` |
| 黏的難度 | 1＋DiminishingReturns(份數, 0.1)，最高 24。1 份 1、500 份 10 | `GetStickySaveDifficulty` | `StickDifficulty` |
| 沾濕 | 踩到、倒在身上、濺到都會沾。最多沾到「力量＋堅韌＋部位數」份，東西照重量；站著先沾到腳上穿的，越深越往上；游泳時全身與背包都溼 | `LiquidVolume.ProcessContact`、`GetMaximumLiquidExposureEvent` | `LiquidVolume.Contact.cs` |
| 多久乾 | 每回合每一份各自滴到地上、染在東西上或乾掉，機率照各液體；還站在同一灘裡不會乾 | `LiquidCovered.ProcessDynamics` | `LiquidCoveredEffect` |
| 沾濕的作用 | 體溫往 25 靠：著火時淋水會降溫，樹液反而燒得更旺；火把沾到不易燃的會熄，溼的時候點不著 | `ProcessExposure`、`TorchProperties` | `LiquidVolume.Chill`、`Torch.GotWet` |
| 染上 | 只有東西會，不會自己掉；沾著水時慢慢洗掉 | `LiquidStained` | `LiquidStainedEffect` |
| 清潔 | 對水袋、井、河水選「清潔」：用 1 份水、1 個動作，洗掉自己、裝備、背包裡沾到與染到的，流到腳下。混了別的水要夠乾淨才行 | `CleanWithLiquid`、`IsLiquidUsableForCleaning` | `GameState.CleanWith` |
| 倒在自己身上 | 「倒」多一個選項；倒在有生物的那一格會淋到牠 | `LiquidVolume.Pour`、`PourIntoCell` | `GameState.PourOnSelf` |
| 流血、濺血 | 流血每回合 50% 弄髒腳下的東西與自己，沒流進一灘裡再有 5% 留下一灘；近戰打中要害時自己與周圍 8 格各自濺到，10% 留下一灘 | `Bleeding.ProcessBleeding`、`GameObject.Bloodsplatter` | `GameState.Bled`、`Splatter` |
| 倒在污泥裡 | 200 份以上：抽 3 次、每次 75% 讓一樣金屬生鏽。精金沒有金屬標籤，不鏽 | `RustOnGoingProne` | `GameState.FellInLiquid` |
| 喝 | 黏液混亂 3d6 回合（閃避與心靈護甲 −5、心智 −7）；污泥中毒 1d4+4 回合、(1d2+2)d2、等級 10；樹液算點心；血與軟泥只寫一句 | `ConfuseOnDrink`、`PoisonOnDrink`、`SnackOnDrink` | `GameState.DrankEffect` |
| 危險的先問 | 走進標了危險的液體要再走一次才進去，喝之前跳視窗；選項可以關 | `GameObject.Move`、OptionConfirmDangerousLiquid | `AsksBeforeDanger` |
| 自動走路與尋路 | 自動動作不走進樹液；尋路時會滑的、黏的、髒的比較難走 | InterruptAutowalk、`GetNavigationWeight` | `Pathfinder.StaysAshore`、`Zone.WaterWeight` |

Qud 標成危險的只有酸、熔岩、中子流，我們都沒有來源，所以「先問」現在遇不到，用測試的液體驗過。

## 2. 液體來源表

有來源才加。加了 5 種，連原有的水共 6 種。

| Qud 的液體 | 我們有沒有來源 | 加了嗎 |
|---|---|---|
| Water 水 | 河、湖、沼澤、水塘、井、水袋 | 原本就有 |
| Blood 血 | 會流血的生物（Qud 沒寫 BleedLiquid 就是血） | 加，「血」 |
| Slime 黏液 | 史萊姆（Gelatinous Wedge）、水母（Plasma Jelly）、兩種黏怪流的都是；黏怪窩的地上 | 加，「黏液」 |
| Sap 樹液 | 食人花（Lagroot）、樹人（Irritable Palm）流的 | 加，「樹液」 |
| Sludge | 褐黏怪死了濺出來 | 加，「污泥」 |
| Ooze | 黑黏怪死了濺出來 | 加，「軟泥」 |
| Gel 凝膠 | 沒有（Qud 是會動的家具與 Nephal 流的） | 不加 |
| Salt 鹽 | 沒有：我們的沼澤、大湖、珊瑚礁一開始就定成淡水 | 不加 |
| Ink 墨 | 沒有（Qud 是海膽流的） | 不加 |
| Oil 油 | 沒有（Qud 是機器人與 Dawning Ape 流的，我們的猿借的是 Albino ape） | 不加 |
| Honey、Wine、Cider、Wax 蜂蜜、酒、蘋果酒、蠟 | 沒有：村莊不賣，也沒有蜂窩、燭台。「蠻力蜜」是藥水，不是液體 | 不加 |
| Asphalt 瀝青、Acid 酸、Lava 熔岩、GreenGoo 綠膿 | 沒有這種地形與生物 | 不加 |
| Putrescence 腐液 | 沒有。我們喝太多會吐，但 Qud 的嘔吐灘（VomitPool）只有定義，程式與資料檔都沒用到，查不到吐了會留下什麼 | 不加 |
| Algae、Convalessence、PrimordialSoup | 沒有 | 不加 |
| BrainBrine、CloningDraught、NeutronFlux、Sunslag、WarmStatic | 科幻，不做 | 不加 |

各液體的數字在 `data/liquids/*.xml`，照 `Liquids.xml` 原樣搬。

## 3. 兩種黏怪

| | 褐黏怪 `BrownJell` | 黑黏怪 `BlackJell` |
|---|---|---|
| Qud | Brown Sludge | Black Jel |
| 等級／生命／護甲 | 18／25／3 | 18／25／3 |
| 力量／敏捷／堅韌／心智 | 31／7／18／1（BaseOoze 第 4 階的平均） | 同左 |
| 打中 | 2d2；15% 讓身上一樣東西生鏽（RustOnHit 預設值，跟規格一樣） | 2d2；Qud 100% 要擲堅韌、難度 25，沒過就染病，**先不傳染** |
| 死了 | 自己與周圍 8 格各 80% 一灘污泥，251～500 份 | 同左，是軟泥 |
| 屍體 | 沒有（CorpseChance 0） | 沒有 |

出現的地方：Qud 有兩處。一處是各階洞穴的黏液窩（`Tier2～8CavePopulation` 的 Lairs，權重 5），裡面 1% 是黏怪窩（`JelLair`）；另一處是 Golgotha 的地城，我們沒有這個地方。對應到我們的第 4、5、7 階洞穴（`Cave 4、5、7`），權重 5：

- 依據：牠們在 `Creatures.xml` 的第 4 階、等級 18。Qud 第 2、3 階也抽得到，我們從第 4 階開始。
- Qud 的窩 99% 是變形蟲，我們沒有，照 PLAN「只取我們有的」全算黏怪窩，所以比 Qud 常見。要改稀有就調 `Creatures.xml` 的權重。
- 窩裡是黑 1～3、褐 1～3、黏液 4～36 灘，照 `JelLair`，拿掉藍色與綠色的。

## 4. 疾病：兩種都不開放

解藥是每一局開局隨機抽的（`XRLCore.CreateCures`），抽的名單是 `Liquids.xml` 的標籤：

- 硬腿 Ironshank：喝一口同時含有**凝膠**與抽到的那一種的液體。
- 爛舌 Glotrot：喝一口三種混合、而且容器**正在燒**的液體，最多的那一種要是第三種。第一、二種從材料抽，第三種從基底抽，不重複。

| Qud 的液體 | 硬腿的材料 | 爛舌的材料 | 爛舌的基底 | 我們有嗎 |
|---|---|---|---|---|
| Gel 凝膠 | 一定要 | | | **沒有** |
| Asphalt 瀝青 | 會抽到 | 會抽到 | | **沒有** |
| Blood 血 | 會抽到 | 會抽到 | | 有 |
| Honey 蜂蜜 | 會抽到 | 會抽到 | 會抽到 | **沒有** |
| Oil 油 | 會抽到 | 會抽到 | | **沒有** |
| Sap 樹液 | 會抽到 | 會抽到 | 會抽到 | 有 |
| Wine 酒 | 會抽到 | 會抽到 | 會抽到 | **沒有** |
| Cider 蘋果酒 | | 會抽到 | 會抽到 | **沒有** |
| Salt 鹽 | | 會抽到 | | **沒有** |
| Water 水 | | | 會抽到 | 有 |

- 硬腿缺凝膠（一定要用），另外會抽到的 6 種裡缺瀝青、蜂蜜、油、酒。
- 爛舌的材料 8 種裡缺瀝青、蘋果酒、蜂蜜、油、鹽、酒；基底 5 種裡缺蘋果酒、蜂蜜、酒。另外要能讓容器著火，我們的物品沒有體溫、不會燒。
- 所以沒有寫疾病的程式：黑黏怪打中、喝軟泥、倒在軟泥裡都不會得病。

以後要開放時的數字：怎麼得是層數偶數得硬腿、奇數得爛舌；潛伏期每 1200 回合擲堅韌對 13，好轉到 −2 痊癒，惡化到 3 或滿 5 天發病。硬腿發病扣移動速度 6～10，每 4800 回合再扣，最多 80，每 15 點加 1 護甲；喝了解藥後每 1200 回合減 6～10。爛舌每 1200 回合惡化一階，到第 3 階舌頭爛掉、不能說話。

## 5. 跟 Qud 不一樣的

| 我們 | Qud | 原因 |
|---|---|---|
| 牆、家具、地面不會沾到血 | 都會 | 我們的地面是一格一個物件，全部記會讓存檔變大 |
| 倒出來、滴下來的會乾，濺出來的血與黏怪留下的不會 | 結果一樣：倒在地上的會混進地面的鹽才會乾，純的不乾 | 我們的地面沒有鹽，用 `Lasting` 分開 |
| 灑進河裡、湖裡的直接沖掉 | 混進去 | 我們的河水是用不完的 |
| 滑出地圖邊緣就留在原地 | 會滑到隔壁區 | 簡化 |
| 沒有裝備欄的生物只算身體沾到，部位數當 0 | 每種生物有自己的部位 | 我們的動物沒有部位 |
| 染上、洗掉時照比例扣成分 | 一份一份隨機抽 | 簡化，平均一樣 |
| 沾到什麼寫在狀態裡，生物的名字不變 | 名字前面加形容詞 | 名字會出現在每一句訊息裡 |
| 地上的字沿用 `~`、`≈` | 圖塊 | 200 份以上畫 `≈`，跟水塘一樣 |

清潔時洗下來的會流到腳下，站著不動可能又沾到一點，Qud 也是這樣，走開就好。

## 6. 沒有做的

- 沒有來源的液體（第 2 節）、兩種疾病（第 4 節）。
- 走過自動裝進容器：不在這一塊的四件事裡，D4-4 還留著。
- 結冰才會滑的水：我們沒有結冰。
- 黏怪濺開時 25% 冒出鰻魚：沒有鰻魚。Cudgel_Bludgeon：技能不做。
- 射箭濺血：Qud 只有技能的瞄準射擊才濺。
- 防滑的裝備（Stable）、會浮在液體上的（飛行、鑽地）：我們沒有。
- 液體導電、蒸發成氣體、結凍成固體：沒有對象。

## 7. 名字候選（使用者最後選）

本機沒有 Dungeon World 的 `Monsters.xml`，只對了矮人要塞（下稱 DF，`data\vanilla`）與 Qud。DF 沒有生鏽或染病的黏怪，最像的是洞穴軟怪。

| 暫名 | 候選 | 出處 |
|---|---|---|
| 褐黏怪 | 鏽泥怪、褐凍怪、洞穴軟怪 | 讓金屬生鏽這件事；Qud 的 brown jell；DF 的 cave blob（`creature_next_underground.txt`，字 `o`） |
| 黑黏怪 | 黑凍怪、腐泥怪、黑漿怪 | Qud 的 black jell；Qud 的 putrid ooze；DF 的 goo（黑色） |
| 血 | 血、鮮血 | DF 的 BLOOD_TEMPLATE；同義 |
| 黏液 | 黏液、滑液、黏涎 | DF 的 SLIME_TEMPLATE、Qud 的 slime；後兩個是同義的說法 |
| 樹液 | 樹液、樹汁、樹脂 | Qud 的 sap；後兩個是同義的說法 |
| 污泥 | 鏽泥、褐泥漿、污泥 | 讓金屬生鏽這件事；Qud 的 brown sludge；`TABLE.md` 的譯名 |
| 軟泥 | 黑軟泥、黑漿、軟泥 | Qud 的 black ooze；DF 的 GOO_TEMPLATE（黑色）；`TABLE.md` 的譯名 |

## 8. PLAN.md 該怎麼改（這個分支不動它）

- D4-4：只剩「走過自動裝進容器」，其他都做了。先不打勾，寫明剩這一項。
- D7-4：可以打勾。打中生鏽、倒在污泥裡都有了；「在生鏽的生態生成」我們沒有那種生態。
- D6-5：生鏽有生物用了；染病沒開放。
- D8-9：滑倒、黏住做了；自動裝液體還沒。
- D4-10、D5-2 的疾病：擱著，缺的液體見第 4 節。
- D10-11：黏住做了。
- D10-12：多兩種黏怪。

存檔是第 44 版。這一塊沒有用到新的亂數編號（80～84 都空著）：滑倒、濺血用遊戲進行中的亂數，黏怪窩用那一區原本的亂數。
