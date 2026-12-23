# D4-9 冷熱、D4-10 疾病：實作規格草稿（輕量版）

> 草稿，還沒開工。名字與自訂項目使用者都還沒核可，開工前要先給他看；檔案行號是 2026-12-23 的。提到的 `data/*.json` 在分支 `v0.1-combat`。

出處簡寫：「Q:類別」＝本機 Qud 的 `Assembly-CSharp.dll` 還原碼（在同資料夾 `decomp/`）；「QX:檔」＝Qud 的 XML；「T」＝`design/qud-survey/TABLE.md`；「自訂」＝查不到出處或刻意偏離，要使用者點頭。
查證範圍：讀過 FE 上述程式與藍圖、Qud 還原碼與 XML；沒編譯、沒開遊戲、沒跑測試。

## 1. 冷熱規則

### 1.1 體溫與門檻
- 生物有體溫，常溫 25；夾在 −10000～10000。Q:Physics
- ≤0 凍僵中（仍可行動）；≤−100 凍住，不能行動；≥350 著火。Q:Physics 欄位預設值
- 每回合結束：體溫在「環境 ±5」以外才動，往環境靠 max(5, ⌊差×0.02⌋)。Q:Physics.UpdateTemperature（ThermalInsulation 5）
- 體溫 ≥25 時的升溫 ×(100−抗熱)%；≤25 時的降溫 ×(100−抗寒)%。同上
- 外來改變（直接）：加熱後會超過 50 才乘抗熱；降溫後會低於 25 才乘抗寒。Q:ProcessTemperatureChange
- 玩家與生物的有效環境溫度：熱區＝max(25, 基準−4×抗熱)；冷區＝min(25, 基準＋抗寒)。Q:Physics.AmbientTemperature
- 冷熱本身：凍僵、凍住不扣血。Q:Freezing、Frozen

### 1.2 凍僵與凍住
- 凍僵中：每個花能量的動作 ×(100＋p)%，p＝(0−體溫)×100÷100，例如 −15 度花 115%、−50 度花 150%。Q:GameObject.UseEnergy、GetEnergyCostEvent
- 凍住：不能行動、不能說話，回到 >−100 解除。Q:Frozen
- 記號：凍僵中 60 格畫面閃一段青色 °（Q:Freezing.Render）；凍住整格青底（Q:Frozen.Render）。T 2-3-b 把 ° 寫成凍住，以程式為準。

### 1.3 著火
- 每回合結束：體溫 <350 就解除；否則受火焰傷害（吃抗熱、護甲擋不了）。超過燃點 0～100→1、101～300→1～2、301～500→2～3、501～700→3～4、701～900→4～5、以上 5～6。Q:Burning.GetBurningAmount
- 沒有固定回合數，靠回常溫熄滅。25 度區：360 度約燒 2 回合，550 度約 20 回合。
- 著火照亮 3 格。Q:Burning BeforeRenderEvent
- 著火者每回合加熱周圍 8 格的生物：Δ＝(自己體溫−5−對方體溫)×0.035，Δ 先吃對方抗熱；已著火的對方不因此降溫。Q:UpdateTemperature、ProcessTemperatureChange(Radiant)。550 度約讓鄰格每回合 +18。輕量版只有著火者傳熱（Qud 是高於環境就傳）。
- 掛上時中斷自動動作（FE 的負面效果已會中斷）。
- 被火燒死不留屍體：FE 已做（`Parts/CreatureParts.cs` Corpse）。

### 1.4 拍火與打滾
- 著火時按等一回合＝拍火：花 1000，體溫 −100，不低於環境。Q:Capabilities.Firefighting、GetFirefightingPerformanceEvent（基礎 −100、打滾 ×2）
- 倒地時＝打滾：−200。同上
- 幫旁邊著火的人拍：−100。對方敵對且能動：1d20＋敏捷修正 < 對方閃避值就拍空（照樣花時間）。同上
- 沒有手：問要不要打滾；答是則倒地（自願）並 −200。同上
- 生物自己拍火：生命 ≤50%、智力 ≥7、意志 ≥7。Q:CanAttemptFirefighting

