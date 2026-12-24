# 第 4 批：附加特性、深處裝備、遺物、書（實作規格草稿）

> 草稿，還沒開工。Qud 沒有的不做、不自己補（使用者定）；換成奇幻的名字要他核可。檔案行號是 2026-12-23 的。提到的 `data/*.json` 在分支 `v0.1-combat`。

名稱一律「（提議）」，使用者定案前不算數，清單在最後。
出處縮寫：Mods＝Qud `Mods.xml`；MF＝`ModificationFactory`；RG＝`RelicGenerator`；PT＝`PopulationTables.xml`；IT＝`ObjectBlueprints`。反編譯與抽出的數字在同一資料夾。

## 1. 附加特性（D7-10）

規則
- 有 `Mods` 標籤的東西擲 3 次，每次 3%，最多 3 個。（MF.ApplyModifications）
- 稀有度權重 C：U：R：R2：R3＝100000：40000：10500：1500：150。先抽稀有度，再從該級可用的特性均抽；該級沒有可用的＝落空；抽到已有的＝落空。（MF；所列特性沒寫 NativeTier，同級等權）
- 特性等級＝物品藍圖的 `Tier`（夾 1～8），10% −1、10% ＋1。不是區域階級。（MF.fuzzTier）
- 價值＝原價×各特性倍率，相乘。（Mods 的 Value）
- 名字：前綴接在本名前，多個用頓號、最後一個「的」，例「銳利、配重的鋼長劍」。固定照下表順序。（中文接法，提議）
- 建立物件時就擲，開局裝備也一樣。（MF）測試要固定亂數。
- 遺物不擲。（RG.GenerateBaseRelic 設 Mods=None）

| Id | 中文（提議） | Qud 原名 | 級 | 價 | 效果 | 適用（Mods 標籤） | 出處 |
|---|---|---|---|---|---|---|---|
| sharp | 銳利 | sharp | C | 1.1 | 穿透 +1（近戰 PenBonus；匕首投擲 Penetration 也 +1） | Blade（匕首、劍、斧） | ModSharp |
| masterwork | 精工 | masterwork | U | 1.2 | 暴擊率 5%→10% | Weapon、Missile | ModMasterwork（Bonus=1，顯示 5×1+5） |
| counterweighted | 配重 | counterweighted | C | 1.1 | 命中 +⌈(等級+1)/3⌉（1～2 級 +1，3～5 級 +2） | Weapon | ModCounterweighted |
| reinforced | 強化 | reinforced | U | 1.2 | 護甲值 +1 | Body | ModReinforced |
| visored | 面甲 | visored | C | 1.1 | 閃避 +1；MinTier 2 | Helmet | Mods、ModVisored |
| sixfingered | 靈巧 | six-fingered | R | 1.3 | 敏捷 +1；MinTier 3 | Glove | Mods、ModSixFingered |
| wooly | 絨毛 | wooly | U | 1.2 | 抗熱、抗寒：身體 +10，其他部位 +5 | Glove、Head、Helmet、Body、Cloak、Boot | ModWooly |
| lanterned | 嵌燈 | lanterned | U | 1.2 | 穿著發光，半徑＝等級+1 | Helmet | ModLanterned |
| slender | 輕巧 | slender | C | 1.1 | 重量 ×0.5 | Common | ModSlender |
| willowy | 羽輕 | willowy | R | 1.3 | 重量 ×0.25 | Common | ModWillowy |
| sturdy | 堅固 | sturdy | C | 1.1 | 生命 +25%、不會壞（打到 0 照舊消失） | Common | ModSturdy |
| engraved | 雕紋 | engraved | C | 2 | 只加價與一行描述 | Common | Mods（歷史圖案不做） |
| jewel | 鑲寶石 | jewel-encrusted | R | 5 | 只加價 | Common | Mods（水商聲望不做） |

- 重量保留小數，整疊加總後才捨去。（Physics.GetWeight）FE 的重量現在是 int，要改。
- 現有藍圖補 `Tier` 與 `Mods`（IT 的 Tier、Mods 標籤）：

| 藍圖 | Tier | Mods |
|---|---|---|
| Club | 1（Qud 0，夾 1） | Weapon,Common |
| BronzeDagger、BronzeLongSword | 1 | Blade,Weapon,Common |
| IronLongSword | 1 | Blade,Weapon,Common |
| ShortBow | 1 | Missile,Common |
| CompoundBow | 3 | Missile,Common |
| WoodenShield | 1 | Shield,Common |
| LeatherArmor | 1 | Body,Common |
| LeatherCap | 1 | Head,Common |
| LeatherGloves | 1 | Glove,Common |
| LeatherBoots | 2 | Boot,Common |

不做：flaming（Qud 要裝電池才會燒，FE 沒有電池）、serrated（斷肢 D6-3 未做）、lacquered（生鏽 D7-4 未做）、freezing／electrified（冷熱、電擊沒接）、spring-loaded（移動消耗要另接）、padded、聲望類。

## 2. 深處的裝備

規則
- 材質：Qud steel→鋼、carbide→百鍊鋼（提議）、folded carbide→秘銀（提議）、fullerite→精金（提議）。護甲的 steel 在 Qud 是第 3 階，照舊放第 3 階。（IT）
- 傷害骰改寫成 Min～Max：1d3+1→2～4、1d4+1→2～5 等。戰鎚是兩顆骰（2d2／2d3／2d4／2d4+1），`MeleeWeapon` 要先能吃骰式；下面藍圖只寫了上下限，開工時改掉。
- 掉落鏈：`X N`＝95% NC＋5% NR，NC 以權重 1 串到 (N+1)C。（PT 的 Melee Weapons、Armor、Ammo）
- 階級 6～8 沒有表，`Populations.Create` 自動退到 5。（Populations.cs:54）
- 地表照地形階級，第 16 層起 2＋(層−16)÷5。（ZoneManager.cs:50，現有）

