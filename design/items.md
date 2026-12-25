# 物品對照表：Qud 的裝備在我們這裡是什麼

規則（使用者定）：
- Qud 的物品本身符合奇幻的，照 Qud 留用。
- 科幻的、只有 Qud 那個世界才有的，從紫色晶石與 DF 找同部位、同用途、同一階的替換：名稱與是什麼東西照替換來的，數值照原本那件 Qud 物品。
- 兩邊都找不到對應的才不做。留用的也用 DF 的叫法取名（例如 Furs 叫毛皮外套）。

怎麼讀：
- 範圍是 Qud 掉落表 `Armor`、`Melee Weapons`、`Missile`、`Ammo` 的第 1～5 階。我們的裝備只到第 5 階，所以 5R 裡第 6、7 階的不列。
- 階是那件東西在 Qud 的階級（`Tier`）。金屬一階一種：銅、青銅、鐵、鋼、精金。
- 出處縮寫：Q＝Qud 的 `ObjectBlueprints/Items.xml`（物件名就是「Qud 原物件」那一欄）；DF＝`data/vanilla/vanilla_items/objects/` 的檔名；紫＝紫色晶石 `exe_strings.txt` 的護甲表（74319 行起是武器、234628 行起是護甲），後面是英文名與它的階。
- 名字裡的職業、款式照紫色晶石的意思直譯，不用它的地名、人名。

## 替換掉的（全部）

| 部位 | 階 | Qud 原物件 | 換成 | 出處 | 為什麼 |
|---|---|---|---|---|---|
| 身體 | 1 | Cloth Overalls | 亞麻襯衫 | 紫 Linen Shirt T1 | 連身工作服是現代的樣子 |
| 臉 | 1 | Issachari Sun Veil | 面紗 | DF item_helm：face veil | Qud 的部族 |
| 手臂 | 1 | Bracelet1～3 | 玻璃珠手環 | DF 的飾品 bracelet | 珠子是從 Qud 的廢料海撈的；三件只差顏色，合成一件 |
| 頭 | 2 | Knollworm Skull | 骨盔 | DF item_helm：helm（BARRED，骨製） | Qud 的生物 |
| 背 | 2 | Issachari Banner | 旅行披風 | 紫 Travelling Cloak T2 | Qud 的部族；聲望沒有做 |
| 腳 | 2 | Sandals of the River-Wives | 涼鞋 | DF item_shoes：sandal | Qud 的人群 |
| 背 | 3 | Nylon Bodypack | 皮背包 | DF 的 backpack | 尼龍 |
| 頭 | 3 | Elastyne Skull Cap | 襯墊頭罩 | 紫 Padded Coif T3 | 科幻的彈性布 |
| 身體 | 3 | Elastyne Skin Suit | 襯墊緊身衣 | 紫 Padded Doublet T3 | 同上 |
| 腳 | 3 | Elastyne Slippers | 馬靴 | 紫 Riding Boots T3 | 同上；兩邊都是走得快的輕鞋 |
| 雙手 | 3 | Elastyne Gloves | 馴鷹手套 | 紫 Falconeer Gloves T3 | 同上 |
| 雙手 | 3 | Ulnar Stimulators | 術士護腕 | 紫 Sorcerer Bracers T3 | 通電的；換過來不用充電，一直有效 |
| 頭 | 3 | Electric Snail Shell | 殼盔 | DF item_helm：helm（SCALED，殼製） | Qud 的生物 |
| 臉 | 3 | Mirrorshades | 鐵面具 | DF item_helm：mask（METAL） | 墨鏡；1% 反光、挨打 1% 壞掉沒有做 |
| 身體 | 4 | Rubber Suit | 雷術師長袍 | 紫 Electromancer Mantle T4 | 橡膠；兩邊都擋電 |
| 身體 | 4 | Plastifer Jerkin | 戰法師長袍 | 紫 Battlemage Mantle T4 | 塑膠泡棉 |
| 頭 | 4 | Plastifer Bonnet | 戰法師兜帽 | 紫 Battlemage Cowl T4 | 同上 |
| 雙手 | 4 | Plastifer Gloves | 戰法師手套 | 紫 Battlemage Gloves T4 | 同上 |
| 腳 | 4 | Plastifer Sneakers | 戰法師靴 | 紫 Battlemage Boots T4 | 同上 |
| 身體 | 4 | Flexivest | 決鬥者緊身衣 | 紫 Duelist Doublet T4 | 塑膠 |
| 腳 | 4 | Spring Boots | 決鬥者靴 | 紫 Duelist Boots T4 | 機關彈簧靴；穿 100 回合後衝刺變三倍沒有做 |
| 腳 | 4 | Yeshyrskin Slippers | 絲鞋 | DF item_shoes：shoe（SOFT，絲製） | Qud 的生物 |
| 背 | 5 | Quartzfur Cloak | 宮廷法師披風 | 紫 Court Wizard Cape T5 | Qud 的生物；彈回 5% 傷害照做 |
| 雙手 | 5 | Quartzfur Gloves | 宮廷法師手套 | 紫 Court Wizard Gloves T5 | 同上 |
| 頭 | 5 | Quartzfur Hat | 宮廷法師頭環 | 紫 Court Wizard Circlet T5 | 同上 |
| 短刃 | 4 | Gaslight Dagger | 鋼彎匕首 | 紫 Jambiya T4 | 光束武器；數值照有電的時候，不吃力量。發光沒有做 |
| 長刃 | 4 | Gaslight Sword | 鋼軍刀 | 紫 Elven Saber T4 | 同上 |
| 長刃 | 3 | SalthopperMandible | 鐵彎刀 | DF item_weapon：scimitar | Qud 的生物 |
| 弓 | 5 | Turbow | 古長弓 | 紫 Relict Longbow T5 | 裝馬達的弓；換過來不用充電 |
| 金屬武器、護甲、盾、箭 | 1～5 | bronze、steel、carbide、folded carbide、fullerite 各件 | 銅、青銅、鐵、鋼、精金 | DF 的矮人金屬 | 先前定的，逐件對照在 `batch4-gear.md` 第 2 節 |

