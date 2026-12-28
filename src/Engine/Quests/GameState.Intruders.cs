namespace FantasyExploration.Engine;

// 一、兩隻狼或哥布林跑進聚落：附近真的有來源，才會有人託這件事（使用者定）。
// 哥布林來郊外有兩種來由（使用者定）：偷了東西，或是來偵查地形；都不用進洞。
// 來源有兩種：附近還沒清掉的巢穴，或旁邊的地形會出現狼群。解決一次之後，同一個村子隔 30 天才會再有。接下任務才放
public sealed partial class GameState
{
    // 解決一次之後隔幾天（使用者定，跟草藥採完再長一樣）、一次最多幾隻
    public const int IntruderDays = 30, MostIntruders = 2;

    // 跑進來的帶著這個標籤，值是任務的編號
    public const string IntruderTag = "Intruder";

    private const string Goblin = "Goblin";
    private static readonly string[] Intruders = { "Wolf", Goblin };
    private static readonly string[] LostThings = { "銀戒指", "舊族譜", "銅鈴", "家傳的酒杯" };

    // 現在可能跑進這個聚落的是哪幾種；剛解決過、附近沒有來源是空的
    public List<string> IntrudersNear()
    {
        var names = Intruders.Select(GameObjectFactory.NameOf).ToHashSet();
        if (Deeds.Any(d => (d.WX, d.WY) == (Town.WX, Town.WY) && (d.Kind == DeedKind.Fetch || d.Kind == DeedKind.Slay && names.Contains(d.Foe))
            && Actions.Turns < d.Turn + (long)IntruderDays * Calendar.TurnsPerDay)) return new();
        var lairs = LairsAround(Town).Where(l => !IsCleared(l)).Select(l => l.Owner).ToHashSet();
        return Intruders.Where(kind => lairs.Contains(kind) || (kind == "Wolf" && WolvesRoam())).ToList();
    }

    // 聚落那一格與周圍 8 格（世界地圖的格）有沒有會出現狼群的地形
    private bool WolvesRoam()
    {
        const int size = ZoneManager.ZonesPerCell;
        return (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
            let x = Town.WX + dx * size
            let y = Town.WY + dy * size
            where ZoneManager.Exists(x, y, Zone.SurfaceZ)
            select World.TerrainAt(x, y)).Distinct().Any(land => Populations.BlueprintsIn(Terrains.Tag(land, "Creatures")).Contains("Wolf"));
    }

    // 跑進哪一區：郊外挑一區；9 區都有建築的聚落沒有郊外，挑中心以外的
    private (int dx, int dy) IntrudedSide(Random r)
    {
        var around = Neighbors8.Where(d => ZoneManager.Exists(Town.WX + d.dx, Town.WY + d.dy, Town.Z)).ToList();
        var outskirts = around.Where(d => World.HomeOf(Town.WX + d.dx, Town.WY + d.dy) == null).ToList();
        var ways = outskirts.Count > 0 ? outskirts : around;
        return ways[r.Next(ways.Count)];
    }

    // 第 turn 件輪到牠們時是什麼事；附近沒有來源是 null
    private Quest? OfferIntruders(int turn)
    {
        var r = new Random(World.ZoneSeed(Town.WX, Town.WY, Town.Z, 100 + turn));
        return IntrudersNear() is { Count: > 0 } kinds ? IntruderQuest(new Quest(), kinds[r.Next(kinds.Count)], r) : null;
    }

    private Quest IntruderQuest(Quest q, string kind, Random r)
    {
        var count = r.Next(1, MostIntruders + 1);
        (q.Kind, q.Target, q.TargetName, q.Need) = (QuestKind.Slay, kind, GameObjectFactory.NameOf(kind), count);
        var way = IntrudedSide(r);
        q.HuntZone = ZoneManager.MakeId(Town.WX + way.dx, Town.WY + way.dy, Town.Z);
        q.Place = $"村子{Compass(way.dx, way.dy)}邊";
        if (kind == Goblin) return GoblinQuest(q, count, r);
        q.Title = $"打倒{q.TargetName}";
        q.Text = $"{CountWord(q.Need)}隻{q.TargetName}跑進聚落，在{q.Place}徘徊，放羊的人都不敢過去。幫我們處理掉。";
        return q;
    }

    // 偷東西、偵查地形機會一樣
    private static Quest GoblinQuest(Quest q, int count, Random r)
    {
        if (r.Next(2) == 0)
        {
            q.Story = Quest.Scouting;
            q.Title = "處理來打探的哥布林";
            q.Text = $"{CountWord(count)}隻哥布林躲在{q.Place}，打探村裡有多少人、路怎麼走。趁還沒回去報信，先處理掉。";
            return q;
        }
        // 世界地圖標在牠們那一區
        (q.Kind, q.Target, q.TargetName, q.Need, q.Thieves) = (QuestKind.Fetch, q.HuntZone, LostThings[r.Next(LostThings.Length)], 1, count);
        q.Title = $"找回{q.TargetName}";
        q.Text = $"哥布林摸進村子，偷走了{q.TargetName}。{CountWord(count)}隻哥布林還在{q.Place}，東西帶在身上。去把它拿回來。";
        return q;
    }

    public static string CountWord(int count) => count == 1 ? "一" : "兩";

    // 接下任務時放進說好的那一區；那裡本來就有同一種的先算進去
    private void LetIn(Quest q)
    {
        if (q.HuntZone.Length == 0) return;
        var id = q.HuntZone.Split('.').Select(int.Parse).ToArray();
        var there = World.GetZone(id[0], id[1], id[2]);
        var (kind, count) = q.Kind == QuestKind.Fetch ? (Goblin, q.Thieves) : (q.Target, q.Need);
        var pack = there.Creatures.Where(o => o.Blueprint == kind && !o.IsDead && !o.IsCompanion).Take(count).ToList();
        pack.AddRange(ZoneBuilder.AddPack(there, kind, count - pack.Count, rng));
        foreach (var o in pack) o.Tags[IntruderTag] = q.Id.ToString();
        if (q.Kind == QuestKind.Fetch) HideLoot(q, there, pack);
    }

    // 失物在其中一隻身上，誰打倒牠都會掉在地上（Inventory 的 DeathEvent）；一隻都放不下時直接掉在那一區
    private void HideLoot(Quest q, Zone there, List<GameObject> pack)
    {
        var item = GameObjectFactory.Create("QuestItem", rng);
        item.GetPart<Render>()!.DisplayName = q.TargetName;
        item.Tags["Quest"] = q.Id.ToString();
        if (pack.Count > 0) { pack[rng.Next(pack.Count)].GetPart<Inventory>()!.Add(item); return; }
        var (x, y) = Around(Zone.Width / 2, Zone.Height / 2).First(p => there.CanEnter(Player, p.x, p.y) && !there.IsDeep(p.x, p.y));
        there.Add(item, x, y);
    }

    // 跑進來的被村民打倒、或流血死掉：一樣算處理掉了，不然任務做不完。冒險者與同伴打倒的在 CountKill 算
    private void IntruderDied(GameObject dead)
    {
        if (dead.Tags.GetValueOrDefault(IntruderTag) is not { } id) return;
        if (Quests.FirstOrDefault(q => q.Id.ToString() == id) is { Kind: QuestKind.Slay, TurnedIn: false } q && q.Progress < q.Need) Advance(q);
    }
}
