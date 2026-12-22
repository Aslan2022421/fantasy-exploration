using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T8 躲進東西裡（D8-2）：進出各一動作、在裡面不能走並寫「你在{名字}裡面。」、加減護甲與閃避、
// 東西被打壞或搬走自動出來、存檔讀檔還在
public class EnclosureTests
{
    public EnclosureTests()
    {
        TestData.Load();
        GameObjectFactory.LoadXml("""
            <objects>
              <object Name="THideBox" Inherits="Object">
                <part Name="Render" DisplayName="大衣櫃" RenderString="O" Color="Brown" RenderLayer="3" />
                <part Name="Physics" Weight="10" Takeable="true" />
                <part Name="Enclosing" AV="3" DV="-2" />
                <stat Name="Hitpoints" Value="100" Min="0" />
              </object>
            </objects>
            """);
    }

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject BoxAtPlayer(GameState g)
    {
        var box = GameObjectFactory.Create("THideBox");
        g.Zone.Add(box, g.Player.X, g.Player.Y);
        return box;
    }

    [Fact]
    public void 進去出來各花一個動作_裡面不能走_加減護甲與閃避()
    {
        var g = Quiet(2);
        var box = BoxAtPlayer(g);
        int av = g.Player.ArmorValue, dv = g.Player.DodgeValue;
        Assert.Contains(g.ActionsFor(box), a => a.Command == Enclosing.Enter && a.Text == "進去");
        g.Perform(box, Enclosing.Enter);
        Assert.Same(box, g.InsideEnclosure);
        Assert.Equal(av + 3, g.Player.ArmorValue);
        Assert.Equal(dv - 2, g.Player.DodgeValue);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Contains(g.ActionsFor(box), a => a.Command == Enclosing.Exit && a.Text == "出來");
        Assert.Contains(g.ActionsFor(g.Player), a => a.Command == Enclosing.Exit && a.Text == "出來");
        // 在裡面不能走：不移動、不花時間、寫「你在{名字}裡面。」
        var (dx, dy) = TestData.FreeDir(g);
        var (px, py) = (g.Player.X, g.Player.Y);
        g.PlayerStep(dx, dy);
        Assert.Equal((px, py), (g.Player.X, g.Player.Y));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Contains($"你在{box.BaseName}裡面。", g.Log);
        // 出來：花一個動作、數值退回
        g.Perform(box, Enclosing.Exit);
        Assert.Null(g.InsideEnclosure);
        Assert.Equal(av, g.Player.ArmorValue);
        Assert.Equal(dv, g.Player.DodgeValue);
        Assert.Equal(2 * ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 東西被打壞就自動出來_不花時間_數值退回()
    {
        var g = Quiet(3);
        var box = BoxAtPlayer(g);
        int av = g.Player.ArmorValue, dv = g.Player.DodgeValue;
        g.EnterEnclosure(box);
        var segments = g.Actions.Segments;
        Damage.Deal(box, 80, g.Player);
        Assert.True(box.IsBroken);
        Assert.Null(g.InsideEnclosure);
        Assert.Equal(av, g.Player.ArmorValue);
        Assert.Equal(dv, g.Player.DodgeValue);
        Assert.Equal(segments, g.Actions.Segments);
        Assert.Contains($"你從{box.BaseName}裡出來了。", g.Log);
    }

    [Fact]
    public void 從旁邊進去會站到那一格_裡面不能上下樓與自動走_旁邊的敵人打得到()
    {
        var g = Quiet(6);
        var (dx, dy) = TestData.FreeDir(g);
        var box = GameObjectFactory.Create("THideBox");
        g.Zone.Add(box, g.Player.X + dx, g.Player.Y + dy);
        g.Perform(box, Enclosing.Enter);
        Assert.Equal((box.X, box.Y), (g.Player.X, g.Player.Y));
        Assert.Same(box, g.InsideEnclosure);
        var segments = g.Actions.Segments;
        foreach (var o in g.Zone.ObjectsAt(box.X, box.Y).Where(o => o.HasTag("Stairs")).ToList()) g.Zone.Remove(o);
        g.Zone.Add(GameObjectFactory.Create("StairsDown"), box.X, box.Y);
        Assert.False(g.Climb(down: true));
        Assert.False(g.EnterWorldMap());
        Assert.False(g.StartWalkTo(box.X + 5, box.Y));
        Assert.False(g.AutoRunning);
        Assert.Equal(segments, g.Actions.Segments);
        // 原本站的那一格來了敵人：照樣打得到
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Zone.Add(wolf, box.X - dx, box.Y - dy);
        g.PlayerStep(-dx, -dy);
        Assert.True(g.Actions.Segments > segments);
        Assert.Same(box, g.InsideEnclosure);
    }

    [Fact]
    public void 東西被搬走就自動出來()
    {
        var g = Quiet(4);
        var box = BoxAtPlayer(g);
        int av = g.Player.ArmorValue;
        g.EnterEnclosure(box);
        g.Zone.Remove(box);
        Assert.Null(g.InsideEnclosure);
        Assert.Equal(av, g.Player.ArmorValue);
    }

    [Fact]
    public void 躲在裡面可以存檔讀檔_出來後數值退回()
    {
        var g = Quiet(5);
        var box = BoxAtPlayer(g);
        int av = g.Player.ArmorValue, dv = g.Player.DodgeValue;
        g.EnterEnclosure(box);
        var path = Path.Combine(Path.GetTempPath(), $"fe-inside-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.NotNull(back.InsideEnclosure);
            Assert.Equal(av + 3, back.Player.ArmorValue);
            Assert.Equal(dv - 2, back.Player.DodgeValue);
            back.LeaveEnclosure();
            Assert.Null(back.InsideEnclosure);
            Assert.Equal(av, back.Player.ArmorValue);
            Assert.Equal(dv, back.Player.DodgeValue);
        }
        finally { File.Delete(path); }
    }
}
