using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 跟身邊的人與物互動（空白鍵）、動作選單（右鍵）、對話、箱子、查看一格、重要地點清單（Backspace）
internal sealed class PlaceMenus(MenuHost host, Action<int, int> walkTo, Action<int, int> lookAt, Action<ActionSpec> openActions, Action<string, Action<int, int>> pickCell)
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

    // 用那一格能用的東西（滑鼠點旁邊的格子）；那裡沒有可以用的就回傳 false
    public bool UseAt(int x, int y)
    {
        var o = Game.Zone.ObjectsAt(x, y).FirstOrDefault(o => o != Game.Player && !o.IsDead && (!o.IsCreature || Game.Visible[x, y]) && Game.UseOf(o) is { } a && Game.InReach(o, a));
        if (o == null) return false;
        UseOne(o);
        return true;
    }

    private string Verb(GameObject o) => Game.UseOf(o)?.Text ?? "";

    private string Direction(GameObject o)
    {
        int dx = o.X - Game.Player.X, dy = o.Y - Game.Player.Y;
        return dx == 0 && dy == 0 ? "腳下" : GameState.Compass(dx, dy);
    }

    private void UseOne(GameObject o)
    {
        // 還不認得的不直接用，先看能做什麼（照 Qud 的 Examiner）
        if (o.GetPart<Examiner>() is { Understood: false }) openActions(ActionsOf(o));
        else if (Game.UseOf(o) is { } use) Start(o, use);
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

    // 那樣東西的零件各自加的動作（GameState.ActionsFor）；預設值最高的一開始就亮著。太遠的照樣列出，選了才說做不到
    public ActionSpec ActionsOf(GameObject o)
    {
        var actions = Game.ActionsFor(o);
        return new ActionSpec(Game.DisplayName(o), o.GetPart<Render>(), actions.Select(a => new ActionItem(a.Key, a.Text,
            Game.InReach(o, a) ? () => Start(o, a) : () => CannotFromHere(o))).ToList(), (o.X, o.Y))
        {
            Selected = actions.FindIndex(a => a.Default == actions.Max(b => b.Default)),
        };
    }

    private void CannotFromHere(GameObject o)
    {
        Action back = () => openActions(ActionsOf(o));
        openActions(new ActionSpec(Game.DisplayName(o), o.GetPart<Render>(), new List<ActionItem> { new('B', "返回", back) }, (o.X, o.Y))
            { Text = "你從這裡做不到。", Back = back });
    }

    // 做一件事之前要問的都問過才做：不是敵人也不是目前目標時攻擊（照 Qud 的 Physics「ReallyAttack」）、
    // 動別人的東西、用掉重要的東西、動作自己的警告
    public void Start(GameObject o, ObjectAction a)
    {
        var name = Game.DisplayName(o);
        var ask = new List<string>();
        if (a.Command == Physics.Attack && !Game.IsHostile(o) && o != Game.Target) ask.Add($"真的要攻擊{name}嗎？");
        if (a.TouchesOwned && Game.WouldOffend(o)) ask.Add($"{name}是別人的東西，被看到會惹上麻煩。真的要{a.Text}嗎？");
        if (a.Consumes && o.IsImportant) ask.Add($"{name}很重要。真的要{a.Text}嗎？");
        if (a.Warning != "") ask.Add(a.Warning);
        Next();

        void Next()
        {
            if (ask.Count == 0) { Do(o, a); return; }
            var question = ask[0];
            ask.RemoveAt(0);
            var at = Game.Holds(o) ? (Game.Player.X, Game.Player.Y) : (o.X, o.Y);
            openActions(new ActionSpec(name, o.GetPart<Render>(), new List<ActionItem> { new('Y', "是", Next), new('N', "否", host.Close) }, at)
                { Text = question, Selected = 1 });
        }
    }

    // 要開視窗的在這裡做，其他的交給零件
    private void Do(GameObject o, ObjectAction a)
    {
        switch (a.Command)
        {
            case Physics.Look: host.Close(); lookAt(o.X, o.Y); return;
            case Physics.ShowEffects: ShowEffects(o); return;
            case Talker.Chat: Talk(o); return;
            case Container.OpenIt: Game.OpenedContainer(o); host.Refresh(); OpenContainer(o); return;
            case LiquidVolume.Pour: PourTo(o.GetPart<LiquidVolume>()!); return;
            case LiquidVolume.Fill: FillFrom(o.GetPart<LiquidVolume>()!); return;
            case MissileWeapon.ReloadAmmo: host.Close(); Reload(o); return;
            case Bed.SleepOn: AskSleep(o); return;
            case DiggingTool.DigTo: host.Close(); pickCell("挖到哪一格？", (x, y) => { Game.StartDigTo(x, y); host.Refresh(); }); return;
            case Tonic.ApplyTo: host.Close(); pickCell("用在誰身上？", (x, y) => { Game.GivePotion(o, x, y); host.Refresh(); }); return;
            case Physics.WriteNote: host.Close(); WriteNote(o); return;
        }
        host.Close();
        Game.Perform(o, a.Command);
        host.Refresh();
    }

    // 睡覺：選睡到幾點；不能睡就只寫原因
    private void AskSleep(GameObject bed)
    {
        if (Game.CannotSleep(bed) is { } why)
        {
            host.Close();
            Game.Log.Add(why);
            host.Refresh();
            return;
        }
        host.Open(new WindowSpec("要睡多久？", Bed.Lengths.Select(turns => new ListRow(null,
            $"睡到 {new Calendar(Game.Now.Ticks + turns).TimeText}", $"{turns} 回合", () => Finish(() => Game.Sleep(bed, turns)))).ToList()));
    }

    // 寫筆記（T6）：開文字輸入框，確定後記在物品的零件上
    private void WriteNote(GameObject o) => host.AskText(new TextSpec($"寫筆記：{o.BaseName}", Game.NoteOf(o) ?? "", 80, text =>
    {
        host.Close();
        Game.SetNote(o, text);
        host.Refresh();
    }, host.Close));

    // 裝上別種箭（T3）：列出背包裡裝得下的，選了花一個動作
    public void Reload(GameObject bowObject)
    {
        if (Game.PlayerDead || bowObject.GetPart<MissileWeapon>() is not { } bow) return;
        var choices = Game.AmmoChoices(bowObject);
        if (choices.Count == 0)
        {
            Game.Log.Add("背包裡沒有可以裝的箭。");
            host.Refresh();
            return;
        }
        host.Open(new WindowSpec("裝上別種箭", choices.Select(c => new ListRow(null, c.Name,
            $"{c.Count} 支{(Game.AmmoFor(bow)?.Blueprint == c.Blueprint ? "（現在裝的）" : "")}", () =>
            {
                Game.LoadAmmo(bowObject, c.Blueprint);
                host.Close();
                host.Refresh();
            })).ToList()));
    }

    // 身上的狀態效果：名字、剩幾回合、說明
    public void ShowEffects(GameObject o)
    {
        var rows = new List<ListRow>();
        foreach (var e in o.Effects.Where(e => e.Name != ""))
        {
            rows.Add(new ListRow(null, e.Name, e.Duration == Effect.Indefinite ? "" : $"剩 {e.Duration} 回合", null));
            if (e.Details != "") rows.AddRange(UiText.Wrap("  " + e.Details, ListWindow.Cols - 4, 2).Select(l => new ListRow(null, l, "", null, Dim: true)));
        }
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有生效中的效果", "", null, Dim: true));
        host.Open(new WindowSpec($"{Game.DisplayName(o)}的狀態", rows));
    }

    // ---- 液體：先選倒到哪、從哪裡裝，再問幾份 ----

    private void PourTo(LiquidVolume source)
    {
        var rows = Game.ContainersFor(source, source: false).Select(o => host.Row(o, () => AskPour(source, o.GetPart<LiquidVolume>()!))).ToList();
        rows.AddRange(from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            let at = (x: Game.Player.X + dx, y: Game.Player.Y + dy)
            where Zone.Inside(at.x, at.y) && Game.Zone.ObjectsAt(at.x, at.y).All(o => o.GetPart<Physics>()?.Solid != true)
            select new ListRow(null, "地上", dx == 0 && dy == 0 ? "腳下" : GameState.Compass(dx, dy), () => host.Ask(new NumberSpec(
                "要倒幾份？", source.Volume, source.Volume, n => Finish(() => Game.PourOnGround(source, n, at))))));
        host.Open(new WindowSpec("倒到哪裡？", rows));
    }

    private void FillFrom(LiquidVolume to)
    {
        var rows = Game.ContainersFor(to, source: true).Select(o => host.Row(o, () => AskPour(o.GetPart<LiquidVolume>()!, to))).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有可以倒進來的液體", "", null, Dim: true));
        host.Open(new WindowSpec("從哪裡裝？", rows));
    }

    private void AskPour(LiquidVolume from, LiquidVolume to)
    {
        var most = Math.Min(from.Volume, to.Room);
        host.Ask(new NumberSpec("要倒幾份？", most, most, n => Finish(() => Game.PourLiquid(from, to, n))));
    }

    private void Finish(Action act)
    {
        host.Close();
        act();
        host.Refresh();
    }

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
        // 拿走最後一樣就關掉，不接著問要不要放東西進去
        void Taken() => Again(() => { if (items.Count == 0) host.Close(); else OpenContainer(box); });
        var rows = ItemMenus.TakeAllRow(host, box, () => OpenContainer(box)).ToList();
        rows.AddRange(items.Select(o => host.Row(o, () => { Game.TakeFrom(box, o); Taken(); })));
        rows.Add(new ListRow(null, "放東西進去", "", () => PutInto(box)));
        host.Open(new WindowSpec(box.Name, rows));
    }

    private void PutInto(GameObject box)
    {
        var rows = Game.Bag.Objects.Where(o => o != box).Select(o => host.Row(o, () => AskPutCount(box, o))).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "背包裡沒有東西", "", null, Dim: true));
        host.Open(new WindowSpec($"放進{box.Name}", rows) { Back = () => OpenContainer(box) });
    }

    // 放進箱子：重要的東西先問一次（T6）
    private void AskPutCount(GameObject box, GameObject o)
    {
        void Ask() => host.AskCount($"要放幾個{MenuHost.PlainName(o)}？", o, n =>
        {
            Game.PutInto(box, o, n);
            Again(() => PutInto(box));
        }, () => PutInto(box));
        if (!o.IsImportant) { Ask(); return; }
        host.Open(new WindowSpec("確定嗎", new List<ListRow>
        {
            new(null, "是", "", Ask),
            new(null, "否", "Esc", () => PutInto(box)),
        }) { Text = $"{o.BaseName}很重要。真的要放進{box.Name}嗎？", Back = () => PutInto(box) });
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
            where o != Game.Player && Game.Visible[o.X, o.Y] && Game.CanTalk(o)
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

    public void Talk(GameObject who)
    {
        if (!Game.CanTalk(who, out var reason))
        {
            Game.Log.Add(reason);
            host.Refresh();
            return;
        }
        Talk(who, who.GetPart<Talker>()!.NextLine());
    }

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
            else if (q.Ready) Say($"「{q.Title}」辦好了。", () => ChooseReward(who, q));
            else Say($"「{q.Title}」是怎麼回事？", () => Talk(who, q.Text));
        }
        if (Game.IsLost) Say("我迷路了，這裡是哪裡？", () =>
        {
            var answer = Game.AskWhereIAm();
            host.Refresh();
            Talk(who, answer);
        });
        // 交易（V4）：對方不能交易就不列（CanTrade 看說話、在旁邊、有 Inventory、NoTrade 與打鬥）
        if (Game.CanTrade(who, out _)) Say("交易。", () => { host.Close(); host.OpenTrade(who); });
        Say("這附近還有別的村子嗎？", () => Talk(who, Game.AskAround()));
        Say("最近怎麼樣？", () => Talk(who));
        Say("再見。", host.Close);
        host.Open(new WindowSpec(who.Name, rows) { Text = says });
    }

    // 三樣報酬挑一樣；按 Esc 先不拿，之後再來還是同樣三樣
    private void ChooseReward(GameObject who, Quest q) => host.Open(new WindowSpec(who.Name,
        Game.RewardsOf(q).Select((r, i) => new ListRow(r[0].GetPart<Render>(), string.Join("、", r.Select(o => o.Name)), MenuHost.Describe(r[0]), () =>
        {
            var reward = Game.TurnInQuest(q, i);
            host.Refresh();
            Talk(who, $"{reward}，拿好。");
        })).ToList()) { Text = "太好了。這幾樣你挑一樣帶走。", Back = () => Talk(who) });

    private void Offer(GameObject who, Quest q) => host.Open(new WindowSpec(who.Name, new List<ListRow>
    {
        new(null, "我去。", "", () => { Game.AcceptQuest(q); host.Refresh(); Talk(who, "麻煩你了，小心一點。"); }),
        new(null, "現在不行。", "", () => Talk(who, "沒關係，想到再來找我。")),
    }) { Text = q.Text, Back = () => Talk(who) });

    // 查看那一格時看得到、記得的東西，最上面的在前；地面排最後，有別的東西就不算
    private List<GameObject> LookThings(int x, int y)
    {
        if (!Game.Seen[x, y]) return new();
        var all = Game.Zone.ObjectsAt(x, y).Where(o => Game.Visible[x, y] || o.GetPart<Render>()?.RenderLayer < 10)
            .OrderByDescending(o => o.GetPart<Render>()?.RenderLayer ?? 0).ToList();
        return all.Any(o => o.GetPart<Render>()?.RenderLayer > 0) ? all.Where(o => o.GetPart<Render>()?.RenderLayer > 0).ToList() : all;
    }

    // 查看的第幾樣；只有地面就是 null
    public GameObject? ThingAt(int x, int y, int index) => LookThings(x, y).Where(o => o.GetPart<Render>()?.RenderLayer > 0).ElementAtOrDefault(index);

    // 查看一格：一次看一樣，好幾樣時標題寫「第幾個／共幾個」（照 Qud 的 Look.ShowLooker）。index 超過範圍就停在頭尾
    public WindowSpec Look(int x, int y, ref int index)
    {
        var things = LookThings(x, y);
        index = Math.Clamp(index, 0, Math.Max(0, things.Count - 1));
        var title = $"查看{(things.Count > 1 ? $"（{index + 1}／{things.Count}）" : "")}{(Game.Visible[x, y] || !Game.Seen[x, y] ? "" : "　記得的樣子")}";
        var rows = things.Count == 0 ? new List<ListRow> { new(null, "還沒看過這裡", "", null, Dim: true) } : LookRows(things[index]);
        if (things.Count > 1) rows.Add(new ListRow(null, "", "[+][-]看別樣", null));
        return new WindowSpec(title, rows) { Away = (x, y) };
    }

    private List<ListRow> LookRows(GameObject o)
    {
        var rows = new List<ListRow>();
        void Dim(string line, int most) => rows.AddRange(UiText.Wrap("     " + line, ListWindow.Cols - 4, most).Select(l => new ListRow(null, l, "", null, Dim: true)));
        rows.Add(new ListRow(o.GetPart<Render>(), o.IsCreature ? o.Name : Game.DisplayName(o), o.GetPart<Physics>()?.Takeable == true ? MenuHost.Describe(o) : "", null));
        if (o.Description.Length > 0) Dim(o.Description, 5);
        if (GameState.DemeanorOf(o) is { Length: > 0 } demeanor) rows.Add(new ListRow(null, "     " + demeanor, "", null, Tint: Palette.OfQud('g')));
        if (Game.SwarmTextOf(o) is { Length: > 0 } swarm) rows.Add(new ListRow(null, "     " + swarm, "", null, Tint: Palette.OfQud('C')));
        if (!o.IsCreature)
        {
            if (Game.NoteOf(o) is { } note) Dim("筆記：" + note, 5);
            return rows;
        }
        var worn = Body.Slots.Select(s => o.GetPart<Body>()?.In(s.Id)).Where(i => i != null).Distinct().Select(i => o == Game.Player ? Game.DisplayName(i!) : i!.Name).ToList();
        if (worn.Count > 0) Dim("身上：" + string.Join("、", worn), 5);
        rows.Add(new ListRow(null, "     " + Game.ConditionOf(o), "", null, Dim: true));
        var effects = string.Join("、", o.Effects.Select(e => e.Name).Where(n => n != ""));
        if (effects != "") Dim("狀態：" + effects, 5);
        return rows;
    }

    private IEnumerable<GameObject> ThingsAround => from dy in Enumerable.Range(-1, 3)
        from dx in Enumerable.Range(-1, 3)
        where Zone.Inside(Game.Player.X + dx, Game.Player.Y + dy)
        from o in ThingsAt(Game.Player.X + dx, Game.Player.Y + dy)
        where o != Game.Player
        select o;

    // O：打開旁邊的箱子或門；只有一樣就直接開
    public void OpenNearby()
    {
        ObjectAction? Opens(GameObject o) => Game.ActionsFor(o).FirstOrDefault(a => a.Command is Container.OpenIt or Door.Toggle && Game.InReach(o, a));
        var near = ThingsAround.Where(o => Opens(o) != null).ToList();
        Choose("打開什麼？", near, "附近沒有可以打開的東西。", o => Start(o, Opens(o)!));
    }

    // Ctrl＋空白、Ctrl＋G：旁邊的東西都列出來（牆除外），選了開它的動作選單
    public void InteractNearby() => Choose("跟哪一樣互動？", ThingsAround.Where(o => !o.HasTag("Wall")).ToList(), "附近沒有東西。", o => openActions(ActionsOf(o)));

    private void Choose(string title, List<GameObject> near, string none, Action<GameObject> act)
    {
        if (near.Count == 0)
        {
            Game.Log.Add(none);
            host.Refresh();
        }
        else if (near.Count == 1) act(near[0]);
        else host.Open(new WindowSpec(title, near.Select(o => new ListRow(o.GetPart<Render>(), Game.DisplayName(o), Direction(o), () =>
        {
            host.Close();
            act(o);
        })).ToList()));
    }

    // 重要地點（照 Qud 的 GetPointsOfInterestEvent、Interesting）：只列看過的樓梯和會給任務的人（村長），
    // 不列箱子、地上的物品、敵對生物；照距離由近到遠排，a～z 選；站在那裡時寫已經在這裡了
    public void PointsOfInterest()
    {
        var me = Game.Player;
        int Far(GameObject o) => Math.Max(Math.Abs(o.X - me.X), Math.Abs(o.Y - me.Y));
        var rows = Game.Zone.AllObjects()
            .Where(o => Game.Seen[o.X, o.Y] && !o.IsDead && !Game.IsHostile(o) &&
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