## 照 Qud 留用的

| 部位 | 階 | Qud 原物件 | 我們的名字 | 名字的出處 | 附註 |
|---|---|---|---|---|---|
| 身體 | 1 | Woven Tunic | 布束腰外衣 | DF item_armor：tunic | |
| 身體 | 1 | Cloth Robe | 布長袍 | DF item_armor：robe | |
| 身體 | 1 | Black Robes | 羊毛長袍 | DF item_armor：robe | |
| 身體 | 1 | Furs | 毛皮外套 | DF item_armor：coat | |
| 身體 | 1 | Leather Armor | 皮甲 | DF item_armor：armor | 先前做的 |
| 身體 | 1 | Studded Leather Armor | 鑲釘皮甲 | 直譯 | |
| 身體 | 1 | Bark Armor | 樹皮甲 | 直譯 | |
| 身體 | 1 | Leather Apron | 皮圍裙 | 直譯 | |
| 身體 | 1 | Pocketed Vest | 布背心 | DF item_armor：vest | |
| 頭 | 1 | Leather Cap | 皮帽 | DF item_helm：cap | 先前做的 |
| 頭 | 1 | Wide-brimmed Hat | 寬邊帽 | 直譯；紫 Broad Brim Hat T1 也有 | |
| 背 | 1 | Worn Burnoose | 羊毛披風 | DF item_armor：cloak | |
| 背 | 1 | Quilted Shawl | 羊毛披肩 | DF item_armor：cape | |
| 背 | 2 | Leather Cloak | 皮披風 | DF item_armor：cloak | 先前做的 |
| 雙手 | 1 | Boar-skin gloves | 皮手套 | DF item_gloves：glove | 先前做的 |
| 腳 | 1 | Leather Moccasins | 鹿皮軟鞋 | 直譯 | 沒有護甲值，Qud 就是這樣 |
| 腳 | 1 | Croccasins | 鱷皮鞋 | DF 的皮革照動物取名、shoe | 聲望沒有做 |
| 腳 | 2 | Leather Boots | 皮靴 | DF item_shoes：boot | 先前做的 |
| 盾 | 1、2 | Wooden Buckler、Iron Buckler | 木盾、銅圓盾 | DF item_shield | 先前做的 |
| 盾 | 2 | EyelessCrabShell | 蟹殼盾 | 直譯 | Qud 拿在手上，我們的盾都綁手臂 |
| 背 | 3 | Ape Fur Cloak | 猿皮披風 | DF 的皮革照動物取名 | 聲望沒有做，下兩件一樣 |
| 頭 | 3 | Ape Fur Hat | 猿皮帽 | 同上 | |
| 雙手 | 3 | Ape Fur Gloves | 猿皮手套 | 同上 | |
| 頭 | 3 | Square Cap | 絲帽 | DF item_helm：cap（絲製） | |
| 頭 | 3 | Miner's Helmet | 礦工盔 | 直譯 | 照亮 6 格 |
| 手臂 | 3 | Snakeskin Armlet | 蛇皮臂環 | 直譯 | |
| 身邊 | 3 | Light-Obfuscating Lens | 遮光鏡片 | 直譯 | 部位「身邊」就是 Qud 的 Floating Nearby |
| 背 | 4 | Molly Netting | 繩編背網 | 照它的說明 | |
| 手臂 | 4 | Homoelectric Wrist Warmer | 毛線護腕 | 直譯，拿掉靜電 | |
| 背 | 4 | Ironweave Cloak | 鋼織披風 | DF item_armor：cloak | 第 4 階的金屬是鋼 |
| 腳 | 4 | Grease Boots | 塗油鋼靴 | 直譯 | 穿著不會卡住 |
| 棍 | 1 | Staff | 木杖 | 直譯 | |
| 斧 | 1 | Hand Axe | 銅手斧 | 直譯；紫的武器表有整類手斧 | |
| 棍 | 1 | Mace2 | 銅釘頭錘 | DF item_weapon：mace | 傷害固定 2 |
| 棍 | 1 | Club | 棍棒 | 直譯 | 先前做的 |
| 弓、箭 | 1～3 | Short Bow、Compound Bow、Wooden Arrow | 短弓、複合弓、木箭 | 直譯 | 先前做的 |

