# 第 4 批：附加特性、深處裝備、遺物、書（實作規格）

> 第 1、2 節的名字已定案（使用者定）；Qud 沒有的不做、不自己補。遺物與書先不做。

出處縮寫：Mods＝Qud `Mods.xml`；MF＝`ModificationFactory`；RG＝`RelicGenerator`；PT＝`PopulationTables.xml`；IT＝`ObjectBlueprints`。

## 1. 附加特性（D7-10）

規則
- 有 `Mods` 標籤的東西擲 3 次，每次 3%，最多 3 個。（MF.ApplyModifications）
- 稀有度權重 C：U：R：R2：R3＝100000：40000：10500：1500：150。先抽稀有度，再從該級可用的特性均抽；該級沒有可用的＝落空；抽到已有的＝落空。（MF；所列特性沒寫 NativeTier，同級等權）
- 特性等級＝物品藍圖的 `Tier`（夾 1～8），擲 1～10 就 −1 再擲、11～20 就 +1 再擲，第 1 階不會再減。不是區域階級。（MF.fuzzTier）
- 價值＝原價×各特性倍率，相乘。（Mods 的 Value）
- 名字：前綴接在本名前，多個用頓號、最後一個「的」，例「銳利、配重的鋼長劍」。固定照下表順序。
- 建立物件時就擲，開局裝備也一樣。（MF）測試要固定亂數。
- 遺物不擲。（RG.GenerateBaseRelic 設 Mods=None）

| Id | 中文 | Qud 原名 | 級 | 價 | 效果 | 適用（Mods 標籤） | 出處 |
|---|---|---|---|---|---|---|---|
| sharp | 銳利 | sharp | C | 1.1 | 穿透 +1（近戰 PenBonus；匕首投擲的加值與上限也各 +1） | Blade（匕首、劍、斧） | ModSharp |
| masterwork | 精工 | masterwork | U | 1.2 | 暴擊率 5%→10% | Weapon、Missile | ModMasterwork（Bonus=1，顯示 5×1+5） |
| counterweighted | 配重 | counterweighted | C | 1.1 | 命中 +⌈(等級+1)/3⌉（1～2 級 +1，3～5 級 +2） | Weapon | ModCounterweighted |
| reinforced | 強化 | reinforced | U | 1.2 | 護甲值 +1 | Body | ModReinforced |
| visored | 覆面 | visored | C | 1.1 | 閃避 +1；MinTier 2 | Helmet | Mods、ModVisored |
| sixfingered | 靈巧 | six-fingered | R | 1.3 | 敏捷 +1；MinTier 3 | Glove | Mods、ModSixFingered |
| wooly | 襯絨 | wooly | U | 1.2 | 抗熱、抗寒：身體 +10，其他部位 +5 | Glove、Head、Helmet、Body、Cloak、Boot | ModWooly |
| lanterned | 嵌燈 | lanterned | U | 1.2 | 穿著發光，半徑＝等級+1 | Helmet | ModLanterned |
| slender | 輕巧 | slender | C | 1.1 | 重量 ×0.5 | Common | ModSlender |
| willowy | 羽輕 | willowy | R | 1.3 | 重量 ×0.25 | Common | ModWillowy |
| sturdy | 堅固 | sturdy | C | 1.1 | 生命 +25%、不會壞、不會破甲（打到 0 照舊消失） | Common | ModSturdy |
| lacquered | 上漆 | lacquered | C | 1.1 | 不會生鏽；標籤 Springy 的套不上 | Common | ModLacquered（Qud 的 Springy 超過 0.5 而且不是金屬的不行） |
| engraved | 雕紋 | engraved | C | 2 | 只加價與一行描述 | Common | Mods（歷史圖案不做） |
| jewel | 鑲寶石 | jewel-encrusted | R | 5 | 只加價 | Common | Mods（水商聲望不做） |

- 重量保留小數，整疊加總後才捨去。（Physics.GetWeight）倍率算在 `ItemMods.WeightFactor`，藍圖的重量不動。
- 哪件東西能套哪幾類寫在藍圖的 `Tier` 與 `Mods` 標籤（IT 的同名標籤）。鎬照 Qud 也能套。

不做：flaming（Qud 要裝電池才會燒，FE 沒有電池）、serrated（斷肢 D6-3 未做）、freezing／electrified（冷熱、電擊沒接）、spring-loaded（移動消耗要另接）、padded、聲望類。

## 2. 深處的裝備

