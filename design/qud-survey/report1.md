# 報告 1：時間與動作、生存

出處都是本機 Qud 2.0.213 的程式（IL 轉出的文字）與 `StreamingAssets/Base` 的資料檔，沒有開遊戲實測。「回合」＝迅捷 100 的人動一次的時間。

## 一、時間與動作

### 1-1 回合與能量

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 能量 | 每一段（segment）每個生物加上自己的迅捷，滿 1000 才能動；10 段算一回合 | ActionManager.RunSegment | 有（PLAN A4） | 現在能做 |
| 能量的隨機浮動 | 每次花的能量乘上 90%～110% 的隨機值，所以出手順序不是死的 | GameObject.UseEnergy（900＋0～200，除以 1000） | 沒有，固定扣 | 現在能做 |
| 寒冷變慢 | 體溫在冰點以下、還沒凍住時，動作花的能量隨體溫變多（越接近凍結越慢） | GameObject.UseEnergy、IsFreezing | 沒有 | 要先有溫度 |
| 移動花的能量 | 動作種類含 Movement 的照移動速度換算；飛行時不套移動速度 | GameObject.UseEnergy | 有（不含飛行） | 現在能做 |
| 一回合結束 | 滿 10 段：所有載入中、沒停住的區與裡面的東西各收到一次「回合結束」，遊戲時間加 1 | ActionManager.ProcessSingleTurn | 部分：我們在輪到自己動時處理，沒有「每回合結束」的通知 | 現在能做；飢餓、體溫、著火、睡覺回血都掛在這裡 |

### 1-2 等待與休息

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 等一回合 | Num5 或 Shift＋空白；花 1000 能量。著火時同一個鍵是拍火（見冷熱） | Commands.xml CmdWait、GameObject.PassTurn | 有（左鍵點自己，GameState.Wait），沒有按鍵 | 現在能做 |
| 等 20 回合 | Num. | Commands.xml CmdWait20 | 沒有 | 現在能做 |
| 等 100 回合 | Ctrl＋Num. | CmdWait100、XRLCore.PlayerTurn | 沒有 | 現在能做 |
| 等 N 回合 | 跳視窗問幾回合；預設值取「最久的能力冷卻」和「上次輸入的數字」較大的那個 | CmdWaitN、XRLCore.PlayerTurn | 沒有 | 現在能做（沒有能力就只用上次的數字） |
| 休息到回滿 | 反引號鍵；一直等到沒有傷，或已經不會自然回血才停；途中顯示已過幾回合 | CmdWaitUntilHealed、RunSegment（設定 r） | 沒有 | 現在能做 |
| 等同伴也回滿 | 自己滿了以後，再等兩個區寬範圍內的同伴都滿 | CmdWaitUntilPartyHealed、RunSegment（r+） | 沒有 | 要先有同伴，不然沒有對象 |
| 休息到天亮 | 已經是白天就說現在是白天，不休息；否則等到清晨，途中顯示還剩幾回合 | CmdWaitUntilMorning、Calendar.TurnsUntilDay | 沒有 | 要先有時刻 |
| 等待選單 | Ctrl＋反引號，列出上面全部 | CmdWaitMenu、XRLCore.CmdWaitMenu | 沒有 | 現在能做 |
| 不能開始 | 附近有察覺得到的敵人就不讓開始，跳訊息說看到誰 | AutoAct.ShouldHostilesInterrupt | 部分：只用在自動走路 | 現在能做 |
| 中斷條件 | 看到敵人、按任何鍵、著火、剛變成極餓、快渴死、離開清醒狀態（睡著）；寫「你停下…，因為…」。休息時「忽略弱敵」的設定不生效 | AutoAct.Interrupt、RunSegment、Burning.Apply、Famished.Apply、Hydration.StageChanged、Asleep.Apply | 部分：自動走路有敵人、受傷、按鍵 | 現在能做（著火、飢渴那幾條等有了再接） |

