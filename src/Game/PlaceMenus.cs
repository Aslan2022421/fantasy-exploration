using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 跟身邊的人與物互動（空白鍵）、動作選單（右鍵）、對話、箱子、查看一格、重要地點清單（Backspace）
internal sealed class PlaceMenus(MenuHost host, Action<int, int> walkTo, Action<int, int> lookAt, Action<int, int> fireAt)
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
    // 太遠做不到的也列出來，灰色並寫原因；沒看過的格子沒有選單，回傳 null
    public WindowSpec? Actions(int x, int y) => ThingsAt(x, y) is { Count: > 0 } things ? ActionsOf(things[0], things.Count > 1) : null;

    // 那一格不只一樣東西時，先選要對哪一樣（Qud 的 AdventureMouseInteractAll）
    public WindowSpec? Everything(int x, int y)
    {
        var things = ThingsAt(x, y);
        return things.Count < 2 ? Actions(x, y) : new WindowSpec("對哪一樣？",
            things.Select(o => new ListRow(o.GetPart<Render>(), Game.DisplayName(o), "", () => host.Open(ActionsOf(o, false)))).ToList()) { Away = (x, y) };
    }

    // 那一格記得或看得到的東西，最上面的在前；有別的東西時不列地面
    private List<GameObject> ThingsAt(int x, int y)
    {
        if (!Game.Seen[x, y]) return new();
        var all = Game.Zone.ObjectsAt(x, y)
            .Where(o => !o.IsDead && o.GetPart<Render>() is { } r && (Game.Visible[x, y] || r.RenderLayer < 10))
            .OrderByDescending(o => o.GetPart<Render>()!.RenderLayer).ToList();
        var things = all.Where(o => o.GetPart<Render>()!.RenderLayer > 0).ToList();
        return things.Count > 0 ? things : all.Take(1).ToList();
    }

    private WindowSpec ActionsOf(GameObject o, bool more)
    {
        var (x, y) = (o.X, o.Y);
        int dx = x - Game.Player.X, dy = y - Game.Player.Y, far = Math.Max(Math.Abs(dx), Math.Abs(dy));
        var rows = new List<ListRow>();
        void Add(string text, bool possible, string why, Action act, string detail = "") =>
            rows.Add(possible ? new ListRow(null, text, detail, act) : new ListRow(null, text, why, null, Dim: true));
        // 先關掉選單再做，做完重畫
        Action Do(Action act) => () => { host.Close(); act(); host.Refresh(); };

        if (o == Game.Player) Add("等一回合", true, "", Do(Game.Wait));
        else if (o.IsCreature)
        {
            var hostile = o.GetPart<Brain>()?.Hostile == true;
            if (GameState.CanTalk(o)) Add("說話", far <= 1, "太遠", () => Talk(o));
            Add("攻擊", far <= 1, "太遠", Sure(o, hostile, Do(() => Game.ForceAttack(dx, dy))));
            if (Game.MissileWeaponObject != null)
            {
                var cannot = Game.CannotFire();
                Add("射擊", cannot == null, cannot?.TrimEnd('。') ?? "", Sure(o, hostile, () => { host.Close(); fireAt(x, y); }),
                    cannot == null ? $"命中率 {Game.Aim(x, y).Percent}%" : "");
            }
        }
        else if (o.HasPart<Door>()) Add(Verb(o), far <= 1, "太遠", Do(() => Game.UseDoor(o)));
        else if (o.HasPart<Container>()) Add("打開", far <= 1, "太遠", () => OpenContainer(o));
        else if (o.GetPart<Physics>()?.Takeable == true) Add("撿起", far == 0, "要站在上面", Do(() => Game.PickUp(o)));
        else if (o.HasPart<StairsDown>()) Add("下樓", far == 0, "要站在上面", Do(() => Game.Climb(down: true)));
        else if (o.HasPart<StairsUp>()) Add("上樓", far == 0, "要站在上面", Do(() => Game.Climb(down: false)));
        Add("查看", true, "", () => { host.Close(); lookAt(x, y); });
        if (more) Add("這一格的其他東西", true, "", () => host.Open(Everything(x, y)!));
        return new WindowSpec(Game.DisplayName(o), rows) { Away = (x, y) };
    }

    // 打不是敵人的對象之前先問一次：打了村民全村會翻臉
    private Action Sure(GameObject target, bool hostile, Action act) => hostile ? act : () => host.Open(new WindowSpec(target.Name, new List<ListRow>
    {
        new(null, "是", "", act),
        new(null, "否", "", host.Close),
    }) { Text = $"{target.Name}不是敵人，真的要攻擊嗎？", Away = (target.X, target.Y) });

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
