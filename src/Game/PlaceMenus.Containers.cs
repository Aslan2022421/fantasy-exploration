using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 液體的倒與裝、箱子的拿與放
internal sealed partial class PlaceMenus
{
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
}
