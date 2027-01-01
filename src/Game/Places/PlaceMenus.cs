using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 跟身邊的人與物互動（空白鍵）、動作選單（右鍵）、對話、箱子、查看一格、重要地點清單（Backspace）
internal sealed partial class PlaceMenus(MenuHost host, Action<GameObject> walkTo, Action<int, int> lookAt, Action<ActionSpec> openActions, Action<string, Action<int, int>> pickCell)
{
    private GameState Game => host.Game;

    // 打開製作頁（鐵砧）
    public required Action OpenCrafting { get; init; }
    // 寫日誌的輸入框
    public required Action WriteDiary { get; init; }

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
        else host.Open(new WindowSpec("使用什麼？", near.Select(o => new ListRow(o.GetPart<Render>(), o.Name, $"{Game.UseText(o)}　{Direction(o)}", () =>
        {
            host.Close();
            UseOne(o);
        })).ToList()));
    }

    // 用那一格能用的東西（滑鼠點旁邊的格子）；那裡沒有可以用的就回傳 false
    public bool UseAt(int x, int y)
    {
        var o = UsableAt(x, y).FirstOrDefault(o => Game.InReach(o, Game.UseOf(o)!));
        if (o == null) return false;
        UseOne(o);
        return true;
    }

    // 那一格能用的東西，人在前面：坐在椅子上、站在床邊的人，點下去是跟他說話，不是用椅子
    public IEnumerable<GameObject> UsableAt(int x, int y) => Game.Zone.ObjectsAt(x, y)
        .Where(o => o != Game.Player && !o.IsDead && (!o.IsCreature || Game.Visible[x, y]) && Game.UseOf(o) != null)
        .OrderByDescending(o => o.IsCreature).ToList();

    // 手上拿著鎬時，那一格敲得了的岩石；有沒有礦不說
    public GameObject? RockAt(int x, int y) => Game.DigTool == null ? null : Game.Zone.ObjectsAt(x, y).FirstOrDefault(o => o.HasTag(Render.RockTag) && !o.IsDead);

    // 自動走到旁邊了：用原本要找的那一個，不照格子重挑。岩石是一直敲到打穿，跟「挖到指定的格子」同一套，會照樣中斷
    public void UseReached(GameObject o)
    {
        if (!o.IsDead && o.HasTag(Render.RockTag)) Game.StartDigTo(o.X, o.Y);
        else if (!o.IsDead && Game.UseOf(o) is { } a && Game.InReach(o, a)) UseOne(o);
    }

    private string Direction(GameObject o)
    {
        int dx = o.X - Game.Player.X, dy = o.Y - Game.Player.Y;
        return dx == 0 && dy == 0 ? "腳下" : GameState.Compass(dx, dy);
    }

    private void UseOne(GameObject o)
    {
        // 還不認得的不直接用，先看能做什麼（照 Qud 的 Examiner）；灶台與鍋爐也是先挑
        if (o.GetPart<Examiner>() is { Understood: false } || GameState.OpensMenu(o)) openActions(ActionsOf(o));
        else if (Game.UseOf(o) is { } use) Start(o, use);
    }

    // 動作選單（照 Qud 的 AdventureMouseInteract、EquipmentAPI.TwiddleObject）：列出那一格最上面的東西能做的事。
    public ActionSpec? Actions(int x, int y)
    {
        if (!Game.Seen[x, y]) return null;
        if (ThingsAt(x, y).FirstOrDefault() is { } top) return ActionsOf(top);
        var rows = new List<ActionItem> { new('L', "查看", () => { host.Close(); lookAt(x, y); }) };
        if (Game.CanCampAt(x, y))
            rows.Add(new('C', "營火", () => { host.Close(); Game.MakeCamp(x, y); host.Refresh(); }));
        return new ActionSpec("地面", null, rows, (x, y));
    }

    // 那一格不只一樣東西時，先選要對哪一樣（Qud 的 AdventureMouseInteractAll）
    public ActionSpec? Everything(int x, int y)
    {
        var things = ThingsAt(x, y);
        return things.Count < 2 ? Actions(x, y) : new ActionSpec("對哪一樣？", null,
            things.Take(26).Select((o, i) => new ActionItem((char)('A' + i), Game.DisplayName(o), () => openActions(ActionsOf(o)))).ToList(), (x, y));
    }

    // 那一格記得或看得到的東西，最上面的在前；不含地面
    private List<GameObject> ThingsAt(int x, int y) => !Game.Seen[x, y] ? new() : Game.Zone.ObjectsAt(x, y)
        .Where(o => !o.IsDead && o.GetPart<Render>() is { RenderLayer: > 0 } r && (Game.Visible[x, y] || r.Remembered))
        .OrderByDescending(o => o.GetPart<Render>()!.RenderLayer).ToList();

    // 那樣東西的零件各自加的動作（GameState.ActionsFor）；預設值最高的一開始就亮著。
    // 太遠做不到的不列（R3）：查看、鎖定目標、看狀態的 Reach 是 Anywhere，多遠都列
    public ActionSpec ActionsOf(GameObject o)
    {
        var actions = Game.ActionsFor(o).Where(a => Game.InReach(o, a)).ToList();
        return new ActionSpec(Game.DisplayName(o), o.GetPart<Render>(), actions.Select(a => new ActionItem(a.Key, a.Text, () => Start(o, a))).ToList(), (o.X, o.Y))
        {
            Selected = actions.FindIndex(a => a.Default == actions.Max(b => b.Default)),
        };
    }

    // 做一件事之前要問的都問過才做：不是敵人也不是目前目標時攻擊（照 Qud 的 Physics「ReallyAttack」）、
    // 動別人的東西、用掉重要的東西、動作自己的警告
    public void Start(GameObject o, ObjectAction a)
    {
        var name = Game.DisplayName(o);
        var ask = new List<string>();
        if (a.Command == Physics.Attack && !Game.IsHostile(o) && o != Game.Target) ask.Add($"真的要攻擊{name}嗎？");
        if (a.TouchesOwned && Game.WouldOffend(o) && !(a.Command == Bed.SleepOn && Game.IsRented(o))) ask.Add($"{(a.Command == Bed.SleepOn && GameState.IsGuestBed(o) ? "這是客房的床，要先跟老闆租。沒租就睡，" : $"{name}是別人的東西，")}被看到會惹上麻煩。真的要{a.Text}嗎？");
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
            case { } c when IsCompanionMenu(c): CompanionMenu(o, c); return;
            case Container.OpenIt: Game.OpenedContainer(o); host.Refresh(); picks.Begin(); OpenContainer(o); return;
            case LiquidVolume.Pour: PourTo(o.GetPart<LiquidVolume>()!); return;
            case LiquidVolume.Fill: FillFrom(o.GetPart<LiquidVolume>()!); return;
            case MissileWeapon.ReloadAmmo: host.Close(); Reload(o); return;
            case Bed.SleepOn: AskSleep(o); return;
            case Anvil.Craft: OpenCrafting(); return;
            case Writer.Write: WriteDiary(); return;
            case Campfire.LongRest: ChooseMeal(o); return;
            case Oven.CookWith: ChooseIngredients(o); return;
            case Oven.CookRecipe: ChooseRecipe(o); return;
            case Cookbook.Read: ReadCookbook(o); return;
            case Monument.Read: host.Close(); Game.Read(o); lookAt(o.X, o.Y); host.Refresh(); return;
            case Book.Read: ReadBook(o); return;
            case DiggingTool.DigTo: host.Close(); pickCell("挖到哪一格？", (x, y) => { Game.StartDigTo(x, y); host.Refresh(); }); return;
            case Tonic.ApplyTo: host.Close(); pickCell("用在誰身上？", (x, y) => { Game.GivePotion(o, x, y); host.Refresh(); }); return;
            case Bandage.ApplyTo: host.Close(); pickCell("包紮誰？", (x, y) => { Game.BandageAt(o, x, y); host.Refresh(); }); return;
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
        // 租下來的客床每次都是長休
        var lengths = Game.IsRented(bed) ? new[] { GameState.LongRestTurns } : Bed.Lengths;
        host.Open(new WindowSpec("要睡多久？", lengths.Select(turns => new ListRow(null,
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
}
