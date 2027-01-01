# 村莊的行業

村民身上帶什麼、村裡有哪些行業、各賣什麼，以及出處。程式在 `src/Engine/Villages/VillageTrades.cs`，貨在 `data/populations/Village.xml` 與 `Wares.xml`。

出處的縮寫：

- Qud：本機 2.0.213 的 `StreamingAssets/Base`（`PopulationTables.xml`、`ObjectBlueprints/*.xml`）與反編譯的 `Assembly-CSharp.dll`。
- DF：`Dwarf Fortress.exe` 裡的店名字串、`data/vanilla/vanilla_entities` 的 `PERMITTED_JOB`。
- 紫色晶石：`G:/Tools/UndertaleModTool/out/Stoneshard/exe_strings.txt`。

## 已經做的

| 誰 | 出現 | 賣什麼、帶什麼 | 屋裡 | 出處 |
|---|---|---|---|---|
| 村民、村長（丘陵、峽谷，一半） | 每個人 | 皮靴、雜貨 1～4 次；另外賣寒地漿果 2～3，每 6000 回合 71% 補貨 | 照住家 | Qud `AppleFarmer`、`AppleFarmerInventory` |
| 村民、村長（丘陵、峽谷，另一半） | 每個人 | 皮靴、蘆葦根 0～2、雜貨 1～4 次；另外賣野豬肉 2d4+10，補貨同上 | 照住家 | Qud `PigFarmer`、`PigFarmerInventory` |
| 村民、村長（其他地方） | 每個人 | 蘆葦根 2～3 | 照住家 | Qud `BaseWatervineFarmer` 的 Vinewafer Sheaf |
| 商人 | 30%，開局村與做買賣的村子一定有 | 雜貨、箭、基本武器護甲、火把、水袋、食物，兩成有藥水或繃帶 | 照住家 | Qud `Village.BuildZone` 的 `If.Chance(30)`、`Tier1Wares`、`GeneralMerchantWares` |
| 鐵匠 | 25%，開局村一定有 | 1 階護甲 5～6 件、2 階 3～4 件、3 階 1 件；銅匕首、銅戰斧、銅長劍各 1；會修東西 | 鐵砧 1、工作台 2～3、桌子 0～2 | 機率、屋裡、修理照 Qud 的工匠（`generateTinker`、`HumanTinker`）；護甲照 `ArmorerInventory`；武器照 `Tier1Wares`；鐵砧是使用者定的，樣子照 Qud 的 `Anvil`，數量照 v0.1 的鐵匠舖 |
| 藥師 | 25%，開局村一定有 | 繃帶 9～11、草藥 2～5、蘆葦根；2 階以上的村子有機會賣藥水 | 桌子 1～2、煉藥桌 0～1、藤籃 2～3 | Qud `generateApothecary`、`Village Apothecary 1`～`5` |
| 肉販 | 25%，包括開局村（使用者定跟鐵匠一樣；Qud 的村莊沒有） | 山豬肉、羊肉，生的或烤過的，一共 2d4+10 份 | 照住家 | 行業：紫色晶石 `npc_butcher`、DF `Butcher's Shop`；數量：Qud `PigFarmerInventory` |
| 皮匠 | 同肉販 | 皮做的衣物 1 階 5～6 件、2 階 3～4 件 | 照住家 | 行業：紫色晶石 `Tanner`、DF `Tanner's Shop`、`Leather clothing shop`；數量：Qud `ShoemakerInventory`、`GloverInventory`、`HaberdasherInventory` |
| 磨坊主人 | 抽到種麥的小聚落 | 麵粉、餅乾，村裡磨好、烤好送來的，各最多 5 份 | 桌子 1、藤籃 1～2 | 行業：紫色晶石 `MillersLostKey`、DF `MILLER` |
| 酒館老闆 | 每個聚落一位（使用者同意） | 葡萄酒、蘋果酒各 4～6 杯；有釀酒工坊的村子多小麥啤酒 | 酒館的椅子 2～4、桌子 1 | 行業：紫色晶石 `Innkeeper`、DF 的 tavern keeper；杯數：Qud `VintnerInventory`；椅子：Qud 坐人的屋子 |

對照時換掉或拿掉的：

