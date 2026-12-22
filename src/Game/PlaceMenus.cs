using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 跟身邊的人與物互動（空白鍵）、動作選單（右鍵）、對話、箱子、查看一格、重要地點清單（Backspace）
internal sealed class PlaceMenus(MenuHost host, Action<int, int> walkTo, Action<int, int> lookAt, Action<ActionSpec> openActions)
{
    private GameState Game => host.Game;

    // 身邊只有一樣能用就直接用，好幾樣就列出來選
    public void Use()
    {
        var near = Game.UsableNearby;
        if (near.Count == 0)
        {
            Game.Log.Add("身邊沒有可以用的東西。");
            host.Refresh();
        }
        else if (near.Count == 1) UseOne(near[0]);
        else host.Open(new WindowSpec("使用什麼？", near.Select(o => new ListRow(o.GetPart<Render>(), o.Name, $"{Verb(o)}　{Direction(o)}", () =>
        {
            host.Close();
            UseOne(o);
        })).ToList()));
    }

    // 用那一格的門、容器或會說話的人（滑鼠點旁邊的格子）；那裡沒有可以用的就回傳 false
    public bool UseAt(int x, int y)
    {
        var o = Game.Zone.ObjectsAt(x, y).FirstOrDefault(o => o != Game.Player && !o.IsDead &&
            (o.HasPart<Door>() || o.HasPart<Container>() || GameState.CanTalk(o)));
        if (o == null) return false;
        UseOne(o);
        return true;
    }

    public static string Verb(GameObject o) =>
        o.GetPart<Door>() is { } d ? (d.Open ? "關上" : "打開") : o.HasPart<Container>() ? "打開" : "說話";

    private string Direction(GameObject o)
    {
        int dx = o.X - Game.Player.X, dy = o.Y - Game.Player.Y;
        return dx == 0 && dy == 0 ? "腳下" : GameState.Compass(dx, dy);
    }

    private void UseOne(GameObject o)
    {
        if (o.HasPart<Door>()) { Game.UseDoor(o); host.Refresh(); }
        else if (o.HasPart<Container>()) OpenContainer(o);
        else Talk(o);
    }

    // 動作選單（照 Qud 的 AdventureMouseInteract、EquipmentAPI.TwiddleObject）：列出那一格最上面的東西能做的事。
    // 沒看過的格子、只有地面的格子沒有選單，回傳 null
    public ActionSpec? Actions(int x, int y) => ThingsAt(x, y).FirstOrDefault() is { } top ? ActionsOf(top) : null;

    // 那一格不只一樣東西時，先選要對哪一樣（Qud 的 AdventureMouseInteractAll）
    public ActionSpec? Everything(int x, int y)
    {
        var things = ThingsAt(x, y);
        return things.Count < 2 ? Actions(x, y) : new ActionSpec("對哪一樣？", null,
            things.Take(26).Select((o, i) => new ActionItem((char)('A' + i), Game.DisplayName(o), () => openActions(ActionsOf(o)))).ToList(), (x, y));
    }

    // 那一格記得或看得到的東西，最上面的在前；不含地面
    private List<GameObject> ThingsAt(int x, int y) => !Game.Seen[x, y] ? new() : Game.Zone.ObjectsAt(x, y)
        .Where(o => !o.IsDead && o.GetPart<Render>() is { RenderLayer: > 0 } r && (Game.Visible[x, y] || r.RenderLayer < 10))
        .OrderByDescending(o => o.GetPart<Render>()!.RenderLayer).ToList();

    // 字母、預設值照 Qud 的 InventoryActions.xml：照字母排，預設值最高的一開始就亮著。
    // 太遠的照樣列出，選了才說做不到；查看和鎖定目標多遠都行
    private ActionSpec ActionsOf(GameObject o)
    {
        var at = (x: o.X, y: o.Y);
        var far = Math.Max(Math.Abs(o.X - Game.Player.X), Math.Abs(o.Y - Game.Player.Y));
        var actions = new List<(ActionItem Item, int Default)>();
        void Add(char key, string text, int @default, int reach, Action act) =>
            actions.Add((new ActionItem(key, text, far <= reach ? act : () => CannotFromHere(o)), @default));
        // 先關掉選單再做，做完重畫
        Action Do(Action act) => () => { host.Close(); act(); host.Refresh(); };

        Add('L', "查看", 0, int.MaxValue, () => { host.Close(); lookAt(at.x, at.y); });
        if (o != Game.Player && o.GetStat(Stats.Hitpoints) != null)
        {
            if (o == Game.Target) Add('T', "取消鎖定", 0, int.MaxValue, Do(() => Game.SetTarget(null)));
            else Add('T', "鎖定目標", 0, int.MaxValue, Do(() => Game.SetTarget(o)));
            Add('K', "攻擊", -10, 1, Sure(o, Do(() => Game.AttackObject(o))));
        }
        if (GameState.CanTalk(o)) Add('H', "說話", 10, 1, () => Talk(o));
        if (o.GetPart<Door>() is { } door) Add(door.Open ? 'C' : 'O', door.Open ? "關上" : "打開", 10, 1, Do(() => Game.UseDoor(o)));
        if (o.HasPart<Container>()) Add('O', "打開", 0, 1, () => OpenContainer(o));
        if (o.GetPart<Physics>()?.Takeable == true)
        {
            Add('G', "撿起", 30, 1, Do(() => Game.PickUp(o)));
            if (Body.SlotsFor(o).Any()) Add('E', "裝備", 0, 1, Do(() => Game.EquipFromGround(o)));
        }
        if (o.HasPart<StairsDown>()) Add('A', "下樓", 0, 0, Do(() => Game.Climb(down: true)));
        if (o.HasPart<StairsUp>()) Add('A', "上樓", 0, 0, Do(() => Game.Climb(down: false)));

        var sorted = actions.OrderBy(a => a.Item.Key).ToList();
        return new ActionSpec(Game.DisplayName(o), o.GetPart<Render>(), sorted.Select(a => a.Item).ToList(), at)
        {
            Selected = sorted.FindIndex(a => a.Default == sorted.Max(b => b.Default)),
        };
    }

