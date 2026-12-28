namespace FantasyExploration.Engine;

// 掩護（S10、D6-2）：擋飛行物的百分比（0～100）。箭與投擲物每進一格，對那格每樣有這個零件的東西擲一次，
// 擲到擋下就打在它身上。現有的物件都沒有掛這個零件（牆、樹、關著的門照舊完全擋）
public sealed class MissileCover : Part
{
    public int Percent { get; set; }
}