### 1-3 自動動作（AutoAct）

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 走到某格、某物 | 尋路走過去；走到就停；可以設「走到旁邊就使用」 | RunSegment（M、U、P、!） | 有（點地圖、重要地點） | 現在能做 |
| 往一個方向一直走（w） | 走到邊界或被擋、有值得注意的東西就停 | CmdWalk、InterruptAutowalkEvent | 沒有 | 現在能做 |
| 走到區的邊緣 | 選方向後尋路到那一側 | CmdMoveToEdge、AutoAct.TryFindEdgeStep | 沒有 | 現在能做 |
| 自動走到樓梯 | 找最近的上樓或下樓；沒有就說附近沒有 | RunSegment（<、>） | 部分：只有上樓（C22） | 現在能做 |
| 自動探索（Num0） | 走向沒看過的地方，順路撿東西、開箱子；全看完就說沒有可探索的 | CmdAutoExplore、AutoAct.FindAutoexploreStep | 沒有 | 現在能做 |
| 自動撿東西 | 走過去時自動撿該撿的；附近有敵人時看選項決定 | RunSegment（g）、Options.AutogetIfHostiles | 沒有 | 現在能做 |
| 自動攻擊（Ctrl＋A） | 對目前目標走近並一直打；不敵對、看不到、走不到就停 | RunSegment（a） | 沒有 | 現在能做 |
| 持續動作 | 製造、拆解這類跨好幾回合的工作，可被中斷 | XRL.OngoingAction、RunSegment（o） | 沒有 | 要先有跨回合的工作 |
| 忽略弱敵、遠敵 | 選項可設定弱於某個難度或遠於某個距離的敵人不打斷 | Options.AutoexploreIgnoreEasyEnemies／IgnoreDistantEnemies | 沒有 | 弱敵要先有難度評估；遠敵現在能做 |

### 1-4 時刻、日夜、曆法

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 一天多長 | 1200 回合一天，50 回合一小時 | Calendar 常數 | 沒有時刻，只有回合數 | 現在能做 |
| 一年 | 365 天（438000 回合），年份從 1001 起 | Calendar.GetYear | 沒有 | 現在能做 |
| 月份 | 12 個月各 30 天，第 6 與第 7 個月之間另有一段 5 天的特別日子，共 13 個名字；顯示「某月某日」 | Calendar.GetMonth、GetDateOfMonth | 沒有 | 現在能做（月名要自訂） |
| 時段名稱 | 一天分 11 個時段，各有名字，起點在第 0、26、151、301、451、576、626、751、901、1051、1176 回合 | Calendar.GetTime | 沒有 | 現在能做（名字要自訂） |
| 白天判定 | 清晨 5 點（第 250 回合）到約 18 點 15 分（第 912 回合）算白天 | Calendar.IsDay | 沒有 | 現在能做 |

### 1-5 衝刺與移動方式

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 誰會衝刺 | 能力「衝刺」掛在 Tactics_Run 技能上，但兩種人類出身開局就有，等於人人會 | Genotypes.xml、Tactics_Run | 有六種步態（照 DF），不是能力 | 已有替代做法 |
| 速度 | 移動速度 ×2 | GetRunningBehaviorEvent（倍率 2）、Running.RecalcMovespeedBonus | 衝刺 140→281、跑 141 | 現在能做 |
| 多久 | 基本 10 回合，裝備、技能可加長；顯示剩幾回合 | Tactics_Run、GetSprintDurationEvent | 沒有時限，一直開著 | 現在能做 |
| 涉水、游泳 | 涉水移動速度 −20，游泳 −50 | Wading、Swimming | 沒有水 | 要先有水 |
| 壞處 | 閃避 −5（Hurdle 技能可免）、近戰命中 −10、遠程變不準 | Running | 沒有任何壞處 | 現在能做 |
| 什麼時候結束 | 近戰攻擊、花 500 以上能量的非移動體力動作、姿勢改變（坐、躺、凍住）、到世界地圖、時間到 | Running.FireEvent、HandleEvent(UseEnergyEvent) | 沒有 | 現在能做 |
| 冷卻 | 開始衝刺後冷卻 100 回合（敏捷會縮短）；中途可以自己停 | Run.StartRunning | 沒有 | 現在能做 |
| 敵人 | 距離 6 以上的敵人也會用 | Run.HandleEvent(AIGetOffensiveAbilityListEvent) | 沒有 | 現在能做 |