| 階 | 近戰（傷害／力量上限／重／價） | 箭（傷害／力量穿透） | 身體甲（AV/DV/重） | 其他護甲與盾（AV/DV） |
|---|---|---|---|---|
| 2 | 鋼匕首 1～4、長劍 1～6、戰斧 2～4、戰鎚 2～4／3 | 鐵箭 2～4／3（現有） | 鱗甲 3/−2/15、鎖子甲 3/−1/35 | 皮靴 1/0、皮披風 0/+1、鐵圓盾 2/−3 |
| 3 | 百鍊鋼 1～6、1～8、2～5、2～6／4 | 百鍊鋼箭 2～5／4 | 鋼板甲 4/−4/60、鎖子甲 | 鋼盔 2/−3、鎖子與鋼手套／靴 2/−3、鋼圓盾 2/−1 |
| 4 | 秘銀 1～8、1～10、2～7、2～8／5 | 秘銀箭 3～6／5 | 秘銀板甲 5/−5/45 | 秘銀護手、靴 3/−5、秘銀絲披風 1/0、鋼盾 3/−2 |
| 5 | 精金 1～10、1～12、2～9、3～9／6 | 精金箭 4～7／6 | 精金板甲 6/−6/160、精金鱗甲 4/−3/90 | 精金盔 3/−4、護手 3/−3、靴 3/−4、盾 5/−4 |

第 1 階另加青銅戰斧 1～2（權重 20）、鐵戰斧 2～3（權重 10）。秘銀絲披風照 Qud 放 4R。

弓：Qud 非科幻的只有短弓、複合弓（IT）。去掉火器後，`Missile 1` 是短弓 15、往下一階 5，`Missile 2`、`Missile 3` 只剩複合弓，第 4 階起沒有弓。（PT）
不做：雙手武器（Hand 格不支援佔兩格）、長槍（Qud 沒有長柄類）、重弩。

