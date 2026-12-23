using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V12 自動存檔：換 5 次區存一次、備份輪替、死掉或放棄時一起刪、存不了不會當掉
public class AutoSaveTests
{
    public AutoSaveTests() => TestData.Load();

    private static void InTempFolder(Action<string> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"fe-autosave-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try { test(Path.Combine(dir, "save.json")); }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // 換 count 次區（在開局村跟隔壁之間來回），每次等一回合
    private static void Cross(GameState g, int count)
    {
        var (wx, wy) = g.World.Villages[0];
        for (var i = 0; i < count; i++)
        {
            g.GoTo(g.Zone.WX == wx ? wx + 1 : wx, wy);
            foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
            g.Wait();
        }
    }

    [Fact]
    public void 換五次區才存_讀回來是存的那一刻() => InTempFolder(path =>
    {
        var g = new GameState(5) { SavePath = path };
        Cross(g, 4);
        Assert.False(File.Exists(path));
        Cross(g, 1);
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(SaveGame.BackupPath(path, 1)));
        var back = SaveGame.Load(path)!;
        Assert.Equal((g.Zone.Id, g.Player.X, g.Player.Y, g.Actions.Segments), (back.Zone.Id, back.Player.X, back.Player.Y, back.Actions.Segments));
        Cross(g, 4);
        Assert.False(File.Exists(SaveGame.BackupPath(path, 1)));
        Cross(g, 1);
        Assert.True(File.Exists(SaveGame.BackupPath(path, 1)));
    });

    [Fact]
    public void 沒有存檔路徑就不存()
    {
        var g = new GameState(5);
        Cross(g, 6);
        Assert.DoesNotContain("自動存檔失敗。", g.Log);
    }

    [Fact]
    public void 備份只留三份_新的在前面() => InTempFolder(path =>
    {
        var g = new GameState(5);
        for (var i = 1; i <= 5; i++)
        {
            g.Log.Clear();
            g.Log.Add($"第 {i} 份");
            SaveGame.AutoSave(g, path);
        }
        Assert.Equal("第 5 份", SaveGame.Load(path)!.Log[0]);
        for (var n = 1; n <= 3; n++) Assert.Equal($"第 {5 - n} 份", SaveGame.Load(SaveGame.BackupPath(path, n))!.Log[0]);
        Assert.Equal(new[] { "save.1.json", "save.2.json", "save.3.json", "save.json" },
            Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    });

    [Fact]
    public void 放棄角色時備份跟存檔一起刪_死亡紀錄留著() => InTempFolder(path =>
    {
        var g = new GameState(5) { SavePath = path };
        for (var i = 0; i < 4; i++) SaveGame.AutoSave(g, path);
        g.Abandon();
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!));
        Assert.Single(Directory.GetFiles(Path.Combine(Path.GetDirectoryName(path)!, "deaths")));
    });

    [Fact]
    public void 存不了的時候寫訊息_遊戲接著玩_原本的存檔還在() => InTempFolder(path =>
    {
        var g = new GameState(5) { SavePath = path };
        SaveGame.Save(g, path);
        var size = new FileInfo(path).Length;
        using (File.Open(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None)) Cross(g, 5);
        Assert.Contains("自動存檔失敗。", g.Log);
        Assert.Equal(size, new FileInfo(path).Length);
        Assert.NotNull(SaveGame.Load(path));
    });
}
