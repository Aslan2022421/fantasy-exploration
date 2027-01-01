using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 裝備頁的鍵盤與滑鼠，以及人形上每個部位的位置
internal sealed partial class GearWindow
{
    // 畫面左右對應角色的左右側。
    private static readonly Dictionary<string, (int Col, int Row)> Paperdoll = new()
    {
        ["Face"] = (0, 0), ["Head"] = (1, 0), ["Back"] = (2, 0),
        ["RightArm"] = (2, 1), ["Body"] = (1, 1), ["LeftArm"] = (0, 1),
        ["RightHand"] = (2, 2), ["Hands"] = (1, 2), ["LeftHand"] = (0, 2),
        [Body.RightMissileSlot] = (2, 3), ["Feet"] = (1, 3), [Body.LeftMissileSlot] = (0, 3),
        [Body.ThrownSlot] = (0, 4),
    };

    private static (int Col, int Row) PaperdollAt(BodySlot slot)
    {
        if (Paperdoll.TryGetValue(slot.Id, out var at)) return at;
        var n = Body.Slots.Where(s => !Paperdoll.ContainsKey(s.Id)).TakeWhile(s => s.Id != slot.Id).Count() + 1;
        return (n % 3, 4 + n / 3);
    }

    // ---- 鍵盤 ----

