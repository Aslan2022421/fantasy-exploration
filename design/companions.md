# 同伴（D9-8）

出處只用兩個（使用者定）：Qud（本機 2.0.213 的程式與資料檔）和第三之書（`G:\LDE3` 的說明檔 `hlp/*.html`、`Lde3.exe` 裡的字串、`re/docs/G_修改器逆向紀錄.md`）。兩邊都沒有的不做。只參考做法，句子重寫。

「—」是沒有這件事，或本機沒找到。做了打勾。

## 1. 招人

| 項目 | Qud | 第三之書 | 採用 | 出處 |
|---|---|---|---|---|
| [x] 怎麼開口 | 對話裡選「入隊」（水之儀式的一個選項） | 酒店裡選一個冒險者按「邀請」 | 問完「你是哪裡人？」才出現的一句，不在第一層（Qud 也要先進到水之儀式裡） | Q `Conversations.Parts.WaterRitualJoinParty`；L `h0601.html` |
| [x] 找得到誰 | 有聲望的人物（村長、英雄），派系或本人標「不入隊」的不行 | 城裡的冒險者；酒店主人、店家不在名單上 | 第三之書：村民都可以，村長與商人不行。Qud 那種英雄我們還沒有，只剩村長；村長走了那一村就沒有人託事 | Q 同上；L `h0204.html`、`h0601.html` |
| [x] 答應的條件 | 花掉他那一派的聲望 200＋（他的等級−你的等級）×12，至少 50；不夠就不行，不擲骰 | 看屬性合不合、魅力、交涉技能，算式沒找到（`G_…紀錄.md` 第 364 行） | Qud。村子的聲望做完村長託的事就有（開局村第一件 50，之後每件 100） | Q `WaterRitualJoinParty.Awake`、`IWaterRitualPart.UseReputation`、`RuleSettings.REPUTATION_BASE_UNIT`＝50 |
| [x] 選項上寫要花多少 | 寫「[200 reputation]」 | — | Qud | Q `WaterRitualJoinParty.HandleEvent(GetChoiceTagEvent)` |
| [x] 人數上限 | 水之儀式找來的不查上限 | 含自己最多 6 人 | 第三之書：同伴最多 5 個。村子的託付做不完，聲望可以一直賺，照 Qud 會把整村帶走 | Q 同上；L `h0601.html`「隊伍的最大成員數含自己的角色在內，最多６人」 |
| [x] 入隊那一刻 | 對你的恩怨清掉（負的那些）；離開原本的派系，改站在你這邊 | — | Qud | Q `Brain.SetPartyLeader`（`Forgive`）、`SetAlliedLeader` |
| [x] 請他離開 | 只有用技能說服的有「解散」（`d`），花 100 | 隨時可以把指定的人「分開」 | 兩邊合起來：都可以解散，花 100 | Q `Proselytized.HandleEvent`；L `h0402.html`「分開」 |
| [x] 離開之後 | 回到原本的派系，原地照自己的習性過 | — | Qud | Q `Proselytized.Remove` |

## 2. 跟著走

| 項目 | Qud | 第三之書 | 採用 | 出處 |
|---|---|---|---|---|
| [x] 跟多近 | 玩家的手下預設 1 格；超過就走過來 | 隊伍是一個整體，不分開走 | Qud | Q `GetPartyLeaderFollowDistanceEvent`、`Bored.TakeActionWithPartyLeader` |
| [x] 走不過去 | 過 2 回合再找路；改走離你最近、走得到的格子，還是不行過 10 回合再試 | — | Qud | Q `Bored.TakeActionWithPartyLeader` |
| [x] 換區、上下樓、掉下坑洞 | 你一換區，不在同一區的手下全部移到你旁邊 3 格以內走得到的空格，花 1000；放下正在做的事。隔多遠都會到；沒有空格就等下次輪到他再試 | 同上 | Qud。所以不會走散，只有留下的才會不在身邊 | Q `ZoneManager.ProcessGoToPartyLeader`、`JoinPartyLeaderCommand`、`Brain.GoToPartyLeader` |
| [x] 你在世界地圖上 | 手下留在原本那一區，那一區照常跑；下來時移到你旁邊 | 同上 | Qud | Q `Brain.HandleEvent(GetZoneSuspendabilityEvent)`、`Brain.GoToPartyLeader` |
| [x] 休息到同伴也回滿 | 自己滿了以後，再等兩個區寬以內的手下都滿；不會自然回血的不等。沒有預設鍵 | 在酒店、迷宮休息時全隊一起回復 | Qud | Q `ActionManager`（`r+`）、`Commands.xml` 的 `CmdWaitUntilPartyHealed`；L `h0402.html`「休息」 |

## 3. 指令

按 Ctrl＋C 列出兩個區寬以內的同伴，選一個開動作選單（Qud 的 `CmdCompanions`）；右鍵、查看也開得到。字母照 `InventoryActions.xml`。第三之書只能下整場戰鬥的方針（`h0807.html`），指令都照 Qud。

聽得到才能下令：聲音傳 20 格，隔著牆每一格少 10（`GameObject.CheckCompanionDirection`、`Zone.FastFloodAudibilityAny`）。改名與給東西不用聽得到。