    private void CannotFromHere(GameObject o)
    {
        Action back = () => openActions(ActionsOf(o));
        openActions(new ActionSpec(Game.DisplayName(o), o.GetPart<Render>(), new List<ActionItem> { new('B', "返回", back) }, (o.X, o.Y))
            { Text = "你從這裡做不到。", Back = back });
    }

    // 不是敵人、也不是目前鎖定的目標時，攻擊前先問一次（照 Qud 的 Physics「ReallyAttack」）
    private Action Sure(GameObject target, Action act) => target.GetPart<Brain>()?.Hostile == true || target == Game.Target ? act
        : () => openActions(new ActionSpec(Game.DisplayName(target), target.GetPart<Render>(),
            new List<ActionItem> { new('Y', "是", act), new('N', "否", host.Close) }, (target.X, target.Y))
            { Text = $"真的要攻擊{target.Name}嗎？", Selected = 1 });

    private void OpenContainer(GameObject box)
    {
        var items = box.GetPart<Inventory>()!.Objects;
        if (items.Count == 0)
        {
            host.Open(new WindowSpec(box.Name, new List<ListRow>
            {
                new(null, "放東西進去", "", () => PutInto(box)),
                new(null, "不用了", "", host.Close),
            }) { Text = "裡面是空的，要放東西進去嗎？" });
            return;
        }
        var rows = items.Select(o => host.Row(o, () =>
        {
            Game.TakeFrom(box, o);
            // 拿走最後一樣就關掉，不接著問要不要放東西進去
            Again(() => { if (items.Count == 0) host.Close(); else OpenContainer(box); });
        })).ToList();
        rows.Add(new ListRow(null, "放東西進去", "", () => PutInto(box)));
        host.Open(new WindowSpec(box.Name, rows));
    }

