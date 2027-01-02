using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 查看一格、附近的東西、重要地點
internal sealed partial class PlaceMenus
{
    // 查看那一格時看得到、記得的東西，最上面的在前；地面排最後，有別的東西就不算
    private List<GameObject> LookThings(int x, int y)
    {
        if (!Game.Seen[x, y]) return new();
        var all = Game.Zone.ObjectsAt(x, y).Where(o => Game.Visible[x, y] || o.GetPart<Render>()?.Remembered == true)
            .OrderByDescending(o => o.GetPart<Render>()?.RenderLayer ?? 0).ToList();
        return all.Any(o => o.GetPart<Render>()?.RenderLayer > 0) ? all.Where(o => o.GetPart<Render>()?.RenderLayer > 0).ToList() : all;
    }

    // 查看的第幾樣；只有地面就是 null
    public GameObject? ThingAt(int x, int y, int index) => LookThings(x, y).Where(o => o.GetPart<Render>()?.RenderLayer > 0).ElementAtOrDefault(index);

    // 查看一格：一次看一樣，好幾樣時標題寫「第幾個／共幾個」（照 Qud 的 Look.ShowLooker）。index 超過範圍就停在頭尾
    public WindowSpec Look(int x, int y, ref int index)
    {
        var things = LookThings(x, y);
        // 查看墓碑、壁畫、雕像就等於讀了
        if (Game.Visible[x, y]) foreach (var o in things) Game.Read(o);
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
        var shownName = o.IsCreature ? o.Name : Game.DisplayName(o);
        rows.Add(new ListRow(o.GetPart<Render>(), shownName, o.GetPart<Physics>()?.Takeable == true ? MenuHost.Describe(o) : "", null, Tint: MenuHost.TintOf(o), Colors: UiText.BadSuffix(shownName)));
        // 名字已經換成他叫什麼的，這裡才寫是哪一種人
        if (o.HasPart<Person>() && o.GetPart<Render>()!.DisplayName is var kind && kind != shownName) Dim(kind + "。", 1);
        if (o.Description.Length > 0) Dim(o.Description, 5);
        if (Game.LodgingTextOf(o) is { Length: > 0 } lodging) Dim(lodging, 2);
        if (GameState.DemeanorOf(o) is { Length: > 0 } demeanor) rows.Add(new ListRow(null, "     " + demeanor, "", null, Tint: Palette.OfQud('g')));
        if (Game.SwarmTextOf(o) is { Length: > 0 } swarm) rows.Add(new ListRow(null, "     " + swarm, "", null, Tint: Palette.OfQud('C')));
        if (o.GetPart<BeastLife>() is { } life) Dim(life.Text, 1);
        if (!o.IsCreature)
        {
            foreach (var line in MenuHost.ModLines(o)) rows.Add(new ListRow(null, "     " + line, "", null, Tint: Palette.OfQud('C')));
            if (Game.ShownContents(o) is { Length: > 0 } shown) Dim("裡面：" + shown, 5);
            if (Game.DeliveryTextOf(o) is { Length: > 0 } delivery) Dim(delivery, 2);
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

    // 重要地點（照 Qud 的 GetPointsOfInterestEvent、Interesting）：只列看過的樓梯、見過的首領（走到哪裡都列）、有事要託或託了你的人（名字後面寫）、
    // 手上委託的收件人（沒見過也列），
    // 和開店的人（商人與工匠，名字後面寫賣什麼，R4）；看過店或首領家的掛牌，人還沒見到也列，選了走到門口（使用者定），人已經在清單上就寫在他後面；一般村民不列，不列箱子、地上的物品、敵對生物；
    // 照距離由近到遠排，a～z 選；站在那裡時寫已經在這裡了。選人會跟著他走，到旁邊就說話，跟左鍵點他一樣
    public void PointsOfInterest()
    {
        var me = Game.Player;
        int Far(GameObject o) => Math.Max(Math.Abs(o.X - me.X), Math.Abs(o.Y - me.Y));
        var shops = Game.SeenShops().ToList();
        // 有事的人寫名字，才跟村民講的對得起來
        string Label(GameObject o)
        {
            var matter = o.HasPart<Talker>() ? Game.MatterText(o) : "";
            return string.Join("，", new[] { matter == "" ? o.Name : Person.Of(o).Name, matter, Game.ReceiveText(o), shops.FirstOrDefault(s => s.Keeper == o).Text ?? "", o.IsTrader ? "賣" + ShopKind.Of(o).Sells : "" }.Where(t => t != ""));
        }
        var listed = Game.Zone.AllObjects()
            .Where(o => !o.IsDead && !Game.IsHostile(o) && (o.HasPart<Talker>() && Game.ReceiveText(o) != "" || (Game.Seen[o.X, o.Y] || o.GetPart<Talker>()?.Met == true) &&
                        (o.HasTag("Stairs") || o.GetPart<Talker>()?.QuestGiver == true || o.IsTrader || o.HasPart<Talker>() && Game.MatterText(o) != "")))
            .ToList();
        ListRow Row(GameObject o, string text) => new(o.GetPart<Render>(), text,
                Far(o) == 0 ? "腳下" : $"{GameState.Compass(o.X - me.X, o.Y - me.Y)}　{Far(o)} 格", () =>
            {
                host.Close();
                if (Far(o) == 0) { Game.Log.Add($"你已經在{o.Name}這裡了。"); host.Refresh(); return; }
                walkTo(o);
            });
        var rows = listed.Select(o => (Thing: o, Text: Label(o)))
            .Concat(shops.Where(s => s.Keeper == null || !listed.Contains(s.Keeper)).Select(s => (Thing: s.Door, s.Text)))
            .OrderBy(r => Far(r.Thing)).Select(r => Row(r.Thing, r.Text)).ToList();
        if (rows.Count == 0)
        {
            Game.Log.Add("附近沒有找到重要地點。");
            host.Refresh();
            return;
        }
        host.Open(new WindowSpec("走去哪裡？", rows));
    }
}
