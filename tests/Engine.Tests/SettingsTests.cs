using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W10 按鍵表、設定檔、選項的作用
public class SettingsTests
{
    public SettingsTests() => TestData.Load();

    private static KeyChord Key(string text) => KeyChord.Parse(text);

    [Theory]
    [InlineData("Add", "GoDown")]
    [InlineData("Shift+OemPeriod", "GoDown")]
    [InlineData("Ctrl+Enter", "MoveTo")]
    [InlineData("Shift+Enter", "MoveToEdge")]
    [InlineData("O", "Open")]
    [InlineData("Ctrl+Space", "Interact")]
    [InlineData("Ctrl+G", "Interact")]
    [InlineData("G", "Get")]
    [InlineData("Ctrl+T", "Target")]
    [InlineData("T", "Throw")]
    [InlineData("Ctrl+Q", "Quit")]
    [InlineData("Q", "Quests")]
    [InlineData("Shift+Up", "MoveNW")]
    [InlineData("Shift+Right", "MoveNE")]
    [InlineData("Shift+Left", "MoveSW")]
    [InlineData("Shift+Down", "MoveSE")]
    [InlineData("Shift+W", "MoveN")] // 多按了 Shift 照樣算
    [InlineData("Ctrl+A", "AutoAttack")]
    [InlineData("Ctrl+W", null)]
    public void 預設按鍵的入口(string chord, string? command) => Assert.Equal(command, new KeyBindings().CommandOf(Key(chord)));

    [Fact]
    public void 方向不管Ctrl與Alt()
    {
        var keys = new KeyBindings();
        Assert.Equal((0, -1), keys.WayOf(Key("Ctrl+W")));
        Assert.Equal((-1, -1), keys.WayOf(Key("Ctrl+Shift+Up")));
        Assert.Equal((1, 0), keys.WayOf(Key("Alt+Right")));
        Assert.Null(keys.WayOf(Key("O")));
    }

