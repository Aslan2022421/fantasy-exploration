using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 多個角色各一份存檔（D12-22）與結束過的局（D12-17）
public class SaveSlotTests
{
    public SaveSlotTests() => TestData.Load();

    private static readonly DateTime Day = new(2026, 12, 25, 10, 30, 0);

    private static void InSaves(Action<string> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"fe-slots-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try { test(dir); }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // 拿掉摘要，變成還沒有寫摘要時的存檔
    private static void Strip(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        root.Remove("Info");
        File.WriteAllText(path, root.ToJsonString());
    }

    [Fact]
    public void 每個角色一個資料夾_同一秒開兩個也分開_剛存的在前() => InSaves(saves =>
    {
        var first = SaveGame.NewSlot(saves, Day);
        SaveGame.Save(new GameState(5), first);
        var second = SaveGame.NewSlot(saves, Day);
        Assert.NotEqual(Path.GetDirectoryName(first), Path.GetDirectoryName(second));
        SaveGame.Save(new GameState(6), second);
        File.SetLastWriteTime(first, Day.AddHours(2));
        File.SetLastWriteTime(second, Day.AddHours(1));
        Assert.Equal(new[] { first, second }, SaveGame.Slots(saves).Select(s => s.Path));
    });

    [Fact]
    public void 原本那一份沒有寫摘要也列得出來_不搬走_接著玩存在原地() => InSaves(saves =>
    {
        var old = Path.Combine(saves, "save.json");
        var g = new GameState(5);
        for (var i = 0; i < 3; i++) g.Wait();
        SaveGame.Save(g, old);
        var info = Assert.Single(SaveGame.Slots(saves));
        Strip(old);
        var before = File.ReadAllBytes(old);
        var whole = Assert.Single(SaveGame.Slots(saves));
        Assert.Equal((old, "", 1, g.Zone.Location, g.TurnsSurvived), (whole.Path, whole.Problem, whole.Level, whole.Place, whole.Turns));
        Assert.Equal((info.Level, info.Place, info.Date, info.Turns), (whole.Level, whole.Place, whole.Date, whole.Turns));
        Assert.Equal(before, File.ReadAllBytes(old));
        Assert.NotNull(SaveGame.Load(old));
    });

    [Fact]
    public void 讀不了的寫出原因_檔案不動() => InSaves(saves =>
    {
        var path = Path.Combine(saves, "save.json");
        File.WriteAllText(path, "{\"FormatVersion\":9}");
        Assert.Equal("版本太舊", Assert.Single(SaveGame.Slots(saves)).Problem);
        File.WriteAllText(path, "不是存檔");
        Assert.Equal("檔案壞了", Assert.Single(SaveGame.Slots(saves)).Problem);
        Assert.Equal("不是存檔", File.ReadAllText(path));
    });

    [Fact]
    public void 死掉的只刪自己那一份_紀錄都放在同一個資料夾() => InSaves(saves =>
    {
        var old = Path.Combine(saves, "save.json");
        SaveGame.Save(new GameState(5), old);
        var path = SaveGame.NewSlot(saves, Day);
        var g = new GameState(6) { SavePath = path };
        SaveGame.Save(g, path);
        SaveGame.RollBackups(path);
        g.Log.Add("最後一句");
        g.Abandon();
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
        Assert.Equal(old, Assert.Single(SaveGame.Slots(saves)).Path);
        var death = Assert.Single(SaveGame.Deaths(saves));
        Assert.Equal(("你放棄了所有希望", 1, "最後一句"), (death.Cause, death.Level, death.Messages[^1]));
        Strip(death.Path);
        Assert.Equal("最後一句", Assert.Single(SaveGame.Deaths(saves)).Messages[^1]);
    });

    [Fact]
    public void 刪掉一個角色_別的東西留著() => InSaves(saves =>
    {
        var path = SaveGame.NewSlot(saves, Day);
        SaveGame.Save(new GameState(6), path);
        SaveGame.RollBackups(path);
        var other = Path.Combine(Path.GetDirectoryName(path)!, "別的.txt");
        File.WriteAllText(other, "");
        SaveGame.DeleteSlot(path);
        Assert.Equal(other, Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!)));
        Assert.Empty(SaveGame.Slots(saves));
    });
}
