# D4-9 冷熱、D4-10 疾病：實作規格草稿（輕量版）

> 草稿，還沒開工。Qud 沒有的不做、不自己補（使用者定）；換成奇幻的名字要他核可。檔案行號是 2026-12-23 的。提到的 `data/*.json` 在分支 `v0.1-combat`。

出處簡寫：「Q:類別」＝本機 Qud 的 `Assembly-CSharp.dll` 還原碼（在同資料夾 `decomp/`）；「QX:檔」＝Qud 的 XML；「T」＝`design/qud-survey/TABLE.md`。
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
- 點著的火把在地上：同格生物（體溫 <400）每回合 25% +400（一次就著火）。Q:TorchProperties EndTurn
- 拿點著的火把近戰打中：目標體溫 <400 時 +3d20。QX:Items.xml Torch（TemperatureOnHit、MaxTemp 400）。25 度目標約 11 下才燒起來。
- 丟火把：FE 已點著丟出的火把（`GameState.Thrown.cs:109`），接上「地上火把加熱」即可；直接命中不另加熱。Qud 的 TemperatureOnHit 沒掛投擲事件。
- 拿在手上的火把不加熱自己。
- 火把涉水熄滅。T 2-1-f

### 1.6 環境溫度
- 每一區 25 度，沒有例外。Q:Zone.BaseTemperature
- Qud 只有一處會改：`BethesdaColdZone`（一座固定地城，越深越冷，每層 −9）。地形和日夜都不影響溫度。FE 沒有對應的地城，所以不做冷區。
- 因此 FE 目前沒有東西會讓人凍僵或凍住；1.2 等有了冰的來源再做。

### 1.7 抗性與狀態列
- 熱抗、冷抗 −100～100 已存在（`Core.xml`、`Damage.cs`），只要讓體溫也讀它。
- 狀態列：接在飢渴後面寫「體溫 25」。≥350 淺紅加「著火」、≤0 青色加「凍僵」、≤−100 加「凍住」；其餘灰白。Qud 寫「T:25ø」。

### 1.8 現有東西怎麼接
| 對象 | 改法 | 出處 |
|---|---|---|
| 熾血藥水 | 刪自記的 Heat，改動真正體溫：原地 +120、移動且 >45 時 −20；行動前 ≤0 拉到 1；≥350 藥效結束，體溫留著所以**真的燒起來**；外來升溫擋掉（不擋自己那 +120） | Q:Blaze_Tonic |
| 熾血藥水過量 | 體溫設為 max(現值, 550)，取代 `new BurningEffect{Duration=5}` | Q:Blaze_Tonic.ApplyOverdose |
| 韌膠藥水 | 已加抗寒 50，自動生效 | `BodyTonicEffects.cs:129` |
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

### 2.2 FE 能不能做
- 得法：Qud 用 `DiseaseOnHit` 的只有 Girshling 兩種咬傷（50%、5%）和軟泥怪兩種偽足（100%），另外是喝泥漿、在泥漿裡跌倒、病氣、孢子。FE 沒有這些生物、液體與氣體。
- 解藥：Qud 用開局隨機的液體混合。FE 沒有那些液體。
- 兩頭都沒有，疾病先不做；等 FE 有了對應的生物與液體再照 2.1 做。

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
| `GameState.Combat.cs:83` SendHit | 已把 `AttackHitEvent` 送給攻擊者與武器，`TemperatureOnHit` 直接聽；沒打中不送 |
| `Parts/Campfire.cs:5` | 加 EndTurn 加熱（營火 `Food.xml:79` 不是 Solid，可站上去） |
| `Light.cs:54` 附近 | 著火的生物當半徑 3 光源（現在只認 `LightSource` 零件） |
| `src/Game/TopBar.cs:53-54` | 加體溫 |
| `SaveGame.cs:19` | 只加零件與效果不必升版；改 Blaze 欄位要測舊檔 |

## 4. 資料草稿

```xml
<!-- Items.xml Torch -->
<part Name="TemperatureOnHit" Amount="3d20" MaxTemp="400" RequiresLit="true" />
```

## 5. 測試清單（`tests/Engine.Tests`，`VaryEnergy=false`）
1. 400→25：逐回合下降；<350 效果消失。
2. 六個傷害級距；抗熱 100 不受傷、不升溫。
3. 360 度約燒 2 回合；550 約 20 回合。
4. 拍火 −100 不低於環境；打滾 −200；拍敵人會落空；沒手。
5. 著火時休息、等 20 回合不會自動拍火。
6. 鄰格升溫；隔兩格不升。
7. 熾血：站著升到 350 後藥沒了而且著火；過量 550；喝藥中外來火不升溫。
8. 地上火把點燃同格生物；背包、手上不會；涉水熄滅。
9. 營火：站在上面長時間會著火。
10. 體溫存檔讀檔；舊檔讀得進（含喝了熾血的）。
11. 全部測試跑一次（`PotionTests.cs:52-100` 的熾血案例會受影響）。
