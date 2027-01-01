namespace FantasyExploration.Engine;

// 冒險者的物品動作：撿、裝備各花一個動作；卸下、丟下不花時間（在 Qud 的程式裡沒看到花能量的地方）
public sealed partial class GameState
{
    public Inventory Bag => Player.GetPart<Inventory>()!;
    public Body Body => Player.GetPart<Body>()!;

    // 身上有幾枚錢幣：背包裡標籤 Currency 的東西的總數（V1；算法在 GameState.Trade.cs 的 CoinsOf）
    public int Coins => CoinsOf(Player);

    // 弓的名字後面寫背包裡第一疊會射出去的箭（「短弓［木箭］」，沒有箭寫「短弓［空］」）；只影響顯示，射擊照舊從背包拿。
    // 選項開著時，近戰武器後面寫穿透加值、上限與傷害（Qud 的 ShowDetailedWeaponStats）
    public string DisplayName(GameObject o)
    {
        if (o.GetPart<MissileWeapon>() is not { } w)
            return Options.DetailedWeaponNames && o.GetPart<MeleeWeapon>() is { } m
                ? $"{o.Name}（穿透 {Math.Min(m.StatModOf(Player), m.MaxStrengthBonus) + m.PenBonus:+0;-0;+0}，上限 {m.MaxStrengthBonus + m.PenBonus:+0;-0;+0}，傷害 {m.MinDamage}～{m.MaxDamage}）" : o.Name;
        var arrow = AmmoFor(w);
        return $"{o.BaseName}［{arrow?.GetPart<Render>()?.DisplayName ?? "空"}］";
    }

    // 腳下可以撿的東西
    public List<GameObject> TakeableHere =>
        Zone.ObjectsAt(Player.X, Player.Y).Where(o => o.GetPart<Physics>()?.Takeable == true).ToList();

    // 腳下或旁邊的東西都撿得到（Qud 的動作選單在旁邊就能用）
    public void PickUp(GameObject item)
    {
        if (PlayerDead || !CanTake(item)) return;
        PickOne(item);
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
        Spend(ActionManager.ActionCost);
    }

    private void PickOne(GameObject item)
    {
        Trespass(item);
        Zone.Remove(item);
        item.Holder = Player;
        Log.Add($"你撿起了{item.Name}。");
        Stow(item);
        CheckQuestItems();
    }

    // 全部拿走（V10，照 Qud 的 PickItem.TakeAll、GameObject.ShouldTakeAll）會拿哪些：腳下的（box 是 null）或箱子裡的，
    // 搬得動的都拿，屍體照選項（預設不拿）
    // auto 只拿平常走過去會自動撿的（照 Qud 的 PickItem.TakeAuto）
    public List<GameObject> TakeAllOf(GameObject? box, bool auto = false) => (box == null ? TakeableHere : box.GetPart<Inventory>()?.Objects ?? new())
        .Where(o => o.GetPart<Physics>()?.Takeable == true && (auto ? AutoPickKind(o) : Options.TakeAllCorpses || !o.HasTag("Corpse"))).ToList();

    // 本來不會太重、全部拿走就會超過負重上限：畫面先問一次
    public bool TakeAllOverloads(GameObject? box, bool auto = false) => (box == null || !Holds(box)) && !Player.IsOverburdened && !Player.HasTag(TestTags.NoWeight)
        && Player.CarriedWeight + TakeAllOf(box, auto).Sum(o => o.Weight) > Player.MaxCarriedWeight;

    // 全部拿走：一樣花一個動作，從箱子拿也是。看得到敵人就不讓開始；每拿一樣之前再看一次，看到敵人、受傷就停
    public void TakeAll(GameObject? box, bool auto = false)
    {
        StopWalkingToFoe();
        if (PlayerDead || VisibleFoesBlock("撿東西", resting: false)) return;
        var hp = CurrentHp;
        BeginTakingAll();
        foreach (var item in TakeAllOf(box, auto))
        {
            if (InterruptingFoes(resting: false) is { Count: > 0 } foes)
            {
                AddLine(LogColor.Mark('r', $"你停下撿東西，因為看到{string.Join("、", foes.Select(f => f.Name).Distinct())}。"));
                break;
            }
            if (CurrentHp < hp) { Log.Add("你停下撿東西，因為你受傷了。"); break; }
            if (box != null) TakeFrom(box, item);
            else if (CanTake(item)) PickOne(item);
            else continue;
            Spend(ActionManager.ActionCost);
            if (PlayerDead) break;
        }
        EndTakingAll();
        if (PlayerDead) return;
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
    }