### 1.5 火源
- 營火同格：生物每回合 10% +150、物品 +150，體溫 <600 才加。Q:Campfire。長時間站在上面約 30 回合後會著火（平均 +15、回溫 −5，推算）。
- 冷區靠營火取暖：同格或相鄰、體溫 <25 的生物每回合 +20，最高到 25。**自訂**（照 Qud 的輻射公式，鄰格只有約 +4，抵不過回溫 −5，等於沒用）。
- 點著的火把在地上：同格生物（體溫 <400）每回合 25% +400（一次就著火）。Q:TorchProperties EndTurn
- 拿點著的火把近戰打中：目標體溫 <400 時 +3d20。QX:Items.xml Torch（TemperatureOnHit、MaxTemp 400）。25 度目標約 11 下才燒起來。
- 丟火把：FE 已點著丟出的火把（`GameState.Thrown.cs:109`），接上「地上火把加熱」即可；直接命中不另加熱。Qud 的 TemperatureOnHit 沒掛投擲事件。
- 拿在手上的火把不加熱自己。
- 踩進水（淺水、水草）：體溫 >25 立刻降到 25；手持或地上的火把熄滅。**自訂**（Qud 是液體沾身降溫；火把涉水熄滅見 T 2-1-f）。

### 1.6 環境溫度（每區一個，不存檔，由地形算）
| 地形 | 白天 | 夜間 | 出處 | 效果 |
|---|---|---|---|---|
| 其他地表、所有地下 | 25 | 25 | Q:Zone.BaseTemperature 預設 25 | 無 |
| 沙漠 | 40 | 10 | **自訂** | 只有狀態列數字（見下） |
| 峽谷 | 30 | 20 | **自訂** | 同上 |
| 山地 | −10 | −10 | **自訂** | 停在約 −5，動作花 105% |
| 水晶地 | −20 | −20 | **自訂** | 停在約 −15，動作花 115% |

- 有 ±5 的死區，所以實際停在基準往 25 靠 5 度處。要山地有 10% 感覺就把基準設 −15。
- 照 Qud 的機制，環境 40 度**沒有任何後果**（要 350 才著火）。要沙漠有感，建議另加「沙漠白天水分扣 2 倍」（**自訂**，可不做）。
- 日夜差 Qud 沒有，**自訂**；不要就只用白天值。

### 1.7 抗性與狀態列
- 熱抗、冷抗 −100～100 已存在（`Core.xml`、`Damage.cs`），只要讓體溫也讀它。
- 狀態列：接在飢渴後面寫「體溫 25」。≥350 淺紅加「著火」、≤0 青色加「凍僵」、≤−100 加「凍住」；其餘灰白。「T:25ø」的寫法是 Qud 的，中文寫法**自訂**。

### 1.8 現有東西怎麼接
| 對象 | 改法 | 出處 |
|---|---|---|
| 熾血藥水 | 刪自記的 Heat，改動真正體溫：原地 +120、移動且 >45 時 −20；行動前 ≤0 拉到 1；≥350 藥效結束，體溫留著所以**真的燒起來**；外來升溫擋掉（不擋自己那 +120） | Q:Blaze_Tonic |
| 熾血藥水過量 | 體溫設為 max(現值, 550)，取代 `new BurningEffect{Duration=5}` | Q:Blaze_Tonic.ApplyOverdose |
| 韌膠藥水 | 已加抗寒 50，自動生效 | `BodyTonicEffects.cs:129` |
| 火蜥蜴噴火 | 敵對且直線 ≤3 格、冷卻 10：1d4 火焰傷害＋目標體溫 +335。傷害、升溫、冷卻照 Qud FlamingRay 1 級；射程 Qud 9 格，給火蜥蜴與 3 格是**自訂**（Qud 的 salamander 不會噴火） | Q:FlamingRay |
| 火蜥蜴抗性 | 抗熱 50 | **自訂** |
| 火把 | 1.5 四條 | 同上 |
| 武器 | 目前沒有火、冰武器；只做通用零件 `TemperatureOnHit`（Amount、MaxTemp、RequiresLit），掛在火把 | Q:TemperatureOnHit |

