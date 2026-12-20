namespace StageSmith.Core.Models;

/// <summary>
/// コンティニューポイント（部屋ヘッダの ContinuePoint フラグ）に到達後、ミスしたときの復帰位置。
/// 部屋ごとに最大1つで、Page が持つ。.def の stage.continues[] に対応し、
/// roomId は出力時に Page.Header.RoomId から解決する。
/// </summary>
public sealed class ContinueRespawn
{
    /// <summary>足元中心の部屋内ピクセルX（0〜255）。</summary>
    public int X { get; set; }

    /// <summary>足元中心の部屋内ピクセルY（0〜239）。</summary>
    public int Y { get; set; }

    public ContinueRespawn Clone() => new() { X = X, Y = Y };
}