    private bool CanTake(GameObject item) => Beside(item) && item.GetPart<Physics>()?.Takeable == true;

    // 地上的東西直接裝備（照 Qud 的 CommandAutoEquipObject）；花一個動作
    public void EquipFromGround(GameObject item)
    {
        if (PlayerDead || !CanTake(item)) return;
        if (SlotToFill(item) is not { } slot) return;
        if (item.IsBusted)
        {
            Log.Add($"{item.BaseName}{item.BustedText}，不能裝備。");
            return;
        }
        Trespass(item);
        Zone.Remove(item);
        item.Holder = Player;
        Bag.Objects.Add(item);
        Disown(item);
        RelicDeed(item);
        Equip(item, slot);
    }

    // 直接穿上時裝在哪：空的部位優先，沒有空的就是第一個；不是穿戴用的東西是 null
    public BodySlot? SlotToFill(GameObject item)
    {
        var slots = Body.SlotsFor(item).ToList();
        return slots.FirstOrDefault(s => Body.In(s.Id) == null) ?? slots.FirstOrDefault();
    }

    // 放進背包，一樣的併成一疊；拿到手就是自己的了
    internal GameObject Stow(GameObject item)
    {
        RelicDeed(item);
        return Bag.Add(Disown(item));
    }

    // 拿到手或換了主人：主人、「自己丟下」、商人的貨（Stock）的記號都清掉，才能跟身上一樣的併在一起
    internal static GameObject Disown(GameObject item)
    {
        item.Tags.Remove("DroppedByPlayer");
        foreach (var tag in new[] { Restocker.StockTag, Restocker.LocalTag, ForShopTag }) item.Tags.Remove(tag);
        if (item.GetPart<Physics>() is { } p) p.Owner = "";
        return item;
    }

    // 把背包裡的東西裝備到指定部位；那個部位原本有東西就換下來放回背包。佔兩格的東西（弓、長矛）兩格原本的東西都卸下。
    // 一疊只裝備一個，其他的留在背包
    public bool Equip(GameObject item, BodySlot slot)
    {
        if (PlayerDead || !Bag.Objects.Contains(item) || !Body.EquipSlotsFor(item).Contains(slot)) return false;
        if (item.IsBusted)
        {
            Log.Add($"{item.BaseName}{item.BustedText}，不能裝備。");
            return false;
        }
        if (!EquipFromBag(item, slot)) return false;
        Log.Add($"你把{Body.In(slot.Id)!.Name}裝備在{slot.Name}。");
        Spend(ActionManager.ActionCost);
        return true;
    }

    // 從背包把一樣東西裝到指定部位（不花時間、不寫訊息）；換上的東西放回背包。佔兩格的東西兩格原本的都卸下
    private bool EquipFromBag(GameObject item, BodySlot slot)
    {
        if (!Bag.Objects.Contains(item) || !Body.EquipSlotsFor(item).Contains(slot)) return false;
        var one = item.Split(1);
        if (one == item) Bag.Objects.Remove(item);
        item = one;
        var freed = Body.TakesBoth(item, slot.Id) ? new[] { slot.Id, Body.OtherSlot(slot.Id)! } : new[] { slot.Id };
        // 用 In 找：原本佔兩格的東西可能記在另一格
        foreach (var id in freed)
        {
            if (Body.In(id) is not { } old) continue;
            Body.Equipped.Remove(Body.Equipped.First(kv => kv.Value == old).Key);
            Bag.Add(old);
        }
        item.Holder = Player;
        Body.Equipped[slot.Id] = item;
        item.GetPart<Torch>()?.Moved();
        return true;
    }

    // 卸下時用 In 找：佔兩格的東西點哪一格都一起卸下
    public void Unequip(BodySlot slot)
    {
        if (PlayerDead || Body.In(slot.Id) is not { } item) return;
        var key = Body.Equipped.FirstOrDefault(kv => kv.Value == item).Key;
        if (key == null) return;
        Body.Equipped.Remove(key);
        Bag.Add(item);
        Log.Add($"你卸下了{item.Name}。");
    }