### 1-6 光線與視野

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 看得到的條件 | 視線通，而且那一格有光（亮度高過「沒有光」）才看得清 | Cell.IsLit、Zone.AddLight | 只看視線 | 要先有光線層 |
| 亮度等級 | 完全黑暗、無光、微光視、安全光、夜視、光、雷達（科幻）、全知，數字高的蓋過低的 | LightLevel、Zone.MixLight | 沒有 | 同上 |
| 光源 | 以所在格為圓心、半徑幾格的圓，牆會擋；裝備在身上或放地上都照。半徑 9999 是整區 | LightSource.RadiateLight、Zone.AddLight | 沒有 | 同上 |
| 光源大小 | 沒寫半徑時 5；火把 4、營火 3、光球 8、火盆類家具 6（有的 8、10） | Items.xml、Furniture.xml | 沒有 | 同上 |
| 火把 | 拿在手上會自動點著，收進背包、卸下就熄；能燒 5000 回合，燒完消失並打斷自動動作；點、熄各花一個動作 | TorchProperties | 沒有 | 同上 |
| 火把自動開關 | 選項開著時，在戶外白天自動熄、晚上或地下自動點，不花時間 | TorchProperties.HandleEvent(EndTurnEvent) | 沒有 | 同上，加時刻 |
| 火把遇水 | 涉水深度的水會弄熄；身上沾到不易燃的液體時點不著 | TorchProperties.IsUnlightable… | 沒有 | 要先有水 |
| 丟出去的火把 | 落地自己點著，每回合 1/4 機率把同格、低於 400 度的東西加熱 400 | TorchProperties.HandleEvent(EndTurnEvent) | 沒有 | 要先有投擲與溫度 |
| 地下 | 地面以下（和標成室內的區）沒有日光，只靠光源；晚上地表一樣 | Zone.IsInside、Daylight | 洞穴固定看 10 格 | 要先有光線層 |
| 夜視 | 裝備或突變，把範圍內當成夜視亮度，只有自己看得到 | LightSource（Darkvision） | 沒有 | 要先有光線層 |
| 最遠看多遠 | 沒有特別設定時 80 格（等於一區寬）；看不看得清由光線決定 | GameObject.GetVisibilityRadius | 部分：地表 80、洞穴 10，沒有光線 | 現在能做 |
| 日光 | 在戶外才有。5 點起以自己為中心的亮圈每回合大 1 格，80 回合後整區全亮；18 點 15 分起每回合小 1 格，80 回合後全暗 | Daylight.HandleEvent(BeforeRenderEvent) | 沒有 | 要先有時刻與光線層 |
| 沒有光時 | 身邊 3 格照樣會記成看過 | Daylight（AddExplored 3） | 沒有 | 要先有光線層 |

## 二、生存

### 2-1 飢餓

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 飽食值 | 0～50000；每回合扣 20 ×（迅捷÷100），迅捷越快越快餓。只有冒險者會餓 | Nutrition、BaseSustenancePart.TickDecay、GetSustenanceDecayEvent | 沒有 | 現在能做（每回合通知） |
| 三階 | 25001 以上飽足、1～25000 餓、0 極餓。從全滿起算，1250 回合（約 1 天）變餓，2500 回合（約 2 天）極餓 | RuleSettings、SustenancePart.EvaluateStage | 沒有 | 現在能做 |
| 餓的後果 | 數值不變；但身上的餐點加成在變餓那一刻就沒了 | Nutrition.StageChanged、CookingEffect.FireEvent(BecameHungry) | 沒有 | 現在能做 |
| 極餓的後果 | 迅捷 −10，跳視窗，打斷自動動作；不能出發到世界地圖遠行。不會扣血、不會餓死 | Famished | 沒有 | 現在能做 |
| 世界地圖上 | 在世界地圖移動時飽食值不扣；走過 2 格以上再下來，飽食值最多只剩 25000（直接變餓） | Nutrition.HandleEvent(EnteredCellEvent)、TickDecay | 沒有 | 現在能做 |
| 光合作用類 | 極餓改稱枯萎，迅捷 −5、自然回血 ×0.9，曬太陽可補（跟突變綁） | Famished、Photosynthesis | 沒有 | 要先有日光與對應的種族 |

