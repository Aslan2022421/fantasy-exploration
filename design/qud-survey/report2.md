# 報告 2：狀態效果、戰鬥

用字：豁免＝抵抗判定（1d20＋屬性修正，要達到難度；完整規則見 report6 的 Stat.RollSave）。「能量 1000」＝迅捷 100 時的一個動作。
沒寫出處檔名副檔名的，都是 `qud\XRL.World.Effects\<名稱>.txt`。「我們」查的是 `src\Engine`、`data\blueprints`。

## 一、狀態效果

### 1-1 全部名稱（422 個檔，煮食 212、其他 210）

| 類別 | 數量 | 名稱（括號是一句作用；沒寫的在 1-3 逐項寫） |
|---|---|---|
| 持續受傷、生病 | 16 | Bleeding、HolographicBleeding（科幻：假流血，識破就沒事）、Nosebleed（流血的一種，跟心靈類連動）、Poisoned、PhasePoisoned（中毒的異相版）、StingerPoisoned（突變毒刺的毒）、PoisonGasPoison（毒氣殘留）、AshPoison（嗆人的灰，每回合受傷）、SporeCloudPoison（孢子雲，每回合受傷）、BasiliskPoison（每回合再慢 1d6 移動速度，14～18 回合）、LifeDrain（每回合被吸生命）、AnemoneEffect（流血每回合加傷害、抗流血變差）、Burning、ContainedAcidEating（容器裡的酸在腐蝕）、CardiacArrest（心跳停止：每回合六屬性各 −1，任一到 0 就死；堅韌或意志豁免恢復）、Ill |
| 不能動、受困 | 24 | Stun、StunGasStun、Paralyzed、Asleep、Flagging（快累垮，倒數完就睡著）、Exhausted、Frozen、Stasis（科幻：時間靜止，不能動也碰不到）、Prone、Immobilized、Stuck、LatchedOnto（被咬住，掙脫前不能走）、Hooked（被鉤住拖行，掙脫前不能走）、Engulfed（被吞進體內，掙脫前不能走，可能一直受傷）、Enclosed（關在東西裡，要花一回合出來）、SpearImpaled、SpearImpaling、SpearImpalator、BaseSpearImpaleEffect（長矛刺穿：被刺的、刺人的、共用底層）、SpearHedgehogging（長矛的架勢）、Suppressed（不能移動）、Grounded（不能飛）、Rooted（扎根，不能移動，三項屬性改變）、WarmingUp（準備中，還不能動） |
| 移動與姿勢 | 18 | Hobbled、Hampered（拿太重的武器，移動變慢）、Overburdened（超重不能走）、MobilityImpaired、Cripple（迅捷 −50）、Interdicted（移動 −10）、Freezing（體溫在冰點下，只有閃爍記號）、Running（衝刺，見 report1）、Springing（衝刺變三倍速）、Dashing（一直衝到撞到東西）、Wading、Swimming、Submerged（涉水、游泳、潛水：移動變慢，潛水時很多事不能做）、Burrowed（鑽地）、Flying、Sitting（見 report1）、Greased（走過蜘蛛網不會黏住）、Lost（迷路，不能用世界地圖） |
| 精神 | 16 | Dazed、Confused、FuriouslyConfused（混亂的加強版）、Terrified、Shaken、Shamed、Disoriented（DV、MA 下降）、Distracted（把誘餌當目標）、Stressed（迅捷改變）、Lovesick（智力、意志各 −6，移動 −5）、Intoxicated（被香味迷住，不能交易）、SynapseSnap（敏捷、智力改變）、MutatedApeTaunted（被嘲弄）、Incommunicado（不知道怎麼回隊長身邊）、ShatterMentalArmor（MA 下降）、Blind |
| 被收服、換身體 | 12 | Beguiled（被迷住當同伴）、Proselytized（被說服當同伴）、Rebuked（被喝令服從）、SupportedFollower（一般隨從）、Dominated、Dominating（心靈附身的兩邊）、DeepDream、WakingDream（作夢當別的生物）、MemberOfPsychicBattle（心靈對戰中）、EpistemicDisguise、Disguised（偽裝）、IsAFollowerGettingTeleport（內部用：隨從跟著傳送） |
| 疾病、感染、餓壞 | 16 | Glotrot、GlotrotOnset、Ironshank、IronshankOnset、Monochrome、MonochromeOnset、FungalSporeInfection、FungalCureQueasy（治菌類感染前的反胃）、Famished（以上見 report1）、ToughnessDrained（堅韌下降）、MutationInfection、Mutating（突變中）、BlinkingTicSickness（戰鬥中小機率亂傳送）、BrainBrineCurse（腦液的詛咒）、CyberneticRejectionSyndrome（科幻：義體排斥，移動變慢）、Budding（快長出分身） |
| 物品與表面狀態 | 17 | Broken、Rusted、IBusted（前兩個的共用底層）、ShatterArmor、ShatteredArmor、IShatterEffect（破甲的共用底層）、ElectromagneticPulsed（科幻：電磁脈衝，機械停擺）、LiquidCovered、LiquidStained（沾到、染到液體）、CoatedInPlasma（科幻：三種抗性 −100）、EnergyCellChargeLevelEffect（科幻：電量）、VehicleUnpowered、Unpiloted、Piloting（科幻：載具沒電、沒人開、駕駛中）、ContainedStaticGlitching（科幻）、Crackling（科幻：電磁不穩）、Adjusted（科幻：機械調整） |
| 有益 | 19 | Healing（每回合回 5%，做別的事或受傷就停）、Refresh（每回合回 5%）、GeometricHeal（一段時間回固定總量）、Meditating（冥想）、BoostStatistic（某項屬性暫時變動）、BoostedImmunity（抗疾病加成）、ToughnessBoosted、Emboldened（某項數值暫時提高）、Ecstatic（迅捷 +10）、Inspired（下次煮食可三選一）、Luminous（照亮 3 格）、Wakeful（不會睡著）、DistractionImmunity、Invulnerable、ProjectileReflectionShield（依機率彈回飛來的東西）、Frenzied（迅捷提高、更愛攻擊）、WarTrance（迅捷 +5、意志 +6）、Trance、Spectacles（近視者戴上眼鏡，看得遠） |
| 只給技能用 | 9 | Berserk、Cudgel_SmashingUp、EmptyTheClips、LongbladeStance_Aggressive、LongbladeStance_Defensive、LongbladeStance_Dueling、LongbladeEffect_EnGarde、ShieldWall、RifleMark |
| 藥劑（科幻） | 13 | Blaze_Tonic（抗熱 +100、迅捷 +10）、Hoarshroom_Tonic（不會中毒、前 5 回合回血）、HulkHoney_Tonic（力量 +6 或 +9、不怕恐懼、每回合扣 1%）、HulkHoney_Tonic_Allergy、LoveTonic（愛上下一個仔細看的東西）、Rubbergum_Tonic（鈍擊與摔傷減半或剩 1/4）、Rubbergum_Tonic_Allergy（移動時 35% 跌倒）、Salve_Tonic（每回合回等級×0.6，最少 3）、ShadeOil_Tonic（DV +8，會異相）、Skulk_Tonic（夜裡與地下變快）、SphynxSalt_Tonic（不會混亂、預見未來）、Ubernostrum_Tonic（同 Salve，第 10 回合清掉短期負面效果並長回一個斷肢）、ITonicEffect（共用底層） |
| 只給突變或科幻感應用 | 26 | AdrenalControl2Boosted、AxonsInflated、AxonsDeflated（迅捷先升後降）、ChameleonCamouflaged、UrbanCamouflaged、FoliageCamouflaged、ICamouflageEffect（在對的地形 DV 提高）、PhotosynthesisEffect、NocturnalApexed（夜裡敏捷 +6）、MutatedTreeTropism、MutatedSpiderWebwalking、MutatedBushHiding、StickyTongueCharging、Shrunken（縮小）、ShiftShareEffect、Scintillating、IrisdualMolting、IrisdualCallow、HeightenedHearingEffect、HeightenedSmellEffect、SenseRobotEffect、SensePsychicEffect、ArtifactDetectionEffect（感應到遠處的東西）、MapperSight、FungalVisionary（迅捷 −60、看得到另一層次）、ItemEffectBonusMutation（物品給突變） |
| 時空與相位（科幻） | 14 | BasePhaseEffect、Phased（穿牆、碰不到東西）、PhasedWhileStuck、Nullphased、PermanentlyNullphased、Omniphase、TimeDilated、TimeDilatedIndependent、ITimeDilated（變慢）、TimeCubed、RealityStabilized、AmbientRealityStabilized、QuantumStabilized、CorpseTethered |
| 內部用（畫面、共用底層） | 10 | SoundRendererEffect、ShrinkVFXClock、IrisdualMoltingSound、IPartEffect、IPartEffect\`1、IEffectWithPrefabImposter、IEffectExtension\`1、IScribedEffectExtension\`1、ResummonGloaming、Gleaming |
| 煮食 | 212 | 共用底層與基本餐 32 個：CookingEffect、BasicCookingEffect（及 Hitpoints 生命 +10%、MA、MS 移動 +6%、Quickness 迅捷 +3%、RandomStat、Regeneration、ToHit、XP）、BasicCookingStatEffect、BasicTriggeredCookingEffect、BasicTriggeredCookingStatEffect、HiddenCookingEffect、ProceduralCookingEffect、ProceduralCookingEffectWithTrigger、ProceduralCookingTriggeredAction、ProceduralCookingEffectUnit（及 Mutation、Skill、1Str、10Regeneration、LessThirst、XP）、OnDrinkWater／OnHeal 觸發、Heal20、Str3（兩檔）、NoThirst（兩檔）、NoPhase。CookingDomain 開頭 180 個，依食材領域分組，見 1-2 |

分類時有些只看了說明文字與檔名，1-3 沒有列出的數字以說明文字（EffectsDetails.xml、GetDetails）為準，沒有逐行核對程式。

### 1-2 煮食效果的領域（CookingDomain，180 個）

命名規則：`Unit…`＝吃了就一直有；`On…`＝觸發條件；`…TriggeredAction`＝觸發後做的事；`…ActionEffect`＝觸發後掛上的狀態。
領域與內容：Acid（抗酸、吐酸氣）、Agility（敏捷、要害時觸發）、Armor（護甲值、被穿透時觸發）、Artifact（鑑定，科幻）、Attributes（25% 永久六項屬性）、Breathers（吐各種氣體，10 種各兩級裡的 9 種）、Burrowing（鑽地爪）、Cloning（分身）、Cold（抗寒、冰手、念力結冰）、Darkness（DV）、Density（永久 AV）、Dissociation、Ego（附身）、Electric（抗電、放電、電磁脈衝）、Fear（威嚇、不怕恐懼、MA）、Heat（抗熱、火手、噴火）、Fungus（抗孢子、菌類聲望）、HP（生命上限、低血時觸發）、HightierRegen／LowtierRegen／RegenHightier／RegenLowtier（回復、止血、清負面狀態）、LiquidSpitting、Love（自我、迷惑）、Medicinal（抗病、治病）、Phase（異相，科幻）、Photosynthesis／PhotosyntheticSkin、Plant（催生植物、植物聲望）、Quickness（迅捷）、Reflect（反彈傷害、尖刺）、Rubber（多跳幾次、減摔傷）、Secrets（揭露秘密）、SelfHarm（自己中毒、爛舌病）、Special（變成別的生物）、Stability（抗推動）、Strength（力量、斷肢或重擊）、Taste（沒作用）、Teleport（傳送）、Tongue（黏舌）、Willpower（意志）。
煮食怎麼做見 report1 的 2-4。

### 1-3 共同規則

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 掛上去 | 先送「能不能掛」的事件，東西、抗性、別的狀態都可以拒絕；各效果的 Apply 回傳否就不掛。每個效果是一個獨立物件，帶自己的剩餘回合 | Effect.Apply、CanApplyEffectEvent、ApplyEffectEvent | 沒有任何狀態效果 | 現在能做：物件掛零件的機制可以沿用，另加剩餘回合、存檔 |
| 誰會中 | 精神類要有腦；代謝類要能進食；呼吸類要能喝水；循環類（流血）要有血；動作類要有身體。液體、氣體、電漿的生物另外擋掉接觸類等 | Effect.CanEffectTypeBeAppliedTo | 沒有 | 現在能做；飲食兩項等有飢渴再接 |
| 時間怎麼減 | 內建倒數預設關；75 個檔打開它。有腦的東西在「輪到自己行動之前」減 1，沒腦的在「回合結束」減 1。所以跑得快的生物，狀態也過得快。流血、中毒、暈眩、昏迷、混亂等自己寫倒數 | Effect.UseStandardDurationCountdown、HandleEvent(BeforeBeginTakeActionEvent)、HandleEvent(EndTurnEvent) | 沒有 | 現在能做 |
| 沒有期限 | 剩餘回合 9999＝不會減 | Effect.DURATION_INDEFINITE | 沒有 | 現在能做 |
| 離開的區 | 有開這個選項的效果，回到停住的區時一次扣掉停住的回合數 | Effect.HandleEvent(ZoneThawedEvent) | 沒有 | 要先有狀態效果 |
| 疊加 | 沒有統一規則，每個效果自己定：流血可以多處並存；中毒、生病、麻痺、發抖取較久的；昏迷時間相加；混亂、倒地、失足已有就不再掛；暈眩再暈眩變昏迷（見 1-4） | 各效果 Apply | 沒有 | 現在能做 |
| 改數值 | 狀態記住自己改了哪些數值、改多少，消失時全部退回 | StatShifter | 部分：裝備會改數值 | 現在能做 |
| 名稱與說明 | 有名稱、一段說明（EffectsDetails.xml 或 GetDetails）；名字空的就不顯示。冒險者自己的在畫面下方與狀態效果頁；別人的在查看時列出 | Effect.GetDescription、GetDetails、SuppressInLookDisplay | 沒有。最下面有「效果」欄，沒內容可放 | 要先有狀態效果 |
| 地圖上的記號 | 每 60 格畫面裡有一小段把生物換成記號：流血暗紅♥、中毒亮綠♥、昏迷青色 !、暈眩 ?、麻痺 X、睡著 z、倒地 _、凍僵 °、混亂閃紅色；著火整格換火焰色 | 各效果 Render | 沒有 | 要先有狀態效果 |
| 解除 | 大多數負面效果標了「可移除」；全面休養（Recuperating）會清掉流血、中毒、生病 | Effect 的 TYPE_REMOVABLE、各效果 FireEvent | 沒有 | 要先有治療方式 |

### 1-4 前期常見的

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 流血 Bleeding | 每回合結束先擲堅韌，難度預設 20：過了就停；沒過難度 −1，再受這次的傷害（來源決定，例如 1、1d2、2～3），護甲與閃避擋不了。一直到擲過才停，沒有回合上限。「可合併」的來源（Stack）碰到已有的傷口只留較高的難度與傷害；不可合併的各算各的傷口。沒有血的生物不會中。50% 機率弄髒腳下的東西，沒弄到再有 5% 灑一灘血 | Bleeding.Apply、ProcessBleeding、RecoveryChance | 沒有 | 現在能做；血跡要先有液體 |
| 流血的來源 | 武器或生物帶「打中會流血」（預設 1d2、難度 20）；荊棘類改裝；斷肢；短刃的流血技能。一般武器沒有技能時不會讓人流血 | BleedingOnHit、ModSpiked、Creatures.xml、Items.xml | 沒有 | 要先有狀態效果 |
| 包紮 | 見 report1 的 2-9 | report1 | 沒有 | 見 report1 |
| 中毒 Poisoned | 每次輪到自己：受「擲骰÷2，無條件進位」，毒擋不了；不自然回血；治療只有一半。時間到變成生病，長度約 35＋毒等級×4.5×（0.8～1.2）回合。已經中毒時不另外掛，回合、傷害、等級各取較大的。站在毒氣裡那回合不重複扣 | Poisoned.Apply、HandleEvent(BeforeBeginTakeActionEvent)、FireEvent | 沒有 | 現在能做 |
| 中毒的來源 | 毒物攻擊（預設：每次打中必定觸發，擲堅韌難度 15，沒過中 6～9 回合、每回合 3d3÷2）；吃到有毒的東西；毒刺 | PoisonOnHit、PoisonOnEat、PoisonMelee | 沒有 | 要先有狀態效果；吃的那項要先有食物 |
| 生病 Ill | 不自然回血、治療只有一半，沒有其他減值。取較久的 | Ill | 沒有 | 現在能做 |
| 暈眩 Dazed | 敏捷 −4、智力 −4、移動 −10。昏迷中不倒數。已經暈眩又被暈眩：改成昏迷 1 回合（難度 30），暈眩時間不變；標了「不昏迷玩家」的來源，冒險者已在昏迷時不再加 | Dazed.Apply、ApplyStats、HandleEvent(BeginTakeActionEvent) | 沒有 | 現在能做 |
| 昏迷 Stun | 不能做任何事，閃避值變 0。一掛上就先丟掉這回合。每次輪到自己擲堅韌（難度預設 15），過了立刻醒，沒過跳過這回合、剩餘 −1。再被昏迷：時間相加、難度取高 | Stun.Apply、ApplyStats、HandleEvent(BeginTakeActionEvent) | 沒有 | 現在能做 |
| 麻痺 Paralyzed | 不能動不能打、閃避值變 0；沒有每回合豁免，等時間到。取較久的。Qud 前期少見，多半是毒刺 | Paralyzed、StingerParalysisProperties | 沒有 | 現在能做 |
| 倒地 Prone | 敏捷 −6、閃避 −5、移動 −80；倒下時丟掉這回合。下次輪到自動站起，花能量 1000。沒有腳的、扎根的不會倒。自願躺下的，走動時才站起。已倒地不會再倒 | Prone.CanApply、Applied、ApplyStats、StandUp | 沒有 | 現在能做 |
| 卡住 Stuck | 每次想走開或攻擊都擲力量（難度預設 15），沒過花 1000 能量、留在原地；過了就脫困，網可以跟著破掉。時間到也會脫困。蜘蛛網：難度 15、12 回合、重量 1000 以上不受影響。卡著不能站起或換姿勢。被傳送走就解除 | Stuck.FireEvent、Stuck.ctor、Sticky.ctor | 沒有 | 現在能做；網是一種地上的東西 |
| 混亂 Confused | DV、MA 各減「等級」；意志、智力、自我減另一個數字。每次輪到：50% 往隨機方向走一步，10% 打旁邊隨機一個東西，40% 照常。冒險者混亂時看到的東西名稱與樣子會亂掉，瞄準也看不到目標。已經混亂就不再掛 | Confused.Apply、ApplyChanges、FireEvent、Combat.ThrowWeapon（IsConfused） | 沒有 | 現在能做 |
| 恐懼 Terrified | 逃離嚇他的那個東西或那個地點；時間到為止。冒險者也會被迫跑。先前的恐懼會換成新的。要不要中由心靈攻擊決定（見二） | Terrified.Apply、SetUpObjectGoal、Attack | 沒有 | 要先有心靈攻擊判定；逃跑用現有尋路 |
| 發抖 Shaken | DV 減「等級」。時間、等級取較大的 | Shaken | 沒有 | 現在能做 |
| 羞恥 Shamed | DV、意志、自我、迅捷都下降（數字看來源） | Shamed.GetDetails | 沒有 | 現在能做 |
| 失明 Blind | 冒險者看不到任何東西（畫面全黑），時間到恢復；沒有命中、閃避的減值 | Blind.HandleEvent(BeforeRenderEvent) | 沒有 | 現在能做 |
| 虛弱 | 沒有叫「虛弱」的共同效果；近似的是 ToughnessDrained（堅韌下降）、各種吸屬性（SapOnPenetration）、CardiacArrest | Effects 名稱清單、Creatures.xml | 沒有 | 現在能做 |
| 力竭 Exhausted | 不能做任何事，時間到為止 | Exhausted | 沒有 | 現在能做 |
| 動不了 Immobilized | 不能移動也不能站起；用敏捷豁免掙脫 | Immobilized、EffectsDetails.xml | 沒有 | 現在能做 |
| 跛腳 Hobbled | 移動速度 −50% | Hobbled、EffectsDetails.xml | 沒有 | 現在能做 |
| 破甲 ShatterArmor、ShatteredArmor | AV 下降，一個掛在生物身上、一個掛在那件護甲上 | 同名檔 | 沒有 | 現在能做 |
| 壞掉 Broken | 物品不能裝備也不能用，要修 | Broken、EffectsDetails.xml | 沒有 | 現在能做；修理要技能 |
| 生鏽 Rusted | 金屬物品不能裝備；再鏽一次就變成灰。機械生物是迅捷 −70 | Rusted | 沒有 | 現在能做 |
| 沾到液體 LiquidCovered | 身上帶著一些液體，由那種液體決定效果，會慢慢滴掉或乾掉 | LiquidCovered | 沒有 | 要先有液體 |
| 著火、凍住、睡著、餓壞、三種疾病、菌類、毒氣 | 見 report1 的 2-1、2-5、2-7、2-8、2-10。補充：餓壞還會讓人不能用世界地圖；失火時冒險者的自動行走會停；睡著被打醒會變暈眩 | report1；Famished.HandleEvent(CanTravelEvent)、Burning.Apply、Asleep.FireEvent | 沒有 | 見 report1 |

## 二、戰鬥

命中、穿透、盾、弓箭、副手、要害：PLAN 有（B2、B3、B12、C7、C11～C14），不重查。

### 2-1 傷害種類與抗性

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 傷害帶標記 | 每份傷害有一個數字加一串標記，可以同時好幾個（例如「毒、氣體、吸入」）。標記決定抗性、死因、訊息 | Damage、DamageTypes.xml、Physics.ProcessTakeDamage | 沒有：傷害只有數字 | 現在能做 |
| 種類 | 四種有抗性：熱（火、熱）、冷（冷、冰、凍）、酸、電（電、閃電、電擊）。其他只當標記：武器種類（劍、斧、棍、短刃、刺、鈍擊、壓碎）、流血、毒、窒息、摔落、撞擊、吸取、心靈、光與雷射、瓦解、電漿等（後三項科幻） | DamageTypes.xml、Physics.ProcessTakeDamage 的死因清單 | 沒有 | 現在能做 |
| 抗性怎麼扣 | 傷害×（100−抗性）÷100，捨去小數；抗性不到 100 時至少受 1 點，100 以上完全免疫。抗性是負數就加重，進位。同一份傷害碰到兩種抗性就各乘一次。在護甲、穿透之後算；帶「無視抗性」的跳過 | DamageResistStatBlueprint.AdjustDamage | 沒有 | 要先有傷害標記 |
| 擋不了的 | 「無法避免」（Unavoidable）：流血、中毒、吸生命、灰都帶這個標記 | Bleeding.DamageAttributes、Poisoned、DamageTypes.xml | 沒有 | 要先有傷害標記 |
| 其他能改傷害的 | 扣血前依序問：被打的、攻擊的、武器或來源、最後再問一次被打的；任何一個可以改數字或取消 | BeforeApplyDamageEvent、AttackerDealingDamageEvent、SourceDealingDamageEvent、LateBeforeApplyDamageEvent | 部分：有受傷事件，沒有這幾道 | 現在能做 |
| 死因文字 | 依標記分：燒死、烤死、凍死、電死、溶解、毒死、流血至死、窒息、摔死、被咬死、被刺死、撞死、心靈毀滅等，再加兇手；非故意的寫「意外」 | Physics.ProcessTakeDamage、DamageTypes.xml 的 deathCategory | 部分：只有「被某某殺死」 | 要先有傷害標記 |

### 2-2 投擲

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 怎麼丟 | T 鍵，要先把東西裝在「投擲武器」格；沒裝就寫沒有投擲武器。瞄準畫面跟射箭同一個，預設對著目前目標；丟自己會先問。世界地圖上、手不能動時不行。花 1000 能量。裝了好幾格就一次全丟，時間平分 | Combat.ThrowWeapon、GameObject.PerformThrow | 沒有 | 現在能做：裝備格加一格、沿用弓的瞄準 |
| 什麼能丟 | 任何裝得進那一格的東西。專門的投擲物（匕首、飛斧等）有自己的數字；其他東西一律傷害 1d2、穿透上限 2、算鈍擊 | PerformThrow、Items.xml 的 ThrownWeapon | 沒有 | 現在能做 |
| 射程 | 4＋力量修正＋加成（技能、物品）＋隨機 1～6 格。瞄準點超出射程時，落點再前後差 −1～+1 格 | GetThrowProfileEvent.Process、RuleSettings、PerformThrow | 沒有 | 現在能做 |
| 偏移 | 隨機 −10～+10 度，敏捷修正每 1 點往 0 靠 1 度 | GetThrowProfileEvent.Process | 沒有，弓的偏移可以沿用 | 現在能做 |
| 命中 | 不看對方閃避值。丟的時候擲一次 1d（敏捷值），3 以上才算準；敏捷 16 約 87.5%。沒準的會從所有生物身邊飛過去。對方身上的特殊能力可以撥開 | PerformThrow 的 RollPenetratingSuccesses、DefenderMissileHitEvent | 沒有 | 現在能做 |
| 穿透與傷害 | 跟近戰同一套穿透判定：加值＝力量修正（至少 1），上限＝武器的投擲穿透；每穿一次算一份傷害，加上「投擲」標記。青銅匕首 1d2／上限 1、鐵匕首 1d3／2、鋼匕首 1d4／3 | PerformThrow、Items.xml | 沒有 | 現在能做 |
| 碰到東西 | 牆、擋路的東西前一格就停；有掩護的東西也可能擋下 | PerformThrow、Cell.FindSolidObjectForMissile | 沒有 | 現在能做 |
| 丟完之後 | 沒壞的掉在停下的那一格，可以撿回來。裝備格自動補一個同類的，不另外花時間。打中誰，誰就變成目前目標。飛過的地方會吵醒附近睡著的生物 | PerformThrow、EquipReplacementThrownWeapon、Cell.WakeCreaturesInArea | 沒有 | 現在能做；吵醒要先有睡覺 |

### 2-3 掩護

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 掩護 | 東西可以有「擋住飛行物的機率」，箭與投擲物每進一格就對那格每樣東西擲一次，擋到就打在它身上。家具裡只有幾種標 10%（掛牆的等），一般桌椅沒有這個設定；沒有「躲在後面加閃避」的規則 | MissileCover、GetMissileCoverPercentageEvent、Cell.FindSolidObjectForMissile、Furniture.xml | 部分：牆、樹、關著的門完全擋下，沒有機率 | 現在能做 |

### 2-4 斷肢與部位受傷

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 部位有沒有血量 | 沒有。部位只有「在」或「被砍掉」，沒有單獨受傷、骨折；打中哪裡也不分部位 | Body、BodyPart、Combat.MeleeAttackWithWeaponInternal | 一樣，沒有部位傷 | 不用做 |
| 什麼時候會斷 | 一般攻擊不會。來源：斧的技能；鋸齒改裝（打中 3%，其中再擲千分之一才會砍頭）；某些特殊武器與陷阱 | Axe_Dismember、ModSerrated、ModFatecaller 等 | 沒有 | 要先有鋸齒類武器特性，或斧的技能 |
| 斷哪裡 | 從可以砍掉的部位裡隨機挑一個 | Axe_Dismember.GetDismemberableBodyPart | 沒有 | 現在能做：我們有部位表 |
| 斷了之後 | 那個部位和底下所有部位穿戴的東西全掉在地上；掉出一截斷肢（可以撿、可以吃）；1d2 流血、豁免難度 35、每處各算；冒險者跳視窗並記進日誌；護甲重算 | Axe_Dismember.Dismember、Body.Dismember | 沒有 | 要先有流血；掉裝備現在能做 |
| 砍到致命部位 | 頭標「致命」，沒了就死 | report6 | 沒有 | 要先有斷肢 |
| 少了腳 | 所有能走的部位都沒了：移動速度 −60。還剩一些：剩的行動力 2 以上時 −60×失去÷（剩＋失去＋2）；剩不到 2 時 −60×失去÷（剩＋失去）。飛行時不扣。效果叫 MobilityImpaired | Body.CalculateMobilitySpeedPenalty | 沒有 | 要先有斷肢 |
| 長回來 | 不會自己長。要突變、藥（科幻）或再生槽（科幻） | RegenerateLimbEvent 的來源：Regeneration、RegenMedication、RegenTank、Ubernostrum_Tonic | 沒有 | 要先有斷肢 |

### 2-5 擊退、撞牆、爆炸

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 推 Push | 推力要大於等於對方的抗推力（預設等於總重量，有特性再加減），才推得動。一格一格推，前面被擋就試左右斜向（隨機先後）。只移動、不受傷 | Physics.Push、GetKineticResistanceEvent | 沒有 | 現在能做：我們有重量 |
| 撞飛 Accelerate | 推力扣掉抗推力後一路飛，直到推力用完或撞到。撞到時雙方都受傷：傷害範圍依剩下的力道分級（1 級 1～2、2 級 1～4、3 級 1～6、4 級 2～6，之後照這樣加），一般算 1 份；撞的是小東西才另外擲穿透。記成撞擊傷害 | Physics.AccelerateInternal、CalculateIncrementalDamageRange | 沒有 | 現在能做 |
| 誰會用 | 全都是技能、突變、科幻裝備或特殊生物；一般武器打人不會推開對方，也沒有普通的擊退 | 呼叫 Accelerate、Push 的檔案清單 | 沒有 | 要先有會推人的能力 |
| 撞牆（Slam） | 棍的技能，把人推到牆上依撞到的牆數加傷害；沒有技能做不到 | Cudgel_Slam、DamageTypes.xml 的 Slam | 沒有 | 要先有技能 |
| 撞倒 | 「打中會倒地」的特性：預設必定觸發，擲力量，難度 25，沒過就倒。一般武器沒有 | ProneOnHit | 沒有 | 要先有倒地 |
| 爆炸 | 有一個威力值（例：2000、5000）。中心那格先受傷，剩下的威力扣掉東西的抗推力，平分給周圍還沒炸到的格子；每格分到超過 100 才繼續往外擴。每樣東西只炸一次。傷害＝那一格的威力÷250，再加附加骰（例 2d6）。威力大過某樣東西的抗推力就把它往外推一格，推不動的會擋住 | Physics.ApplyExplosion、ExplosionDamage、Items.xml 的 ExplodeOnHit | 沒有 | 現在能做 |
| 誰會爆 | 手榴彈（科幻）、爆炸箭與彈（科幻）、爆炸果實、死後爆的生物 | Items.xml、ExplosiveFruit、AcidCorpseExplosion | 沒有 | 要先有會爆的東西；手榴彈類要投擲 |

### 2-6 毒氣

見 report1 的 2-10（氣體怎麼飄、濃度、各種氣體）。

### 2-7 逃跑

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 士氣 | 沒有士氣值。只有標了「自保」的生物會退：生命剩的百分比低於它的門檻（藍圖各寫 15～99，沒寫是 35）就放下別的事撤退 30～50 回合 | AISelfPreservation、Creatures.xml（40 處以上） | 沒有：敵人打到死 | 現在能做 |
| 怎麼逃 | 見 report4 的「逃跑」「保持距離」「環境傷害逃開」 | report4 | 沒有 | 見 report4 |
| 被嚇跑 | 恐懼效果，見 1-4 與 2-8 | Terrified | 沒有 | 見 1-4 |

### 2-8 心靈攻擊、心靈護甲、自我與智力

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 心靈護甲 MA | 4＋意志力修正＋加成（PLAN 有） | Stats.GetCombatMA | 有數值，沒東西會打它 | 要先有心靈攻擊 |
| 要不要中 | 攻擊方擲骰，大於等於對方的心靈護甲就中；沒有心靈護甲的東西不會中。骰子由能力決定，例如恐懼光環是 1d8＋4、吃到嚇人的東西是 1d8。沒指定骰子的，用跟近戰一樣的穿透判定，拿心靈護甲當護甲值 | Mental.PerformAttack、FearAura、FearOnEat、Stat.RollPenetratingSuccesses | 沒有 | 現在能做 |
| 前後可以改 | 開始前、命中後，攻守雙方各有機會改數字、取消或反射回去（反射是突變 MentalMirror） | BeginMentalAttackEvent、BeforeMentalDefendEvent、MentalMirror | 沒有 | 現在能做 |
| 自我在戰鬥 | 部分心靈攻擊的骰子是 1d8＋自我修正。其他是隨從、威嚇、突變強度，見 report6 | Stat.rollMentalAttackPenetrations | 沒有作用 | 要先有心靈攻擊 |
| 智力在戰鬥 | 命中與傷害都不用。生物開門、滅火、估投擲距離會看，見 report6、report4 | report6、report4 | 部分：開門有 | 無 |
| 心靈類武器 | 武器的屬性若是智力、意志、自我，這一下算心靈傷害：對心靈護甲而不是護甲判定，對沒有腦的東西無效 | Combat.MeleeAttackWithWeaponInternal | 沒有 | 現在能做 |

### 2-9 睡著、昏迷、倒地時被打與偷襲

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 偷襲、背刺 | 沒有。沒發現你的敵人被打，命中與傷害都不變 | 在 XRL.World 各處搜尋 Sneak、Backstab、Surprise、Unaware，沒有戰鬥相關的；Combat 也沒有 | 一樣 | 不用做 |
| 打睡著的 | 對方閃避 −12，穿透 +4；受傷就醒，醒來帶暈眩 | Asleep、GetDefenderHitDiceEvent | 沒有 | 要先有會睡的生物 |
| 打不能動的 | 昏迷、麻痺：閃避變 0（所以幾乎必中）。倒地：閃避 −5，另外敏捷 −6 再低 3 點 | Stun、Paralyzed、Prone | 沒有 | 要先有這些狀態 |

### 2-10 武器種類與武器特性

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 種類的差別 | 沒有技能時，長刃、短刃、斧、棍、拳的判定完全一樣，種類只是一個名字，拿來決定吃哪一套技能、揮擊聲音、能加哪些改裝。架勢、斷肢、暈眩、流血、破甲全都要技能 | Combat.MeleeAttackWithWeaponInternal、MeleeWeapon.GetNormalPenetration、Skill 目錄 | 一樣，沒有種類 | 種類標記現在能做；差別要先有技能 |
| 實際差在數字 | 同樣是青銅：長劍 1d3、重 5；匕首 1d2、重 1、可投擲；斧 1d2、重 5；鎚固定 2、重 6；力量上限都是 1 | Items.xml | 部分：有傷害、重量、力量上限 | 現在能做（加藍圖） |
| 不是武器的東西 | 也能拿來打，當棍算 | MeleeWeapon.IsImprovisedWeapon | 沒查我們 | 現在能做 |
| 穿透用的屬性 | 武器可以寫好幾個屬性，用修正最高的那個；也可以標「不吃力量」 | MeleeWeapon.GetNormalPenetration | 只吃力量 | 現在能做 |
| 打中附加效果 | 掛在武器或生物的攻擊上，各有機率、豁免：中毒（預設 100%、難度 15）、流血（1d2、難度 20）、昏迷（難度 12、1 回合）、倒地（難度 25）、黏住、混亂、改變體溫、生鏽、染病、放氣體、放電（科幻）、吸屬性或生命、口渴、喝醉、嘔吐、石化、爆炸等 | 名稱以 OnHit、OnPenetration 結尾的零件；Creatures.xml、Items.xml | 沒有 | 要先有狀態效果，體溫、氣體等各要自己的系統 |
| 改裝的特性 | 見 report3 的物品改裝 | report3 | 沒有 | 見 report3 |

### 2-11 死亡之後

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 可以攔下來 | 生命到 0 時先問「真的要死嗎」，特殊能力可以取消 | BeforeDieEvent | 沒有 | 現在能做 |
| 生物死 | 依序：死亡聲、訊息（各生物可以自訂動詞或整句）、通知兇手、給兇手經驗、處理身上的東西與屍體、從地圖移除。凍住的會碎裂聲。屍體依生物有機率，見 report1 | GameObject.Die、KilledEvent、BeforeDeathRemovalEvent | 部分：掉東西、屍體、經驗有 | 自訂死亡文字現在能做 |
| 冒險者死 | 記下死因、日期寫進日誌、結束這一局、記分；檢查點模式出選單（PLAN C1、report6 有） | GameObject.Die、CheckpointingSystem | 有（C1） | 無 |

## 三、沒查到或沒查完

| 項目 | 找過哪裡 |
|---|---|
| Shamed、Stressed、SynapseSnap、FuriouslyConfused、BrainBrineCurse 等的確切數字 | 只看了各檔的說明文字，數字由掛上的來源決定，沒追每個來源 |
| SpearHedgehogging、Trance、Adjusted、ResummonGloaming、Gleaming、CoatedInPlasma 等少見效果的細節 | 只看檔名與說明文字；Gleaming、ResummonGloaming、Adjusted 的分類是依檔名推測 |
| 煮食 212 個的每個數字 | 依要求只列名稱與作用，領域內容多半依檔名整理 |
| 撞飛時「剩下的力道」每級對應多少推力 | AccelerateInternal 的算式約為（兩邊抗推力總和－彈性）按比例分攤後÷20，沒有逐步驗算 |
| 爆炸最外圈的實際半徑 | 看地形與路上東西的重量而定，沒算；開放地形可用「威力÷格數大於 100」估 |
| 冰凍、著火、疾病、飢渴、睡覺、氣體 | 依指示不重查，見 report1 |

都沒有開 Qud 實測，全部來自讀程式與資料檔。

## 四、查過的類別與檔案

- Effect.txt（只跳過存檔、複製相關）；`XRL.World.Effects\` 422 檔的檔名全列；整份讀過 Bleeding、Poisoned、Burning、Frozen、Freezing、Dazed、Stun、Prone；用搜尋讀重點行的有 Asleep、Confused、Terrified、Stuck、Paralyzed、Ill、Blind、Shaken、Famished；其他非煮食效果只看說明文字。
- EffectsDetails.xml、DamageTypes.xml 全部；Creatures.xml、Items.xml、Furniture.xml、Bodies.xml 只搜尋相關零件。
- 戰鬥：Combat（ThrowWeapon、近戰的標記與判定段）、GameObject（PerformThrow、Die、抗推力）、Physics（ProcessTakeDamage 前段、Push、AccelerateInternal 部分、ApplyExplosion、ExplosionDamage、撞擊穿透）、Stat（RollPenetratingSuccesses、rollMentalAttackPenetrations）、RuleSettings、GetThrowProfileEvent、GetKineticResistanceEvent、DamageResistStatBlueprint、Mental、SavingThrows、MissileCover、Cell.FindSolidObjectForMissile、MeleeWeapon、Body（斷肢、行動力）、Axe_Dismember、ModSerrated、AISelfPreservation、Retreat、FearAura、FearOnEat、PoisonOnHit、StunOnHit、BleedingOnHit、ProneOnHit、Sticky。
- 我們：`src\Engine`、`src\Game` 搜尋過狀態效果相關字（沒有）、PLAN.md 第 682～960 行。