- Qud 的工匠賣廢料、資料碟、義肢，都是科幻的，我們沒有，所以鐵匠的貨改用同一個遊戲裡賣護甲的 `Armorer`。那張表另有青銅錠 2～4，我們沒有金屬錠，不放。
- `ArmorerInventory` 只抽身體護甲。我們每一階的身體護甲只有一兩種，改用整張護甲表（含靴子、手套、盾）。
- `Tier1Wares` 還有一把釘頭錘，我們 1 階沒有金屬的鎚，不放。
- 藥師的 Witchwood Bark 換成四種草藥隨機（草藥本來就照它定價）；蜂蜜、Yuckwheat、面罩、派、噴瓶、食譜我們沒有。
- 農夫的草帽、布衣、涼鞋、鐮刀、果醬、蘋果酒、肉乾我們沒有。
- Qud 用水當錢，鐵匠和藥師的錢幣跟商人一樣（4d65−4 枚）。
- Qud 的村民是當地的生物，丘陵與峽谷的名單裡果農、養豬的農夫都有，沒寫比重，所以一人一半。草原這些沒有農夫名單的地方，用種田的 `WatervineFarmer`。

## 貨已經有、機率查不到，還沒做

這些東西遊戲裡已經有，但是 Qud 的村莊沒有這幾種人，DF 與紫色晶石的機率本機查不到，要等使用者定出現的機會。

| 行業 | 可以賣什麼 | 出處 |
|---|---|---|
| 賣魚的 | 魚肉、烤魚肉 | 紫色晶石 `npc_fish_trader`、`npc_fisher` |
| 賣水果的 | 香蕉、芒果、木瓜、寒地漿果 | 紫色晶石 `npc_fruit_trader`；DF `Fruit and vegetable market`；Qud `AppleMerchant`、`BananaRancher` |
| 賣蔬菜的 | 蘆葦根 | 紫色晶石 `npc_vegetable_trader` |
| 裁縫 | 布做的衣物 | 紫色晶石 `npc_tailor`；Qud 的 `HatterInventory`、`HaberdasherInventory` |
| 做弓的 | 短弓、複合弓、箭 | DF `Bowyer's shop` |
| 賣書的 | 舊書 | Qud `BookBinderInventory` |
| 賣礦石的 | 銅礦、鐵礦、銀礦、冰晶礦、石塊 | DF `Stoneworker's Shop`、`Metal craft shop`；PERMITTED_JOB 的 `MINER` |

Qud 另有一處市集（Six Day Stilt），帳篷的比重是有的：蘋果、書、蜂蜜、酒、鞋、醃魚、帽子、手套、雜貨、護甲、槍、炸彈、資料碟各 4，廚師 8，水菸 10，藥師 3，墨水、珠寶、義肢各 1（`StiltTents`）。那是一整區的市集，不是村莊，做市集時可以用。

## 還沒有東西可以賣，不做

| 行業 | 缺什麼 | 出處 |
|---|---|---|
| 木匠賣家具（弓、箭、木盾、木材已經在賣，見 `PLAN.md`） | 木製家具不能買賣 | 紫色晶石 `Carpenter's Workshop`；DF `Carpenter's shop` |
| 賣酒的、釀酒的 | 酒 | 紫色晶石 `npc_wine_trader`、`Brewery`；DF `BREWER`；Qud `VintnerInventory` |
| 賣乳酪的 | 乳酪、奶 | 紫色晶石 `npc_cheese_trader`、`npc_dairytrader`；DF `Cheese market` |
| 養蜂的 | 蜂蜜 | DF `BEEKEEPER`；Qud `BeeKeeperInventory` |
| 珠寶匠、切寶石的 | 首飾、寶石（只有珍珠） | 紫色晶石 `npc_jeweller01gq`；DF `Gem cutter's shop`；Qud `JewelerInventory` |
| 布店、織布的 | 布、布衣 | DF `Cloth shop`、`Woven clothing shop` |
| 骨雕、石雕、陶、玻璃 | 工藝品 | DF `Bone carver's shop`、`Stone furniture shop`、`POTTER`、`GLASSMAKER` |
| 麵包 | 麵包 | 紫色晶石的麵包師 |
| 附魔師 | 附魔 | 紫色晶石 `npc_enchanter_recipeManticore_leave_tavern` |
| 機械師 | 機關零件 | DF `Mechanic's Shop` |

## 修理

照 Qud 的 `TradeUI.DoVendorRepair`：交易畫面選到壞掉的東西按 R。價錢是 5＋價值÷25（捨去小數，至少 5），乘上幾個；價值用沒壞時的價，不看自我與聲望。修好只拿掉「壞了」，剩多少生命不變。