### 1.9 省掉的與差別
| 省掉 | 差在哪 |
|---|---|
| 物品、地板、植物的體溫 | 不會燒草、燒樹、燒掉地上物品，火只傷生物 |
| 沒著火的熱物不傳熱 | 340 度的生物不會烤熱隔壁 |
| 汽化（10000） | 沒有東西到得了 |
| 比熱 | 全部生物升降溫一樣快 |
| 液體溫度、沾濕 | 只用「踩水降到 25」 |
| 凍住的敵人碎裂、冷傷害 | Qud 的 Frozen 本身也不扣血 |
| 尋路避開高溫格 | 生物會走上營火與火把 |

## 2. 疾病

### 2.1 Qud 原樣
| 病 | 得法 | 潛伏與惡化 | 後果 | 解藥 | 出處 |
|---|---|---|---|---|---|
| 爛舌 | 喝泥漿、泥漿裡跌倒（堅韌 13）、帶病生物打中（5／50／100%，堅韌 25）、病氣（5＋等級＋濃度÷10） | 每 1200 回合擲堅韌 13；好轉到 −2 痊癒，惡化到 3 或滿 5 天發病；喝蜂蜜、吃 Yuckwheat 下次 +3 | 吃喝時撕裂流血（1、難度 25）；每天升 1 級，第 3 級不能說話；交易 −3 | 開局隨機三種液體混合、點火喝；之後停止惡化，等再生長回舌頭 | Q:GlotrotOnset、Glotrot、DiseaseOn*、GasDisease |
| 硬腿 | 同上（Qud 照地下層數奇偶分兩病） | 同上，加成是 **+2**（蜂蜜、膠、Yuckwheat） | 移動 −6～10，每 4800 回合再 −6～10，最多 −80；每 15 點 +1 護甲值 | 膠＋開局隨機液體；**每喝一次**，一天後減 6～10，要天天喝到歸零 | Q:IronshankOnset、Ironshank |
| 單色 | 專門攻擊 | 同類潛伏 | 畫面灰階 | 純液體＋51 回合內被閃光照 | Q:Monochrome（本次未重讀，T） |
| 真菌 | 孢子氣：堅韌 10＋濃度層級÷3 | 皮膚癢 2400～3600 回合，每 300 回合提示 | 某部位長菌，脫掉原裝備、佔住欄位（手：1d4 棍＋護甲 1；身：護甲 3） | 吃指定蟲屍（作嘔 100 回合）時塗膠＋液體 | Q:GasFungalSpores、FungalSporeInfection、FungalCureQueasy |

T 2-2-h 要更正兩處：硬腿的潛伏加成是 +2；解藥是一次減一次，不是喝一次每天減。

### 2.2 奇幻版（名稱全是提議）
潛伏期照 Qud（每 1200 回合堅韌 13、−2／3／5 天）。只有冒險者會得。潛伏期不擋回血（只有「生病」Ill 擋，已做）。

| 名稱 | 怎麼得 | 後果 | 怎麼治 | 潛伏期幫忙 | 成本 |
|---|---|---|---|---|---|
| 鐵脛病（提議） | 水蛭打中 5%，堅韌 25 | 照硬腿原數字 | 營火熬藥：蘆薈×1＋香茅×1；每喝一次，一天後移動懲罰減 6～10 | 吃香茅 +2 | 低，建議先做 |
| 爛喉熱（提議） | 鬣狗、胡狼打中 5%，堅韌 25 | 照爛舌（流血、第 3 級不能說話）；交易懲罰省略 | 營火熬藥：蓍草＋薄荷＋蘆薈各 1，熱著喝一次即痊癒 | 吃薄荷 +3 | 中（要掛吃喝） |
| 菌癬（提議） | 噴孢菇、蘑菇人打中 10%，堅韌 15 | 癢 2400～3600 回合後長在手或身，佔欄位（手：護甲 1、1d4；身：護甲 3） | 吃毒腺（作嘔 100 回合）期間抹蘆薈 | 無 | 高（要不可卸裝備），可緩 |