規則
- 材質照矮人要塞的金屬，一階一種：銅、青銅、鐵、鋼、精金（使用者定）。對應的 Qud 材質是 bronze、steel、carbide、folded carbide、fullerite；護甲的 steel 在 Qud 是第 3 階，所以是鐵。數值照 Qud，只換名字。（IT）
- 一顆骰的傷害寫成 Min～Max：1d3+1→2～4、1d4+1→2～5 等。戰鎚是兩顆骰（2d2／2d3／2d4／2d4+1），寫在 `MeleeWeapon.Damage`。
- 掉落鏈：`X N`＝95% NC＋5% NR，NC 以權重 1 串到 (N+1)C。（PT 的 Melee Weapons、Armor、Ammo）
- 每一階只出該階以上的裝備（使用者定）；Qud 同一張表裡更低階的不放。
- 階級 6～8 沒有表，`Populations.Create` 自動退到 5。
- 地表照地形階級，第 16 層起 2＋(層−16)÷5。（`ZoneManager`，現有）

| 階 | 近戰（傷害／力量上限） | 箭（傷害／力量穿透） | 身體甲（AV/DV/重） | 其他護甲與盾（AV/DV） |
|---|---|---|---|---|
| 1 銅 | 銅匕首 1～2、銅長劍 1～3、銅戰斧 1～2、棍棒 1～2／1 | 木箭 1～4／2 | 皮甲 2/0/15 | 皮帽、皮手套 1/0，木盾 1/−1，銅圓盾 2/−3 |
| 2 青銅 | 青銅匕首 1～4、長劍 1～6、戰斧 2～4、戰鎚 2d2／3 | 青銅箭 2～4／3 | 青銅鱗甲 3/−2/15、青銅鎖子甲 3/−1/35 | 皮靴 1/0、皮披風 0/+1 |
| 3 鐵 | 鐵匕首 1～6、長劍 1～8、戰斧 2～5、戰鎚 2d3／4 | 鐵箭 2～5／4 | 鐵胸甲 4/−4/60 | 鐵盔、鐵護手、鐵靴、鐵鎖子手套、鐵鎖子靴 2/−3，鐵圓盾 2/−1 |
| 4 鋼 | 鋼匕首 1～8、長劍 1～10、戰斧 2～7、戰鎚 2d4／5 | 鋼箭 3～6／5 | 鋼胸甲 5/−5/45 | 鋼護手、鋼靴 3/−5，鋼盾 3/−2 |
| 5 精金 | 精金匕首 1～10、長劍 1～12、戰斧 2～9、戰鎚 2d4+1／6 | 精金箭 4～7／6 | 精金胸甲 6/−6/160、精金鱗甲 4/−3/90（抗熱抗寒 +12、抗酸抗電 +3） | 精金盔 3/−4、護手 3/−3、靴 3/−4、盾 5/−4 |

匕首丟出去的傷害跟近戰一樣，穿透上限跟力量上限一樣（IT 的 ThrownWeapon）。

弓：Qud 非科幻的只有短弓、複合弓（IT）。去掉火器後，`Missile 1` 是短弓 15、往下一階 5，`Missile 2`、`Missile 3` 只剩複合弓，第 4 階起沒有弓。（PT）
長矛：Qud 的 DLC（`StreamingAssets/DLC/Diaspora/Objects/Items.xml`、`PopulationTables.xml`）有，五階都做了：2d2、3d2、3d2+1、3d2+2、5d2，穿透 +1，要兩隻手拿（`MeleeWeapon.UsesTwoSlots`）。隔一格刺到是技能，不做。

不做：其他雙手武器、重弩。

藍圖在 `data/blueprints/Items.xml`（第 1 階）、`Weapons.xml`、`Armor.xml`；掉落表在 `data/populations/Loot.xml`（第 1 階）、`Loot2.xml`。跟 Qud 不一樣的地方：

- `Melee 1R`：Qud 放的是鐵武器，我們的第 1 階只有銅，換成下一階的青銅。
- `Melee 5R` 在 Qud 是第 6 階與雙手武器，我們都沒有，所以沒有這張表。
- 銅圓盾在 Qud 放在 `Armor 2C`，它是第 1 階，放到 `Armor 1C`。
- 村莊商人 `Wares 1` 賣第 1 階。