Qud 太複雜的東西工匠修不了，看的是零件的等級，我們的東西沒有這個等級，所以都修得了。

## 房子

Qud 的房子樣式（`Villages_BuildingStyle`）有方屋、圓屋、帳篷、拼圖樣四種，機會一樣。做了方屋與圓屋；帳篷要帆布牆，拼圖樣要它的圖檔。每一間各抽一次，照 `Village.BuildZone`。

屋子的用途（`Villages_BuildingTheme_Standard`）：住家 100，其他合起來 30。其他裡做了坐人的（10，椅子 2～4）與儲藏室（16，藤籃 3～4）；醫療、刑求、兒童、豪華、行業、水、學者、工藝、存放液體的擺設我們沒有。

店與住家以外的房子在 `WorkHouses`，東西在 `data/blueprints/Works.xml`：

| 房子 | 裡面 | 出處 |
|---|---|---|
| 穀倉 | 糧箱 3、木桶 2 | 舊版 v0.1.7 的 `barn` |
| 熔爐 | 熔爐 1、工作台 1、藤籃 1～2 | DF `Smelter`；爐子的數值照 Qud `Kiln` |
| 鞣皮場、漁屋、鋸木場 | 工作的架子 2，木桶或藤籃 1～2 | DF `Tanner's Shop`、`Fishery`、`Sawmill`；裡面幾樣是自訂 |
| 磨坊 | 手推磨 2、藤籃 1～2 | DF `Quern`；裡面幾樣是自訂 |
| 釀酒工坊 | 蒸餾器 2、木桶 2 | DF `Still`；裡面幾樣是自訂 |
| 曬藥房 | 曬藥架 2、藤籃 1～2 | 自訂 |
| 豬圈、馬廄 | 飼料槽 2，豬或馬 2～6 | 隻數照 Qud 市集牲口欄的山羊；豬的數值照 Qud `Pig` |
| 書庫 | 書架 3～4（一座 0～1 本）、桌 1、椅 1～2 | Qud `VillageBookshelf`；幾座是自訂 |
| 瞭望塔 | 瞭望台 1、椅 1 | 舊版的 `village-tower`；紫色晶石 `Watchtower` |
| 墓地 | 一格隔一格的墓碑，三成空位 | 舊版的墓地 |
| 鎮公所 | 公文桌 2、椅 3、藤籃 1 | 舊版的 `hall` |
| 兵營 | 床 5、藤籃 1；衛兵 5 | 舊版的 `barracks`；衛兵的裝備與力量照 Qud 守望者的出身（`StartingGear_Warden`），站定點照 Qud `Guard`，人數照床數 |
| 城堡 | 王座 1、桌 2、椅 4、藤籃 2 | 舊版的 `castle`；王座的數值照 Qud `Throne` |
| 焦屋 | 沒有東西，牆塌掉三成 | 自訂 |

## 作息

| 做什麼 | 規則 | 出處 |
|---|---|---|
| 睡床 | 有自己的床的 22:00 睡到天亮（`plan/world.md`「聚落的房間」）；沒有的晚上沒事做時走去自己村子的空床睡 150、375 或 600 回合，一張床 50 回合內只給一個人 | Qud `Bed` 的 `IdleQueryEvent`、`AttemptSleep` |
| 不睡的 | 沒有自己的床的鐵匠、藥師 | Qud `HumanTinker`、`HumanApothecary` 的 `NoSleep` |
| 坐椅子 | 每次沒事做，每張椅子 1%；在旁邊就坐，遠的要 1d40 大於距離；坐著的也是 1% 站起來；一張椅子 50 回合內只給一個人 | Qud `Chair` 的 `IdleQueryEvent` |
| 工作 | 白天閒下來要走走時，去一個工作的地方站著做，一個地方 50 回合內只給一個人 | DF 的村民在工坊做事；怎麼挑、站多久跟酒館一樣 |
| 買東西 | 一般村民一天一次：還沒買的，每次沒事做 25% 去最近、有貨可買的店，到了買一份日常的貨 | 25% 照 Qud `AIShopper`；真的買東西是使用者定的，一天一次、每樣留一份是 Claude 定的 |

逛店在 Qud 是市集（Six Day Stilt）的客人才有，生成村莊時會拿掉；使用者指定要做，所以機率照市集的。
