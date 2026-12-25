# 英雄

程式在 `Heroes`（樣板）、`HeroParties`（哪裡會出現）、`Follower`（護衛跟著隊長）、`LairBuilder`（據點的主人）。數值與機率照本機 Qud 2.0.213。

## 樣板

| 項目 | 數值 | 出處 |
|---|---|---|
| 生命、等級 | ×2、×1.5（捨去小數） | `HeroMaker.MakeHero` |
| 六項屬性 | 各加四分之一，進位；熊、山丘巨人、猿、食人魔、紫晶人的力量，巨蠍、巨蜘蛛的敏捷，穴居人的智力加兩次；幽靈的敏捷、智力不加 | `Statistic.BoostStat`；`Creatures.xml` 的 `BaseBear`、`BaseApe`、`BaseSpider`、`BaseIssachari`、`Templar` |
| 經驗 | 等級 ÷ 2 × 200，雜兵變的 × 100 | `HeroMaker.MakeHero` |
| 顏色 | 亮洋紅 | `HeroTileColor` 的 `&M` |
| 東西 | 那一階的稀有物品一份，空著的部位穿得上就穿 | `FactionEncounterLeaderInventory_*` 的 `Junk {zonetier}R` |
| 護衛 | 2～4 隻同類，沒有目標時待在 5 格以內 | `HeroHasGuards`；`DEFAULT_DISTANCE_NON_PLAYER_LED` |
| 哥布林的底子 | 生命 20、護甲 2、閃避 3，領頭的加成 2 | `Snapjaw Hero 0`、`Snapjaw Warlord` |
| 據點的主人 | 屬性再加一次、生命再 ×2，沒有護衛（手下就是同類） | `JoppaWorldBuilder.GenerateLairOwner` |

## 在哪裡出現

| 地方 | 機率 | 出處 |
|---|---|---|
| 哥布林隊伍 | 3% | `SnapjawParty1` |
| 獸人隊伍 | 5% | `GoatfolkParty` |
| 洞穴的箱子旁邊 | 20% 擲一次頭目表：第 1 階是哥布林或獸人，第 2～4 階是巨蟹 | `ZoneTemplates.xml` 的 `Caves`、`Tier1BossEncounter`～`Tier4BossEncounter` |
| 派系隊伍 | 一區擲 2 次，每次 2%；11 派選一，我們有對應的是熊、蛛蠍、猿、鳥，等級差 10 以內才來 | `FactionEncounters`、`GenericFactionPopulation`、`FactionEncounterNumber` |
| 據點最底層 | 一定有；九頭蛇、山丘巨人除外 | `AddLairAt` |

村莊、遺跡沒有；據點地下的各層除了主人以外也沒有。

## 名字與稱號（提議）

寫成「稱號＋種類＋名字」，例如「傳奇獸人卡加什」「粗壯的哥布林戈祖爾」。名字從 `names.md` 的名單抽：

| 名單 | 派系 |
|---|---|
| 人類 | 不死生物、半人馬 |
| 龍裔 | 爬蟲與蛙 |
| 精靈 | 樹人、蘑菇、草食動物、鳥與蝙蝠 |
| 矮人 | 石像與紫晶人 |
| 獸人 | 其他全部 |

稱號：Qud 沒有另外寫的派系一律用同一個稱號，我們叫「傳奇」。它的 Snapjaw 與 Troll 有附帶效果的稱號，效果照 `SnapjawHero`、`TrollHero1`，字是自己寫的：

| 哥布林 | 效果 | 巨魔 | 效果 |
|---|---|---|---|
| 腳快的 | 移動速度 +25～50 | 狂躁的 | 速度 +25～50 |
| 狡猾的 | 智力加 1～3 次四分之一 | 不倒的 | 生命 +40～60 |
| 耐打的 | 生命 +10～20 | 嗜血的 | 敏捷加 1～3 次四分之一 |
| 凶狠的 | 自我加 1～3 次四分之一 | 巨大的 | 力量加 1～3 次四分之一 |
| 滑溜的 | 閃避 +3～6 | 厚皮的 | 護甲 +4 |
| 粗壯的 | 力量加 1～3 次四分之一 | | |
