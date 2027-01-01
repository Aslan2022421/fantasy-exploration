# 出處與授權

遊戲隨附或改作的外部素材。加新素材時在這裡補一筆，授權全文放在素材旁邊。

## 地圖字型（CP437）

- 檔案：`assets/glyphs/cp437/cp437.txt`
- 來源：PxPlus IBM BIOS，出自 The Ultimate Oldschool PC Font Pack，(c) 2016-2020 VileR，<https://int10h.org/oldschool-pc-fonts/>
- 授權：CC BY-SA 4.0，<https://creativecommons.org/licenses/by-sa/4.0/>；全文見 `assets/glyphs/cp437/LICENSE-oldschool-pc-font-pack.txt`
- 修改：把字型的 CP437 字轉成 8×8 點陣的字元檔（標籤 `v0.1.7` 的 `tools/cp437/make.mjs`）。這個字元檔，以及再轉出的 `assets/fonts/sadconsole/cp437_8x8.*`，同樣以 CC BY-SA 4.0 釋出。
- 原字型 `tools/cp437/PxPlus_IBM_BIOS.ttf` 只用來產生字元檔，不隨遊戲散布。

## 介面字型

- 檔案：`assets/fonts/sadconsole/ui_zh_9x22.*`、`ui_zh_wide.txt`
- 來源：Noto Sans TC 可變字型 2.04 版（Windows 11 內附的 `NotoSansTC-VF.ttf`），(c) 2014-2021 Adobe，保留字型名稱 Source，<https://github.com/notofonts/noto-cjk>
- 授權：SIL Open Font License 1.1（寫在字型檔的授權欄）；全文見 `assets/fonts/OFL-noto-sans-tc.txt`
- 修改：`tools/fonts/make_fonts.py` 轉成 9×22 的點陣圖，英數縮窄成等寬，只收 Big5 與遊戲用到的字；轉出來的檔案同樣以 OFL 1.1 釋出。原字型檔不放進專案。

右上按鈕的圖示（`buttons_36x44.*`）是同一支程式自己畫的。

## 物種名單與體型

- 檔案：`data/blueprints/Creatures.xml`、`Wildlife*.xml` 的一部分生物名（中文名是自取的）；原始資料在標籤 `v0.1.7` 的 `data/species/`
- 來源：System Reference Document 5.2.1，(c) Wizards of the Coast LLC。名單只取 SRD 5.2.1 收錄的生物，不取只在 OGL 名單上的怪物
- 授權：CC BY 4.0，<https://creativecommons.org/licenses/by/4.0/legalcode>
- 出處聲明：This work includes material from the System Reference Document 5.2.1 ("SRD 5.2.1") by Wizards of the Coast LLC, available at <https://www.dndbeyond.com/srd>. The SRD 5.2.1 is licensed under the Creative Commons Attribution 4.0 International License, available at <https://creativecommons.org/licenses/by/4.0/legalcode>.
- 核對：這段聲明讀自轉載 SRD 法律段的網頁（<https://rules.omnisgm.com/en/dnd/srd-5.2/legal/>），還沒對照官方 PDF 原文，上架前要核對一次
- 修改：只取名字當參考；數值不用 SRD 的

## Dungeon World 的怪物

- 檔案：`data/blueprints/Wildlife2.xml` 的食人魔、蜥蜴人、九頭蛇，`Wildlife3.xml` 的 9 種
- 來源：Dungeon World，Sage LaTorra、Adam Koebel，<https://github.com/Sagelt/Dungeon-World>，`text/monster_settings/`（作者名照出版的書，儲存庫的 README 與 LICENSE 沒有寫）
- 授權：CC BY 3.0，<https://creativecommons.org/licenses/by/3.0/legalcode>
- 修改：只用怪物的種類與概念，中文名與描述是自己寫的，數值不用它的

## 世界簡介卡的空格與選項

- 檔案：`data/world/Card.xml`
- 來源：《奇幻探索物語 Quest》中文翻譯的「構築一個世界」，<https://hazmole.github.io/quest-zh-release/guide/build-a-world/>
- 授權：原書只有「Quest Creators Resource」部分是 CC BY 4.0，「構築一個世界」在不在裡面、譯本的授權，上架前要確認
- 修改：只參考空格的分法與選項的方向，句子都是自己寫的，不收書裡的文字