### 2-2 口渴

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 水分值 | 0～50000；每回合扣 20 ×（迅捷÷100）；只有冒險者會渴 | Hydration、GetSustenanceDecayEvent | 沒有 | 現在能做 |
| 五階 | 0 脫水、～10000 很渴、～20000 渴、～30000 解渴、～50000 飽脹 | RuleSettings、Hydration | 沒有 | 現在能做 |
| 喝一口 | 一份（dram）淨水 +10000，迅捷 100 的人約撐 500 回合 | Hydration.Hydrate | 沒有 | 要先有水與容器 |
| 自己喝 | 對裝液體的東西選「喝」，花一個動作；摻了別的液體就照淨水的比例補水分 | LiquidVolume.HandleEvent(InventoryActionEvent)、WaterHydration | 沒有 | 同上 |
| 自動喝水 | 選項預設開、門檻預設「渴」（20000）：低於門檻自動從身上的容器喝一口，不花時間；先喝剩最少的那個。凍住或手腳不能動時喝不了 | Options.xml OptionAutoSip、Hydration.ShouldHydrate、Hydrate | 沒有 | 要先有水與容器 |
| 喝別的液體 | 酒也補水；鹽水倒扣；蜂蜜、蘋果酒、樹液算點心；酸、岩漿會受傷；泥漿得病；綠黏液中毒；腐水嘔吐；黏液混亂 | Liquids.xml 各液體的 …OnDrink | 沒有 | 要先有液體 |
| 喝過頭 | 超過 50000 先問一次，硬喝會吐 | Hydration.FireEvent(AddWater)、InduceVomitingEvent | 沒有 | 要先有水 |
| 脫水 | 完全不會自然回血；每回合擲一次堅韌（1d堅韌），沒過就扣 2 點生命，可以渴死；停掉自動動作並跳警告 | Hydration.TickDehydration、NaturalHealing.Process | 沒有 | 要先有水，不然沒有解法 |

### 2-3 吃東西（Food）

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 花的時間 | 一個動作（1000）；吃完那一份就沒了 | Food.HandleEvent(InventoryActionEvent) | 沒有 | 現在能做 |
| Satiation | Snack：飽食 +200（約 10 回合）；Meal：補滿到 50000；None：不變 | Food | 沒有 | 要先有飢餓 |
| Thirst | 吃下去加（或減）多少水分值 | Food | 沒有 | 要先有口渴 |
| Healing | 骰一次，直接回那麼多生命；生物受傷時也會自己吃 | Food、AIGetDefensiveItemListEvent | 沒有 | 現在能做 |
| Gross | 噁心的東西，極餓時才肯吃 | Food.HandleEvent(BeforeConsumeEvent) | 沒有 | 要先有飢餓 |
| IllOnEat | 吃了必定生病 100 回合 | Food.IllnessChance | 沒有 | 要先有生病 |
| Message | 吃完跳視窗寫的話，後面接目前飢渴狀態 | Food | 沒有 | 現在能做 |
| 肉食者 | 吃不是肉的東西不會飽，而且 50% 生病；吃肉一定不生病（跟突變綁） | Food.IllnessChance | 沒有 | 要先有生病與對應的種族 |

#### 各類食物實際的數值（Foods.xml、Items.xml）

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 一般食物（Food） | Meal，一份吃飽 | Foods.xml Food | 沒有食物 | 現在能做（飽食要先有飢餓） |
| 點心（Snack）：水果、香菇、肉乾、起司 | 飽食 +200 | Foods.xml Snack、Jerky | 沒有 | 同上 |
| 加水分的 | 水果 +1500（香蕉 250、黃瓜 1000）、藤片 +500（不飽）、特製塔可 +15000 | Foods.xml | 沒有 | 要先有口渴 |
| 生肉 | 吃飽，但必定生病 100 回合 | Foods.xml Raw Meat（IllOnEat） | 沒有 | 要先有生病 |
| 屍體 | 吃飽；Gross＋IllOnEat，極餓才肯吃，而且必定生病 100 回合；一個動作 | Items.xml Corpse | 有屍體，不能吃 | 要先有飢餓與生病 |
| 屍體怎麼來 | 各生物機率不同：狗 100%、熊 50%、山羊 10%；燒死的改掉燒焦的或灰 | Corpse.ProcessCorpseDrop、Creatures.xml | 死了一定留屍體 | 現在能做 |
| 切肉 | 屍體切割成生肉要屠宰技能 | Butcherable | 沒有 | 要先有技能 |
| 直接回血的 | 只有一種漿果（Urberry）：Healing 100、水 +5000 | Foods.xml Urberry | 沒有 | 現在能做 |
| 慢慢回血的 | 巫木樹皮（Witchwood Bark）：GeometricHeal 數值 12～14、比例 −50、3 回合；同時會混亂 5d3 回合 | Items.xml 10823、GeometricHealOnEat、ConfuseOnEat | 沒有 | 混亂要先有；回血現在能做 |
| 整個回滿的（科幻） | Arsplice 種子帶 HealOnEat | Foods.xml | 沒有 | 現在能做 |
| 特殊效果 | 升高體溫、傳送、恐懼、混亂、噴吐、跳躍、得知祕密、重置能力冷卻、永久 −1 自我、反射傷害 | Foods.xml 的各 OnEat 零件 | 沒有 | 各看對應系統 |
| 保存食材 | 生肉、水果可以在營火醃成食材，份數寫在食物上（熊肉 5 份、豬肉 3 份）；食材本身多半不飽，是煮菜用的 | PreservableItem、Campfire.PreserveItems | 沒有 | 要先有技能 |
| 會壞嗎 | 在 Food 零件裡沒有腐壞的欄位或計時 | Food | 沒有 | — |

