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

    private static void Edit(string path, Action<JsonObject> change)
    {
        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(root);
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
    public void 直接放在存檔資料夾的那一份也列得出來_不搬走() => InSaves(saves =>
    {
        var old = Path.Combine(saves, "save.json");
        var g = new GameState(5);
        for (var i = 0; i < 3; i++) g.Wait();
        SaveGame.Save(g, old);
        var info = Assert.Single(SaveGame.Slots(saves));
        Assert.Equal((old, "", 1, g.Zone.Location, g.TurnsSurvived), (info.Path, info.Problem, info.Level, info.Place, info.Turns));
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
        // 版本再舊也看得到：只看摘要，不用讀世界
        Edit(death.Path, root => root["FormatVersion"] = 40);
        var older = Assert.Single(SaveGame.Deaths(saves));
        Assert.Equal(("", "你放棄了所有希望", "最後一句"), (older.Problem, older.Cause, older.Messages[^1]));
    });

    // 太舊的：清單上寫「版本太舊」，讀了不當掉也不接著玩，檔案不動
    [Theory]
    [InlineData(9, true)]
    [InlineData(9, false)]
    [InlineData(41, true)]
    [InlineData(55, true)]
    [InlineData(55, false)]
    public void 太舊的存檔寫版本太舊_不當掉_檔案不動(int version, bool summary) => InSaves(saves =>
    {
        var path = SaveGame.NewSlot(saves, Day);
        SaveGame.Save(new GameState(5), path);
        Edit(path, root =>
        {
            root["FormatVersion"] = version;
            if (!summary) root.Remove("Info");
            // 以前的存檔裡有、現在已經沒有的東西
            var first = root["Zones"]![0]!["Objects"]![0]!.AsObject();
            first["Blueprint"] = "GlowMushroom";
            first["Parts"]!.AsArray().Add(new JsonObject { ["Type"] = "Stomach", ["Water"] = "30000" });
        });
        var before = File.ReadAllBytes(path);
        Assert.Equal("版本太舊", Assert.Single(SaveGame.Slots(saves)).Problem);
        Assert.Null(SaveGame.Load(path));
        Assert.Equal(before, File.ReadAllBytes(path));
    });

    // 第 56 版還讀得進來：多出來的那幾項與家人略過，再存一次就沒有了
    [Fact]
    public void 第五十六版的存檔照樣接著玩() => InSaves(saves =>
    {
        var path = SaveGame.NewSlot(saves, Day);
        var g = new GameState(5);
        for (var i = 0; i < 3; i++) g.Wait();
        SaveGame.Save(g, path);
        Edit(path, root =>
        {
            root["FormatVersion"] = 56;
            (root["Plain"], root["OldLairSpots"]) = (false, false);
            foreach (var name in new[] { "LostLairs", "LostRuins", "OldVillages", "OldWilds", "OldMarkets" }) root[name] = new JsonArray();
            foreach (var part in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()).SelectMany(o => o!["Parts"]!.AsArray()).Where(p => (string?)p!["Type"] == "Relations"))
                part!["KinName"] = "阿大";
        });
        Assert.Equal("", Assert.Single(SaveGame.Slots(saves)).Problem);
        var back = SaveGame.Load(path)!;
        Assert.Equal((g.Zone.Id, g.TurnsSurvived, g.Player.X, g.Player.Y), (back.Zone.Id, back.TurnsSurvived, back.Player.X, back.Player.Y));
        Assert.Equal(g.Zone.AllObjects().Count(), back.Zone.AllObjects().Count());
        SaveGame.Save(back, path);
        Assert.All(new[] { "KinName", "OldVillages", "Plain" }, word => Assert.DoesNotContain($"\"{word}\"", File.ReadAllText(path)));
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