### 藍圖草稿（建議新檔 `data/blueprints/Items2.xml`，外包 `<objects>`）
```xml
<object Name="BronzeBattleAxe" Inherits="Equipment"><part Name="Render" DisplayName="青銅戰斧" RenderString="\" Color="Brown" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="劈" MinDamage="1" MaxDamage="2" MaxStrengthBonus="1" /><part Name="Commerce" Value="3" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="1" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>長柄上裝著一片青銅斧刃。</description></object>
<object Name="IronBattleAxe" Inherits="Equipment"><part Name="Render" DisplayName="鐵戰斧" RenderString="\" Color="LightGray" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="劈" MinDamage="2" MaxDamage="3" MaxStrengthBonus="2" /><part Name="Commerce" Value="13" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>鐵打的戰斧，比青銅的沉手。</description></object>
<object Name="SteelDagger" Inherits="Equipment"><part Name="Render" DisplayName="鋼匕首" RenderString="\" Color="White" /><part Name="Physics" Weight="1" /><part Name="MeleeWeapon" Verb="刺" MinDamage="1" MaxDamage="4" MaxStrengthBonus="3" /><part Name="ThrownWeapon" MinDamage="1" MaxDamage="4" Penetration="1" /><part Name="Commerce" Value="20" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>鋼打的短刃。</description></object>
<object Name="SteelLongSword" Inherits="Equipment"><part Name="Render" DisplayName="鋼長劍" RenderString="\" Color="White" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="砍" MinDamage="1" MaxDamage="6" MaxStrengthBonus="3" /><part Name="Commerce" Value="30" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>鋼打的長劍。</description></object>
<object Name="SteelBattleAxe" Inherits="Equipment"><part Name="Render" DisplayName="鋼戰斧" RenderString="\" Color="White" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="劈" MinDamage="2" MaxDamage="4" MaxStrengthBonus="3" /><part Name="Commerce" Value="25" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>鋼打的戰斧。</description></object>
<object Name="SteelWarHammer" Inherits="Equipment"><part Name="Render" DisplayName="鋼戰鎚" RenderString="\" Color="White" /><part Name="Physics" Weight="4" /><part Name="MeleeWeapon" Verb="敲" MinDamage="2" MaxDamage="4" MaxStrengthBonus="3" /><part Name="Commerce" Value="20" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Weapon,Common" /><tag Name="Blunt" /><description>鋼打的戰鎚。</description></object>
<object Name="TemperedDagger" Inherits="Equipment"><part Name="Render" DisplayName="百鍊鋼匕首" RenderString="\" Color="LightGray" /><part Name="Physics" Weight="1" /><part Name="MeleeWeapon" Verb="刺" MinDamage="1" MaxDamage="6" MaxStrengthBonus="4" /><part Name="ThrownWeapon" MinDamage="1" MaxDamage="6" Penetration="1" /><part Name="Commerce" Value="40" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>百鍊鋼打的短刃。</description></object>
<object Name="TemperedLongSword" Inherits="Equipment"><part Name="Render" DisplayName="百鍊鋼長劍" RenderString="\" Color="LightGray" /><part Name="Physics" Weight="6" /><part Name="MeleeWeapon" Verb="砍" MinDamage="1" MaxDamage="8" MaxStrengthBonus="4" /><part Name="Commerce" Value="55" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>百鍊鋼打的長劍。</description></object>
<object Name="TemperedBattleAxe" Inherits="Equipment"><part Name="Render" DisplayName="百鍊鋼戰斧" RenderString="\" Color="LightGray" /><part Name="Physics" Weight="6" /><part Name="MeleeWeapon" Verb="劈" MinDamage="2" MaxDamage="5" MaxStrengthBonus="4" /><part Name="Commerce" Value="55" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>百鍊鋼打的戰斧。</description></object>
<object Name="TemperedWarHammer" Inherits="Equipment"><part Name="Render" DisplayName="百鍊鋼戰鎚" RenderString="\" Color="LightGray" /><part Name="Physics" Weight="6" /><part Name="MeleeWeapon" Verb="敲" MinDamage="2" MaxDamage="6" MaxStrengthBonus="4" /><part Name="Commerce" Value="40" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Weapon,Common" /><tag Name="Blunt" /><description>百鍊鋼打的戰鎚。</description></object>
<object Name="MithrilDagger" Inherits="Equipment"><part Name="Render" DisplayName="秘銀匕首" RenderString="\" Color="LightCyan" /><part Name="Physics" Weight="1" /><part Name="MeleeWeapon" Verb="刺" MinDamage="1" MaxDamage="8" MaxStrengthBonus="5" /><part Name="ThrownWeapon" MinDamage="1" MaxDamage="8" Penetration="1" /><part Name="Commerce" Value="75" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>秘銀打的短刃。</description></object>
<object Name="MithrilLongSword" Inherits="Equipment"><part Name="Render" DisplayName="秘銀長劍" RenderString="\" Color="LightCyan" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="砍" MinDamage="1" MaxDamage="10" MaxStrengthBonus="5" /><part Name="Commerce" Value="95" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>秘銀打的長劍。</description></object>
<object Name="MithrilBattleAxe" Inherits="Equipment"><part Name="Render" DisplayName="秘銀戰斧" RenderString="\" Color="LightCyan" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="劈" MinDamage="2" MaxDamage="7" MaxStrengthBonus="5" /><part Name="Commerce" Value="95" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>秘銀打的戰斧。</description></object>
<object Name="MithrilWarHammer" Inherits="Equipment"><part Name="Render" DisplayName="秘銀戰鎚" RenderString="\" Color="LightCyan" /><part Name="Physics" Weight="5" /><part Name="MeleeWeapon" Verb="敲" MinDamage="2" MaxDamage="8" MaxStrengthBonus="5" /><part Name="Commerce" Value="80" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Weapon,Common" /><tag Name="Blunt" /><description>秘銀打的戰鎚。</description></object>
<object Name="AdamantDagger" Inherits="Equipment"><part Name="Render" DisplayName="精金匕首" RenderString="\" Color="Yellow" /><part Name="Physics" Weight="2" /><part Name="MeleeWeapon" Verb="刺" MinDamage="1" MaxDamage="10" MaxStrengthBonus="6" /><part Name="ThrownWeapon" MinDamage="1" MaxDamage="10" Penetration="1" /><part Name="Commerce" Value="150" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>精金打的短刃。</description></object>
<object Name="AdamantLongSword" Inherits="Equipment"><part Name="Render" DisplayName="精金長劍" RenderString="\" Color="Yellow" /><part Name="Physics" Weight="9" /><part Name="MeleeWeapon" Verb="砍" MinDamage="1" MaxDamage="12" MaxStrengthBonus="6" /><part Name="Commerce" Value="195" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>精金打的長劍。</description></object>
<object Name="AdamantBattleAxe" Inherits="Equipment"><part Name="Render" DisplayName="精金戰斧" RenderString="\" Color="Yellow" /><part Name="Physics" Weight="9" /><part Name="MeleeWeapon" Verb="劈" MinDamage="2" MaxDamage="9" MaxStrengthBonus="6" /><part Name="Commerce" Value="185" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Blade,Weapon,Common" /><description>精金打的戰斧。</description></object>
<object Name="AdamantWarHammer" Inherits="Equipment"><part Name="Render" DisplayName="精金戰鎚" RenderString="\" Color="Yellow" /><part Name="Physics" Weight="9" /><part Name="MeleeWeapon" Verb="敲" MinDamage="3" MaxDamage="9" MaxStrengthBonus="6" /><part Name="Commerce" Value="160" /><tag Name="Category" Value="近戰武器" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Weapon,Common" /><tag Name="Blunt" /><description>精金打的戰鎚。</description></object>
<object Name="TemperedArrow" Inherits="Equipment"><part Name="Render" DisplayName="百鍊鋼箭" RenderString="/" Color="LightGray" /><part Name="Physics" Weight="0" /><part Name="Ammo" Kind="Arrow" BasePenetration="0" StrengthPenetration="4" MinDamage="2" MaxDamage="5" /><part Name="Commerce" Value="0.1" /><tag Name="Category" Value="彈藥" /><tag Name="Tier" Value="3" /><description>箭頭是百鍊鋼打的。</description></object>
<object Name="MithrilArrow" Inherits="Equipment"><part Name="Render" DisplayName="秘銀箭" RenderString="/" Color="LightCyan" /><part Name="Physics" Weight="0" /><part Name="Ammo" Kind="Arrow" BasePenetration="0" StrengthPenetration="5" MinDamage="3" MaxDamage="6" /><part Name="Commerce" Value="0.2" /><tag Name="Category" Value="彈藥" /><tag Name="Tier" Value="4" /><description>箭頭是秘銀打的。</description></object>
<object Name="AdamantArrow" Inherits="Equipment"><part Name="Render" DisplayName="精金箭" RenderString="/" Color="Yellow" /><part Name="Physics" Weight="0" /><part Name="Ammo" Kind="Arrow" BasePenetration="0" StrengthPenetration="6" MinDamage="4" MaxDamage="7" /><part Name="Commerce" Value="0.4" /><tag Name="Category" Value="彈藥" /><tag Name="Tier" Value="5" /><description>箭頭是精金打的。</description></object>
<object Name="ScaleArmor" Inherits="Equipment"><part Name="Render" DisplayName="鱗甲" RenderString="]" Color="LightGray" /><part Name="Physics" Weight="15" /><part Name="Armor" WornOn="Body" AV="3" DV="-2" /><part Name="Commerce" Value="20" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Body,Common" /><description>鐵片像魚鱗一樣疊在皮襯上。</description></object>
<object Name="ChainMail" Inherits="Equipment"><part Name="Render" DisplayName="鎖子甲" RenderString="]" Color="LightGray" /><part Name="Physics" Weight="35" /><part Name="Armor" WornOn="Body" AV="3" DV="-1" /><part Name="Commerce" Value="25" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Body,Common" /><description>一環扣一環的鐵衫。</description></object>
<object Name="LeatherCloak" Inherits="Equipment"><part Name="Render" DisplayName="皮披風" RenderString="]" Color="Brown" /><part Name="Physics" Weight="3" /><part Name="Armor" WornOn="Back" AV="0" DV="1" /><part Name="Commerce" Value="5" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Cloak,Common" /><description>擋風也讓人看不準身形。</description></object>
<object Name="SteelPlateArmor" Inherits="Equipment"><part Name="Render" DisplayName="鋼板甲" RenderString="]" Color="White" /><part Name="Physics" Weight="60" /><part Name="Armor" WornOn="Body" AV="4" DV="-4" /><part Name="Commerce" Value="75" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Body,Common" /><description>整片鋼板打成的胸甲。</description></object>
<object Name="SteelHelmet" Inherits="Equipment"><part Name="Render" DisplayName="鋼盔" RenderString="]" Color="White" /><part Name="Physics" Weight="12" /><part Name="Armor" WornOn="Head" AV="2" DV="-3" /><part Name="Commerce" Value="25" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Helmet,Head,Common" /><description>護到臉頰的鋼盔。</description></object>
<object Name="ChainGauntlets" Inherits="Equipment"><part Name="Render" DisplayName="鎖子手套" RenderString="]" Color="LightGray" /><part Name="Physics" Weight="10" /><part Name="Armor" WornOn="Hands" AV="2" DV="-3" /><part Name="Commerce" Value="25" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Glove,Common" /><description>鐵環編的手套。</description></object>
<object Name="SteelGauntlets" Inherits="Equipment"><part Name="Render" DisplayName="鋼護手" RenderString="]" Color="White" /><part Name="Physics" Weight="12" /><part Name="Armor" WornOn="Hands" AV="2" DV="-3" /><part Name="Commerce" Value="20" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Glove,Common" /><description>指節包著鋼片。</description></object>
<object Name="ChainBoots" Inherits="Equipment"><part Name="Render" DisplayName="鎖子靴" RenderString="]" Color="LightGray" /><part Name="Physics" Weight="10" /><part Name="Armor" WornOn="Feet" AV="2" DV="-3" /><part Name="Commerce" Value="25" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Boot,Common" /><description>外面罩著鐵環的靴子。</description></object>
<object Name="SteelBoots" Inherits="Equipment"><part Name="Render" DisplayName="鋼靴" RenderString="]" Color="White" /><part Name="Physics" Weight="15" /><part Name="Armor" WornOn="Feet" AV="2" DV="-3" /><part Name="Commerce" Value="29" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="3" /><tag Name="Mods" Value="Boot,Common" /><description>鋼片包覆的重靴。</description></object>
<object Name="MithrilPlateArmor" Inherits="Equipment"><part Name="Render" DisplayName="秘銀板甲" RenderString="]" Color="LightCyan" /><part Name="Physics" Weight="45" /><part Name="Armor" WornOn="Body" AV="5" DV="-5" /><part Name="Commerce" Value="190" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Body,Common" /><description>泛著冷光的板甲。</description></object>
<object Name="MithrilGauntlets" Inherits="Equipment"><part Name="Render" DisplayName="秘銀護手" RenderString="]" Color="LightCyan" /><part Name="Physics" Weight="18" /><part Name="Armor" WornOn="Hands" AV="3" DV="-5" /><part Name="Commerce" Value="150" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Glove,Common" /><description>泛著冷光的護手。</description></object>
<object Name="MithrilBoots" Inherits="Equipment"><part Name="Render" DisplayName="秘銀靴" RenderString="]" Color="LightCyan" /><part Name="Physics" Weight="15" /><part Name="Armor" WornOn="Feet" AV="3" DV="-5" /><part Name="Commerce" Value="150" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Boot,Common" /><description>泛著冷光的戰靴。</description></object>
<object Name="MithrilCloak" Inherits="Equipment"><part Name="Render" DisplayName="秘銀絲披風" RenderString="]" Color="LightCyan" /><part Name="Physics" Weight="6" /><part Name="Armor" WornOn="Back" AV="1" DV="0" /><part Name="Commerce" Value="200" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="4" /><tag Name="Mods" Value="Cloak,Common" /><description>秘銀細絲織成的披風。</description></object>
<object Name="AdamantPlateArmor" Inherits="Equipment"><part Name="Render" DisplayName="精金板甲" RenderString="]" Color="Yellow" /><part Name="Physics" Weight="160" /><part Name="Armor" WornOn="Body" AV="6" DV="-6" /><part Name="Commerce" Value="345" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Body,Common" /><description>重得像一扇門。</description></object>
<object Name="AdamantScaleArmor" Inherits="Equipment"><part Name="Render" DisplayName="精金鱗甲" RenderString="]" Color="Yellow" /><part Name="Physics" Weight="90" /><part Name="Armor" WornOn="Body" AV="4" DV="-3" /><part Name="Commerce" Value="320" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Body,Common" /><description>精金薄片綴成的鱗甲。</description></object>
<object Name="AdamantHelmet" Inherits="Equipment"><part Name="Render" DisplayName="精金盔" RenderString="]" Color="Yellow" /><part Name="Physics" Weight="25" /><part Name="Armor" WornOn="Head" AV="3" DV="-4" /><part Name="Commerce" Value="95" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Helmet,Head,Common" /><description>厚實的精金盔。</description></object>
<object Name="AdamantGauntlets" Inherits="Equipment"><part Name="Render" DisplayName="精金護手" RenderString="]" Color="Yellow" /><part Name="Physics" Weight="25" /><part Name="Armor" WornOn="Hands" AV="3" DV="-3" /><part Name="Commerce" Value="195" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Glove,Common" /><description>精金護手。</description></object>
<object Name="AdamantBoots" Inherits="Equipment"><part Name="Render" DisplayName="精金靴" RenderString="]" Color="Yellow" /><part Name="Physics" Weight="35" /><part Name="Armor" WornOn="Feet" AV="3" DV="-4" /><part Name="Commerce" Value="195" /><tag Name="Category" Value="護甲" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Boot,Common" /><description>精金戰靴。</description></object>
<object Name="IronShield" Inherits="Equipment"><part Name="Render" DisplayName="鐵圓盾" RenderString="}" Color="LightGray" /><part Name="Physics" Weight="9" /><part Name="Shield" WornOn="Arm" AV="2" DV="-3" /><part Name="Commerce" Value="10" /><tag Name="Category" Value="盾" /><tag Name="Tier" Value="1" /><tag Name="Mods" Value="Shield,Common" /><description>綁在手臂上的金屬盾。</description></object>
<object Name="SteelBuckler" Inherits="Equipment"><part Name="Render" DisplayName="鋼圓盾" RenderString="}" Color="White" /><part Name="Physics" Weight="8" /><part Name="Shield" WornOn="Arm" AV="2" DV="-1" /><part Name="Commerce" Value="50" /><tag Name="Category" Value="盾" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Shield,Common" /><description>綁在手臂上的金屬盾。</description></object>
<object Name="SteelShield" Inherits="Equipment"><part Name="Render" DisplayName="鋼盾" RenderString="}" Color="White" /><part Name="Physics" Weight="12" /><part Name="Shield" WornOn="Arm" AV="3" DV="-2" /><part Name="Commerce" Value="50" /><tag Name="Category" Value="盾" /><tag Name="Tier" Value="2" /><tag Name="Mods" Value="Shield,Common" /><description>綁在手臂上的金屬盾。</description></object>
<object Name="AdamantShield" Inherits="Equipment"><part Name="Render" DisplayName="精金盾" RenderString="}" Color="Yellow" /><part Name="Physics" Weight="20" /><part Name="Shield" WornOn="Arm" AV="5" DV="-4" /><part Name="Commerce" Value="200" /><tag Name="Category" Value="盾" /><tag Name="Tier" Value="5" /><tag Name="Mods" Value="Shield,Common" /><description>綁在手臂上的金屬盾。</description></object>
```

