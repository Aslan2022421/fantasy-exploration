using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T6 物品小動作（D7-16）：右鍵選單直接裝備到部位、標記重要、筆記（不併疊、存檔、查看）、自動動作略過重要
public class ItemActionsTests
{
    public ItemActionsTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    [Fact]
    public void 背包裡的東西動作選單可以選裝在哪個部位()
    {
        var g = Quiet(2);
        var cap = GameObjectFactory.Create("LeatherCap");
        g.Bag.Add(cap);
        var actions = g.ActionsFor(cap);
        var equip = Assert.Single(actions, a => a.Command == Physics.EquipAtPrefix + "Head");
        Assert.Equal("裝備在頭", equip.Text);
        Assert.Contains(actions, a => a.Command == Physics.EquipAtPrefix + "Thrown");
        Assert.Equal(0, g.Actions.Segments);
        g.Perform(cap, equip.Command);
        Assert.Same(cap, g.Body.In("Head"));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 標記重要與取消重要_自動撿略過重要()
    {
        var g = Quiet(3);
        var cap = GameObjectFactory.Create("LeatherCap");
        // 地上的東西不能標（照 Qud 只有自己身上的）
        g.Zone.Add(cap, g.Player.X, g.Player.Y);
        Assert.DoesNotContain(g.ActionsFor(cap), a => a.Command is Physics.MarkImportant or Physics.WriteNote);
        g.Zone.Remove(cap);
        g.Bag.Add(cap);
        Assert.Contains(g.ActionsFor(cap), a => a.Command == Physics.MarkImportant && a.Text == "標記重要");
        g.Perform(cap, Physics.MarkImportant);
        Assert.True(cap.HasTag("Important"));
        Assert.True(cap.IsImportant);
        Assert.Equal(0, g.Actions.Segments);
        Assert.Contains(g.ActionsFor(cap), a => a.Command == Physics.UnmarkImportant && a.Text == "取消重要");
        // 標成重要後自動撿略過，就算這一種打開了也一樣
        g.Bag.Objects.Remove(cap);
        g.Zone.Add(cap, g.Player.X, g.Player.Y);
        g.SetAutoPick(cap, true);
        Assert.False(g.WouldAutoPick(cap));
        Assert.Equal(0, g.AutoPickHere());
        g.SetImportant(cap, false);
        Assert.False(cap.IsImportant);
        Assert.True(g.WouldAutoPick(cap));
    }

    [Fact]
    public void 筆記顯示在查看裡_不跟沒筆記的併_存檔讀檔還在_刪除就不見()
    {
        var g = Quiet(4);
        var cap = GameObjectFactory.Create("LeatherCap");
        g.Bag.Add(cap);
        Assert.Contains(g.ActionsFor(cap), a => a.Command == Physics.WriteNote && a.Text == "寫筆記");
        g.SetNote(cap, "村長的東西");
        Assert.Equal("村長的東西", g.NoteOf(cap));
        Assert.Contains(g.ActionsFor(cap), a => a.Command == Physics.DeleteNote && a.Text == "刪除筆記");
        g.Bag.Add(GameObjectFactory.Create("LeatherCap"));
        Assert.Equal(2, g.Bag.Objects.Count(o => o.Blueprint == "LeatherCap"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-note-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var noted = Assert.Single(back.Bag.Objects, o => o.Blueprint == "LeatherCap" && o.HasPart<Note>());
            Assert.Equal("村長的東西", back.NoteOf(noted));
        }
        finally { File.Delete(path); }
        var segments = g.Actions.Segments;
        g.Perform(cap, Physics.DeleteNote);
        Assert.Null(g.NoteOf(cap));
        Assert.Equal(segments, g.Actions.Segments);
    }
}
