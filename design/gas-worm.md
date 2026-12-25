# 孢子、噴孢菇、會繁殖的蚯蚓

數字與行為照本機 Qud 2.0.213；字與顏色照本機矮人要塞。生物的名字是暫名，候選在最後。

## 孢子（零件 `Gas`，藍圖 `SporeCloud`）

| 項目 | 現在的做法 | 出處 |
|---|---|---|
| 變淡 | 每回合結束濃度少 1～3 | `Gas.GetDispersalRate` |
| 擴散 | 濃度 11 以上，每回合 25% 機率挑 1～4 次方向，每次分出 1～30，不超過剩下的 | `Gas.ProcessGasBehavior` |
| 散掉 | 濃度 10 以下不再變淡，每回合 50% 整團消失 | 同上 |
| 合併 | 分過去的那一格有同種同色的就併進去 | `CheckMergeToGas`、`IsGasMergeable` |
| 擋住 | 牆、樹、關著的門擋得住；不出這一區 | `Cell.IsSolidFor`、`GetLocalCellFromDirection` |
| 作用 | 走進去、或回合結束還在裡面就「沾滿孢子」2～5 回合，每回合受 1 點傷；又沾上就重擲回合 | `GasFungalSpores.ApplyGas`、`SporeCloudPoison` |
| 不怕的 | 噴孢菇、蘑菇人（借的 `FungusPuffer2` 自己不怕）、不會進食的 | `SporePuffer.FireEvent`、`ImmuneToFungus`、效果種類 Metabolic |
| 尋路 | 智力 7 以上的：濃度÷2＋20（最多 80），隔壁一格 濃度÷10＋4（最多 16）；其他 10 與 2 | `GasFungalSpores` 的兩個 NavigationWeight 事件 |
| 閒晃、逃跑 | 閒晃不挑難走 3 以上的格子；逃跑不進 10 以上的，嚇壞的不進 50 以上的 | `Wander`、`WanderRandomly`、`Flee` |
| 畫面 | `░▒▓█` 一秒輪一次，每團錯開；圖層在物品上面、生物下面；顏色跟著噴的那一隻；走開就不記得 | `Gas.Render`、藍圖 `Gas` 的 `RenderLayer`、`RenderIfDark` |
| 停住的區 | 不變，回來也不補；上世界地圖趕路時，剛離開的那一區一次過完那幾回合 | `Gas` 沒有處理 `ZoneThawedEvent`；`TerrainTravel` 呼叫 `ProcessTurnTick` |

矮人要塞的氣體也是四級圖（`graphics_flows.txt` 的 `FLOW_MIASMA:1`～`4`），怎麼分級沒有寫在文字檔裡，所以照 Qud 輪流畫。

## 噴孢菇（零件 `SporePuffer`，藍圖 `PuffMushroom`）

| 項目 | 現在的做法 | 出處 |
|---|---|---|
| 什麼時候噴 | 輪到自己時，旁邊 8 格有不友好的生物（中立的也算） | `SporePuffer.HandleEvent(BeginTakeActionEvent)`、`IsAlliedTowards` |
| 噴多少 | 周圍 8 格各一團、濃度 100，有牆的那一格也放 | 同上、`Gas` 的預設 `Density` |
| 冷卻 | 20＋1d6，所以隔 21～26 次行動 | 同上 |
| 其他行動 | 不打人、不移動 | 同上（每次行動都花掉） |
| 繞路 | 不友好的把旁邊一圈當成 97 | `GetAdjacentNavigationWeightEvent` |
| 數值 | 23 級、生命 150、護甲 0，原本就有，沒改 | `FungusPuffer` |
| 出現 | 蘑菇林 75%、2～7 株（原本就有）；任何階級的一般洞穴 5／130 × 50%、0～2 株，約 1.3% 的洞穴有 | `RainbowWoodZoneGlobals`、`CaveGlobals` 的 Mushroomy |

洞穴那一份在 `data/populations/CaveGlobals.xml`，亂數編號 85。86～89 沒有用到。

## 會繁殖的蚯蚓（零件 `Breeder`，藍圖 `Earthworm`）