### 2-4 煮食與紮營

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 不能煮的情形 | 附近有敵人、被凍住、不餓（飽足時，當天已吃過 3 次也不行；沒滿 3 次還可以再吃一次換效果） | Campfire.Cook、BeforeCook、IsHungry | 沒有 | 要先有營火與飢餓 |
| 隨便煮一餐 | 不需要技能、也不需要材料。補滿飽食；10% 機率「特別好吃」，七種小加成隨機一種 | Campfire.CookFromIngredients、RollTasty、RandomTastyEffect | 沒有 | 要先有營火與飢餓 |
| 生營火 | 能力「紮營」（Survival_Camp），兩種人類出身開局就有。選身邊一格；不用材料，程式裡沒看到花時間。附近有敵人、那格有東西擋著或是水池就不行；24 格內已經有自己生的營火時，先問要不要走過去 | Survival_Camp.AttemptCamp、Genotypes.xml | 沒有 | 現在能做 |
| 營火燒多久 | 沒有燃料或計時，不熄就一直在；照亮 3 格；熄了變成餘燼，可以直接再點著（泡在水裡不行） | Campfire、CampfireRemains.AttemptLight、Furniture.xml | 沒有 | 現在能做（光要先有光線層） |
| 特別好吃的七種 | 生命 +10%、心靈護甲 +1、移動速度 +6%、迅捷 +3%、隨機一項屬性 +1、自然回血 +10%、命中 +1 | BasicCookingEffect_… | 沒有 | 現在能做（要先有飢餓決定何時結束） |
| 餐點效果多久 | 到變餓為止（迅捷 100 約 1250 回合），或吃下一餐換掉 | CookingEffect.FireEvent | 沒有 | 要先有飢餓 |
| 材料煮的效果 | 最多 2 種材料（Spicer 技能 3 種），依材料種類組出效果；靈感狀態時可以三選一並記成食譜 | Campfire.CookFromIngredients | 沒有 | 要先有技能 |
| 選材料煮、照食譜煮、醃製保存 | 都要「烹飪與採集」技能 | Campfire.GetCookingActionsEvent | 沒有 | 要先有技能 |
| 現成餐點 | 某些爐火有固定菜色，不用技能就能吃 | Campfire.CookPresetMeal | 沒有 | 要先有營火與飢餓 |
| 草藥治療 | 止血、解毒、治病、治初期疾病，要醫療類技能 | Campfire.Nostrums… | 沒有 | 要先有技能 |
| 火熄掉 | 淹到 10 份以上的液體、被凍住、或手動熄滅 | Campfire.CanExtinguish、EndTurnEvent | 沒有 | 要先有營火 |
| 站在火上 | 同一格的東西體溫低於 600 時每次加熱 150；生物每回合只有 10% 機率中 | Campfire.HandleEvent(EndTurnEvent) | 沒有 | 要先有溫度 |

### 2-5 睡覺

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 入睡 | 對床用（SleepOnBed 或智慧使用）；在旁邊會先走上去。坐著、飛著、床壞了、沒鋪在地上都不行 | Bed.AttemptSleep | 沒有，床只是家具 | 現在能做 |
| 睡多久 | 選三種：150、375、600 回合（3、7.5、12 小時），選項寫「睡到某時段」 | Bed.AttemptSleep | 沒有 | 現在能做；寫時段要先有時刻 |
| 回血 | 除了自然回血，床每（10−床的階級）回合再回 1 點 | Bed.ProcessTurnAsleep | 沒有 | 現在能做（物品階級沒有，當 0） |
| 睡著時 | 閃避 −12，被打時穿透 +4，不能動 | Asleep | 沒有 | 現在能做 |
| 被打斷 | 受傷就醒，暈眩 3～4 回合；床被搬走或毀掉也醒。敵人靠近不會叫醒你 | Asleep.FireEvent、Bed.DetachEffects | 沒有 | 現在能做 |
| 自然醒 | 自願睡的醒來沒有加成；不是自願睡著的，醒後 3～5 回合不會再被弄睡 | Asleep.Remove、Wakeful | 沒有 | 現在能做 |
| 叫醒別人 | 對睡著的生物選叫醒，花一個動作 | Asleep.HandleEvent(InventoryActionEvent) | 沒有 | 要先有會睡的生物 |
| NPC 睡覺 | 有標記的 NPC 晚上會去找床睡（夜行的白天睡），只睡自己派系的或沒主人的床 | Bed.HandleEvent(IdleQueryEvent) | 沒有 | 要先有時刻 |

