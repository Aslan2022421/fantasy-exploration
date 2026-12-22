# 報告三：物品、互動（Caves of Qud 2.0.213 對照 Fantasy Exploration）

- 「1 個動作」＝1000 能量，迅捷 100 時等於 1 回合。「不花時間」＝在處理那個動作的程式裡沒看到扣能量。
- 出處寫「類別.方法」的在 `qud\`，寫 `.xml` 的在 Qud 的 `Base\`。
- 只讀檔案，沒有開 Qud 實測。
- 已在 PLAN.md 第 690 行以後查過的寫「PLAN 有」。

---

# 一、物品

## 1. 種類總覽

數量是數藍圖得來的大約值，包含特殊品，不含抽象的基礎藍圖時會再少一點。

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 整體 | 物品檔約 1,360 個藍圖，家具檔約 690 個。物品分成 20 節：近戰、遠程、投擲、護甲、遺物、屍體、義體、書、資料碟、能源、光源、藥、廢料、工具、交易品、小玩意、液體容器、雜項、任務物品 | Items.xml、Furniture.xml 開頭的目錄 | 部分：武器、護甲、盾、弓箭共 13 樣 | 現在能做（加藍圖） |
| 畫面上的分類 | 每樣東西有 Category，物品欄照它分組：Melee Weapons、Missile Weapons、Ammo、Armor、Shields、Clothes、Thrown Weapons、Grenades、Food、Corpses、Meds、Tonics、Applicators、Books、Light Sources、Water Containers、Tools、Trade Goods、Trinkets、Artifacts、Scrap、Energy Cells、Data Disks、Cybernetic Implants、Quest Items 等。還不認識的東西一律歸在 Artifacts | Physics 的 Category；Examiner.HandleEvent(GetInventoryCategoryEvent) | 沒有 | 現在能做 |
| 近戰武器 | 匕首約 18、斧約 21、棍棒約 29、長劍約 21 | Items.xml 的 BaseDagger、BaseAxe、BaseCudgel、BaseLongBlade | 部分：匕首、棍棒、長劍，沒有斧 | 現在能做 |
| 弓與箭 | 弓類 4 種（其中 2 種科幻）、箭 9 種 | BaseBow、BaseArrow | 部分：弓 2、箭 2 | 現在能做 |
| 槍械（科幻） | 手槍、步槍、重武器約 46 | BasePistol、BaseRifle、BaseHeavyWeapon | 沒有 | 不確定 |
| 投擲 | 小石、大石、飛斧、漁網等；手榴彈（科幻）約 19 類、多數各三級 | BaseThrownWeapon、Grenade | 沒有 | 投擲動作（按鍵與飛行判定） |
| 身體護甲 | 約 40 | BaseArmor | 1 | 現在能做 |
| 披風、頭、臉、手腕、手套、鞋、盾 | 披風約 22、頭（帽與盔）約 32、臉（面具、眼鏡、首飾）約 27、手腕與臂環約 25、手套約 18、鞋約 24、盾約 12 | BaseCloak、BaseHat、BaseHelmet、BaseMask、BaseEyewear、BaseBracelet、BaseGlove、BaseBoot、BaseShield | 部分：帽、手套、靴、盾各 1；披風、臉、手腕沒有 | 現在能做（部位已經有） |
| 食物 | 約 200 個藍圖：生肉、器官、水果、蘑菇、醃製品、肉乾 | Foods.xml | 沒有 | 吃的動作；飽足那一半要飢餓數值 |
| 家具 | 門、書架、床、椅、箱、桶籃、燈、液體容器、爐、桌、裝飾、雕像、告示、墓碑，以及通電的機器（科幻） | Furniture.xml 開頭的目錄 | 部分：門、床、桌、箱 | 現在能做 |

## 2. 堆疊、重量、價值

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 堆疊 | 所有物品預設都能堆。進到同一個背包或同一格時，完全一樣的（每個零件都比過）自動合成一疊，名字後面寫 x 數量。裝備、使用時自動拆出一個。家具標「永遠不堆」；繃帶標「永遠堆」 | Stacker.CheckInventoryForStacking、CheckCellForStacking；Furniture 的 NeverStack | 部分：只有箭會併疊 | 現在能做：把箭的併疊改成所有物品通用，丟下、交易要能選數量 |
| 重量 | 一疊的重量＝每件重量×數量，容器另外加裡面液體的重量（每 dram 0.25，蜂蜜、樹液、蠟、瀝青、熔岩 0.5） | Physics.GetWeight；LiquidBlueprint 預設值；Liquids.xml | 部分：有重量，沒有液體 | 現在能做；液體重量要有液體 |
| 負重上限 | 力量×15（PLAN 有）。體型巨大的再乘 2；護甲可以帶「負重加幾 %」 | GetMaxCarriedWeightEvent.GetFor；Armor.HandleEvent(GetMaxCarriedWeightEvent) | 有 | 裝備加負重：現在能做 |
| 價值 | 每件有基本價，沒寫就是 0.01。損壞或生鏽變成 1%；附加特性乘上倍率；容器加上裡面液體的價 | GameObject.get_ValueEach；Broken、Rusted 的 AdjustValueEvent；Mods.xml 的 Value | 沒有 | 一個價值欄位現在就能加；用得到要有交易 |
| 買賣價差 | 倍率＝0.35＋0.07×（自我修正＋加成），夾在 0.05～0.95。賣東西拿到定價乘倍率，買東西付定價除以倍率（買賣兩邊的乘除方向是從變數名推的，沒有逐行確認） | GetTradePerformanceEvent.GetFor | 沒有 | 交易畫面、貨幣。Qud 用淡水當錢，一 dram 價值 1 |

## 3. 鑑定（看不懂的東西）

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 認得程度 | 每種東西有「複雜度」，玩家對每種東西有「理解度」。理解度到複雜度＝認得；有一點＝半懂；零＝不認得，名字、外觀、說明換成替代品。複雜度 0 的一開始就認得 | Examiner.GetAppropriateEpistemicStatus、GetActiveSample | 沒有 | 每種藍圖的理解度要記在遊戲裡、存檔 |
| 認得一種就認得全部 | 理解度記在藍圖名稱上，同一種的其他件一起認得 | Examiner.UnderstandingTable、SetUnderstanding | 沒有 | 同上 |
| 檢查 Examine（x） | 還不認得的東西才有。用「智力−難度＋加成」擲一次。結果四種：全懂；懂一部分；沒進展；0 以下弄壞它（標明不會壞的除外）。特別好時另外給它加一個附加特性。混亂時減分。別人的東西先問，會惹到主人。花 1 個動作 | Examiner.HandleEvent(InventoryActionEvent)、Result* 各方法 | 沒有 | 認得程度、損壞狀態 |
| 加成 | 坐著檢查最多 +4（椅子等級＋2） | Sitting.HandleEvent(GetTinkeringBonusEvent) | 沒有 | 坐下 |
| 用過就認得 | 喝藥、打藥的當下會認得它 | Tonic.HandleEvent(InventoryActionEvent) | 沒有 | 認得程度 |
| 沒認得時按空白鍵 | 不會直接用，改成打開它的動作選單 | Examiner.HandleEvent(CommandSmartUseEarlyEvent) | 沒有 | 認得程度 |

## 4. 損壞與生鏽

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 怎麼壞 | (1) 東西的生命從高於四分之一掉到四分之一以下；(2) 檢查失敗；(3) 少數面具、眼鏡每次挨近戰有 1% 壞掉；(4) 太重的生物睡床、坐椅；(5) 某些棍棒技能；(6) 修理大失敗。一般揮劍、挨打不會慢慢磨損 | Physics.CheckHP；Examiner.ResultCriticalFailure；BreakableInMelee；Bed、Chair；Repair | 沒有。東西打到 0 就消失 | 損壞狀態；現在能做 |
| 哪些會壞 | 所有無生命物預設會壞；食物、屍體、書、藥、繃帶、毛皮、營火不會 | PhysicalPhenomena.xml 的 InorganicObject；各藍圖刪掉 Breakable | 沒有 | 同上 |
| 壞了怎樣 | 立刻脫落、不能裝備、功能停用、價值剩 1%、名字加標記；容器會漏 | Broken.Apply、HandleEvent；LeakWhenBroken | 沒有 | 同上 |
| 怎麼生鏽 | 被會讓東西生鏽的攻擊打中、倒在污泥裡、在生鏽的生態區生成 | RustOnHit（預設 15%）；RustOnGoingProne；RustedTemplate | 沒有 | 鏽的來源（怪或液體） |
| 生鏽怎樣 | 不能裝備、價值剩 1%；再鏽一次就變成灰消失。機器生物生鏽是迅捷 −70 | Rusted.Apply、GetDetails | 沒有 | 同上 |
| 怎麼修 | 自己修要技能（Tinkering_Repair）加修補材料，附近有敵人不能修，花 1 個動作。不會修的可以找會修的人，或用修理噴劑（科幻）。少數家具自帶「修理」動作，用智力擲 | Skill.Tinkering_Repair；Parts.Repair；FixitSpray | 沒有 | 損壞狀態；自己修要技能 |

## 5. 液體與容器

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 液體種類 | 27 種：水、鹽、血、蜂蜜、酒、蘋果酒、樹液、油、墨、蠟、酸、熔岩、瀝青、黏液、軟泥、污泥、腐液、綠膿、凝膠、藻、療癒液，與複製藥、中子流等（後幾種科幻） | Liquids.xml | 沒有。水只是地形 | 液體零件：種類、量、混合比例 |
| 容器 | 皮水袋、油袋、水壺 64 dram；駱駝膀胱 32，背在背上時裡面的液體不算重；玻璃瓶 1。水袋開局隨機 0～64 | Items.xml 的 WaterContainer 以下 | 沒有 | 液體零件 |
| 封口 | 手動封口的容器封起來就不能喝、倒、裝；封、開各 1 個動作 | LiquidVolume 的 Seal、Unseal | 沒有 | 同上 |
| 混合 | 倒進別的液體會照比例混，名字跟著變；有兩種時兩種效果都算。清水混進別的就不再是清水 | LiquidVolume.MixWith、NormalizeProportions | 沒有 | 同上 |
| 喝 | 每次 1 dram，每種成分各自發作：水解渴（1 dram 清水 +10,000）；鹽水反而更渴；蜂蜜、樹液、藻算點心；酒、蘋果酒會醉；酸扣 1d10×純度，熔岩 1d100×純度；綠膿、污泥中毒；軟泥生病；腐液嘔吐；黏液混亂 | Liquids.xml 的 OnDrink 零件；WaterHydration.Drank | 沒有 | 液體；解渴要有口渴，其他效果要有對應狀態 |
| 倒 | 先問倒到哪：另一個容器、旁邊的格子、自己身上；再問幾 dram。倒在地上變成水池或水漬，倒在身上會沾濕。不花時間（這段沒看到扣能量） | LiquidVolume.Pour、PourIntoCell | 沒有 | 液體、地上的水池物件 |
| 裝 | 從背包的其他容器倒進這個容器；原本有別種液體會先問要不要倒掉。不花時間 | LiquidVolume.PerformFill、FillFrom | 沒有 | 同上 |
| 從水池裝 | CollectLiquid：自動裝進身上適合的容器，一次裝很多先問，花 1 個動作。容器可開「自動收集」，走過就裝 | LiquidVolume 的 CollectLiquid、AutoCollectLiquid | 沒有 | 同上 |
| 水池深淺 | 200 dram 以上要涉水，移動速度 −20；2000 以上要游泳，−50 | LiquidVolume.IsWadingDepth、IsSwimmingDepth；Wading、Swimming.GetTargetMoveSpeedPenalty | 部分：有水的地形；有沒有扣速度沒有逐格查 | 涉水、游泳狀態；現在能做 |
| 踩到：滑 | 油、墨、凝膠、黏液（還沒到涉水深度），以及結冰的水，走進去擲敏捷；失敗就往隨機方向滑一格。難度＝5＋隨量增加的部分，最高 24 | BaseLiquid.ObjectEnteredCell、GetSlipperySaveDifficulty | 沒有 | 水池物件、屬性檢定、強制移動 |
| 踩到：黏 | 蜂蜜、樹液、蠟、瀝青擲檢定，失敗黏住，最多 12 回合 | 同上；Stuck | 沒有 | 水池物件、黏住狀態 |
| 沾濕、染色 | 碰到液體時身體或裝備會沾上，先沾到腳上的；沾著酸、火油這類會持續作用；沾了髒東西名字會變 | LiquidVolume.ProcessContact；LiquidCovered | 沒有 | 沾液體狀態 |
| 蒸發 | 地上的液體每回合照揮發度機率減少（水 2%、酒 3%、血 1%），量越大掉越多 | LiquidVolume.ProcessTurns | 沒有 | 水池物件 |
| 清潔 | 水、療癒液等夠乾淨的液體，用 1 dram 洗掉身上物品的沾污，1 個動作 | LiquidVolume 的 CleanWithLiquid；Physics 的 CleanItem | 沒有 | 沾污 |

## 6. 光源

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 光的大小 | 光源有半徑：火把 4、螢光球 8、某些發光液體 6。自己只看得清楚照亮的格子 | Items.xml 的 LightSource；LightSource.RadiateLight | 沒有：地表視野 80、洞穴 10，是整區固定值 | 每格的亮度；現在的固定視野要改成「照得到才看得到」 |
| 火把 | 燃料 5000 回合，點著才減，燒完就消失並提醒。剩 3500、2000、500 以下名字標示不同。拿在手上自動點著，收起或放到別的部位自動熄 | TorchProperties.EndTurn、EquippedEvent、UnequippedEvent | 沒有 | 光源與照亮；拿在手上的裝備已經有 |
| 自動點滅 | 玩家手上的火把白天在室外自動熄，晚上或地下自動點（選項 AutoTorch）。世界地圖上不燒 | TorchProperties.HandleEvent(EndTurnEvent) | 沒有 | 日夜 |
| 火把放在地上 | 還燃著時，同格的東西每回合四分之一機率被加熱，可能著火 | 同上 | 沒有 | 溫度與著火 |
| 沾濕 | 沾到不可燃的液體或泡在水裡點不著 | TorchProperties.IsUnlightableBecause* | 沒有 | 液體 |
| 固定的燈 | 火炬架、燈柱等家具，不會燒完；不能拿走 | Furniture.xml「Light sources」 | 沒有 | 光源 |

## 7. 藥與一次性用品

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 繃帶 | 止血 1d4+4，可以包自己或旁邊不敵對的人；沒流血、傷口太深會說明。花 1 個動作、用掉 1 個。基本價 1 | BandageMedication.PerformBandaging；Items.xml | 沒有 | 流血狀態 |
| 藥劑 Tonic（科幻的外形是注射器） | 約 10 種：回血、加速、隱身、加力、硬身、看未來等。用在自己或給別人用；壞了、生鏽不能用。花 1 個動作 | Tonic；Items.xml 的 Tonic | 沒有 | 有時間的狀態效果 |
| 同時用兩種 | 同時最多 1 種藥在作用；再用第二種，對每個已有的藥擲堅韌（難度 16 起），失敗就過量，出現壞效果。突變的另外有 5% 機率過量 | Tonic；GameObject.GetTonicCapacity | 沒有 | 同上 |
| 拿藥攻擊 | 藥打中而且有穿透，就當場對被打的人生效 | Tonic.FireEvent | 沒有 | 同上 |
| 丟藥、毒箭 | 藥可以當投擲物和彈藥 | Items.xml 的 Medication | 沒有 | 投擲 |
| 噴劑、藥丸（科幻） | 修理噴劑、瓶裝噴劑、脫鹽丸、複製膠、活化噴劑、磁鐵，各 1 個動作、用掉 | Applicator、FixitSpray、Spraybottle、DesalinationPellet、Polygel、AnimatorSpray、MagnetizedApplicator | 沒有 | 各自的對象 |
| 醃製、乾糧 | 吃了算點心，也能當料理材料 | Foods.xml 的 Preservable | 沒有 | 飢餓、料理 |

## 8. 書

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 一般書 | 約 35 本固定的書，翻頁讀。讀不花時間，書不會消失；讀過的不再預設亮著，第一次讀會記一筆生平 | Book；Items.xml 的 Book | 沒有 | 翻頁視窗、文字內容；現在能做 |
| 隨機書 | 內容用程式拼出來 | MarkovBook | 沒有 | 產生文字的方法 |
| 訓練書 | 第一次讀加 1 點某項屬性，或學會一項技能；同一本只有效一次 | TrainingBook | 沒有 | 加屬性的部分現在能做；學技能要技能 |
| 食譜書 | 讀了學會食譜 | Cookbook | 沒有 | 料理 |
| 揭露地點的書 | 讀了在日誌記下一個地點或傳聞 | RevealObservationOnRead、VillageHistoryBook | 沒有（村民會標村莊） | 現在能做：沿用「打聽」標地圖的做法 |
| 地圖 | 用了揭露整區地圖，用掉，1 個動作 | MapReveal | 沒有 | 現在能做 |

## 9. 裝備部位與護甲

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 人形的部位 | 頭、臉、身體、背、左右臂、左右手、雙手、腳，加上遠程武器（每隻手一格）、投擲武器、浮在身邊的東西 | Bodies.xml 的 Humanoid 與 bodyparttype | 部分：沒有投擲武器、浮在身邊 | 投擲格要有投擲動作 |
| 手持的東西 | 手可以拿任何東西，包含火把、盾、容器、樂器；不是武器的用 1d2 打 | PhysicalPhenomena.xml 的 PhysicalObject | 部分：只能裝武器、盾、護甲 | 現在能做 |
| 護甲對閃避 | 護甲帶固定的閃避加減；越重的扣越多，越輕的加 | Armor.DV；Items.xml | 有 | 無 |
| 護甲對速度 | 護甲可以帶迅捷加減，但一般護甲沒有用到，速度減值在物品檔裡一件都找不到；只有兩件特殊面具 +10 | Armor.UpdateStatShifts；Items.xml | 一樣：我們也沒有 | 無 |
| 護甲其他加成 | 六項屬性、四種抗性、心靈護甲、命中、負重 | Armor 的欄位 | 沒有 | 屬性加成現在能做；抗性要有元素傷害 |
| 同部位有好幾個 | 多隻手、多個頭時，同類部位的護甲取平均 | Armor.RecalculateArmor | 沒有；人形只有一組，不受影響 | 有多肢種族時才需要 |
| 裝備組 | 可以把身上的裝備存成一組，之後一次換上 | Physics 的 LoadoutOn、LoadoutOff、LoadoutCreate；EquipmentLoadoutSystem | 沒有 | 現在能做 |

## 10. 附加特性與遺物

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 不靠技能會不會拿到 | 會。每件可以加特性的物品生成時擲 3 次，每次 3%（手榴彈 2%），所以約 9% 帶一個以上，最多 3 個。商人、英雄身上的另有加成 | ModificationFactory.ApplyModifications | 沒有 | 現在能做 |
| 怎麼挑 | 五個稀有度，權重 100000：40000：10500：1500：150；還要符合物品類型和階級 | getBaseRarityWeight；Mods.xml 的 Rarity、Tables、MinTier | 沒有 | 同上 |
| 有哪些 | 約 60 種。奇幻也說得通的：防鏽、不會壞、減重、大幅減重、鑲寶石、銳利（穿透 +1）、精工（要害加倍）、鋸齒（3% 斷肢）、配重、帶電、冰凍、著火、強化（護甲 +1）、面甲（閃避 +1）、加襯、帶燈、雙面、可怖、安詳、帶刺、六指（敏捷 +1）、羽毛、鱗片、羊毛（抗冷熱）、黏蝸牛、彈簧（移動 +5～10）、防滑、彩飾、雕刻、彩繪、巨大。其餘（懸浮、分光、奈米、無線供電等）（科幻） | Mods.xml | 沒有 | 數值類現在能做；冰火電要元素傷害，聲望類要派系 |
| 自己加特性 | 要技能與材料 | ItemModding.CanMod；Physics 的 Mod | 沒有 | 技能 |
| 遺物 | 隨機生成、有名字的裝備，8 階。先給一個基本加成，再照它的主題元素給一個特效，常另外帶派系聲望。屬性加成 4 階以下 1～2、5 階以上 3～4；抗性 20～30 起，4 階以上每階再加 20。名字跟世界歷史裡的人物、地區連在一起 | RelicGenerator.GenerateRelic 等 | 沒有 | 產生名字與加成現在能做；連到歷史要有世界歷史 |
| 固定神器 | 另有約 20 件固定的特殊裝備 | Items.xml 第 7100～7625 行 | 沒有 | 各自的效果 |

## 11. 彈藥、生成、屍體、家具

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 彈藥裝在武器裡 | PLAN 有（C14）。補充：右鍵可以選哪一種箭裝上、也能卸下 | MagazineAmmoLoader.GetInventoryActionsEvent | 部分：永遠射第一疊，不能選 | 現在能做 |
| 生成表 | 一張表裡有好幾項，每項有權重和數量（例如 3d6）；項目可以是東西，也可以是另一張表。有「挑一個」和「每項各自判斷」兩種 | PopulationTables.xml；PopulationManager | 部分：所有帶 Loot 標籤的藍圖等機率挑一樣 | 現在能做：一份表加讀表的程式 |
| 階級 | 每類分 1～8 階。挑第 1 階時 95% 出普通、5% 出稀有；普通表裡再有約百分之一的機會跳到下一階 | PopulationTables.xml 的 Junk 1、Armor 1、Artifact 1 等 | 沒有 | 區的難度階級；現在只有一階 |
| 雜貨表第 1 階 | 錢、工具、食物、彈藥、武器、護甲各 40，藥、遠程、廢料、裝置各 20，小玩意 5，第 2 階 1 | Junk 1C | 沒有 | 同上 |
| 箱子 | 木箱分 1～7 階，內容由對應階的雜貨表擲；件數的上限由程式擲 1～10 決定，因區域變數看不到，確切分布沒查到 | InventoryChestJunk.BuildPart；Furniture.xml 的 Chest1～Chest7 | 部分：固定一樣 | 生成表 |
| 商人的貨 | 每種商人一張表，「每項各自判斷」。藥師：繃帶 9～11 個、草藥各 2～3 個等 | Village Apothecary 0 等 | 沒有 | 生成表、交易 |
| 屍體會不會留下 | 照機率：人 90%、狗 100%、熊 50%、蜥蜴與蜘蛛 25%、野豬 15%、山羊 10%。燒死的改成灰，沒寫的生物不留 | Corpse.ProcessCorpseDrop；Creatures.xml | 部分：每次都留 | 現在能做 |
| 屍體能做什麼 | 可以撿、可以切割（要技能）。也能直接吃：算一頓，但很噁心、必定生病，不到最餓不肯吃。擋門。重量小型 10、動物 40、人形 80、節肢 30 | Items.xml 的 Corpse；Food | 部分：可以撿，重量一樣 | 吃要有飢餓與生病；切割要技能 |
| 屍體會不會爛 | 沒查到會爛的做法 | 看過 Items.xml 的 Corpse 藍圖與 Corpse 零件 | 一樣 | — |
| 家具搬不搬得走 | 家具預設可以撿，只看重量：椅子 2～5、鋪蓋捲 4、箱子 1（沒寫重量就用預設）、水罐 8～15、床約 50～400。固定式的（門、爐、火炬架、大機器）、桌子、藤籃、營火不能撿。自動撿東西會略過家具 | Furniture.xml 的 Furniture、MountedFurniture、Table、Chest、Bedroll | 沒有：都搬不走 | 現在能做：設成可以撿、給重量。箱子被撿走時裡面的東西要跟著存 |
| 搬走別人的東西 | 有主人的東西拿了、用了、喝了，主人會求援 | Physics.BroadcastForHelp | 部分：只有攻擊會翻臉 | 物品要記主人 |

---

# 二、互動

## 1. 動作選單的共同規則

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 選項從哪來 | 每個零件各自加選項，同名的只留一個。字母、預設值在資料檔；預設值最高的一開始亮著 | IInventoryActionsEvent.AddAction | 有（C27），但寫死在選單裡 | 東西變多後改成零件自己加 |
| 太遠的 | 照樣列出，選了才說做不到；標了「遠處可用」的除外 | InventoryActions.xml 的 worksAtDistance | 有 | 無 |
| 做完關不關選單 | 花時間的做完會關掉整個介面；封口、標記這類不會 | 各處的 RequestInterfaceExit | 有 | 無 |
| 重要的東西 | 標成重要的、任務物品、樓梯、有來歷的物品，要用掉或切掉前都會再問一次；自動動作會略過 | GameObject.IsImportant、ConfirmUseImportant | 沒有 | 現在能做 |

## 2. 一般會用到的動作

| 動作（字母，預設值） | 哪個零件、什麼時候出現 | 選下去發生什麼、花多少時間 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|---|
| 查看 Look（L） | 所有東西 | 開說明。不花時間 | Description | 有 | 無 |
| 回想來歷 ReadStory（s） | 有來歷的物品 | 顯示它的故事。不花時間 | Description | 沒有 | 有來歷的物品 |
| 鎖定 Target、取消 Untarget（t） | 可以當目標的 | 設成目前目標；取消時同伴也停手。不花時間 | GameObject.HandleOwnerGetInventoryActionsEvent | 有 | 無 |
| 看狀態 ShowEffects（w） | 所有東西，多遠都行 | 列出身上的效果與說明。不花時間 | 同上 | 沒有 | 要先有狀態效果 |
| 攻擊 Attack（k，−10） | 有生命值、在地上的 | 不是敵人先問；打一次 | Physics | 有 | 無 |
| 說話 Chat（h，10） | 會說話的 | 對方在打鬥、著火、結冰、敵對時不肯說。不花時間（這個零件裡沒看到扣能量） | ConversationScript | 部分：沒有「打鬥中不肯說」 | 現在能做 |
| 撫摸 Pet（p，5） | 標明可以摸的生物與東西 | 要有手（沒有就用頭），對方要願意：不願意會躲開。願意就寫一句反應，可能有叫聲。只是氣氛，沒找到數值效果。1 個動作。一般村民、英雄這類按空白鍵優先說話 | Pettable.Pet、WillingToBePettedBy | 沒有 | 現在能做 |
| 叫醒 WakeSleeper（w，100） | 睡著的生物 | 搖醒，1 個動作 | Effects.Asleep | 沒有 | 睡著狀態 |
| 扶起 BeStoodUp（s，100） | 倒著又自己站不起來的東西 | 把它扶正 | NoStandUp | 沒有 | 倒下狀態 |
| 撿起 CommandTakeObject（g，30） | 可以拿、不在自己身上的 | 1 個動作（PLAN 有） | Physics、Inventory | 有 | 無 |
| 丟下 CommandDropObject（d） | 在自己身上、沒標不能丟的；世界地圖上不能丟 | 一疊時問丟幾個，預設全部。放腳下。不花時間。之後自動撿東西不會再撿它 | Inventory.HandleEvent(InventoryActionEvent) | 部分：沒有問數量 | 現在能做 |
| 丟棄整疊 CommandDropAllObject（D） | 同上，要開選項 | 不問數量整疊丟 | 同上 | 沒有 | 現在能做 |
| 自動裝備 CommandAutoEquipObject（e） | 能拿而且沒標不能裝的 | 自動挑部位，1 個動作；這種東西越適合裝備，這一項越會預設亮著 | Physics；GetAutoEquipPriorityEvent | 有 | 無 |
| 手動裝備 CommandEquipObject（E） | 同上 | 讓玩家選部位，1 個動作 | Physics、Inventory | 部分：在裝備頁裡可以選，右鍵沒有 | 現在能做 |
| 卸下 Unequip（r，10） | 身上裝備的 | 放回背包。不花時間（PLAN 有） | Physics | 有（裝備頁） | 無 |
| 換下 UnequipSwap（s） | 同上 | 卸下後馬上開清單選新的 | Physics | 沒有 | 現在能做 |
| 裝備組 LoadoutOn、LoadoutOff、LoadoutCreate（q） | 身上裝備的 | 加進、移出、新建一組。不花時間 | Physics、EquipmentLoadoutSystem | 沒有 | 現在能做 |
| 換握法 CommandChangeGrip（c） | 少數兩用武器 | 換成另一種武器型態 | GripChange | 沒有 | 兩種數值的武器 |
| 打開、關上 Open、Close（o、c，10） | 門 | PLAN 有（C21）：按鍵開關 1 個動作。生物、家具、屍體擋著關不上；智力不夠又不是人形的不會開 | Door | 有 | 無 |
| 上鎖的門 | 門標明上鎖 | 選打開時，身上有對應的鑰匙就自動解鎖並打開，鑰匙不會消失。沒有就說打不開，響一聲。要在旁邊才能解。沒找到撬鎖；可以把門打壞 | Door.AttemptOpen | 沒有 | 現在能做：鎖、鑰匙 |
| 打開 OpenCasual（o，0） | 箱子、桌子、書架等容器 | PLAN 有（C20）。有主人的先問；可以撿的容器也能先撿走。沒看到箱子上鎖的做法 | Container.AttemptOpen | 有 | 無 |
| 吃 Eat、EatSus（a，20 或 0） | 有 Food 的東西 | 要能動、會消化。噁心的不到最餓不肯吃。依序：加水分、補血（擲骰）、點心加 200 飽足或正餐加滿、寫出現在的飢渴程度；標明的必定生病 100 回合。吃掉 1 個，1 個動作 | Food | 沒有 | 食物；補血現在就能做，飽足要飢餓 |
| 喝 Drink（k） | 有液體又沒封口的 | 見物品第 5 節。危險的先問，別人的先問。1 個動作 | LiquidVolume | 沒有 | 液體 |
| 倒 Pour（p） | 同上 | 見物品第 5 節。不花時間 | LiquidVolume.Pour | 沒有 | 液體 |
| 裝水 FillFrom、FillSlotted（f） | 沒封口的容器；武器或機器裡的也行 | 從身上其他容器倒進來。不花時間 | LiquidVolume.PerformFill | 沒有 | 液體 |
| 收集 CollectLiquid（c） | 地上水池、別人的容器 | 裝進身上的容器，1 個動作 | LiquidVolume | 沒有 | 液體 |
| 自動收集 AutoCollectLiquidOn、Off（a，−1） | 身上沒封口、只裝一種液體的容器 | 切換，走過同種液體自動裝 | LiquidVolume | 沒有 | 液體 |
| 放掉 Drain（r，−1） | 有排水孔的大容器 | 問過後全部流到地上 | LiquidVolume | 沒有 | 液體 |
| 封口 Seal、開封 Unseal（s、u） | 可手動封口的 | 各 1 個動作；壞了的封不住 | LiquidVolume | 沒有 | 液體 |
| 清潔全部 CleanWithLiquid（n，20）、清潔一件 CleanItem（a，−1） | 有能清潔的液體，而且有東西髒 | 用 1 dram 洗掉，1 個動作 | LiquidVolume、Physics | 沒有 | 沾污、液體 |
| 睡覺 SleepOnBed（s，10） | 床、鋪蓋捲 | 先走到床上。飛著、坐著、床壞了不行；鋪蓋捲要先放地上。選睡 150、375、600 回合（一天 1200），選單寫的是睡到幾點。睡著時閃避 −12，打你的穿透 +4，受傷就醒而且頭暈。每 10 回合另外回 1 生命（高階的床更快）。沒找到要「累」才能睡 | Bed.AttemptSleep、ProcessTurnAsleep；Asleep.GetDetails | 沒有 | 睡著狀態、連續過時間；睡到幾點要有一天的時刻 |
| 坐下 SitOnChair、站起 StandUpFromChair（s，5） | 椅子、凳、長椅 | 坐、站各 1 個動作。坐在身上帶的椅子會先放到地上。坐著閃避 −6；每「10−椅子等級」回合回 1 生命；檢查物品有加成；要先站起才能走。椅子被拿走就跌倒 | Chair；Sitting | 沒有 | 坐著狀態；現在能做（沒有椅子，要加） |
| 進出 EnterEnclosing、ExitEnclosing（e，15） | 可以躲進去的東西（鐵處女、某些槽與袋） | 進、出各 1 個動作。太大進不去；有的要擲敏捷才進得去、擲力量或敏捷才出得來，失敗也花時間。在裡面不能走，加或減護甲與閃避，有的持續受傷 | Enclosing | 沒有 | 躲在容器裡的狀態 |
| 進出內部 EnterInterior、ExitInterior（e，15） | 帶內部空間的東西（車、巨像） | 進到一個小地圖 | Interior、InteriorPortal | 沒有 | 附屬在物件上的小地圖；區編號要能對應物件 |
| 上樓、下樓 Ascend、Descend（a） | 樓梯 | 只有站在上面有用 | StairsUp、StairsDown | 有 | 無 |
| 採收 Harvest（h，15） | 熟了的植物，而且有技能 CookingAndGathering_Harvestry | 得到果實（固定、隨機數量或擲表），植物變成沒熟或消失，1 個動作。沒熟的過一段時間再熟。有技能時走進那一格就自動採（附近有敵人就不採） | Harvestable.AttemptHarvest、Ripen | 沒有 | 植物分熟沒熟；Qud 要技能 |
| 切割 Butcher（b，20） | 可切割的屍體，而且有技能 CookingAndGathering_Butchery | 屍體消失，得到肉或器官；也可能什麼都沒有。1 個動作，拿著切割工具減半。有技能時走上去自動切 | Butcherable.AttemptButcher | 沒有 | 食物；Qud 要技能 |
| 檢查 Examine（x） | 還不認得的 | 見物品第 3 節，1 個動作 | Examiner | 沒有 | 認得程度 |
| 讀 Read（r，15）、ReadUnread（100） | 書、告示、墓碑、訓練書、食譜書 | 開書頁，不花時間。沒讀過的預設亮著 | Book、MarkovBook、TrainingBook、Cookbook、VillageHistoryBook、RevealObservationOnRead | 沒有 | 現在能做 |
| 用藥 Apply（a）、ApplyImportant、ApplyDefault | 藥、繃帶、噴劑、地圖 | 1 個動作，用掉 1 個。標重要的先問；繃帶在流血時預設亮著 | Tonic、Medication、Applicator、MapReveal | 沒有 | 流血、狀態效果 |
| 給別人用藥 ApplyTo（A）、ApplyEat（e）、ApplyToEat（f） | 藥 | 選旁邊的人。對方不敵對才肯；敵對的要裝備起來攻擊。1 個動作。吃的那種藥寫「吃」「餵」 | Tonic | 沒有 | 同上 |
| 點火把 TorchLight（i）、滅 TorchExtinguish（x） | 拿在手上的火把 | 各 1 個動作 | TorchProperties | 沒有 | 光源 |
| 點營火 LightCampfire（i，10） | 熄掉的營火 | 變回營火；泡在液體裡點不著。沒看到扣時間 | CampfireRemains | 沒有 | 營火 |
| 滅營火 ExtinguishCampfire（x） | 營火，標明可以滅的 | 變成營火餘燼 | Campfire | 沒有 | 營火 |
| 撲火 FightFire（f，40） | 著火的人或東西 | 用手拍，溫度 −100；拍別人時對方可能閃開。沒有手就問要不要在地上滾，−200 但倒下。1 個動作 | Physics；Firefighting | 沒有 | 溫度與著火 |
| 寫筆記 AddNotes（n） | 自己身上的東西 | 打字，接在舊筆記後面，寫在說明裡。不花時間 | Physics、Notes | 沒有 | 現在能做：文字輸入框 |
| 刪筆記 RemoveNotes（n） | 有筆記的 | 整份刪掉 | Physics | 沒有 | 同上 |
| 標記重要、不重要 MarkImportant、MarkUnimportant（i，−1） | 自己身上的東西 | 切換。之後用掉、切割、丟棄型的動作會先問，自動動作略過 | Physics、GameObject.SetImportant | 沒有 | 現在能做 |
| 自動撿不撿 ToggleAllowAutogetStart、Stop（S，−1） | 可能自動撿的種類 | 這一種以後要不要自動撿 | AutogetBlacklist | 沒有 | 自動撿東西 |
| 裝箭 LoadMagazineAmmo（o）、卸箭 UnloadMagazineAmmo（u） | 要彈藥的遠程武器 | 選一種裝上；卸回背包 | MagazineAmmoLoader | 部分：自動用第一疊 | 現在能做 |
| 自訂能力 CmdCustomAbilityAdd、Edit（u，−1） | 背包裡的東西 | 把它的一個動作做成能力列按鈕 | InventoryAbilitySystem | 沒有 | 能力列（使用者定不做） |
| 祈禱 Pray（y，−10） | 神龕 | 寫一句，發出「祈禱過」的事件給聲望等用；1 個動作 | Shrine | 沒有 | 神龕；要有作用需要派系或神 |
| 褻瀆 Desecrate（D，−10） | 神龕 | 要用 1 dram 髒液體；會惹到信它的人；1 個動作 | Shrine | 沒有 | 液體、派系 |
| 獻祭 Sacrifice（s，100） | 一口特定的井 | 選身上的古物丟進去換聲望 | StiltWell | 沒有 | 派系 |
| 翻垃圾 RifleThroughGarbage（r，100） | 垃圾堆 | 小機率找到東西，多半沒有；有技能另外得到線索；1 個動作。走上去也會自動翻 | Garbage | 沒有 | 生成表；現在能做 |
| 扳開關 FlipSwitch（f，100） | 開關 | 觸發連著的機關，遠處聽得到聲音 | Switch | 沒有 | 機關 |
| 抽水煙 SmokeHookah（s，10） | 水煙壺 | 壺裡要有水；吐一口煙，氣氛為主；1 個動作 | Hookah | 沒有 | 液體 |
| 薰香 SmokeThurible（i，10） | 香爐 | 冒煙，氣氛；1 個動作 | Thurible | 沒有 | 現在能做 |
| 升旗 RaiseBanner（r，10） | 旗幟 | 升起後，看得到它的指定派系得到一個效果 | Banner | 沒有 | 派系、狀態效果 |
| 吹號角 ActivateAjiConch、BlowGrandfatherHorn（b） | 兩件特殊樂器 | 各自的特殊效果（只確認出處，效果沒逐行讀） | AjiConch、GrandfatherHorn | 沒有 | 不確定 |
| 畫畫 DrawWithCrayons（w） | 蠟筆 | 選一格畫圖，極小機率變成真的東西，1 個動作 | Crayons | 沒有 | 現在能做 |
| 氣氛小東西 BubbleLevel（f）、PressIron（p）、SpiralIron | 水平儀、熨斗 | 只寫一句話 | BubbleLevel、SpiralIron | 沒有 | 現在能做 |
| 摘下 PluckPolyp（p，50） | 珊瑚柱 | 摘掉，可能露出藏著的東西 | PluckablePolyp | 沒有 | 現在能做 |
| 刺青 Tattoo（t）、雕刻 Engrave（e） | 刺青槍、雕刻筆 | 在自己或同伴的身體部位上畫，附近不能有敵人，花 10 個動作 | TattooGun、Engraver | 沒有 | 現在能做 |
| 修理 Repair（r，25）、RepairOnActor（R） | 壞掉的東西 | 見物品第 4 節 | Parts.Repair；Tinkering_Repair | 沒有 | 損壞；RepairOnActor 要技能 |

## 3. 煮東西（選營火的 Cook 之後出現）

| 動作 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| Cook（c，10） | 營火、爐子。打開下面的選單 | Campfire | 沒有 | 營火 |
| CookWhipUp（m） | 隨便煮一頓。不餓時不煮，只是烤火休息；不用技能 | Campfire.BeforeCook、GetCookingActionsEvent | 沒有 | 飢餓 |
| CookChooseIngredients（i） | 選材料煮出有效果的料理；要技能 CookingAndGathering | CookFromIngredients | 沒有 | 飢餓、料理效果；Qud 要技能 |
| CookFromRecipe（r） | 照學會的食譜煮 | Campfire | 沒有 | 食譜 |
| CookPreserve（f）、CookPreserveExotic（x） | 把新鮮食材做成醃製品；稀有的逐樣選；要技能 | Preserve、PreserveExotic | 沒有 | 食物；Qud 要技能 |
| CookStopBleeding（b）、CookTreatPoison（p）、CookTreatIllness（l）、CookTreatDiseaseOnset（d） | 在營火旁治流血、中毒、生病、初期疾病；治療這類選項跟技能 Physic_Nostrums 有關 | Campfire.GetCookingActionsEvent | 沒有 | 對應的狀態；Qud 要技能 |
| 營火本身 | 會把同一格的東西加熱到約 600，可能燒起來；液體倒上去會滅 | Campfire.HandleEvent(EndTurnEvent) | 沒有 | 溫度 |

## 4. 對同伴下的指令

下指令花十分之一個動作（100 能量），有心靈聯繫時再除以 10。都要先有同伴系統；我們沒有。出處都是 `GameObject.HandleInventoryActionEvent`（第 24765～25400 行）。

| 動作 | 選下去發生什麼 |
|---|---|
| CompanionAttackTarget（a） | 選一個目標，同伴放下手上的事去打 |
| CompanionToggleEngagementAggressive、Defensive（e） | 切換主動攻擊或只防守 |
| CompanionCome（c）、CompanionStay（s） | 跟上、留在原地 |
| CompanionMoveTo（m） | 選一格叫牠走過去 |
| CompanionChangeFollowDistance（f） | 跟隨距離：近 1、中 5、遠 9 格 |
| CompanionGiveItems（g） | 開交易畫面，不用付錢；要在旁邊；1 個動作 |
| CompanionAbilityUse（u） | 設定同伴可不可以用哪些能力 |
| CompanionRename（r） | 改名；本來就有專名的不肯改。玩家自己和改過名的也能改 |
| CompanionStopFlying（_） | 叫牠別飛 |
| CompanionEnterVehicle（f） | 叫牠上車（科幻） |
| DismissProselyte（d）、DismissServitor（d） | 解散用能力收來的同伴 |

## 5. 科幻、劇情、突變、除錯專用（併列）

| 類別 | 動作名稱 | 備註 |
|---|---|---|
| 劇情終端與地點（科幻） | InterfaceWithGritGateMainframe、InterfaceWithBecomingNook、InterfaceWithTerminal、ActivateGolemMound、StarshipLaunch、AscendCable、DescendCable | GritGateMainframeTerminal、GenericTerminal、GolemQuestMound、ShevaStarshipControl、AscensionCable |
| 車輛（科幻） | VehicleControl、ReleaseVehicle、RecallVehicle、RepairVehicle、CommandSingleSeatEject | Vehicle、VehicleControl、VehicleRecall、VehicleRepair、EjectionSeat |
| 電力與電池（科幻） | RechargeCapacitor、RechargeEnergyCell、RechargeEnergyCellSlotted、ReplaceSocketCell、ReplaceSocketCellEmpty、PowerSwitchOn、PowerSwitchOff、RemotePowerSwitchOn、RemotePowerSwitchOff、WindUp | WindUp 是上發條，不科幻：轉動發條裝置，1 個動作（Windup） |
| 傳送（科幻） | ImprintRecoiler、ActivateRecoilerTeleporter、ActivateTeleporter、ActivateTeleporterPair、ActivateTeleporterPairCooldown、ActivateTeleprojector | Teleporter、ProgrammableRecoiler 等，各 1 個動作 |
| 裝置（科幻） | ActivateForceProjector、DeactivateForceProjector、ToggleForceEmitterActivate、ToggleForceEmitterDeactivate、ActivateHologramBracelet、DeactivateHologramBracelet、ActivateMechanicalWings、ActivatePortableWall、ActivateSpiralBorer、ActivateSkyshroud、ActivateSummoningCurio、ActivateGenocideCurio、ActivateAnimateObject、ActivateTimeCube、ConfigureTemperatureController、DeployInfrastructure、FlipBeam、ActivateStopsvalinn、DeactivateStopsvalinn、ActivateTemplarPhylactery、DeactivateTemplarPhylactery | 同名零件 |
| 藥匣與複製（科幻） | LoadTonics、EjectTonics、LoadTonic、ResupplyForCloning、Supply | CyberneticsMedassistModule、Cloneling、SupplyableIntegratedHost |
| 修補技能 | Disassemble、DisassembleAll、Mod、BuildFromDataDisk、LearnFromDataDisk、ToggleScrapOn、ToggleScrapOff | 要 Tinkering 類技能 |
| 炸彈地雷 | Detonate、ArmMine、DisarmMine、LayMine、LayMineBomb | Detonate 在手榴彈上是引爆自己腳下；各 1 個動作；解除要技能 |
| 派系 | ActivateFactionDeed、ActivatePassiveFactionDeed | 派系文件 |
| 突變、能力 | Psychometry、DrinkCharge、CancelLifeDrain、TelekineticPull、TelekineticPullOne、TelekineticPullAndTake、TelekineticPullAndTakeOne、TelekineticHurl、TelekineticHurlOne、TelekineticMove、TelekineticMoveOne | 只有有那項突變或能力時出現；資料檔註明念力不在本體遊戲 |
| 除錯、未使用 | DebugShowAttitude、DebugEnableThinkOutLoud、DebugDisableThinkOutLoud、ShowInternals、Destroy、Defibrillate | 要開除錯選項；Destroy 屬於 CorruptObject；Defibrillate 註明不在本體遊戲 |

## 6. 不走動作清單、由程式直接處理的互動

| 項目 | Qud 怎麼做 | 出處 | 我們 | 要做需要什麼 |
|---|---|---|---|---|
| 撞上去 | PLAN 有（C18、C21、C23）：敵人就打、不敵對就換位、門就開。補充：被擋住會寫「被什麼擋住」，同一句不重複；被推著撞上去會寫撞到了 | Physics.HandleEvent(ObjectEnteringCellEvent) | 部分：同一區撞牆有沒有寫被什麼擋住沒有逐行查 | 現在能做 |
| 走上去自動發生 | 採收、切割（有技能）、翻垃圾、自動撿、自動裝液體、踩液體滑倒或黏住 | Harvestable、Butcherable、Garbage 的 ObjectEnteringCell；LiquidVolume | 沒有 | 各自的系統 |
| 空白鍵「使用」 | 每樣東西自己說能不能用，同一格挑畫在最上面而且能用的。門：開關；容器：打開；人：說話；可以摸的：摸；床：睡；椅子：坐或站；樓梯：上下；營火：煮；開關：扳；成熟的植物：採；還不認得的：開動作選單；書這類沒有預設使用。實心東西後面的用不到 | SmartUse.CanSmartUse、PerformSmartUse；各零件的 CanSmartUseEvent | 部分：門、容器、說話 | 現在能做：改成零件自己說能不能用 |
| Ctrl＋空白鍵、Ctrl＋G | 跟附近互動：先選方向，再選那一格的哪一樣，開動作選單 | Commands.xml 的 CmdGetFrom；XRLCore.PlayerTurn | 沒有鍵盤版，只有滑鼠右鍵 | 現在能做 |
| Ctrl＋方向 | 強制攻擊那個方向，不敵對的也打；也能選任意一格 | Commands.xml 的 CmdAttackN 等、CmdAttackCell | 部分：按 \ 再選方向（PLAN 有） | 現在能做 |
| O 鍵 | 打開旁邊的東西 | CmdOpen | 沒有獨立的鍵，空白鍵可以 | 現在能做 |
| T 鍵 | 投擲裝在投擲格的東西 | CmdThrow | 沒有 | 投擲 |
| R 鍵 | 重新裝彈 | CmdReload | 沒有；自動補 | 不需要 |
| 等待（Num 5、Shift＋空白鍵） | 等 1 回合，同時找旁邊藏著的東西。自己著火時改成撲火；結冰時改成掙扎，溫度 +20 | XRLCore.PlayerTurn 第 3469 行起 | 部分：有等待 | 撲火、解凍要溫度；找東西要隱藏物 |
| 等很久 | 20 回合、100 回合、自訂回合、等到回滿血、等到同伴回滿、等到早上 | Commands.xml 的 CmdWait* | 沒有 | 現在能做；等到早上要有日夜 |
| 走到地圖邊 | Shift＋Enter 選一邊自動走過去 | CmdMoveToEdge | 沒有 | 現在能做 |
| 自動撿 | 走過去自動撿：錢幣類、交易品、食物、書、裝清水的輕容器、沒重量的、廢料，每類可各自關掉；自己丟下的不撿 | GameObject.ShouldAutoget | 沒有 | 現在能做 |

---

# 三、沒查到或沒查完的

| 項目 | 找過哪裡 |
|---|---|
| 箱子裡件數的確切分布 | InventoryChestJunk.BuildPart；看得到擲 1～10，但區域變數在轉出的文字裡被去掉，看不出怎麼比 |
| 檢查 Examine 四種結果的確切門檻 | Examiner.HandleEvent(InventoryActionEvent)；只確定 0 以下會弄壞，其他比較的變數看不到 |
| 買、賣各自乘還是除那個倍率 | GetTradePerformanceEvent、TradeUI；倍率公式確定，套用方向沒有逐行讀 |
| 屍體會不會腐爛 | Items.xml 的 Corpse、Corpse 零件沒有看到；沒有查遍所有生態規則 |
| 箱子能不能上鎖 | Container、Furniture.xml 的箱子沒有看到鎖；DoubleContainer、InteriorContainer 沒細讀 |
| 撬鎖 | Door 沒有；只看到鑰匙、開鎖義體、一項突變 |
| 撫摸有沒有數值效果 | Pettable.Pet 沒看到；可能由聽到這個事件的其他零件處理，沒有追 |
| 第 5 節併列的動作 | 只確認名稱與零件，效果沒有逐個讀 |
| 號角兩件、換握法、自訂能力的細節 | 只確認由哪個零件提供 |
| 各種生成表的全部內容 | 只讀了第 1 階的雜貨、護甲、彈藥、藥、書、藥師；同一檔共約 2,000 組 |

# 四、查過的類別與檔案

**程式**
- `XRL.World`：GameObject（相關段落）、IInventoryActionsEvent、GetMaxCarriedWeightEvent、GetTradePerformanceEvent、GetFirefightingPerformanceEvent、ModificationFactory、RelicGenerator（部分）
- `XRL.World.Parts`：Physics、Inventory、LiquidVolume、Food、Bed、Chair、Harvestable、Butcherable、TorchProperties、LightSource、Pettable、Examiner、Door、Container、Enclosing、Tonic、Medication、BandageMedication、Applicator、Book、TrainingBook、MapReveal、Shrine、Garbage、Campfire、CampfireRemains、Repair、Stacker、Commerce、Armor、Corpse、MagazineAmmoLoader、BreakableInMelee、RustOnHit、Switch、Hookah、Thurible、Banner、Crayons、Engraver、TattooGun、Windup、StiltWell、PluckablePolyp、BubbleLevel、SpiralIron、ConversationScript、StairsDown、Interior（部分）
- `XRL.World.Effects`：Broken、Rusted、Asleep、Sitting、Swimming、Wading
- `XRL.World.Capabilities`：Firefighting、SmartUse
- 其他：XRL.Liquids.BaseLiquid、XRL.Liquids.Parts.WaterHydration、XRL.Blueprints.LiquidBlueprint、XRL.World.PartBuilders.InventoryChestJunk、XRL.World.Parts.Skill.Tinkering_Repair、XRL.Core.XRLCore（等待、使用、樓梯）
- 所有呼叫 `AddXMLAction` 的地方都用搜尋列過一次，用來對出每個動作由哪個零件提供

**資料檔**：InventoryActions.xml（整份）、Commands.xml（相關段落）、Liquids.xml、Mods.xml、Bodies.xml、PopulationTables.xml（第 1 階幾張表）、ObjectBlueprints 的 Items、Foods、Furniture、PhysicalPhenomena、Creatures（只看屍體機率）

**我們的遊戲**：`data/blueprints/Items.xml`、`Village.xml`、`src/Engine/Parts/ItemParts.cs`、`PlaceParts.cs`、`GameState.Items.cs`、`GameState.Interact.cs`、`src/Game/PlaceMenus.cs`、`design/PLAN.md` 第 682 行以後
