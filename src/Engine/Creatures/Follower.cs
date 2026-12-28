namespace FantasyExploration.Engine;

// 跟著隊長（照 Qud 的 Bored.TakeActionWithPartyLeader）：沒有目標時待在隊長 Distance 格以內，不自己閒晃。
// LeaderId 是隊長的編號；隊長死了、不在這一區，就照平常的習性。做法在 GameState.Following.cs
public sealed class Follower : Part
{
    // 隊長不是玩家時離多遠才跟上（GetPartyLeaderFollowDistanceEvent 的 DEFAULT_DISTANCE_NON_PLAYER_LED）
    public const int Distance = 5;

    public int LeaderId { get; set; }

    public GameObject? Leader => LeaderId == 0 ? null : Parent.Zone?.CreatureWithId(LeaderId);

    public static void Follow(GameObject o, GameObject leader) => (o.GetPart<Follower>() ?? o.AddPart(new Follower())).LeaderId = leader.EnsureId();
}