### 生成表草稿（建議新檔 `data/populations/Loot2.xml`，外包 `<populations>`；標「加」的併進 Loot.xml 原表）
```xml
<!-- Melee 1C：原四項之外加 -->
<object Blueprint="BronzeBattleAxe" Weight="20" />
<object Blueprint="IronBattleAxe" Weight="10" />
<table Name="Melee 2C" Weight="1" />
<population Name="Melee 2C">
  <group Style="pickone">
    <object Blueprint="SteelDagger" Weight="20" />
    <object Blueprint="SteelLongSword" Weight="20" />
    <object Blueprint="SteelBattleAxe" Weight="20" />
    <object Blueprint="SteelWarHammer" Weight="20" />
    <table Name="Melee 3C" Weight="1" />
  </group>
</population>
<population Name="Melee 3C">
  <group Style="pickone">
    <object Blueprint="TemperedDagger" Weight="20" />
    <object Blueprint="TemperedLongSword" Weight="20" />
    <object Blueprint="TemperedBattleAxe" Weight="20" />
    <object Blueprint="TemperedWarHammer" Weight="20" />
    <table Name="Melee 4C" Weight="1" />
  </group>
</population>
<population Name="Melee 4C">
  <group Style="pickone">
    <object Blueprint="MithrilDagger" Weight="20" />
    <object Blueprint="MithrilLongSword" Weight="20" />
    <object Blueprint="MithrilBattleAxe" Weight="20" />
    <object Blueprint="MithrilWarHammer" Weight="20" />
    <table Name="Melee 5C" Weight="1" />
  </group>
</population>
<population Name="Melee 5C">
  <group Style="pickone">
    <object Blueprint="AdamantDagger" Weight="20" />
    <object Blueprint="AdamantLongSword" Weight="20" />
    <object Blueprint="AdamantBattleAxe" Weight="20" />
    <object Blueprint="AdamantWarHammer" Weight="20" />
  </group>
</population>
<population Name="Melee 2R">
  <group Style="pickone">
    <table Name="Melee 3C" Weight="1" />
  </group>
</population>
<population Name="Melee 3R">
  <group Style="pickone">
    <table Name="Melee 4C" Weight="1" />
  </group>
</population>
<population Name="Melee 4R">
  <group Style="pickone">
    <table Name="Melee 5C" Weight="1" />
  </group>
</population>
<population Name="Melee 5R">
  <group Style="pickone">
    <table Name="Melee 5C" Weight="1" />
  </group>
</population>
<population Name="Melee 2">
  <group Style="pickone">
    <table Name="Melee 2C" Weight="95" />
    <table Name="Melee 2R" Weight="5" />
  </group>
</population>
<population Name="Melee 3">
  <group Style="pickone">
    <table Name="Melee 3C" Weight="95" />
    <table Name="Melee 3R" Weight="5" />
  </group>
</population>
<population Name="Melee 4">
  <group Style="pickone">
    <table Name="Melee 4C" Weight="95" />
    <table Name="Melee 4R" Weight="5" />
  </group>
</population>
<population Name="Melee 5">
  <group Style="pickone">
    <table Name="Melee 5C" Weight="95" />
    <table Name="Melee 5R" Weight="5" />
  </group>
</population>
<!-- Armor 1C：原五項之外加 -->
<object Blueprint="IronShield" Weight="20" />
<table Name="Armor 2C" Weight="3" />
<population Name="Armor 2C">
  <group Style="pickone">
    <object Blueprint="ScaleArmor" Weight="20" />
    <object Blueprint="ChainMail" Weight="20" />
    <object Blueprint="LeatherBoots" Weight="20" />
    <object Blueprint="IronShield" Weight="20" />
    <object Blueprint="LeatherCloak" Weight="10" />
    <table Name="Armor 3C" Weight="1" />
  </group>
</population>
<population Name="Armor 3C">
  <group Style="pickone">
    <object Blueprint="ChainMail" Weight="25" />
    <object Blueprint="ChainGauntlets" Weight="25" />
    <object Blueprint="ChainBoots" Weight="25" />
    <object Blueprint="SteelGauntlets" Weight="25" />
    <object Blueprint="SteelBoots" Weight="25" />
    <object Blueprint="SteelHelmet" Weight="25" />
    <object Blueprint="SteelPlateArmor" Weight="25" />
    <object Blueprint="SteelBuckler" Weight="25" />
    <table Name="Armor 4C" Weight="1" />
  </group>
</population>
<population Name="Armor 4C">
  <group Style="pickone">
    <object Blueprint="MithrilPlateArmor" Weight="20" />
    <object Blueprint="MithrilGauntlets" Weight="20" />
    <object Blueprint="MithrilBoots" Weight="20" />
    <object Blueprint="SteelShield" Weight="20" />
    <table Name="Armor 5C" Weight="1" />
  </group>
</population>
<!-- 4R 其餘項目開工時照 PT 抄 -->
<population Name="Armor 4R">
  <group Style="pickone">
    <object Blueprint="MithrilCloak" Weight="5" />
  </group>
</population>
<population Name="Armor 4">
  <group Style="pickone">
    <table Name="Armor 4C" Weight="95" />
    <table Name="Armor 4R" Weight="5" />
  </group>
</population>
<population Name="Armor 5C">
  <group Style="pickone">
    <object Blueprint="AdamantPlateArmor" Weight="20" />
    <object Blueprint="AdamantScaleArmor" Weight="20" />
    <object Blueprint="AdamantHelmet" Weight="20" />
    <object Blueprint="AdamantShield" Weight="20" />
    <object Blueprint="AdamantGauntlets" Weight="20" />
    <object Blueprint="AdamantBoots" Weight="20" />
    <object Blueprint="MithrilPlateArmor" Weight="10" />
  </group>
</population>
<!-- Ammo 1：原兩項之外加 -->
<table Name="Ammo 2" Weight="3" />
<population Name="Ammo 2">
  <group Style="pickone">
    <object Blueprint="IronArrow" Weight="50" Number="4d6" />
    <object Blueprint="TemperedArrow" Weight="10" Number="2d6" />
    <table Name="Ammo 3" Weight="1" />
  </group>
</population>
<population Name="Ammo 3">
  <group Style="pickone">
    <object Blueprint="IronArrow" Weight="15" Number="4d6" />
    <object Blueprint="TemperedArrow" Weight="35" Number="2d6" />
    <object Blueprint="MithrilArrow" Weight="10" Number="2d6" />
    <table Name="Ammo 4" Weight="1" />
  </group>
</population>
<population Name="Ammo 4">
  <group Style="pickone">
    <object Blueprint="IronArrow" Weight="2" Number="4d6" />
    <object Blueprint="TemperedArrow" Weight="8" Number="4d6" />
    <object Blueprint="MithrilArrow" Weight="20" Number="4d6" />
    <table Name="Ammo 5" Weight="1" />
  </group>
</population>
<population Name="Ammo 5">
  <group Style="pickone">
    <object Blueprint="MithrilArrow" Weight="8" Number="4d6" />
    <object Blueprint="AdamantArrow" Weight="22" Number="4d6" />
  </group>
</population>
<population Name="Missile 2">
  <group Style="pickone">
    <object Blueprint="CompoundBow" Weight="2" />
  </group>
</population>
<population Name="Missile 3">
  <group Style="pickone">
    <object Blueprint="CompoundBow" Weight="10" />
  </group>
</population>
<population Name="Loot 2C">
  <group Style="pickone">
    <table Name="Ammo 2" Weight="40" />
    <table Name="Melee 2C" Weight="40" />
    <table Name="Armor 2C" Weight="40" />
    <table Name="Missile 2" Weight="20" />
    <table Name="Utility 1" Weight="40" />
    <table Name="Food 1" Weight="40" />
    <table Name="Potions 1" Weight="9" />
    <object Blueprint="Coin" Weight="40" Number="10" />
  </group>
</population>
<population Name="Loot 2R">
  <group Style="pickone">
    <table Name="Melee 2R" Weight="40" />
    <table Name="Missile 2" Weight="20" />
  </group>
</population>
<population Name="Loot 2">
  <group Style="pickone">
    <table Name="Loot 2C" Weight="95" />
    <table Name="Loot 2R" Weight="5" />
  </group>
</population>
<population Name="Chest 2">
  <group Style="pickone">
    <table Name="Loot 2" Weight="95" Number="2-4" />
    <table Name="Special Chest 2" Weight="5" />
  </group>
</population>
<population Name="Special Chest 2">
  <group Style="pickone">
    <table Name="Melee 2" Number="1d4+2" />
    <table Name="Armor 2C" Number="1d4+2" />
    <table Name="Missile 2" Number="1d4+2" />
    <table Name="Ammo 2" Number="1d4+2" />
  </group>
</population>
<population Name="Loot 3C">
  <group Style="pickone">
    <table Name="Ammo 3" Weight="40" />
    <table Name="Melee 3C" Weight="40" />
    <table Name="Armor 3C" Weight="40" />
    <table Name="Missile 3" Weight="20" />
    <table Name="Utility 1" Weight="40" />
    <table Name="Food 1" Weight="40" />
    <table Name="Potions 1" Weight="9" />
    <object Blueprint="Coin" Weight="40" Number="10" />
  </group>
</population>
<population Name="Loot 3R">
  <group Style="pickone">
    <table Name="Melee 3R" Weight="40" />
    <table Name="Missile 3" Weight="20" />
  </group>
</population>
<population Name="Loot 3">
  <group Style="pickone">
    <table Name="Loot 3C" Weight="95" />
    <table Name="Loot 3R" Weight="5" />
  </group>
</population>
<population Name="Chest 3">
  <group Style="pickone">
    <table Name="Loot 3" Weight="95" Number="2-4" />
    <table Name="Special Chest 3" Weight="5" />
  </group>
</population>
<population Name="Special Chest 3">
  <group Style="pickone">
    <table Name="Melee 3" Number="1d4+2" />
    <table Name="Armor 3C" Number="1d4+2" />
    <table Name="Missile 3" Number="1d4+2" />
    <table Name="Ammo 3" Number="1d4+2" />
  </group>
</population>
<population Name="Loot 4C">
  <group Style="pickone">
    <table Name="Ammo 4" Weight="40" />
    <table Name="Melee 4C" Weight="40" />
    <table Name="Armor 4" Weight="40" />
    <table Name="Utility 1" Weight="40" />
    <table Name="Food 1" Weight="40" />
    <table Name="Potions 4" Weight="9" />
    <object Blueprint="Coin" Weight="40" Number="10" />
  </group>
</population>
<population Name="Loot 4R">
  <group Style="pickone">
    <table Name="Melee 4R" Weight="40" />
  </group>
</population>
<population Name="Loot 4">
  <group Style="pickone">
    <table Name="Loot 4C" Weight="95" />
    <table Name="Loot 4R" Weight="5" />
  </group>
</population>
<population Name="Chest 4">
  <group Style="pickone">
    <table Name="Loot 4" Weight="95" Number="2-4" />
    <table Name="Special Chest 4" Weight="5" />
  </group>
</population>
<population Name="Special Chest 4">
  <group Style="pickone">
    <table Name="Melee 4" Number="1d4+2" />
    <table Name="Armor 4" Number="1d4+2" />
    <table Name="Ammo 4" Number="1d4+2" />
  </group>
</population>
<population Name="Loot 5C">
  <group Style="pickone">
    <table Name="Ammo 5" Weight="40" />
    <table Name="Melee 5C" Weight="40" />
    <table Name="Armor 5C" Weight="40" />
    <table Name="Utility 1" Weight="40" />
    <table Name="Food 1" Weight="40" />
    <table Name="Potions 4" Weight="9" />
    <object Blueprint="Coin" Weight="40" Number="10" />
  </group>
</population>
<population Name="Loot 5R">
  <group Style="pickone">
    <table Name="Melee 5R" Weight="40" />
  </group>
</population>
<population Name="Loot 5">
  <group Style="pickone">
    <table Name="Loot 5C" Weight="95" />
    <table Name="Loot 5R" Weight="5" />
  </group>
</population>
<population Name="Chest 5">
  <group Style="pickone">
    <table Name="Loot 5" Weight="95" Number="2-4" />
    <table Name="Special Chest 5" Weight="5" />
  </group>
</population>
<population Name="Special Chest 5">
  <group Style="pickone">
    <table Name="Melee 5" Number="1d4+2" />
    <table Name="Armor 5C" Number="1d4+2" />
    <table Name="Ammo 5" Number="1d4+2" />
  </group>
</population>
<population Name="Potions 4">
  <group Style="pickone">
    <table Name="Potions 1" Weight="561" />
    <table Name="MegaPotions" Weight="1" />
  </group>
</population>
<population Name="MegaPotions">
  <group Style="pickone">
    <object Blueprint="NectarPotion" Weight="10" />
    <table Name="Potions 1" Weight="1" />
  </group>
</population>
```
- `Loot N` 的權重沿用現有 `Loot 1C`。
- `Chest N` 一定要有，否則箱子退回 `Chest 1`→`Loot 1`。
- 村莊商人 `Wares 1` 不改（仍賣第 1 階）。

