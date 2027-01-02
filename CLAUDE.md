# Fantasy Exploration 的工作規則

給在這個專案工作的 Claude（包括子代理與雲端工作階段）。使用者提供概念、決定好不好玩，Claude 寫程式。

## 開工前

- 讀 `design/PLAN.md`（很短）：現在要做什麼、等使用者決定什麼，和規格的目錄。規格照主題放在 `design/plan/`，只讀這次用到的那一段；別處寫「見 PLAN「某某」」的也照目錄找。做完在那一段打勾，並更新 `PLAN.md` 的「還沒做的」。規則以 `design/` 為準。v0.2 起是新引擎（C# 加 SadConsole，照 Caves of Qud 的框架），舊的 JavaScript 版在標籤 `v0.1.7`。
- 改程式或資料之前讀 `.claude/skills/fe-recipes/SKILL.md`：已有的共用函式、加區域／生物／行業／任務／存檔要連哪些地方一起改、測試與實玩截圖與打包的腳本。做地圖生成、回合規則、裝備與任務、製作與食物、對話時，再照它的「通用的避雷範例」讀旁邊對應的那份（數字不採用）。
- 使用者交代的規格照做。做不到或互相衝突的那一項先擱著，不換成近似的做法；其他部分照規格做完，在回報裡逐條列出，由使用者決定。

## 指令

dotnet 在 `C:\Program Files\dotnet\dotnet.exe`（.NET 10 SDK）。

- `dotnet build FantasyExploration.sln`：建置。
- 測試一律用 `python .claude/skills/fe-recipes/scripts/test.py`，不直接下 `dotnet build`、`dotnet test`：使用者會同時用這台電腦，腳本只用 4 個核心、每支程式最多 5 GB 記憶體、不留背景程式，而且一次只准跑一批（實玩截圖與打包也算）。
  - 測試照引擎的分枝放在 `tests/Engine.Tests/<枝>/`，新測試放進它測的那一枝。
  - 改到一半：`test.py 枝名` 跑那一枝（例如 `test.py Villages Trade`），或寫類別名只跑那一類；也可以用 `--changed` 看 git 改了哪裡自己挑，牽連很廣時改跑改到的那幾枝，改到大家都用的底層才停下來。它只比對名字，可能漏挑，所以改到的枝要自己補上。
  - 跑完會列出最慢的幾項。好幾個測試要看同樣的世界時共用一份，只讀不改，不要每項重新生成：東西多的用 `IClassFixture`（跑完就放掉，例 `OutskirtsTests`），或只記下要檢查的數字（例 `RuinThingsTests`）。
  - 合併前：改到生成（世界、地形、聚落、人名、據點）或存檔的，才不接參數跑一次全部（2000 多個，約 5 分鐘）；其他改動跑改到的那幾枝就好（使用者定，2027-01-02）。都必須通過（看它自己的結束代碼）。`--fast` 有 1700 多個，也當成跑全部。這兩種跑之前先問使用者什麼時候可以跑；規格還在談的時候不跑。
- 寫測試：不需要村子的用 `new GameState(種子, openField: true)`，只鋪地面，不用生成整個村莊再清掉。單獨跑超過 3 秒的（多半是掃好幾個世界、算機率）標 `[Trait("Speed", "Slow")]`。
- `python .claude/skills/fe-recipes/scripts/test.py TreeTests`：檢查各枝有沒有越界，約 10 秒；改到 `src` 就跑一次。
- `dotnet run --project src/Game`：開遊戲視窗試跑。
- `dotnet publish src/Game/Game.csproj -c Release -o <暫存資料夾>`：打包成單一個 `FantasyExploration.exe`（執行環境與 MonoGame 的系統函式庫都包在裡面，約 80 MB），再複製到專案根目錄改名 `Fantasy Exploration.exe`。使用者雙擊這個檔玩；程式改完、該跑的測試過了就直接重新打包換上，不用問（使用者定，沒換他就不能試玩），回報時寫明打包的是哪個提交。
- 用之前先讀已裝套件實際提供的功能（NuGet 快取 `~/.nuget/packages/<套件>/<版本>/lib/net10.0/*.xml` 的文件註解），有現成的就不自己寫。

## 程式

- C#（.NET 10），SadConsole 10（MonoGame 當畫面），xUnit 測試。
- 程式像樹狀圖，一個主題一枝、一枝一個資料夾：哪裡要改就動那一枝，別枝只能問它結果或叫它做事，不能直接改它裡面的東西。有哪幾枝與規矩在 `design/plan/tree.md`，越界時 `TreeTests` 會報錯。
- 資料夾：`src/Engine`（規則，不碰畫面）、`src/Game`（SadConsole 的畫面與按鍵，入口 `Program.cs`）、`tests/Engine.Tests`、`data/`（資料，一類型一資料夾，條目帶 `id`）、`assets/`（隨遊戲帶走的檔案）、`tools/`（原料）。
- 依賴只往下走：`Game` 可以讀 `Engine`，`Engine` 不讀 `Game`。規則要能不開視窗測。
- 一個檔案管一件事，超過 300 行就拆。
- 地圖照 DF 冒險模式：一格一個字，CP437 字集（`assets/glyphs/cp437/cp437.txt` 是從 PxPlus IBM BIOS 轉出的 8×8 點陣，不要手改），字的選法照 DF，顏色用 Qud 的 16 色，地面底色跟著時刻與深度變（`Palette`、`MapBackground`，規格見 PLAN「重核遊戲基礎」）；冒險者畫 `@`，生物與村民照 DF raws 的字，顏色照 PLAN 的對照換成 Qud 的。
- 註解用繁體中文，寫現在怎麼運作、為什麼；試過什麼、原本怎樣寫進提交訊息。
- 不使用區塊鏈、挖礦、虛擬貨幣的概念與用語。

## 素材

加任何外部素材（字型、圖、資料、規則文字）都要在 `CREDITS.md` 補一筆：來源、作者、授權、有沒有修改，授權全文放在素材旁邊。

## git

- 每個階段一支短分支，名稱先問使用者；合併由使用者決定。
- `main` 是現在的主分支（v0.2 起的新引擎）；在工作分支上做，使用者同意才快轉合進 `main` 並推送。舊版都在標籤裡，見 `design/PLAN.md` 開頭。
- `bin/`、`obj/`、根目錄的 `Fantasy Exploration.exe` 不進 git。

## 文件與文字

- 開發日誌在使用者電腦上的 Obsidian vault，不在這個儲存庫；雲端工作階段在回報裡寫好要加進日誌的那一段。
- 一律繁體中文、台灣用語；全形標點，引號用「」；中文與英文、數字之間加半形空格。日期 YYYY-MM-DD。
