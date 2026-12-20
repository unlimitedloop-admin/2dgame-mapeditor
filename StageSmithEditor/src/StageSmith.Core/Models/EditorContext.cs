namespace StageSmith.Core.Models;

public enum EditorBrushKind
{
    Tile,
    MetaTile
}

/// <summary>
/// エディタの現在の状態を保持するランタイム専用のハブクラス。
/// このクラス自体は .sseproj / .ssestage のどちらにも保存されない。
///
/// 保有データは性質の異なる2種類に分かれる。
///   1. <see cref="Project"/> 経由の参照データ（実データの持ち主ではない）
///      Project (EditorProject) の先にある Stage / Page / TileMap 等の実データは、
///      .sseproj（StageFilePath一覧・ブックマークのみ）と各 .ssestage（ステージ本体）に
///      分かれて保存される。EditorContext はそれらを操作するための参照点でしかない。
///   2. セッション限りの一時状態（config相当・.sseprojには含めない）
///      CurrentStageIndex / CurrentPageIndex / CurrentBrushKind / SelectedTileId /
///      SelectedMetaTile は、BD-004 7.2節で定義される「選択ページ」等のエディタ作業状態
///      そのものであり、プロジェクトデータではない。将来的にエディタ終了時の状態復元を
///      行う場合は、config（EditorConfig）側で別途永続化する。
/// </summary>
public class EditorContext
{
    //========================
    // Project
    //========================
    public EditorProject? Project { get; set; }

    /// <summary>
    /// 隣接部屋を新たに設定した方向のスクロールが None の場合に自動設定する種別。
    /// None の場合は自動設定しない。EditorConfig.AutoScrollTypeOnConnect の実行時反映先。
    /// </summary>
    public Constants.ScrollType AutoScrollTypeOnConnect { get; set; } = Constants.ScrollType.Free;

    //========================
    // 現在位置
    //========================
    public int CurrentStageIndex { get; private set; } = 0;
    public int CurrentPageIndex { get; private set; } = 0;

    //========================
    // 参照（安全取得）
    //========================
    public Stage? CurrentStage => Project?.Stages.ElementAtOrDefault(CurrentStageIndex);

    public Page? CurrentPage => CurrentStage?.Pages.ElementAtOrDefault(CurrentPageIndex);

    public TileMap? CurrentTileMap => CurrentPage?.TileMap;

    //========================
    // 現在の配置ブラシ
    //========================
    public EditorBrushKind CurrentBrushKind { get; private set; } = EditorBrushKind.Tile;

    public int SelectedTileId { get; private set; } = -1;

    public MetaTile? SelectedMetaTile { get; private set; }

    public event Action? BrushChanged;

    private void NotifyBrushChanged()
    {
        BrushChanged?.Invoke();
    }

    public void SetSelectedTile(int tileId)
    {
        SelectedTileId = tileId;
        SelectedMetaTile = null;
        CurrentBrushKind = EditorBrushKind.Tile;

        NotifyBrushChanged();
    }

    public void SetSelectedMetaTile(MetaTile? metaTile)
    {
        SelectedMetaTile = metaTile;
        CurrentBrushKind = metaTile == null
            ? EditorBrushKind.Tile
            : EditorBrushKind.MetaTile;

        NotifyBrushChanged();
    }

    //========================
    // 現在の配置用エンティティテンプレート
    //========================
    // NOTE: タイル/メタタイルのブラシ（CurrentBrushKind）とは独立して保持する。
    // オブジェクトツール使用中のみ参照されるため、タイル側の選択を変えても解除しない。
    public EntityTemplate? SelectedEntityTemplate { get; private set; }

    public event Action? EntityTemplateChanged;

    public void SetSelectedEntityTemplate(EntityTemplate? template)
    {
        if (ReferenceEquals(SelectedEntityTemplate, template)) return;

        SelectedEntityTemplate = template;
        EntityTemplateChanged?.Invoke();
    }

    //========================
    // 操作
    //========================
    public event Action? ContextChanged;

    private void NotifyChanged()
    {
        ContextChanged?.Invoke();
    }

    public void SetStage(int index)
    {
        if (Project == null) return;
        if (index < 0 || index >= Project.Stages.Count) return;

        CurrentStageIndex = index;
        CurrentPageIndex = 0; // ページリセット

        NotifyChanged();
    }

    public void SetPage(int index)
    {
        var stage = CurrentStage;
        if (stage == null) return;
        if (index < 0 || index >= stage.Pages.Count) return;

        CurrentPageIndex = index;

        NotifyChanged();
    }

    public void MovePrevPage()
    {
        if (CurrentPageIndex > 0)
            SetPage(CurrentPageIndex - 1);
    }

    public void MoveNextPage()
    {
        var stage = CurrentStage;
        if (stage == null) return;
        if (CurrentPageIndex < stage.Pages.Count - 1)
            SetPage(CurrentPageIndex + 1);
    }

    public void MoveFirstPage() => SetPage(0);

    public void MoveLastPage()
    {
        var stage = CurrentStage;
        if (stage == null) return;
        SetPage(stage.Pages.Count - 1);
    }

    public int PageCount => CurrentStage?.Pages.Count ?? 0;

    //========================
    // ユーティリティ
    //========================
    public bool HasProject => Project != null;
    public bool HasStage => CurrentStage != null;
    public bool HasPage => CurrentPage != null;

}