### 古神漿
- 第 4 階起，`Meds 4` 總權重 562 裡 `MegaMeds` 佔 1，`MegaMeds` 裡神漿 10、其他 1。照這個比例，約 600 份藥水出一瓶。（PT 2269～2380）

## 3. 遺物（D7-11）：先不做

- Qud 的遺物放在蘇丹的地城：歷史上有記載的放進該座地城，隨機的地城區 10% 放一件。（`JoppaWorldBuilder`、`SultanDungeon.BuildRandomZone`）
- 名字取自世界歷史的人物與地區。（RG.GenerateRelicName）
- FE 兩樣都沒有，要等世界歷史（D13-8）和對應的地城。加成規則到時直接讀 `RelicGenerator`。

## 4. 書（D7-7）：先不做

- 機制：讀過照書的 ID 記；訓練書第一次讀才生效，生出時 70% 給一項技能、30% 給一項屬性 +1。（`Book`、`TrainingBook`）
- 來源：書在 `Trinkets N` 裡權重 35，`Trinkets N` 在掉落表裡權重 5。（PT）
- Qud 的書是它自己的世界內容，不能搬；FE 的書名與內文等使用者給。技能也還沒做。

## 5. 檔案與接點（行號為目前版本）

共用：裝備加值（靈巧、絨毛）
- `Core/Statistic.cs`：加 `Gear`（不存檔），`Value` 算進去；`Clone` 一併。
- `Parts/Body.cs`：加 `RefreshGear()`（把 `Worn` 且沒壞的加總寫進 `Gear`；沒有該 Statistic 就補一個 0）。`Armor` 加 Agility、HeatResist、ColdResist。
- 所有改 `Equipped` 的地方要呼叫：`GameState.Items.cs` 145、149、160、173、231、244；`GameState.Loadouts.cs` 60；`GameState.Potions.cs` 65；`GameState.Thrown.cs` 81、119；`Parts/Body.cs` 69；`Core/GameObjectFactory.cs` 72；`SaveGame.cs` 313（整個物件讀完、Stats 套完之後再呼叫）。

