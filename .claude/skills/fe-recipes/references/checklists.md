# 檢查表

每一張都是「改這個的時候，別忘了這些」。用不到的項目跳過，不用為了打勾而做。

## 加一種區域（例如市集）

生成：

- [ ] 判斷「這一區是不是」寫成 `ZoneManager` 的一個方法，先用便宜的條件擋掉。
- [ ] `ZoneBuilder.Surface` 開頭分流到自己的 Builder；地下的在 `ZoneBuilder.Cave`。
- [ ] `PlaceName`：右上角與訊息裡叫什麼。
- [ ] `HasStairsDown`：有沒有往下的樓梯。地表與地下兩層看同一個答案，答案變了，舊存檔會上不來。
- [ ] `ZoneManager.GetZone` 之後放的東西：`Provisions`（水井、水池、營火）、`PlantBuilder.PlaceBank`。
- [ ] 世界的路穿過這一區時，`RoadShape.Mouths` 要接得上。
- [ ] 人與東西是誰的：設 `Zone.Home`，主人就是中間那個聚落。

別的系統會不會找到這裡來：

- [ ] `git grep -n -E "IsVillage\(|Zone\.WX, Zone\.WY|Neighbors8"` 每一處都看：把「這一區」當成村莊、或從隔壁區隨便挑一區的，遇到新區域對不對。
- [ ] 任務：`OfferQuest` 會在隔壁區放怪；找東西、找地點的任務會不會挑到這裡。
- [ ] 對話：打聽、問路、介紹附近，說的話跟所在的地方合不合。
- [ ] 世界地圖、日誌、聲望頁要不要列。

收尾：

- [ ] 存檔：見下面「改存檔」。
- [ ] 測試：哪些區是、哪些不是；每個人、門、箱子走得到；攤商這種站著的人上下左右沒被家具圍死；同種子一樣；存讀檔一樣。
- [ ] `tools/Measure` 加一項，量 25 個世界。

## 加一種生物

- [ ] 藍圖 `data/blueprints/`（`Creatures.xml`、`Wildlife*.xml`、`Oozes.xml`）：字與顏色照 DF raws，數值照 Qud，註解寫出處。
- [ ] 出現在哪：`data/populations/Creatures.xml`；洞穴零星的在 `CaveGlobals.xml`；成窩的另開一張表。
- [ ] 派系與好惡：`data/factions/`。
- [ ] 新能力寫成零件，放在它那一枝的資料夾（打中附帶的效果在 `src/Engine/Combat/`，狀態在 `Conditions/`）。Qud 那一隻有、這隻生物說不通的能力不拿。
- [ ] 尋路、閒晃、逃跑要不要避開牠或牠放出來的東西：`Zone.NavWeight`。
- [ ] 屍體、掉落、割得到什麼。
- [ ] 名字有出處；來源是外部素材就補 `CREDITS.md`。

## 加一種村民行業

- [ ] 藍圖 `data/blueprints/Village.xml`，貨與身上帶的 `data/populations/Village.xml`。
- [ ] `VillageTrades`：哪些村有、機率、屋裡擺什麼，用新的亂數編號。
- [ ] `ShopKind` 加一列：賣什麼、說哪幾句、是不是做東西的人。台詞在 `data/dialogue/Villagers.xml`；新台詞先給使用者看。
- [ ] 其他村民的位置會跟著變：`CardEffectTests`、`VillageTradeTests` 可能要換種子。

## 加一種任務

- [ ] `QuestKind` 加在最後（存檔記的是第幾個），`DeedKind` 也加同名的一個，並放進 `GameState.IsChore`。
- [ ] `src/Engine/Quests/Kinds/` 寫一個檔，放進 `QuestType.All`：誰託、什麼時候託、接下做什麼、怎樣算進度、報酬、說哪幾句都在這個檔。送東西的從 `DeliveryQuest` 接。共用的流程、世界地圖的 `!`、任務頁不用動。
- [ ] 台詞放在 `data/dialogue/`：開口、答應、做到一半、做完、有誰需要幫忙、同伴的感想、村民傳的話。每一句的編號照旁邊那幾種。
- [ ] 目的地挑得到、走得到、不會落在村莊或市集裡。
- [ ] 完成的條件：先做完再接、東西丟掉再撿、同伴打倒的算不算。

## 改存檔

- [ ] 形狀變了就加 `SaveGame.FormatVersion`，上面的註解寫一行「第 N 版起……更舊的……」。
- [ ] 已經生成過的區不會重生。新規則跟它對不上的（樓梯、名字）要記下來；世界整個接不上就提高 `OldestReadable`，更舊的存檔會寫「版本太舊」。
- [ ] 刪掉藍圖或零件：還讀得進來的存檔裡會有，`SaveGame.ReadObject` 讀到會出錯。要嘛在那裡換掉，要嘛提高 `OldestReadable`。拿掉的只是零件的屬性，讀到會自己略過。
- [ ] 測試：存一份、把版本號改舊、拿掉新欄位、讀回來，再存再讀一次。

## 改介面

- [ ] 設計照 `dev-workflow.md` 的四層看：看得懂、步數少、資訊近、按錯救得回來。
- [ ] 滑鼠與鍵盤都走得到；同一個鍵在哪裡都是同一個意思。
- [ ] 遊戲裡不放教學文字。
- [ ] `play.py` 截圖，從玩家的角度看。
