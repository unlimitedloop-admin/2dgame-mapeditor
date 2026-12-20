namespace StageSmith.Core.Models;

/// <summary>
/// 敵出現グループ（.def の spawnGroups[] の1要素）。
/// 所属する複数の敵配置（出現地点）で同時存在上限を共有する。間隔は各地点で個別に計時する。
/// 定義はステージごとに持つ（Stage.SpawnGroups）。
/// </summary>
public sealed class SpawnGroup
{
    /// <summary>ステージ内で一意のグループ ID（空白だけは不可）。</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>同時存在上限（体）。1 以上。</summary>
    public int MaxActive { get; set; } = 1;

    /// <summary>基本間隔（ゲーム更新フレーム）。同じ地点から次に出現するまで。1 以上。</summary>
    public int IntervalFrames { get; set; } = 60;

    public void Normalize()
    {
        Id = Id?.Trim() ?? string.Empty;
    }

    public SpawnGroup Clone()
    {
        return new SpawnGroup
        {
            Id             = Id,
            MaxActive      = MaxActive,
            IntervalFrames = IntervalFrames,
        };
    }
}