### 2-6 坐下

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 坐下、站起 | 各花一個動作；在旁邊會先走過去；背包裡的椅子會先放到地上 | Chair.SitDown、StandUp | 沒有 | 要先有椅子（物件） |
| 坐著時 | 閃避 −6；移動前要先花一個動作站起來 | Sitting | 沒有 | 現在能做 |
| 回血 | 每（10−椅子等級）回合多回 1 點 | Sitting.HandleEvent(EndTurnEvent) | 沒有 | 現在能做 |
| 研究物品 | 查看、拆解東西有加成：2＋等級，最多 +4 | Sitting.HandleEvent(GetTinkeringBonusEvent) | 沒有 | 要先有鑑定或拆解 |
| 有害的椅子 | 等級 −10 以下每回合扣血 | Sitting | 沒有 | 現在能做 |
| 被弄翻 | 椅子被搬走或毀掉，坐的人倒地 | Chair.DetachEffects | 沒有 | 要先有倒地狀態 |

### 2-7 冷熱

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 體溫 | 每樣東西都有，常溫 25；預設 0 以下開始凍、−100 以下凍住、350 以上著火、10000 以上汽化 | Physics 欄位預設值、IsFreezing、IsFrozen、IsAflame、IsVaporizing | 沒有 | 現在能做 |
| 回到常溫 | 每回合往環境溫度靠近差距的 2%，至少 5；抗熱、抗寒會影響升降 | Physics.UpdateTemperature | 沒有 | 現在能做 |
| 著火傷害 | 每回合依超過燃點多少：100 以內 1、300 以內 1～2、500 以內 2～3、700 以內 3～4、900 以內 4～5、以上 5～6 | Burning.GetBurningAmount | 沒有 | 要先有溫度 |
| 著火的光與蔓延 | 照亮 3 格；比環境熱的東西會加熱旁邊的格子 | Burning、Physics.UpdateTemperature | 沒有 | 光要先有光線層 |
| 凍住 | 完全不能動，直到體溫回到凍結點以上 | Frozen、GameObject.CheckFrozen | 沒有 | 要先有溫度 |
| 拍火 | 等待鍵在著火時變拍火：一個動作，體溫 −100；倒地時改成打滾，−200；沒有手的問要不要打滾。也能幫旁邊的人拍 | Firefighting、GetFirefightingPerformanceEvent | 沒有 | 要先有溫度 |
| 環境溫度 | 每一區有基準溫度，一般 25；有一處特殊地城越深越冷。沒找到隨天氣、日夜、生態改變的 | Zone.BaseTemperature、BethesdaColdZone | 沒有 | 現在能做 |
| 抗熱、抗寒 | 照百分比減少升溫、降溫 | Physics.ProcessTemperatureChange | 沒有 | 現在能做 |