    private void PutInto(GameObject box)
    {
        var rows = Game.Bag.Objects.Select(o => host.Row(o, () =>
        {
            Game.PutInto(box, o);
            Again(() => PutInto(box));
        })).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "背包裡沒有東西", "", null, Dim: true));
        host.Open(new WindowSpec($"放進{box.Name}", rows) { Back = () => OpenContainer(box) });
    }

    private void Again(Action next)
    {
        host.Refresh();
        if (Game.PlayerDead) host.Close(); else next();
    }

    // C 鍵：跟身邊會說話的人說話（用空白鍵也一樣）；只有一個就直接說，好幾個就選
    public void TalkNearby()
    {
        var near = (from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            from o in Game.Zone.ObjectsAt(Game.Player.X + dx, Game.Player.Y + dy)
            where o != Game.Player && GameState.CanTalk(o)
            select o).ToList();
        if (near.Count == 0)
        {
            Game.Log.Add("身邊沒有可以說話的人。");
            host.Refresh();
        }
        else if (near.Count == 1) Talk(near[0]);
        else host.Open(new WindowSpec("跟誰說話？", near.Select(o => new ListRow(o.GetPart<Render>(), o.Name, Direction(o), () =>
        {
            host.Close();
            Talk(o);
        })).ToList()));
    }

    public void Talk(GameObject who) => Talk(who, who.GetPart<Talker>()!.NextLine());

    private void Talk(GameObject who, string says)
    {
        var rows = new List<ListRow>();
        void Say(string line, Action then) => rows.Add(new ListRow(null, line, "", then));
        if (who.GetPart<Talker>()!.QuestGiver)
        {
            if (Game.CurrentQuest is not { } q)
            {
                var offer = Game.OfferQuest();
                Say("有什麼要幫忙的嗎？", () => Offer(who, offer));
            }
            else if (q.Ready) Say($"「{q.Title}」辦好了。", () =>
            {
                Game.TurnInQuest(q);
                host.Refresh();
                Talk(who, $"太好了。這個你拿去，{Game.Bag.Objects[^1].Name}。");
            });
            else Say($"「{q.Title}」是怎麼回事？", () => Talk(who, q.Text));
        }
        Say("這附近還有別的村子嗎？", () => Talk(who, Game.AskAround()));
        Say("最近怎麼樣？", () => Talk(who));
        Say("再見。", host.Close);
        host.Open(new WindowSpec(who.Name, rows) { Text = says });
    }

    private void Offer(GameObject who, Quest q) => host.Open(new WindowSpec(who.Name, new List<ListRow>
    {
        new(null, "我去。", "", () => { Game.AcceptQuest(q); host.Refresh(); Talk(who, "麻煩你了，小心一點。"); }),
        new(null, "現在不行。", "", () => Talk(who, "沒關係，想到再來找我。")),
    }) { Text = q.Text, Back = () => Talk(who) });

    // 查看一格：看得到的列出全部，去過但現在看不到的只列記得的地形與東西
    public WindowSpec Look(int x, int y)
    {
        var rows = new List<ListRow>();
        bool visible = Game.Visible[x, y], seen = Game.Seen[x, y];
        var things = !seen ? new List<GameObject>() : Game.Zone.ObjectsAt(x, y)
            .Where(o => visible || o.GetPart<Render>()?.RenderLayer < 10)
            .OrderByDescending(o => o.GetPart<Render>()?.RenderLayer ?? 0).ToList();
        foreach (var o in things)
        {
            if (!o.IsCreature)
            {
                rows.Add(new ListRow(o.GetPart<Render>(), Game.DisplayName(o), o.GetPart<Physics>()?.Takeable == true ? MenuHost.Describe(o) : "", null));
                if (o.Description.Length > 0)
                    rows.AddRange(UiText.Wrap("     " + o.Description, ListWindow.Cols - 4, 5).Select(l => new ListRow(null, l, "", null, Dim: true)));
                continue;
            }
            rows.Add(new ListRow(o.GetPart<Render>(), o.Name, "", null));
            if (o.Description.Length > 0)
                rows.AddRange(UiText.Wrap("     " + o.Description, ListWindow.Cols - 4, 5).Select(l => new ListRow(null, l, "", null, Dim: true)));
            var worn = Body.Slots.Select(s => o.GetPart<Body>()?.In(s.Id)).Where(i => i != null).Distinct().Select(i => o == Game.Player ? Game.DisplayName(i!) : i!.Name).ToList();
            if (worn.Count > 0) rows.Add(new ListRow(null, "     身上：" + string.Join("、", worn), "", null, Dim: true));
            var mood = o.HasTag("Player") ? "" : (o.GetPart<Brain>() switch { { Hostile: true } => "敵對", { Friendly: true } => "友好", _ => "中立" }) + "，";
            rows.Add(new ListRow(null, "     " + mood + o.WoundLevel, "", null, Dim: true));
        }
        if (rows.Count == 0) rows.Add(new ListRow(null, "還沒看過這裡", "", null, Dim: true));
        return new WindowSpec(visible || !seen ? "查看" : "查看（記得的樣子）", rows) { Away = (x, y) };
    }

    // 重要地點（照 Qud 的 GetPointsOfInterestEvent、Interesting）：只列看過的樓梯和會給任務的人（村長），
    // 不列箱子、地上的物品、敵對生物；照距離由近到遠排，a～z 選；站在那裡時寫已經在這裡了
    public void PointsOfInterest()
    {
        var me = Game.Player;
        int Far(GameObject o) => Math.Max(Math.Abs(o.X - me.X), Math.Abs(o.Y - me.Y));
        var rows = Game.Zone.AllObjects()
            .Where(o => Game.Seen[o.X, o.Y] && !o.IsDead && o.GetPart<Brain>()?.Hostile != true &&
                        (o.HasTag("Stairs") || o.GetPart<Talker>()?.QuestGiver == true))
            .OrderBy(Far)
            .Select(o => new ListRow(o.GetPart<Render>(), o.Name, Far(o) == 0 ? "腳下" : $"{GameState.Compass(o.X - me.X, o.Y - me.Y)}　{Far(o)} 格", () =>
            {
                host.Close();
                if (Far(o) == 0) { Game.Log.Add($"你已經在{o.Name}這裡了。"); host.Refresh(); return; }
                walkTo(o.X, o.Y);
            })).ToList();
        if (rows.Count == 0)
        {
            Game.Log.Add("附近沒有找到重要地點。");
            host.Refresh();
            return;
        }
        host.Open(new WindowSpec("走去哪裡？", rows));
    }
}
