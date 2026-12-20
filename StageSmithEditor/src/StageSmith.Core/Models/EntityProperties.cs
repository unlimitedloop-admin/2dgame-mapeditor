namespace StageSmith.Core.Models;

/// <summary>
/// .def の entities[].properties に対応する値。
/// EntityTemplate（配置時の既定値）と EntityPlacement（実際の配置値）の両方で使う。
/// null の任意項目は .def に出力せず、ゲーム側の既定値に任せる。
/// </summary>
public sealed class EntityProperties
{
    /// <summary>敵定義の id（例: "metall"）。必須。</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>パレットプリセット id。null ならゲーム側既定の "default"。</summary>
    public string? Palette { get; set; }

    /// <summary>EntityConstants.FacingValues のいずれか。null ならゲーム側既定の "player"。</summary>
    public string? Facing { get; set; }

    /// <summary>EntityConstants.RespawnValues のいずれか。null なら部屋（Page.EnemyRespawn）の既定に従う。</summary>
    public string? Respawn { get; set; }

    /// <summary>null ならゲーム側既定の true。</summary>
    public bool? DespawnOffscreen { get; set; }

    /// <summary>
    /// 所属する敵出現グループの Id（Stage.SpawnGroups）。null なら未所属（従来の単体配置）。
    /// グループはステージごとの定義なので、EntityTemplate（プロジェクト共有）の値としては使わない。
    /// </summary>
    public string? SpawnGroup { get; set; }

    /// <summary>
    /// この地点だけの出現間隔（フレーム）。null ならグループの基本間隔を継承する。
    /// SpawnGroup が null のときは指定できない。
    /// </summary>
    public int? SpawnIntervalFrames { get; set; }

    public void Normalize()
    {
        Kind ??= string.Empty;

        // 空文字は「未指定」と同じ扱いにそろえる（UIのコンボで空を選んだ場合など）
        if (string.IsNullOrWhiteSpace(Palette)) Palette = null;
        if (string.IsNullOrWhiteSpace(Facing)) Facing = null;
        if (string.IsNullOrWhiteSpace(Respawn)) Respawn = null;
        if (string.IsNullOrWhiteSpace(SpawnGroup)) SpawnGroup = null;
    }

    /// <summary>
    /// 出現グループ関連の値を取り除く（テンプレート用）。
    /// </summary>
    public void ClearSpawnSettings()
    {
        SpawnGroup = null;
        SpawnIntervalFrames = null;
    }

    public EntityProperties Clone()
    {
        return new EntityProperties
        {
            Kind                = Kind,
            Palette             = Palette,
            Facing              = Facing,
            Respawn             = Respawn,
            DespawnOffscreen    = DespawnOffscreen,
            SpawnGroup          = SpawnGroup,
            SpawnIntervalFrames = SpawnIntervalFrames,
        };
    }

    /// <summary>全項目が等しいか。</summary>
    public bool SameAs(EntityProperties other)
        => Kind == other.Kind
        && Palette == other.Palette
        && Facing == other.Facing
        && Respawn == other.Respawn
        && DespawnOffscreen == other.DespawnOffscreen
        && SpawnGroup == other.SpawnGroup
        && SpawnIntervalFrames == other.SpawnIntervalFrames;
}