## 沒做的

| 部位 | 階 | Qud 原物件 | 缺什麼 |
|---|---|---|---|
| 頭 | 1 | Witchwood Wreath | 沒有數值，用途是拆成藥材；紫色晶石與 DF 沒有這種帽子 |
| 臉 | 3 | Vinewood Sap Mask、Gas Mask | 擋毒氣；我們沒有毒氣（紫色晶石有 Plague Doctor Mask，等有毒氣再換） |
| 臉 | 2、3 | Goggles、Spectacles | 擋閃光、治近視；我們沒有這兩種狀態 |
| 手臂 | 1 | Blood-stained neck-ring | 只加聲望 |
| 手臂 | 2 | Compass Bracelet | 減少迷路；我們不會迷路 |
| 雙手 | 3 | Spiked Gauntlets | 空手打會流血；其他數值跟鐵護手一樣 |
| 背、頭、身體 | 3、4 | Grassy Yurtmat、Leafy Helm、Leafy Vest | 在草叢裡隱蔽 |
| 背 | 3 | Portable Beehive | 自己產蜂蜜；沒有蜂蜜 |
| 身體 | 4 | Recycling Suit | 自己產水 |
| 頭 | 3 | Fork-Horned Helmet 3、4 | 用角頂人的另一下攻擊 |
| 頭 | 3 | Headlamp | 頭燈；紫色晶石與 DF 沒有會發光的帽子，礦工盔已經有光 |
| 身體 | 4 | Plastifer Chem Vest | 用藥不花時間；其他數值跟戰法師長袍一樣 |
| 頭、背、腳、手臂 | 4、5 | Ganglionic Teleprojector、Helping Hands、Gyrocopter Backpack、Step Sowers、Slip Ring、Force Bracelet | 控制別人、多兩隻手、飛、走過長出植物、滑脫、力場；兩邊都沒有同用途的 |
| 手臂 | 3、4 | Wrist Fan、Wristcalc、Precinct Navigator | 吹散毒氣、計算、導航；同上 |
| 短刃、斧 | 2 | Steel Kukri、Steel Utility Knife、Steel Butcher Knife、Steel Vinereaper、Desert Kris | 數值跟匕首、戰斧一樣，做了只是同一把換名字 |
| 棍、長刃、短刃、斧 | 1、2 | Wrench、Pestle、Warhammer2、iron 各件 | 工具；iron 是 Qud 夾在兩階中間的，我們一階一種金屬 |
| 短刃 | 4 | ArmDagger4 | 裝在手臂上的武器，要讓手臂也能攻擊 |
| 各種雙手武器 | 1～5 | Two-Handed Sword、…th、Maghammer | 先前定的，除了長矛不做雙手武器 |
| 遠程 | 1～5 | 手槍、步槍、霰彈槍、雷射、榴彈與它們的子彈、電池，Electrobow | 換成弩最合適，要新的彈藥與好幾種射法，等使用者決定 |
| 箭 | 2 | Boomrose Arrow | 會爆炸的箭 |