### 衣物與其他部位（`Clothes.xml`）
- 25 件，每件上面的註解寫著對到 Qud 哪一件、DF 有沒有這種東西。掉落在 `Armor 1C`～`4C`、`1R`～`4R`；第 5 階 Qud 只有石英猿毛與科幻的，沒有。
- 臉與手臂在 Qud 的表裡本來就少：臉只有面紗；手臂是手環、蛇皮臂環、毛線護腕。手腕沒有自己的部位，都戴在手臂，跟盾搶同一格。
- 「身邊」是 Qud 的 Floating Nearby，裝著時不算重量。
- 標籤 `NoRelic` 不當遺物的底：遺跡照種子現算，底的清單一變，舊存檔的遺物就會換一件。
- 沒做：靠毒氣、偽裝、聲望、羅盤、頂角、彈回傷害才有用的，科幻的。

### 生鏽（D7-4）
- 標籤 `Metal`＝Qud 同一件有 Metal 零件。精金的武器與盾有、精金的護甲沒有；鐵箭、鋼箭有，青銅箭、精金箭沒有。（IT）
- `GameState.Rust` 讓一樣東西生鏽，`GameObject.Repair` 修好（壞掉也用它）。零件 `RustOnHit` 可以掛在生物或武器上（預設 15%），現在沒有東西掛著。

### 武器種類（D6-6）
- `MeleeWeapon.Kind`；暴擊效果不用技能（`Combat.MeleeAttackWithWeaponInternal`、`Skill.LongBlades`、`ShortBlades`、`Axe`、`Cudgel`）：長刃穿透與上限再 +2；短刃流血 1d2−1、難度 20＋敏捷修正；斧破甲 1 點 300 回合、最多 1 點；棍暈眩 1～4 回合；矛沒有。
- 生物天生的爪牙沒寫種類，沒有暴擊效果。
- 手可以拿任何東西，不是武器的 1d2、不吃力量、當棍算；拿在手上的護甲、盾沒有作用。

### 古神漿
- 第 4 階起，`Meds 4` 總權重 562 裡 `MegaMeds` 佔 1，`MegaMeds` 裡神漿 10、其他 1。照這個比例，約 600 份藥水出一瓶。（PT）

### 舊存檔
- 第 28 版以前的存檔照版本換代號（`SaveGame.OldBlueprints`）：青銅匕首、青銅長劍、鐵長劍變成銅匕首、銅長劍，鐵箭變成青銅箭。裝備組、弓上裝的箭、自動撿的開關一起換。

## 3. 遺物（D7-11）：先不做

- Qud 的遺物放在蘇丹的地城：歷史上有記載的放進該座地城，隨機的地城區 10% 放一件。（`JoppaWorldBuilder`、`SultanDungeon.BuildRandomZone`）
- 名字取自世界歷史的人物與地區。（RG.GenerateRelicName）
- FE 兩樣都沒有，要等世界歷史（D13-8）和對應的地城。加成規則到時直接讀 `RelicGenerator`。

## 4. 書（D7-7）：先不做

- 機制：讀過照書的 ID 記；訓練書第一次讀才生效，生出時 70% 給一項技能、30% 給一項屬性 +1。（`Book`、`TrainingBook`）
- 來源：書在 `Trinkets N` 裡權重 35，`Trinkets N` 在掉落表裡權重 5。（PT）
- Qud 的書是它自己的世界內容，不能搬；FE 的書名與內文等使用者給。技能也還沒做。

## 5. 檔案與接點

- 裝備加值：`Armor` 寫六項屬性、四種抗性、移動速度（另有近戰命中、負重百分比），`Body.RefreshGear` 加總寫進 `Statistic.Gear`（不存檔）。`Body.Equipped` 是 `WornItems`，裝上、拿下時自己重算；讀檔與壞掉時另外叫一次。
- 特性：`Parts/ItemMods.cs`。`Roll` 擲、`Add` 套上去，數值直接改在零件上，`ItemMods` 只記有哪幾個。`GameObjectFactory.Create` 建立物件時擲；測試把 `ItemMods.Chance` 設成 0，要測的自己開。
- 名字：`GameObject.FullName` 加前綴，`Render.DisplayName` 不動。

## 6. 最容易錯的地方
1. 新的改數值的方式不要寫進 `Bonus`：那個會存檔，讀回來會疊兩次。
2. 補了 `Loot N` 卻漏 `Chest N`：深處箱子會退回第 1 階。
3. 多抽亂數會改變同種子新生成區的內容，固定種子的測試可能要更新。

## 7. 測試
`tests/Engine.Tests/Items/GearTests.cs`（裝備、掉落、加值、舊存檔）、`ItemModTests.cs`（附加特性）。