特性
- 新 `Parts/ItemMods.cs`：`string List`；一支 `ItemMods.Roll(obj, rng)` 直接改數值。數值改在零件上，存檔與 `Copy`、`SameAs` 自動跟著（`SaveGame` 只寫跟藍圖不同的屬性）。
- 在 `GameObjectFactory.Create` 建立物件時 `Roll`；一疊的東西沒有 `Mods` 標籤，不會擲到。
- `Core/GameObject.cs:31/35`：`BaseName` 加前綴。不要改 `Render.DisplayName`。
- `Parts/CreatureParts.cs:144`：`MeleeWeapon` 與 `MissileWeapon`（MissileParts.cs:6）加 `CritBonus`。
- `MeleeCombat.cs:59`、`MissileCombat.cs:154`：暴擊門檻加 `CritBonus`。
- `Parts/Physics.cs:59`：堅固的直接 return（不壞）。
- 嵌燈：加 `LightSource` 零件（`Light.cs` 已照身上裝備發光）。
- `GearCompare.cs:6`：補穿透、命中、暴擊、重量、抗性、屬性、特性幾列；`ItemMenus.cs:152` 的說明列出特性效果。

裝備：新 `Items2.xml`、`Loot2.xml`；改 `Items.xml`（Tier、Mods 標籤）、`Loot.xml`（三張 1 階表加項）。