    public void Press(Keyboard k)
    {
        if (typing) { Type(k); return; }
        var ctrl = k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl);
        if (k.IsKeyPressed(Keys.Escape)) { if (place.Search != "") Search(""); else close(); return; }
        if (ctrl)
        {
            if (k.IsKeyPressed(Keys.F)) StartTyping();
            else if (Selected is { } o)
            {
                if (k.IsKeyPressed(Keys.D)) items.QuickDrop(o);
                else if (k.IsKeyPressed(Keys.A)) items.Quick(o, Food.Eat);
                else if (k.IsKeyPressed(Keys.Q)) items.Quick(o, LiquidVolume.Drink);
                else if (k.IsKeyPressed(Keys.P)) items.Quick(o, Tonic.Apply, Bandage.Apply, Salve.Apply, Schematic.LearnIt);
            }
            return;
        }
        if (SheetTabs.Flip(k) is var flip and not 0) { onTab((tab + tabs.Length + flip) % tabs.Length); return; }
        if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Space)) Choose();
        else if (k.IsKeyPressed(Keys.Up) || NumPadKeys.Pressed(k, Keys.NumPad8)) Move(0, -1);
        else if (k.IsKeyPressed(Keys.Down) || NumPadKeys.Pressed(k, Keys.NumPad2)) Move(0, 1);
        else if (k.IsKeyPressed(Keys.Left) || NumPadKeys.Pressed(k, Keys.NumPad4)) Move(-1, 0);
        else if (k.IsKeyPressed(Keys.Right) || NumPadKeys.Pressed(k, Keys.NumPad6)) Move(1, 0);
        else if (k.IsKeyPressed(Keys.PageUp)) ScrollBy(-Capacity);
        else if (k.IsKeyPressed(Keys.PageDown)) ScrollBy(Capacity);
        else if (k.IsKeyPressed(Keys.Tab)) items.ToggleEquipmentView();
        else if (k.IsKeyPressed(Keys.S)) { place.ByName = !place.ByName; (place.Item, place.Scroll) = (0, 0); Draw(); }
        else if (k.IsKeyPressed(Keys.OemPlus) || NumPadKeys.Pressed(k, Keys.Add)) { place.Collapsed.Clear(); Draw(); }
        else if (k.IsKeyPressed(Keys.OemMinus) || NumPadKeys.Pressed(k, Keys.Subtract)) { place.Collapsed.UnionWith(categories); Draw(); }
        else
            for (var i = 0; i < Math.Min(Letters.Length, Capacity); i++)
                if (k.IsKeyPressed(Keys.A + (Letters[i] - 'a')) && place.Scroll + i < lines.Count)
                {
                    (place.OnEquipment, place.OnBar, place.Item) = (false, false, place.Scroll + i);
                    Choose();
                    return;
                }
    }

    private void StartTyping()
    {
        (typing, place.OnEquipment, place.OnBar) = (true, false, false);
        TextInput.Start(Position.X + (RightX + 5) * FontSize.X, Position.Y + SearchY * FontSize.Y, FontSize.Y);
        Draw();
    }

    private void Search(string text)
    {
        place.Search = text;
        (place.Item, place.Scroll) = (0, 0);
        Refill();
        // 停在第一樣東西上，不停在分類
        if (text != "") place.Item = Math.Max(0, lines.FindIndex(l => l.Item != null));
        Draw();
    }

    // 邊打邊篩；Enter 或往下就停下來選，Esc 清掉
    private void Type(Keyboard k)
    {
        var text = UiText.Printable(TextInput.Take(out var busy));
        if (text != "") Search(place.Search + text);
        if (busy) return;
        if (k.IsKeyPressed(Keys.Back) && place.Search != "") Search(place.Search[..^1]);
        else if (k.IsKeyPressed(Keys.Escape)) { StopTyping(); Search(""); }
        else if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Down) || k.IsKeyPressed(Keys.Tab)) StopTyping();
    }

    private void StopTyping()
    {
        typing = false;
        TextInput.Stop();
        Draw();
    }

    private void Choose()
    {
        if (place.OnEquipment)
        {
            if (SelectedSlot is { } slot) items.OpenSlot(slot);
        }
        else if (place.OnBar) { place.OnBar = false; Draw(); }
        else if (place.Item < lines.Count)
        {
            if (lines[place.Item].Item is { } o) { items.OpenItem(o); return; }
            var category = lines[place.Item].Category;
            if (!place.Collapsed.Remove(category)) place.Collapsed.Add(category);
            Draw();
        }
    }

    private void Move(int dx, int dy)
    {
        if (place.OnEquipment) MoveOnBody(dx, dy);
        else if (place.OnBar)
        {
            var bar = Bar().Select(b => b.Name).ToList();
            var at = bar.IndexOf(place.Category) + dx;
            if (dy > 0) place.OnBar = false;
            else if (at < 0) (place.OnBar, place.OnEquipment) = (false, true);
            else if (at < bar.Count) { place.Category = bar[at]; (place.Item, place.Scroll) = (0, 0); }
        }
        else if (dx < 0) place.OnEquipment = true;
        else if (dy < 0 && place.Item == 0) place.OnBar = true;
        else if (dy != 0) place.Item = Math.Clamp(place.Item + dy, 0, Math.Max(0, lines.Count - 1));
        Draw();
    }

    // 往那個方向最近的一格；右邊沒有了就到物品那一欄
    private void MoveOnBody(int dx, int dy)
    {
        var from = SlotBox(place.Slot);
        var next = Enumerable.Range(0, SlotCount).Select(i => (i, Box: SlotBox(i)))
            .Where(b => dx != 0 ? b.Box.Y == from.Y && Math.Sign(b.Box.X - from.X) == dx : Math.Sign(b.Box.Y - from.Y) == dy)
            .OrderBy(b => dx != 0 ? Math.Abs(b.Box.X - from.X) : Math.Abs(b.Box.Y - from.Y) * 100 + Math.Abs(b.Box.X - from.X)).Select(b => (int?)b.i).FirstOrDefault();
        if (next is { } slot) place.Slot = slot;
        else if (dx > 0) place.OnEquipment = false;
    }

    private void ScrollBy(int by)
    {
        if (lines.Count == 0) return;
        place.Item = Math.Clamp(place.Item + by, 0, lines.Count - 1);
        place.Scroll = Math.Clamp(place.Scroll + by, 0, Math.Max(0, lines.Count - Capacity));
        Draw();
    }

    // ---- 滑鼠：左鍵點了就選、點兩下穿上或使用，右鍵列出能做什麼；按著拖到別的地方放開就裝備、換位置或卸下 ----

    private GameObject? dragged;
    private BodySlot? draggedFrom;
    private Point pressedAt;
    private int dragOver = -1;
    private bool held;
    private Point? mouse;

    // 上一次點的是哪一樣、什麼時候：同一樣在 DoubleClickMs 之內再點一次算點兩下（Windows 預設的間隔）
    private const int DoubleClickMs = 500;
    private GameObject? lastClicked;
    private long lastClickAt;

    private int SlotAt(int x, int y)
    {
        for (var i = 0; i < SlotCount; i++)
        {
            var (bx, by, w, h) = SlotBox(i);
            if (x >= bx && x < bx + w && y >= by && y < by + h) return i;
        }
        return -1;
    }

    private int ItemAt(int x, int y) => x > Divider && x < Width - 1 && y >= RowTop && y < RowTop + Capacity && place.Scroll + y - RowTop < lines.Count ? place.Scroll + y - RowTop : -1;

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject) { if (!state.Mouse.LeftButtonDown) Release(); return base.ProcessMouse(state); }
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        var (slot, item) = (SlotAt(x, y), ItemAt(x, y));
        if (state.Mouse.ScrollWheelValueChange != 0 && x > Divider) ScrollBy(state.Mouse.ScrollWheelValueChange > 0 ? 3 * -1 : 3);
        if (state.Mouse.RightClicked && !held)
        {
            if (typing) StopTyping();
            Pick(slot, item);
            if (Selected != null) Choose();
            return true;
        }
        if (state.Mouse.LeftButtonDown && !held)
        {
            (held, pressedAt) = (true, state.CellPosition);
            draggedFrom = slot >= 0 && slot < Body.Slots.Length ? Body.Slots[slot] : null;
            dragged = draggedFrom != null ? Game.Body.In(draggedFrom.Id) : item >= 0 ? lines[item].Item : null;
        }
        // 還按著：抓著東西就看拖到哪；沒抓東西（按在關閉、分頁上）等放開才算點，不然視窗先關了，放開那一下會點到底下的地圖
        else if (state.Mouse.LeftButtonDown)
        {
            if (dragged == null) return true;
            var over = state.CellPosition != pressedAt && slot >= 0 && slot < Body.Slots.Length && Body.EquipSlotsFor(dragged).Contains(Body.Slots[slot]) ? slot : -1;
            if (over != dragOver) { dragOver = over; Draw(); }
        }
        else if (held)
        {
            var (what, from, start) = (dragged, draggedFrom, (SlotAt(pressedAt.X, pressedAt.Y), ItemAt(pressedAt.X, pressedAt.Y)));
            Release();
            if (start == (slot, item)) { Click(x, y, slot, item); return true; }
            if (what == null) return true;
            if (slot >= 0 && slot < Body.Slots.Length) items.MoveTo(what, from, Body.Slots[slot]);
            else if (from != null && x > Divider) items.TakeOff(from);
            return true;
        }
        else if (mouse != null && mouse != state.Mouse.ScreenPosition) Hover(slot, item);
        mouse = state.Mouse.ScreenPosition;
        return true;
    }

    private void Release()
    {
        var shown = dragOver >= 0;
        (held, dragged, draggedFrom, dragOver) = (false, null, null, -1);
        if (shown) Draw();
    }

    private void Hover(int slot, int item)
    {
        if (typing) return;
        if (slot >= 0 && !(place.OnEquipment && place.Slot == slot)) (place.OnEquipment, place.OnBar, place.Slot) = (true, false, slot);
        else if (item >= 0 && !(SelectedItemRow == item)) (place.OnEquipment, place.OnBar, place.Item) = (false, false, item);
        else return;
        Draw();
    }

    private int SelectedItemRow => place.OnEquipment || place.OnBar ? -1 : place.Item;

    private void Click(int x, int y, int slot, int item)
    {
        if (x >= CloseX && x < CloseX + 8 && y >= 1 && y <= 3) { close(); return; }
        if (y == 2 && SheetTabs.At(tabs, x) is { } to) { onTab(to); return; }
        if (y == SearchY && x > Divider) { if (!typing) StartTyping(); return; }
        if (typing) StopTyping();
        if (y == BarY && x > Divider)
        {
            foreach (var (name, bx, w) in Bar().ToList())
                if (x >= bx && x < bx + w) { place.Category = name; (place.Item, place.Scroll) = (0, 0); Draw(); return; }
            return;
        }
        if (!Pick(slot, item)) return;
        // 分類那一列是展開、收合；空的部位列出能裝什麼
        if (Selected is not { } o) { Choose(); return; }
        var twice = o == lastClicked && Environment.TickCount64 - lastClickAt <= DoubleClickMs;
        (lastClicked, lastClickAt) = (twice ? null : o, Environment.TickCount64);
        if (!twice) Draw();
        else if (SelectedSlot is { } worn) items.TakeOff(worn);
        else items.Use(o);
    }

    // 選起滑鼠指的部位或東西；兩個都沒指到是 false
    private bool Pick(int slot, int item)
    {
        if (slot >= 0) (place.OnEquipment, place.OnBar, place.Slot) = (true, false, slot);
        else if (item >= 0) (place.OnEquipment, place.OnBar, place.Item) = (false, false, item);
        else return false;
        return true;
    }
}