    // 丟在腳下，一疊可以只丟幾個；裝備中的也可以直接丟
    public void Drop(GameObject item, int count = int.MaxValue)
    {
        if (PlayerDead) return;
        if (OnWorldMap) { Log.Add("在世界地圖上不能丟東西。"); return; }
        var worn = Body.Equipped.FirstOrDefault(kv => kv.Value == item).Key;
        if (worn != null)
        {
            Body.Equipped.Remove(worn);
            item.GetPart<Torch>()?.Set(false);
        }
        else if (!Bag.Objects.Contains(item)) return;
        else
        {
            var part = item.Split(count);
            if (part == item) Bag.Objects.Remove(item);
            item = part;
        }
        var name = item.Name;
        // 自己丟下的東西不再自動撿
        item.Tags["DroppedByPlayer"] = "1";
        Zone.Drop(item, Player.X, Player.Y);
        Log.Add($"你丟下了{name}。");
        CheckQuestItems();
    }

    // ---- 物品小動作（T6）----

    // 標記重要／取消重要：用標籤 Important；標了之後丟下、放進箱子、丟出去先問，自動動作略過
    public void SetImportant(GameObject o, bool on)
    {
        if (on) o.Tags["Important"] = "1";
        else o.Tags.Remove("Important");
        Log.Add(on ? $"你把{o.BaseName}標記為重要。" : $"你取消了{o.BaseName}的重要標記。");
    }

    // 物品上的筆記；沒有或空的是 null
    public string? NoteOf(GameObject o) => o.GetPart<Note>() is { Text.Length: > 0 } n ? n.Text : null;

    // 寫筆記：文字存在 Note 零件上（空白就當成刪除）；不花時間
    public void SetNote(GameObject o, string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0) { DeleteNote(o); return; }
        if (o.GetPart<Note>() is not { } note) note = o.AddPart(new Note());
        note.Text = trimmed;
        Log.Add($"你在{o.BaseName}上寫下筆記。");
    }

    // 刪除筆記就拔掉 Note 零件，回到能跟同種併成一疊
    public void DeleteNote(GameObject o)
    {
        if (o.GetPart<Note>() is { } note) o.RemovePart(note);
        Log.Add($"你刪除了{o.BaseName}的筆記。");
    }

    // 東西壞掉（Physics 判斷生命掉到上限四分之一以下時呼叫，D7-3）：穿在身上的自動卸下放回背包並寫訊息
    public void ItemBroke(GameObject item)
    {
        // 躲在裡面的東西壞掉，裡面的人先自動出來（T8）
        EnclosureGone(item);
        BedGone(item);
        TakeOffBusted(item, "壞了");
    }

    // 穿在身上的東西壞了、生鏽了：卸下放回背包並寫訊息；沒有穿著就回傳 false
    private bool TakeOffBusted(GameObject item, string what)
    {
        if (item.Holder is not { } holder || holder.GetPart<Body>() is not { } body) return false;
        var key = body.Equipped.FirstOrDefault(kv => kv.Value == item).Key;
        if (key == null) return false;
        var name = item.FullName;
        body.Equipped.Remove(key);
        if (holder.GetPart<Inventory>() is { } bag) bag.Add(item);
        else holder.Zone?.Drop(item, holder.X, holder.Y);
        if (holder == Player || (holder.Zone == Zone && Visible[holder.X, holder.Y]))
            Log.Add(holder == Player ? $"{name}{what}，你把它卸下放回背包。" : $"{holder.Name}身上的{name}{what}。");
        return true;
    }

    // 火把燒完了：不見了；冒險者拿著的寫一句，正在做的自動動作停下
    internal void BurntOut(GameObject torch, bool mine)
    {
        if (torch.Zone is { } zone) zone.Remove(torch);
        else if (torch.Holder is { } holder)
        {
            if (holder.GetPart<Body>() is { } body && body.Equipped.FirstOrDefault(kv => kv.Value == torch).Key is { } key) body.Equipped.Remove(key);
            holder.GetPart<Inventory>()?.Objects.Remove(torch);
        }
        if (!mine) return;
        Log.Add("你的火把燒完了。");
        InterruptAuto("火把燒完了");
    }

    // 太重時走不動；攻擊、換裝、丟東西都還可以
    internal bool TooHeavyToMove()
    {
        if (!Player.IsOverburdened) return false;
        Log.Add("你帶的東西太重，走不動。");
        return true;
    }
}