    [Fact]
    public void 預設沒有兩個指令用同一個鍵()
    {
        var all = KeyBindings.All.SelectMany(c => c.Defaults).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Equal(KeyBindings.All.Count, KeyBindings.All.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void 改按鍵_有人用的先問_換過來之後原本的就沒有()
    {
        var keys = new KeyBindings();
        Assert.Equal(BindResult.Conflict, keys.Bind("Open", Key("L"), force: false, out var other));
        Assert.Equal("Look", other!.Id);
        Assert.Equal("Look", keys.CommandOf(Key("L")));
        Assert.Equal(BindResult.Done, keys.Bind("Open", Key("L"), force: true, out _));
        Assert.Equal("Open", keys.CommandOf(Key("L")));
        Assert.Empty(keys.Of("Look"));
        Assert.Equal(BindResult.Done, keys.Bind("Look", Key("F5"), force: false, out other));
        Assert.Null(other);
    }

    [Fact]
    public void 必要的指令不能沒有鍵()
    {
        var keys = new KeyBindings();
        Assert.False(keys.Unbind("Menu", Key("Escape")));
        Assert.Equal(BindResult.Refused, keys.Bind("Open", Key("Escape"), force: true, out var other));
        Assert.Equal("Menu", other!.Id);
        Assert.True(keys.Unbind("MoveN", Key("Up")));
        Assert.True(keys.Unbind("MoveN", Key("W")));
        Assert.False(keys.Unbind("MoveN", Key("NumPad8")));
        Assert.True(keys.Unbind("Look", Key("L")));
    }

    [Fact]
    public void 恢復預設()
    {
        var keys = new KeyBindings();
        keys.Bind("Open", Key("L"), force: true, out _);
        keys.Unbind("Talk", Key("C"));
        Assert.Equal(3, keys.Changed().Count);
        keys.Restore();
        Assert.Empty(keys.Changed());
        Assert.Equal("Look", keys.CommandOf(Key("L")));
    }

    [Fact]
    public void 設定重開還在_壞掉或沒有就用預設()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-settings-{Guid.NewGuid():N}.json");
        try
        {
            var s = Settings.Load(path);
            Assert.True(s.Options.AutoTorch);
            foreach (var row in OptionRow.All) row.Set(s.Options, row.Choices.Length - 1 - row.Get(s.Options));
            var chosen = OptionRow.All.Select(r => r.Get(s.Options)).ToList();
            s.Keys.Bind("Open", Key("L"), force: true, out _);
            s.Keys.Bind("Look", Key("F5"), force: false, out _);
            s.Save(path);
            var back = Settings.Load(path);
            Assert.Equal(chosen, OptionRow.All.Select(r => r.Get(back.Options)));
            Assert.Equal("Open", back.Keys.CommandOf(Key("L")));
            Assert.Equal("Look", back.Keys.CommandOf(Key("F5")));
            Assert.Equal("Talk", back.Keys.CommandOf(Key("C")));
            Assert.Contains("任務物品", back.Options.AutoPickCategories);
            File.WriteAllText(path, "{ 壞掉的");
            Assert.True(Settings.Load(path).Options.AutoTorch);
            File.WriteAllText(path, """{ "Options": { "AutoTorch": false } }""");
            var partial = Settings.Load(path);
            Assert.False(partial.Options.AutoTorch);
            Assert.Equal((5, 40), (partial.Options.ZonesPerAutoSave, partial.Options.LowHpWarningPercent));
        }
        finally { File.Delete(path); }
    }

    // 規格的預設值
    [Theory]
    [InlineData("自動點熄火把", "開")]
    [InlineData("拿著挖掘工具走向牆就挖", "開")]
    [InlineData("自動探索時開箱子", "開")]
    [InlineData("忽略弱於這個難度的敵人", "不忽略")]
    [InlineData("忽略這麼遠以外的敵人", "不忽略")]
    [InlineData("看到敵人時中斷按住的移動", "開")]
    [InlineData("進沒去過的區時中斷按住的移動", "關")]
    [InlineData("自動移動每秒幾格", "20 格")]
    [InlineData("換區幾次自動存檔", "5 次")]
    [InlineData("備份幾份", "3 份")]
    [InlineData("生命警告門檻", "40%")]
    [InlineData("走去樓梯前先問", "開")]
    [InlineData("去世界地圖前先問", "關")]
    [InlineData("全部拿走時拿屍體", "關")]
    [InlineData("樓梯一直標亮", "關")]
    [InlineData("戰鬥每回合加分隔線", "關")]
    [InlineData("武器名寫詳細穿透與傷害", "關")]
    [InlineData("飄傷害數字", "開")]
    [InlineData("冒險者的字依生命變色", "開")]
    public void 選項的預設值(string name, string value)
    {
        var row = OptionRow.All.Single(o => o.Name == name);
        Assert.Equal(value, row.Choices[row.Get(new GameOptions())]);
        for (var i = 0; i < row.Choices.Length; i++)
        {
            var o = new GameOptions();
            row.Set(o, i);
            Assert.Equal(i, row.Get(o));
        }
    }

    [Fact]
    public void 選項真的有作用()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        // 全部拿走時拿屍體
        g.Zone.Drop(GameObjectFactory.Create("Corpse"), g.Player.X, g.Player.Y);
        Assert.Empty(g.TakeAllOf(null));
        g.Options.TakeAllCorpses = true;
        Assert.Single(g.TakeAllOf(null));
        // 武器名
        var sword = GameObjectFactory.Create("BronzeBattleAxe");
        Assert.Equal("青銅戰斧", g.DisplayName(sword));
        g.Options.DetailedWeaponNames = true;
        Assert.Matches(@"^青銅戰斧（穿透 [+-]\d，上限 \+3，傷害 2～4）$", g.DisplayName(sword));
        // 分隔線：看得到敵人才有
        g.Options.TurnSeparator = true;
        g.Wait();
        Assert.DoesNotContain("--- 新的一回合 ---", g.Log);
        ConditionTests.Put(g, "Wolf", 5, 0);
        g.Wait();
        Assert.Contains("--- 新的一回合 ---", g.Log);
    }

    [Fact]
    public void 自動探索不開箱子的選項()
    {
        foreach (var open in new[] { true, false })
        {
            var g = ConditionTests.Field();
            var chest = GameObjectFactory.Create("Chest", new Random(1));
            g.Zone.Add(chest, 45, 12);
            g.Options.ExploreOpensChests = open;
            g.StartExplore();
            for (var i = 0; i < 400 && g.TickAuto(); i++) { }
            Assert.Equal(open, chest.HasTag("Opened"));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(5, 4)]
    public void 備份幾份照選項_多的刪掉(int keep, int expected)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"fe-backup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "save.json");
            File.WriteAllText(path, "現在");
            for (var n = 1; n <= 3; n++) File.WriteAllText(SaveGame.BackupPath(path, n), $"舊 {n}");
            SaveGame.RollBackups(path, keep);
            Assert.Equal(expected, Enumerable.Range(1, 9).Count(n => File.Exists(SaveGame.BackupPath(path, n))));
            if (keep > 0) Assert.Equal("現在", File.ReadAllText(SaveGame.BackupPath(path, 1)));
            Assert.Equal("現在", File.ReadAllText(path));
        }
        finally { Directory.Delete(dir, true); }
    }
}