| 項目 | 現在的做法 | 出處 |
|---|---|---|
| 數值 | 7 級、生命 18、護甲 4、迅捷 125、咬 1d3（斧類） | `Worm of the Earth`、`Earthworm_Beak` |
| 屬性 | 力 20、敏 10、堅 25、智意自 4 | `BaseWorm` 的骰子取平均，堅韌加 `Boost` 1 |
| 繁殖 | 每回合 5% 在旁邊空格生一隻；沒有空格就不生、機率不變 | `Breeder.CheckBreed`、`IsEmptyForPopulation` |
| 變少 | 每生一隻，自己少 1%；小的接下降過的，50% 再少 1% | 同上、`ReductionChance` |
| 繼承 | 派系、脾氣、目標、隊長跟著父母，恩怨不傳 | `TakeAllegiance`、`CopyTarget`、`CopyLeader` |
| 經驗 | 每一隻都是 175，繁殖出來的一樣給 | `*XP`（7÷2×50）；`Breeder` 沒有設 `NoXP` |
| 派系 | 蟲類（跟水蛭一樣，Qud 都是 Worms，開局聲望 −475） | `Factions.xml` |
| 屍體 | 一定留、重 70，切得到肉 | `Earthworm Corpse`、`Raw Worm Meat` |
| 出現 | 第 2 階洞穴，挑 3 次、每次 55 份裡的 5 份、1～3 隻 | `Tier2CaveCreatures` 的 `DynamicInheritsTable:Creature` 那一列 |
| 停住的區 | 不繁殖，回來也不補 | `Breeder` 沒有處理 `ZoneThawedEvent` |
| 字與顏色 | `W`、淺灰 | 矮人要塞 `GIANT_EARTHWORM`：`'W'`、`7:0:0` |

Qud 的蚯蚓沒有寫在任何一張固定的生成表，只從「任何一種第 2 階生物」那種動態表抽到。我們把那一列整列給蚯蚓，所以比 Qud 常見。

### 繁殖量測

- 推算：一隻最後平均 19.8 隻，最多 32 隻。
- 只跑繁殖 24 窩：平均 19.5 隻，最少 14、最多 26，全部停住。
- 真的洞穴、真的遊戲跑 1500 回合，各從 1 隻開始：15、18、20、22 隻，約 400 回合後不再增加，剩下的機率都是 0。

## 不做的

| 項目 | 原因 |
|---|---|
| 真菌感染 | 解藥要的液體、佔住裝備欄的部位都還沒有（使用者定）。`Gas.Touch` 留了註解 |
| 其他三種顏色的噴孢菇 | 差別在感染哪一種真菌，等感染一起做 |
| 噴的那一刻閃一下的 `*` | 我們的地圖記號只有命中結果，沒有這種粒子 |
| 噴孢菇在黑暗裡也看得到（`RenderIfDark`） | 我們看不看得到只看光線 |
| 氣體的等級、滲過牆、不會變淡、風 | 噴孢菇用不到，風還沒做 |
| 蚯蚓的再生、敏銳聽覺、鑽牆的喙、`Tactics` 與斧的技能 | 突變與技能不做（使用者定） |
| 噴孢菇、蚯蚓當據點主人或派系隊伍 | 這次只做自然出現的地方 |

簡化：Qud 每回合打亂順序處理氣體，我們照格子順序，所以往右、往下分出去的可能同一回合再動一次。

## 存檔

第 45 版。氣體的濃度、顏色、誰噴的，噴孢菇的冷卻，蚯蚓剩下的機率都存。舊存檔的噴孢菇讀進來會噴；已經生成過的區不會多出蚯蚓。

## 名字候選

| 現在 | 候選 | 出處 |
|---|---|---|
| 噴孢菇（原本就有） | 噴孢菇 | 「18 組地形」的表 |
| | 菇帽菇 | 矮人要塞 `MUSHROOM_HELMET_PLUMP`（plump helmet），意譯 |
| | 孢子樹 | 矮人要塞 `SPORE_TREE`（spore tree），它的特徵寫「落下孢子」 |
| 巨蚯蚓（暫名） | 巨蚯蚓 | 矮人要塞 `GIANT_EARTHWORM`（giant earthworm） |
| | 蠕蟲 | 矮人要塞 `WORM`（worm） |
| | 裂身蚯蚓 | 新提案，照牠裂開繁殖的樣子，沒有出處 |
| 孢子（暫名） | 孢子 | 矮人要塞 `SPORE_TREE` 的 `raining spores` |
| | 孢子雨 | 同上，意譯 |
| | 瘴氣 | 矮人要塞 `FLOW_MIASMA`（miasma），它指的是腐爛的臭氣 |

本機沒有 Dungeon World 的資料，沒有查。

## PLAN 可以改的項目

- D4-12 毒氣：部分完成。擴散、變淡、合併、尋路避開做了，種類只有孢子；毒氣、睡氣、蒸氣與風還沒有。
- D10-10：自己繁殖做了；下蛋、分裂、死後生出還沒有。
- 「18 組地形」第 3 批「還沒做」的噴孢子：做了。
- 「排在後面」的「繁殖、下蛋、分裂」：繁殖做了。
- D13-12 的風：還是沒做。
