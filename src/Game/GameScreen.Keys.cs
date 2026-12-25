using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 鍵盤：開著的視窗、選格子、瞄準先處理；走在地圖上時照按鍵表（KeyBindings，玩家可以改）找是哪個指令
internal sealed partial class GameScreen
{
    // 改按鍵時等著收下一個按法；Esc 取消
    private Action<KeyChord?>? captureKey;

    public override bool ProcessKeyboard(Keyboard k)
    {
        if (building is { } attributes) { attributes.Press(k); return true; }
        if (captureKey is { } capture)
        {
            if (ChordOf(k) is not { } chord) return true;
            captureKey = null;
            capture(chord.Key == nameof(Keys.Escape) ? null : chord);
            return true;
        }
        // 一幀只處理一個動作，按太快多的不排隊
        if (k.KeysPressed.Count > 0 && game.AutoRunning) game.InterruptAuto("你按了鍵");
        if (deathOpen)
        {
            if (k.IsKeyPressed(Keys.R) || k.IsKeyPressed(Keys.Enter)) { StartNewWorld(); return true; }
            if (k.IsKeyPressed(Keys.Escape)) { ExitGame(); return true; }
            list?.Press(k);
            return true;
        }
        if (gaitWindow.IsVisible)
        {
            foreach (var g in Gait.All)
                if (k.IsKeyPressed(Keys.A + (g.Key - 'a'))) SelectGait(g);
            if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Escape) || k.IsKeyPressed(Keys.M)) CloseGait();
            return true;
        }
        if (map.LookCell is { } c) { PressLooking(k, c); return true; }
        if (text is { } input) { input.Press(k); return true; }
        if (number is { } ask) { ask.Press(k); return true; }
        if (menu is { } actions) { actions.Press(k); return true; }
        if (trade is { } shop) { shop.Press(k); return true; }
        if (list is { } open) { open.Press(k); return true; }
        if (aim is { } at) { PressAiming(k, at); return true; }
        if (pickCell is { } fc) { PressPick(k, fc); return true; }
        if (edgePending || forcePending)
        {
            var edge = edgePending;
            if (k.IsKeyPressed(Keys.Escape)) edgePending = forcePending = false;
            else if (Direction(k) is { } d)
            {
                edgePending = forcePending = false;
                if (edge) game.StartWalkEdge(d.dx, d.dy);
                else game.ForceAttack(d.dx, d.dy);
                AfterAction();
            }
            DrawBottom();
            return true;
        }
        if (game.PlayerDead) return true;
        return PressInGame(k);
    }

    private bool PressInGame(Keyboard k)
    {
        if (ChordOf(k) is not { } chord) return false;
        var id = settings.Keys.CommandOf(chord);
        if (id != null && KeyBindings.Way(id) == null) { Run(id); return true; }
        // 方向：Alt 走到那一側（Alt 同時也是疊加資訊）、Ctrl 強制攻擊，都沒按就走一步
        if (settings.Keys.WayOf(chord) is not { } d) return false;
        if (chord.Alt) { StopAuto(); game.StartWalkEdge(d.dx, d.dy); Redraw(); }
        else if (chord.Ctrl) { StopAuto(); game.ForceAttack(d.dx, d.dy); AfterAction(); }
        else HeldStep(d.dx, d.dy);
        return true;
    }

    // 走一步。按住方向鍵會連發：看到新的敵人、走進沒去過的區（照選項）就停，放開再按才走
    private void HeldStep(int dx, int dy)
    {
        if (holdStopped) return;
        var known = game.VisibleFoes;
        var before = game.Zone;
        var been = game.Options.StopHeldMoveOnNewZone ? game.World.Zones.Values.Where(z => z.Seen.Cast<bool>().Any(s => s)).ToHashSet() : null;
        game.PlayerStep(dx, dy);
        holdStopped = (game.Options.StopHeldMoveOnFoe && game.VisibleFoes.Except(known).Any())
            || (been != null && game.Zone != before && !been.Contains(game.Zone));
        AfterAction();
    }

    // 做一個指令（KeyBindings.All）；按鈕也走這裡
    private void Run(string id)
    {
        switch (id)
        {
            case "GoUp": TryGoUp(); break;
            case "GoDown": TryGoDown(); break;
            case "MoveTo": StartPickAt("走到哪裡？", game.Player.X, game.Player.Y, ForceMove, PickLimit.Explored); break;
            case "MoveToEdge": edgePending = true; DrawBottom(); break;
            case "MoveToCenter": game.StartWalkCenter(); Redraw(); break;
            case "Points": places.PointsOfInterest(); break;
            case "Explore": StopAuto(); game.StartExplore(); Redraw(); break;
            case "Gait": OpenGait(); break;
            case "Use": places.Use(); break;
            case "Talk": places.TalkNearby(); break;
            case "Companions": places.CompanionsNearby(); break;
            case "Get": sheet.Items.PickUp(); break;
            case "Open": places.OpenNearby(); break;
            case "Interact": places.InteractNearby(); break;
            case "Look": LookAt(game.Player.X, game.Player.Y); break;
            case "Fire": StartAim(); break;
            case "Throw": StartThrowAim(); break;
            case "Reload": Reload(); break;
            case "Target": StartTargetPick(); break;
            case "AutoAttack": StopAuto(); game.StartAutoAttack(); Redraw(); break;
            case "ForceAttack": forcePending = true; DrawBottom(); break;
            case "ForceAttackCell": StartPick("選一格強制攻擊", ForceAttackCellAt); break;
            case "ForceAttackUp": StopAuto(); game.ForceAttackStairs(-1); AfterAction(); break;
            case "ForceAttackDown": StopAuto(); game.ForceAttackStairs(1); AfterAction(); break;
            case "Wait1": game.WaitOrBeatFire(); AfterAction(); break;
            case "Wait20": StartWait(20); break;
            case "Wait100": StartWait(100); break;
            case "Rest": game.StartRest(); Redraw(); break;
            case "RestParty": game.StartRestParty(); Redraw(); break;
            case "WaitMenu": OpenWaitMenu(); break;
            case "Character": sheet.Open(CharacterSheet.StatusPage); break;
            case "Equipment": sheet.Open(CharacterSheet.EquipmentPage); break;
            case "Inventory": sheet.Open(CharacterSheet.InventoryPage); break;
            case "Journal": sheet.Open(CharacterSheet.JournalPage); break;
            case "Quests": sheet.Open(CharacterSheet.QuestPage); break;
            case "Reputation": sheet.Open(CharacterSheet.ReputationPage); break;
            case "Effects": places.ShowEffects(game.Player); break;
            case "Menu": OpenMenu(); break;
            case "Quit": ConfirmExit(); break;
        }
    }

    private static readonly Keys[] Modifiers =
        { Keys.LeftControl, Keys.RightControl, Keys.LeftShift, Keys.RightShift, Keys.LeftAlt, Keys.RightAlt, Keys.LeftWindows, Keys.RightWindows, Keys.CapsLock, Keys.NumLock };

    private static readonly Keys[] PadKeys =
        { Keys.NumPad0, Keys.NumPad1, Keys.NumPad2, Keys.NumPad3, Keys.NumPad4, Keys.NumPad5, Keys.NumPad6, Keys.NumPad7, Keys.NumPad8, Keys.NumPad9,
          Keys.Decimal, Keys.Add, Keys.Subtract, Keys.Multiply, Keys.Divide };

    // 這一幀按了什麼。數字鍵區的先看：NumLock 開著時，它們也會被當成打字區的數字
    private static KeyChord? ChordOf(Keyboard k)
    {
        bool Down(Keys left, Keys right) => k.IsKeyDown(left) || k.IsKeyDown(right);
        Keys? key = null;
        foreach (var pad in PadKeys) if (NumPadKeys.Pressed(k, pad)) { key = pad; break; }
        key ??= k.KeysPressed.Select(a => a.Key).Where(a => !Modifiers.Contains(a)).Cast<Keys?>().FirstOrDefault();
        return key is { } found ? new KeyChord(found.ToString(), Down(Keys.LeftControl, Keys.RightControl), Down(Keys.LeftShift, Keys.RightShift), Down(Keys.LeftAlt, Keys.RightAlt)) : null;
    }

    // 選方向、移動選取格用的方向，跟走路同一套鍵
    private (int dx, int dy)? Direction(Keyboard k) => ChordOf(k) is { } chord ? settings.Keys.WayOf(chord) : null;

    // + 與 -（打字區或數字鍵區）
    private static int PlusMinus(Keyboard k) =>
        k.IsKeyPressed(Keys.OemPlus) || NumPadKeys.Pressed(k, Keys.Add) ? 1 : k.IsKeyPressed(Keys.OemMinus) || NumPadKeys.Pressed(k, Keys.Subtract) ? -1 : 0;
}