- 草藥對照、誰傳哪種病、觸發機率（5、10）都是**自訂**；5% 與堅韌 25 取自 Qud 的 DiseaseOnHit。
- 解藥固定，不照 Qud 每局隨機（**自訂**：只有四種草，隨機沒得猜，又沒有 Qud 那種查解藥的途徑）。
- 取得：蓍草草原（1 階）、薄荷沼澤（1 階）、蘆薈沙漠（2 階）、香茅雨林（3 階）、毒腺深雨林（6 階）。水蛭在 1 階，鐵脛病解藥要到 2、3 階；惡化慢（4800 回合一級）撐得住。商人有沒有賣草藥沒查。
- 潛伏訊息：「你的小腿發僵。」「喉嚨有點痛。」「皮膚好癢。」（文字**自訂**，照 Qud 句意）

## 3. 要改的檔案與接點

| 檔案:行 | 改什麼 |
|---|---|
| 新 `src/Engine/Parts/Temperature.cs` | 零件 `Thermal{int Temperature=25}`（公開屬性自動存檔）＋`Change(amount)`、EndTurn 回溫／傳熱／掛解效果。第一次改變時 `AddPart`（`GameObject.cs:96` 上方，會清 `idle` 快取），舊存檔免處理；或寫進 `data/blueprints/Core.xml:32` 的 Creature |
| `Parts/BlazeEffect.cs:5-41` | 照 1.8；刪 `Heat` 欄（舊檔讀到多的屬性要確認會忽略） |
| `Parts/BlazeEffect.cs:60-90` | `BurningEffect`：拿掉固定 1d6、Duration；改 EndTurn、`CountsDown=false`、傷害照 1.3 |
| 新效果 `FreezingEffect`、`FrozenEffect` | Frozen 覆寫 `BlocksAction`，Kind 含 Negative |
| `src/Engine/ActionManager.cs:51、65` 與 `GameState.cs:198-204`（Spend） | 凍僵加成：三處花能量都要乘；`Conditions.cs` StandUpToWalk 直接扣能量可不管 |
| `GameState.cs:105`（Wait） | **不要**直接改 Wait：`GameState.Auto.cs:214` 的等待、休息、睡覺也呼叫它。另寫 `WaitOrFirefight()`，給 `GameScreen.cs:416、730`、`GameScreen.Keys.cs:118` |
| `GameState.Auto.cs`（StartWait、StartRest） | 著火時不開始；拍火只走單按 |
| `Parts/Torch.cs:38` | EndTurn：`HeldBy==null` 且在地上且點著→同格加熱；注意 `Parts/ItemParts.cs:32` 收進背包會熄 |
| `GameState.Combat.cs:83` SendHit | 已把 `AttackHitEvent` 送給攻擊者與武器，`TemperatureOnHit`、`DiseaseOnHit` 直接聽；沒打中不送 |
| `Parts/Campfire.cs:5` | 加 EndTurn 加熱（營火 `Food.xml:79` 不是 Solid，可站上去）；加「熬藥」動作 |
| `Zone.cs:31` 附近 | `AmbientTemperature` 屬性：地表照 `World.TerrainAt(WX,WY)` 的標籤 `TempDay`／`TempNight`，其餘 25；世界地圖 25 |
| `data/blueprints/WorldTerrain.xml:34、94、129`、`WorldTerrain2.xml:209` | 峽谷、沙漠、山地、水晶地加標籤 |
| `Light.cs:54` 附近 | 著火的生物當半徑 3 光源（現在只認 `LightSource` 零件） |
| `src/Game/TopBar.cs:53-54` | 加體溫 |
| `Parts/Stomach.cs:41` | 選做：沙漠白天水分扣 2 倍（只乘水，不乘飽食） |
| `Parts/SicknessConditions.cs` 旁新 `Diseases.cs` | `OnsetEffect`（病種、Stage、Days、Count、Bonus，EndTurn 計 1200）、`IronshankEffect`（`Shift(MoveSpeed,-p)`、`Shift(AV,p/15)`；FE 移速越高越快，符號跟 Qud 相反；p 變動時先退回再加）、`GlotrotEffect` |
| `Parts/Food.cs:37`、`Parts/Stomach.cs` 的 `HandleEvent(DrankLiquidEvent)`、`AutoDrink` | 爛喉流血；**AutoDrink 直接 AddWater、不送事件**，要另外掛；同一回合只流一次 |
| `GameState.Talk.cs:8-30` | 爛喉第 3 級用 `CanTalkEvent` 拒絕 |
| `Specialties.xml:7-37`、`Specialties2.xml:25` | 草藥加吃的動作 |
| `SaveGame.cs:19` | 只加零件與效果不必升版；改 Blaze 欄位要測舊檔 |

