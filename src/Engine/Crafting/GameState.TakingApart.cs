namespace FantasyExploration.Engine;

// 拆裝備（照 Qud 的 TinkerItem、Tinkering.Disassembly；使用者定不用技能）
public sealed partial class GameState
{
    // 主料以外每一份拿回來的機率（Disassembly 的 BitChance、Skills.xml 的說明）
    public const int PartPercent = 50;

    // 拆的時候學會那一件怎麼做的機率：使用者定 25%，跟 Skills.xml 的說明一樣（Disassembly.Continue 裡實際擲的是 15）
    public const int LearnPercent = 25;

    // 只拆一件不花時間（TinkerItem 把 EnergyCostPer 設成 0）
    internal void TakeApart(GameObject o)
    {
        if (Recipes.ToTakeApart(o) is not { } r) return;
        TakeApartOne(o, r);
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
    }

    // 拆整疊：看得到敵人不能開始；一件花一個動作，看到敵人、受傷就停
    internal void TakeApartAll(GameObject o)
    {
        if (Recipes.ToTakeApart(o) is not { } r || VisibleFoesBlock("拆東西", resting: false)) return;
        var hp = CurrentHp;
        for (var left = o.Count; left > 0; left--)
        {
            if (InterruptingFoes(resting: false) is { Count: > 0 } foes)
            {
                AddLine(LogColor.Mark('r', $"你停下拆東西，因為看到{string.Join("、", foes.Select(f => f.Name).Distinct())}。"));
                break;
            }
            if (CurrentHp < hp) { Log.Add("你停下拆東西，因為你受傷了。"); break; }
            TakeApartOne(o, r);
            Spend(ActionManager.ActionCost);
            if (PlayerDead) return;
        }
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
    }

    private void TakeApartOne(GameObject o, Recipe r)
    {
        var name = o.FullName;
        RemoveOne(o);
        Body.RefreshGear();
        var got = new List<string>();
        for (var i = 0; i < r.Needs.Count; i++)
        {
            var need = r.Needs[i];
            // 主料的第一份一定有
            var count = Enumerable.Range(0, need.Count).Count(n => i == 0 && n == 0 || rng.Next(100) < PartPercent);
            if (count == 0) continue;
            var part = GameObjectFactory.Create(Original(need), rng);
            part.GetPart<Stacker>()!.Count = count;
            got.Add($"{part.PlainName}（{count}）");
            Stow(part);
        }
        Log.Add($"你拆了{name}，拿到{string.Join("、", got)}。");
        CheckQuestItems();
        if (!Knows(r) && rng.Next(100) < LearnPercent)
        {
            Learn(r);
            AddLine(LogColor.Mark('G', $"你看懂了{r.Name}怎麼做！"));
        }
    }

    // 現存多少：冒險者身上的、開過的箱子裡的、丟在地上的。賣掉、用掉的就不算了
    private int Existing(string blueprint)
    {
        int In(IEnumerable<GameObject> all) => all.Sum(o => (o.Blueprint == blueprint ? o.Count : 0) + (o.GetPart<Inventory>() is { } bag ? In(bag.Objects) : 0));
        return In(Bag.Objects) + In(Body.Equipped.Values)
            + World.Zones.Values.Sum(z => In(z.AllObjects().Where(o => o.HasTag("Opened") || o.HasTag("DroppedByPlayer"))));
    }

    // 做好的東西沒有記是用哪一種材料：照 v0.1.7 算成現存最多的那一種，一樣多照編號
    private string Original(RecipeNeed need) => need.Of.Count == 1 ? need.Of[0] : need.Of.MaxBy(Existing)!;
}