### 2-8 疾病

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 生病（Ill） | 期間完全不會自然回血，其他治療減半；到時間就好，重複得病取較長的 | Ill | 沒有 | 現在能做 |
| 怎麼得病 | 喝泥漿（Ooze）或在泥漿裡跌倒：層數是偶數得硬腿病、奇數得爛舌病；某些生物打中時 5%～100%；病氣；得單色病的另有專門的攻擊 | DiseaseOnDrink、DiseaseOnGoingProne、DiseaseOnHit、GasDisease、MonochromePoisonOnDamage | 沒有 | 要先有液體或毒氣，或只做「被咬得病」 |
| 潛伏期 | 每天（1200 回合）擲一次堅韌對 13：過了好轉一級、沒過惡化一級。好轉到 −2 痊癒；惡化到 3、或拖滿 5 天就真的發病 | GlotrotOnset、IronshankOnset、MonochromeOnset | 沒有 | 要先有時刻（或只算回合） |
| 潛伏期怎麼幫忙 | 喝含蜂蜜的、吃 Yuckwheat，下一次擲骰 +3 | GlotrotOnset.FireEvent | 沒有 | 要先有食物 |
| 爛舌病（Glotrot） | 每天惡化一級，舌頭爛掉後不能說話；爛掉前吃喝會流血 | Glotrot | 沒有 | 要先有流血 |
| 硬腿病（Ironshank） | 剛得病移動速度 −6～10，每 4800 回合再加 6～10，最多 −80；每慢 15 護甲值 +1 | Ironshank | 沒有 | 現在能做 |
| 單色病（Monochrome） | 整個畫面變灰階 | Monochrome | 沒有 | 現在能做 |
| 解藥 | 每一局開局隨機決定：爛舌病是三種液體混合、點著火再喝；硬腿病是膠加某種液體，喝了之後每天減 6～10 直到沒有；單色病喝某種純液體，51 回合內再被閃光照到 | XRLCore.CreateCures、Glotrot.IsFlamingIck、Ironshank、Monochrome | 沒有 | 要先有液體混合與著火 |
| 真菌感染 | 吸到孢子後過一段時間（畫面寫皮膚癢）在某個部位長出真菌，佔住那個裝備欄 | GasFungalSpores、FungalSporeInfection | 沒有 | 要先有毒氣與部位佔用 |
| 真菌怎麼治 | 先吃開局隨機決定的一種蟲屍體（作嘔 100 回合），趁作嘔時把膠加某種液體塗在身上 | FungalInfection.FireEvent、GenerateFungalCure | 沒有 | 要先有液體與吃屍體 |

### 2-9 自然回血以外的治療

自然回血 PLAN 有。補充：脫水時不回；冥想中 ×3（要技能）（NaturalHealing.Process）。

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 繃帶 | 只止血，不回血；一個動作、用掉一條；可以幫旁邊的人包。降低流血的豁免難度 1d4＋4，當場再擲一次 | BandageMedication、Items.xml Bandage | 沒有 | 要先有流血 |
| 流血 | 每回合扣血；每回合擲堅韌，過了就停，沒過難度降 1 | Bleeding.ProcessBleeding、RecoveryChance | 沒有 | 現在能做 |
| 藥膏針（Salve，科幻） | 5 回合，每回合回 等級×0.6（至少 3） | Items.xml SalveTonic 的說明欄 | 沒有 | 現在能做 |
| 高級藥針（Ubernostrum，科幻） | 10 回合，同樣的量；最後清掉短期身體負面狀態並長回一個斷肢 | Items.xml UbernostrumTonic 的說明欄 | 沒有 | 斷肢要先有身體部位受損 |
| 吃的 | Urberry 回 100；巫木樹皮分幾回合回（見 2-3） | Foods.xml、Items.xml | 沒有 | 現在能做 |
| 床、椅子 | 見 2-5、2-6 | Bed、Sitting | 沒有 | 現在能做 |
| 高級醫療床（科幻） | 每回合清掉病、毒、流血；每 100 回合有一次再生 | Furniture.xml 3076 | 沒有 | 現在能做 |

### 2-10 呼吸與毒氣

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 缺氧、水下憋氣 | 沒找到。程式只分「要呼吸」和「不用呼吸」，不用呼吸的不怕吸入型毒氣 | GameObject.get_Respires | 沒有 | — |
| 毒氣怎麼擴散 | 有濃度。每回合降 1～3，並隨機分 1～30 給旁邊沒被擋的格子；降到 10 以下時每回合約一半機率散掉；同類相遇合併；風速會影響 | Gas.ProcessGasBehavior、GetDispersalRate | 沒有 | 現在能做 |
| 毒氣（Poison） | 在裡面每回合扣血，離開後再中毒 1～10 回合、每回合扣 等級×2 | GasPoison.ApplyGas、PoisonGasPoison | 沒有 | 要先有毒氣 |
| 睡氣（Sleep） | 擲堅韌，難度 5＋等級＋濃度÷10，沒過睡 4d6＋等級 回合 | GasSleep.ApplySleep | 沒有 | 要先有毒氣與睡覺 |
| 寒氣（Cryo，科幻） | 體溫最多拉到 −（濃度×2.5），另扣血 | GasCryo.ApplyCryo | 沒有 | 要先有毒氣與溫度 |
| 蒸氣 | 只燙生物，每次扣 濃度×0.18（至少 1） | GasSteam.ApplySteam | 沒有 | 要先有毒氣 |
| 其他 | 麻痺、混亂、灰燼、酸、病氣、真菌孢子、電漿（科幻）、解除特異（科幻）；只確認有這些種類與對應的狀態，數值沒逐一查 | PhysicalPhenomena.xml、Gas… | 沒有 | 要先有毒氣 |
| 防毒面具（科幻） | 吸入的濃度減 強度×5、豁免加強度、毒氣傷害減強度%；兩種面具強度 3、8 | GasMask、Items.xml | 沒有 | 要先有毒氣 |
| 敵人會避開 | 尋路時把毒氣當成比較難走的格子 | GasPoison.HandleEvent(GetNavigationWeightEvent) | 沒有 | 要先有毒氣 |