## Dungeon World 的人名

- 檔案：`src/Engine/Ruins/RuinHistory.cs` 的 40 個人名（史事裡的人）
- 來源：Dungeon World，Sage LaTorra、Adam Koebel，<https://github.com/Sagelt/Dungeon-World>，各職業建議的人類名字
- 授權：CC BY 3.0，<https://creativecommons.org/licenses/by/3.0/legalcode>
- 修改：從人類的名單挑 40 個音譯成中文；古國名、遺跡名與史事的句子是自己寫的

## 村民的人名、國名與聚落名

- 檔案：`data/names/Names.xml`，原文對照在 `design/names.md`
- 來源一：Dungeon World，Sage LaTorra、Adam Koebel，各職業建議的名字，CC BY 3.0，<https://creativecommons.org/licenses/by/3.0/legalcode>
- 來源二：Fantasy Map Generator，Max Haniyeu（Azgaar），`src/data/name-bases/`，MIT，<https://github.com/Azgaar/Fantasy-Map-Generator/blob/master/LICENSE>
- 修改：挑選後音譯成中文

## Azgaar 的種族分布

- 檔案：`src/Engine/History/Nations.cs`（種族怎麼分布、國家怎麼佔地）、`data/races/Races.xml` 的 `Branches`
- 來源：Fantasy Map Generator，Max Haniyeu（Azgaar），<https://github.com/Azgaar/Fantasy-Map-Generator>，`src/model/society/cultures-generator.ts`
- 授權：MIT，Copyright 2017-2024 Max Haniyeu (Azgaar)，<https://github.com/Azgaar/Fantasy-Map-Generator/blob/master/LICENSE>
- 修改：用 C# 重寫，只取擴張的規則與數字；沒有用到氣溫、高度、河流的部分

## Azgaar 放城鎮的距離

- 檔案：`src/Engine/World/SettlementSites.cs`（分數乘隨機數、從高到低放、彼此隔多遠）
- 來源：Fantasy Map Generator v1.99，Max Haniyeu（Azgaar），<https://github.com/Azgaar/Fantasy-Map-Generator/blob/v1.99/modules/burgs-and-states.js>
- 授權：MIT，Copyright 2017-2024 Max Haniyeu (Azgaar)，<https://github.com/Azgaar/Fantasy-Map-Generator/blob/master/LICENSE>
- 修改：用 C# 重寫，只取規則與數字；距離不再隨機加減，放不滿時照它放首都的做法每次除以 1.2

## 開發用的技能（不隨遊戲散布）

- 檔案：`.claude/skills/` 底下的 `procedural-gen/`、`roguelike/`、`rpg/`、`survival-crafting/`、`dialogue-systems/`
- 來源：awesome-gamedev-agent-skills，gamedev-skills，<https://github.com/gamedev-skills/awesome-gamedev-agent-skills>（提交 2edd54a）
- 授權：Apache-2.0，全文在各資料夾的 `LICENSE`，聲明在 `NOTICE`
- 修改：沒有

## 程式套件

執行時用到的 NuGet 套件（授權照各套件 `.nuspec` 的 license 欄位），授權全文在 `~/.nuget/packages/<套件>/<版本>/`，上架時一起附上：

- SadConsole、SadConsole.Host.MonoGame 10.10.1：MIT
- TheSadRogue.Primitives 1.6.0：MIT
- GoRogue 3.0.0-beta11：MIT，Christopher Ridley（Chris3606），<https://github.com/Chris3606/GoRogue>
- ShaiRandom 0.0.2（GoRogue 帶進來的）：MIT，Tommy Ettinger
- OptimizedPriorityQueue 4.2.0（GoRogue 帶進來的）：MIT，Copyright (c) 2013 Daniel "BlueRaja" Pflughoeft，<https://github.com/BlueRaja/High-Speed-Priority-Queue-for-C-Sharp>
- MonoGame.Framework.DesktopGL 3.8.6.1：MS-PL
- MonoGame.Library.SDL 2.32.10.2（SDL2）：zlib 式授權（套件附的 LICENSE.txt）
- MonoGame.Library.OpenAL 1.24.3.4：套件附的 LICENSE 只寫了 BSD-3-Clause 的部分；OpenAL Soft 本身的授權上架前要再查
- .NET 10 執行環境（打包進 exe）：MIT