| 項目 | 怎麼做 | 花多少 | 出處（`GameObject.HandleInventoryActionEvent`） |
|---|---|---|---|
| [x] A 攻擊 | 選看得到的一格，放下手上的事去打那裡的生物；不敵對的也打 | 100 | `CompanionAttackTarget`、`Kill.Directed` |
| [x] E 只防守／主動攻擊 | 只防守時不自己找目標，被打才還手 | 100 | `CompanionToggleEngagement`、`Brain.CanAcquireTarget` |
| [x] S 留下 | 留在原地，不跟、不換區；照樣會打敵人 | 100 | `CompanionStay`、`Brain.Stay` |
| [x] C 跟上 | 留下的時候才有 | 100 | `CompanionCome` |
| [x] M 走到 | 選一格探索過的，走過去，途中不打；最多走 100 步。留下的走到新的地方留下 | 100 | `CompanionMoveTo` |
| [x] F 跟隨距離 | 近 1、中 5、遠 9 | 100 | `CompanionChangeFollowDistance` |
| [x] G 給東西 | 要在旁邊；開交易畫面，兩邊都不用錢，拿得回來；換好之後他自己換上比較好的裝備 | 1000 | `CompanionGiveItems`、`TradeUI`、`Brain.PerformReequip` |
| [x] R 改名 | 本來就有名字的不肯改；改過的可以再改 | 1000 | `HandleRename` |
| [x] D 解散 | 見上一節 | 100 | `Proselytized` |

沒做的：可以用哪些能力（還沒有能力）、別飛（還沒有會飛的）、改名時隨機取名（有名字的都不肯改，沒有名字的還沒有種族可以取）。

自己換裝備時怎麼比（`Brain.PreciseWeaponScore`、`PreciseArmorScore`、`PreciseShieldScore`）照 Qud 的算式，只留我們有的數值。Qud 沒有盾牌技能的不拿盾；我們沒有技能，誰拿盾都擋得了，所以會拿。

## 4. 一起打

| 項目 | Qud | 第三之書 | 採用 | 出處 |
|---|---|---|---|---|
| [x] 同伴把誰當敵人 | 照你的看法：正在打你或你的手下的算敵人，其他看那一派對你的好感 | 整隊同一邊 | Qud | Q `Brain.GetFeeling` |
| [x] 別人怎麼看同伴 | 跟看你一樣 | 整隊同一邊 | Qud | 同上 |
| [x] 先打誰 | 沒有目標時先去打你的目標（看得到才打），再自己找 | — | Qud | Q `Bored.TakeActionWithPartyLeader` |
| [x] 你取消目標 | 從動作選單取消時，手下也不打那一個了 | — | Qud | Q `GameObject.HandleInventoryActionEvent`（`Untarget`） |
| [x] 不誤傷 | 射箭、投擲的路上有自己人就不射；同隊的打到彼此不記恨 | 被魅惑才會打同伴（`h0304.html`） | Qud。你打到同伴也不會翻臉 | Q `Kill`、`Brain.HandleEvent(TookDamageEvent)` 的 `InSamePartyAs` |
| [x] 經驗 | 你得到經驗時，同一區 10 格內的手下得同樣多（各自照等級差打折）；手下打倒的，經驗也給你，不再分給其他手下 | 戰利品與報酬全隊平分 | Qud。我們的報酬是挑一樣東西，沒辦法平分 | Q `Experience.HandleEvent(AwardXPEvent)`；L `h0208.html` |
| [x] 升級 | 跟玩家同一張表：生命 1d4＋堅韌修正，每 6 級每項屬性 +1 | — | Qud。屬性點不給，同伴不會自己花 | Q `Leveler.LevelUp` |
| [x] 同伴打倒的算誰的 | 有名的人物死在手下手裡，一樣扣你的聲望 | 委託由整隊完成 | 任務數量、傳聞、聲望都算你的 | Q `GivesRep`；L `h0601.html` |
| [x] 同伴死亡 | 跳視窗：你的同伴某某死了，後面寫死因 | 死去的同伴可以在寺院復活 | Qud。我們沒有寺院 | Q `GameObject` 的 `Destroy`；L `h0604.html` |

## 5. 說話

第三之書：選一件事問同伴，每種委託各有好幾句，照性格分成反對、贊成、無所謂（`h0402.html`「談話」、`h0601.html`「聽取意見」、`Lde3.exe` 0x22C334 起）；丟下同伴的屍體，其他人會說話（0x2204D0 起）。Qud 的同伴照原本的對話說話，沒有反應。

採用第三之書：照我們的三種脾氣（熱心、怕事、不在乎）。台詞在 `design/dialogue.md` 第 11 節（提議）。

- [x] 問他委託的事；接下委託時，在旁邊的說一句
- [x] 同伴死了、做完委託、清掉據點、打倒大傢伙、帶走遺物時，旁邊的說一句
- [x] 受傷時的話、答應入隊、不肯入隊、離隊

一次只有離你最近的一個說話，要在同一區 10 格以內（跟分經驗同一個範圍），免得洗掉訊息。

## 6. 存檔

- [x] 同伴的狀態記在他身上的零件 `Companion`，跟著物件一起存；沒有這個零件的舊存檔就是沒有同伴，格式版本不用加。