## 沒查到或沒查完

| 項目 | 找過哪裡 |
|---|---|
| 沒有烹飪技能時「隨便煮一餐」會不會用到身上的材料 | Campfire.CookFromIngredients：程式有依機率挑材料的一段，但轉出的文字去掉了區域變數，機率是多少看不出來 |
| 缺氧、水下憋氣 | GameObject 裡搜 Breath、Respires，只有要不要呼吸 |
| 食物腐壞 | Food 零件的欄位與方法、Foods.xml，沒有相關欄位；沒有搜過所有零件 |
| 隨天氣、日夜、生態改變的氣溫 | 搜 BaseTemperature 全部程式與資料，只有 Zone 的預設值 25 和一處特殊地城 |
| 麻痺、混亂、灰燼、酸、病氣、孢子、電漿氣的數值 | 只看到種類，沒有逐一讀 |
| 材料煮食各種效果的內容 | 有數百個效果類別，都要烹飪技能，沒有逐一讀 |
| 爛舌病各級的細部 | 只讀到主要門檻，細部數字沒核對 |
| 在毒氣裡面每回合扣的確切數字 | GasPoison.ApplyGas 看得到是（某數＋1）÷20、至少 1，某數應該是吸入濃度，轉出的文字去掉了變數名，沒有確認 |
| 藥針的回血量 | 只讀資料檔的說明欄，沒有讀藥針本身的程式 |

## 查過的類別與檔案

- 時間：ActionManager、XRLCore（等待、休息、解藥）、Calendar、AutoAct、GameObject（UseEnergy、PassTurn、Heal、ArePerceptibleHostilesNearby、GetVisibilityRadius）、Run、Running、GetRunningBehaviorEvent、GetSprintDurationEvent、Tactics_Run（只看持續時間）、Swimming、Wading
- 光：Daylight、LightSource、LightLevel、TorchProperties、Zone、Cell
- 飢渴與食物：Nutrition、Hydration、BaseSustenancePart、SustenancePart、GetSustenanceDecayEvent、RuleSettings、Famished、Stomach（舊存檔用，現在拆成 Nutrition、Hydration、NaturalHealing）、Food、Corpse、Butcherable、HealOnEat、GeometricHeal、WaterHydration、SnackOnDrink、LiquidVolume（只看喝）
- 煮食：Campfire、CampfireRemains、Survival_Camp（只看生火條件）、CookingEffect、BasicCookingEffect 七種
- 睡與坐：Bed、Asleep、Wakeful、Chair、Sitting
- 冷熱：Physics（溫度的部分）、Burning、Frozen、Freezing、Firefighting、GetFirefightingPerformanceEvent
- 疾病與治療：Ill、Glotrot、Ironshank、Monochrome 與三種潛伏期、FungalSporeInfection、FungalInfection、DiseaseOnDrink、Bleeding、BandageMedication、NaturalHealing
- 毒氣：Gas、GasPoison、PoisonGasPoison、GasSleep、GasSteam、GasStun、GasCryo、GasMask、GetRespiratoryAgentPerformanceEvent
- 資料檔：Commands.xml、Options.xml、Statistics.xml、Genotypes.xml、Liquids.xml、Foods.xml、Items.xml、Furniture.xml、Creatures.xml、PhysicalPhenomena.xml
- 我們：PLAN.md 第 685 行以後、ActionManager.cs、Gait.cs、Fov.cs、GameState.cs（等待），藍圖五個檔的物件清單；其餘用關鍵字搜過 `src`