## 6. 最容易錯的地方
1. 漏掉某個改 `Equipped` 的地方→加值卸不掉或讀檔後消失；`Gear` 若誤存進 `Bonus` 會疊兩次。測試每條路徑。
2. 特性掛在 `GameObjectFactory.Create`，現有測試會隨機失敗，要先固定亂數。
3. 補了 `Loot N` 卻漏 `Chest N`：深處箱子仍是第 1 階。
4. 多抽亂數會改變同種子新生成區的內容，固定種子的測試可能要更新。

## 7. 測試清單
- 特性：固定亂數下 10 萬件，帶 ≥1 個約 8.5～8.7%、最多 3 個；各稀有度比例。
- 特性：每種改到的數值、價值倍率；不重複；只套在允許的標籤。
- 特性：存檔讀回名字與數值相同；`Split` 後兩份相同；不同特性不併疊。
- 堅固打到四分之一以下不壞。
- 暴擊率 5%／10%（近戰、弓）。
- 裝備加值：裝備、卸下、丟下、壞掉、裝備組、投擲格、死亡、讀檔各一次，數值回到原值；投擲格不加。
- 掉落：`MissingReferences()` 為空；`Loot 2～5`、`Chest 2～5` 抽 1000 次只出該階以上；階 8 退到 5。

## 8. 要使用者核可的名字
- 13 個特性的中文名與前綴接法。
- 材質：百鍊鋼（carbide）、秘銀（folded carbide）、精金（fullerite），以及各裝備名。