## 4. 資料草稿

```xml
<!-- WorldTerrain*.xml -->
<tag Name="TempDay" Value="40" /> <tag Name="TempNight" Value="10" />   <!-- WorldDesert；峽谷 30/20 -->
<tag Name="TempDay" Value="-10" /> <tag Name="TempNight" Value="-10" /> <!-- WorldMountains；水晶地 -20 -->

<!-- Items.xml Torch -->
<part Name="TemperatureOnHit" Amount="3d20" MaxTemp="400" RequiresLit="true" />

<!-- Wildlife2.xml Salamander -->
<part Name="FlameBreath" Range="3" Damage="1d4" Heat="335" Cooldown="10" />
<stat Name="HeatResistance" Value="50" />

<!-- Wildlife*.xml -->
<part Name="DiseaseOnHit" Disease="Ironshank" Chance="5" Strength="25" />    <!-- Leech -->
<part Name="DiseaseOnHit" Disease="Glotrot" Chance="5" Strength="25" />      <!-- Hyena、胡狼 -->
<part Name="DiseaseOnHit" Disease="Fungus" Chance="10" Strength="15" />      <!-- PuffMushroom、MushroomMan -->
```

## 5. 測試清單（`tests/Engine.Tests`，`VaryEnergy=false`）
1. 25→環境 −10：每回合 −5，停在 −5；抗寒 100 不降。
2. 400→25：逐回合下降；<350 效果消失。
3. 六個傷害級距；抗熱 100 不受傷、不升溫。
4. 360 度約燒 2 回合；550 約 20 回合。
5. 凍僵 −50 動作花 1500（玩家與生物）；−100 不能行動，回溫後解除、不卡迴圈。
6. 拍火 −100 不低於環境；打滾 −200；拍敵人會落空；沒手。
7. 著火時休息、等 20 回合不會自動拍火。
8. 鄰格升溫；隔兩格不升。
9. 熾血：站著升到 350 後藥沒了而且著火；過量 550；喝藥中外來火不升溫。
10. 地上火把點燃同格生物；背包、手上不會；踩水熄滅與降溫。
11. 營火：冷區鄰格回到 25；站上面長時間會著火。
12. 噴火：射程、冷卻、被牆擋。
13. 環境溫度：地下 25、日夜切換、世界地圖 25。
14. 體溫與病程存檔讀檔；舊檔讀得進（含喝了熾血的）。
15. 潛伏：固定亂數下 −2 痊癒、3 發病、5 天發病、加成用一次就清。
16. 鐵脛：移速遞減到 −80 封頂、護甲值、解藥一次減一次、痊癒後數值全退回。
17. 爛喉：吃、手動喝、自動喝都流血且一回合一次；第 3 級不能交談。
18. 全部測試跑一次（`PotionTests.cs:52-100` 的熾血案例會受影響）。

## 6. 自訂清單（要使用者點頭）
1. 病名：鐵脛病、爛喉熱、菌癬（提議）；單色病不做。
2. 傳病生物、機率、解藥配方、潛伏期吃草加成的對照；解藥固定不隨機；爛喉熱喝一次即痊癒（Qud 要等再生）。
3. 環境溫度：沙漠 40／10、峽谷 30／20、山地 −10、水晶地 −20；日夜差。
4. 沙漠白天水分 ×2（可不做）。
5. 營火取暖鄰格 +20、最高 25。
6. 踩水降到 25。
7. 火蜥蜴噴火（射程 3）與抗熱 50。
8. 狀態列寫法、潛伏訊息文字。
9. 省略項（1.9）。
