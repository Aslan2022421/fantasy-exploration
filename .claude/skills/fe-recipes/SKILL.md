---
name: fe-recipes
description: >
  Fantasy Exploration（C#、SadConsole）的現成做法：加一種區域、生物、行業、任務、存檔欄位時要連哪些地方一起改，
  已有哪些共用函式，以及實玩截圖、跑測試、打包的腳本。改這個專案的程式或資料之前先讀。
---

# Fantasy Exploration 的現成做法

動手前照這個順序，少走回頭路：

1. **先弄對要做什麼。** 使用者提到某個遊戲的東西（例如 Six Day Stilt），先打開本機檔案看它實際長什麼樣，再用一兩句講出理解，他點頭才寫。看錯就會整份重做。
2. **查出處。** 行為和數字都要對到 Qud、DF 或紫色晶石的檔案。「哪些地方會有」這種條件也算數字，查不到就先問，不自己訂。
3. **找現成的函式。** 見下表；沒有再看已裝套件，最後才自己寫。
4. **照檢查表改。** `references/checklists.md`：加區域、生物、行業、任務、存檔欄位各一張。
5. **只跑相關測試**，改到不再動了，才跑 `/simplify`、`/code-review`，最後實玩一次、打包、提交；改到生成或存檔的，合併前再跑一次全部測試。

## 已有的共用函式

| 要做的事 | 用這個 |
|---|---|
| 把一區切成一塊一塊的地 | `RegionMap.Open`（空地）、`RegionMap.Around`（繞開路或牆）、`Largest`（塊裡最大的長方形） |
| 長方形的格子、外框、縮一圈 | `Rect.Cells`、`OnEdge`、`Contains`、`Shrink` |
| 畫一條彎的路 | `RoadShape.Draw`；只要路徑用 `RoadShape.Route`；世界的路從哪進來用 `RoadShape.Mouths` |
| 走不走得到 | `ZoneBuilder.Reachable`（八方向） |
| 走到某一格、開門 | `Pathfinder.Toward`；冒險者用 `Pathfinder.FirstStep` |
| 看得到哪裡 | `Fov.Compute` |
| 由近到遠找空格 | `GameState.Around`、旁邊八格 `GameState.Neighbors` |
| 照比重抽、照表生東西 | `Populations.Roll`、`Populations.Create` |
| 放村子的東西、人 | `VillageBuilder.Put`、`Place`；主人自動是 `Zone.VillageFaction` |
| 牆或路的線條字 | `Roads.Glyph` |
| 平滑的雜訊 | `Noise.At`、`Noise.Fractal` |
| 那一格是哪種地形、要什麼地面 | `ZoneManager.TerrainAt`、`Terrains.Tag` |
| 住著哪種地形的生物、第幾階（近處的水照岸邊） | `ZoneManager.WildAt`、`SurfaceTierAt` |
| 是不是水、是不是湖或海 | `TerrainFeatures.IsWater`、`IsOpenWater`、`IsSea` |
| 從開局村走不走得到（要玩家去的東西都要先問） | `ZoneManager.CanReach` |
| 由世界種子開新的亂數或雜訊 | 先用 `Geography.Seed(種子, 用途)` 打散 |

## 腳本

從專案根目錄執行；每個都自己印結果，失敗時結束代碼不是 0。

| 指令 | 做什麼 |
|---|---|
| `python .claude/skills/fe-recipes/scripts/test.py Villages RoadTests` | 編譯後只跑這一枝與這一類，列出最慢的幾項 |
| `python .claude/skills/fe-recipes/scripts/test.py` | 編譯後跑全部測試（改到生成或存檔的，合併前跑一次，先問使用者什麼時候可以跑；其他改動不用） |
| `python .claude/skills/fe-recipes/scripts/play.py <種子> <圖片資料夾>` | 視窗開在螢幕外，從主選單玩一遍並存圖。要走別的路線就改 `play/Scenario.cs` |
| `python .claude/skills/fe-recipes/scripts/publish.py` | 打包、換上根目錄的執行檔並核對大小 |

## 容易踩到的

- 測試只編測試專案，不會重編 `tools/Measure`。不然量到的是舊引擎；量測前先跑一次 `test.py TreeTests`，它會先編整個方案。
- 這些腳本只用 4 個核心、每支程式最多 5 GB 記憶體、一次只准跑一批，使用者的電腦才不會變慢（`common.py`）。不要直接下 `dotnet build`、`dotnet test` 繞過去；測試在跑的時候不要同時截圖或打包。
- 改了地圖生成，「沒動到的地方」要證明：同樣的種子，新舊兩版各把整區印成字再比。
- `ZoneManager` 的路、國家、據點、遺跡、洞口都是用到才算，互相問會繞圈。新的判斷要能在 `pickingCaves` 時直接回答。
- 亂數編號（`…Salt`）不能重複：`git grep -n -E "Salt[A-Za-z]* = [0-9]+" -- src/Engine`，挑沒用過的。`ZoneSeed` 也有直接寫數字的地方，一起搜。
- 廣場、門口、帳篷口之後還會放水井、營火、家具。先放的東西要替後放的留位置，不然會堵住人。

## 通用的避雷範例

旁邊五份是外來的技能，原文沒有改。動手前讀對應那份的 `Gotchas`，做完照它的檢查步驟（`Check it`、`Validate`）挑用得上的測：

| 要做的事 | 讀哪一份 |
|---|---|
| 地圖生成、掉落表、種子 | `procedural-gen` |
| 回合排程、視野、生怪 | `roguelike` |
| 裝備加成、狀態效果、任務進度 | `rpg` |
| 製作、採集、食物、飢渴 | `survival-crafting` |
| 村民對話、選項的花費與條件 | `dialogue-systems` |

- 只取避雷、檢查與資料結構。數字、機率、保底、資源重生、升級節奏這類設計建議不採用，以有出處的為準。
- 裡面叫你去問使用者的步驟略過，照專案的 `CLAUDE.md` 決定要不要問。
- 範例是 Python 或 GDScript，改寫成 C#。提到的其他技能沒有裝，略過。
