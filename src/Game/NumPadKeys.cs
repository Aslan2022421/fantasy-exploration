using SadConsole.Input;
using XnaKeyboard = Microsoft.Xna.Framework.Input.Keyboard;
using XnaKeys = Microsoft.Xna.Framework.Input.Keys;

namespace FantasyExploration.Game;

// 數字鍵區的鍵：SadConsole 在 NumLock 開著時把數字鍵區的鍵換成打字區的數字（AsciiKey.Fill），
// 問 NumPad8 有沒有按時打字區的 8 也算有。這裡再看 MonoGame 的實際按鍵狀態，只認數字鍵區
internal static class NumPadKeys
{
    public static bool Pressed(Keyboard k, Keys pad) => k.IsKeyPressed(pad) && XnaKeyboard.GetState().IsKeyDown((XnaKeys)(int)pad);
}
