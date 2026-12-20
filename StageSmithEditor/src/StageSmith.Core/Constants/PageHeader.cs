namespace StageSmith.Core.Constants;

/// <summary>
/// ページヘッダーのフラグ定義。
/// binファイル $0D に対応する。
/// ゲームアプリ側が参照する演出・状態フラグ。
///
/// NOTE: 旧版の IsWater は廃止した。タイル単位の水中判定（泳ぎ物理）は
/// ページ単位のフラグでは表現できない（同一ページ内で地上/水中が混在する
/// ケースがあるため）。これはステージ単位の tileAttributes（タイルID範囲
/// →属性）側に一本化する。C++側は BGTileManager::SetTileAttribute /
/// GetTileAttribute を通じてタイル単位で参照する想定。
///
/// 各ビットは性質によって3分類できる。この分類が「なぜDarknessだけ
/// PostEffectsと統合しなかったのか」の判断基準になっている。
///   - ゲームロジック系: ContinuePoint, NoScrollBack
///     （プレイの進行管理そのものに関わる）
///   - 装飾演出系: PostEffects
///     （画面に見えるだけで、操作性・判断には影響しない）
///   - 知覚メカニクス系: Darkness
///     （見た目の変化が視認性＝立ち回りに直結する。PostEffectsとは性質が違うため独立ビット）
///   - 物理干渉系: Wind, GravityModifier
///     （オブジェクトの挙動そのものに介入する）
/// </summary>
[Flags]
public enum PageFlags : byte
{
    None = 0,

    // --- ゲームロジック系 ---
    ContinuePoint = 1 << 0,     // bit0: この部屋を通過したらミス後再開する分岐点になる
    NoScrollBack = 1 << 1,      // bit1: 一方通行（後戻り不可）

    // --- 装飾演出系 ---
    PostEffects = 1 << 2,       // bit2: 画面全体に視覚エフェクトを掛ける（雨など。操作性には影響しない）

    // --- 知覚メカニクス系 ---
    Darkness = 1 << 3,          // bit3: 暗闇演出（視認性そのものに影響する立ち回りメカニクス）

    // --- 物理干渉系 ---
    Wind = 1 << 4,              // bit4: 風。オブジェクトの挙動に直接影響する
    GravityModifier = 1 << 5,   // bit5: 重力(等)の変化エリア。名称・詳細仕様は今後変更前提
                                //       （水中の低速移動演出もこの系統に統合される可能性あり）

    // bit6〜7: 将来拡張用（未使用）
}

/// <summary>
/// 方向ごとのスクロール種別。$08〜$0Bにそれぞれ1バイト・生値のまま格納する
/// （ニブル分割なし）。C++側 mm2hack::apps::resources::bg::RoomScrollType と
/// 値を完全一致させること。
///
/// NOTE: 旧版にあった Locked/Axis/Dynamic は廃止した。
///   - Locked（隣接部屋はあるがスクロール不可）は None に統合。
///     「部屋はあるが進めない」状態は、ヘッダー上は本来の種別（例: Page）を
///     保持したまま、ゲームロジック側のイベントで実行時に None 相当へ
///     オーバーライドする方式で表現する（中ボス部屋などのギミック）。
///   - Axis は Loop に統合（水平/垂直の区別はどのフィールドに格納するかで決まる）。
///   - Dynamic は EventDriven に統合。
/// </summary>
public enum ScrollType : byte
{
    None         = 0,  // スクロール不可／隣接部屋なし
    Free         = 1,  // 自由スクロール（8方向スクロールも上下左右をFreeにすることで実現）
    Page         = 2,  // ページ単位スクロール（画面端到達で隣室へ）
    Auto         = 3,  // オートスクロール（時間駆動）
    ObjectFollow = 4,  // オブジェクト依存スクロール（プレイヤー以外の座標基準）
    EventDriven  = 5,  // イベント駆動型（詳細はゲームロジック/.def側に委ねる）
    Loop         = 6,  // ループ部屋（水平/垂直はフィールド位置で決まる）
}

/// <summary>
/// ページヘッダーのマジック値（$00 / $0F）。
/// binファイル読み込み時の整合性チェック、および各所でのヘッダー生成に使用する。
///
/// NOTE: PageHeader構造体には既に MagicStart/MagicEnd という同名プロパティが
/// あるため（プロパティと定数は名前空間を共有し同名にできない）、
/// あえて構造体の外に定数クラスとして分離している。
/// C++側 mm2hack::apps::resources::bg::kPageHeaderMagicStart /
/// kPageHeaderMagicEnd と値を完全一致させること。
/// </summary>
public static class PageHeaderMagic
{
    public const byte Start = 0xA5; // $00
    public const byte End = 0x5A;   // $0F
}

/// <summary>
/// ページヘッダー構造体。
/// binファイルの $00-$0F（16byte）に対応する。
///
/// アドレスマップ:
///   $00: MagicStart (<see cref="PageHeaderMagic.Start"/>)
///   $01: RoomId
///   $02: LeftPage
///   $03: RightPage
///   $04: UpPage
///   $05: DownPage
///   $06: FrontPage
///   $07: BackPage
///   $08: ScrollLeft
///   $09: ScrollRight
///   $0A: ScrollUp
///   $0B: ScrollDown
///   $0C: Z
///   $0D: Flags
///   $0E: Reserved
///   $0F: MagicEnd (<see cref="PageHeaderMagic.End"/>)
/// </summary>
public struct PageHeader
{
    public const int Size = 0x10; // 16byte

    public byte MagicStart { get; set; }  // $00 固定値。PageHeaderMagic.Start を使うこと

    public byte RoomId { get; set; }      // $01 自分自身の部屋番号

    public byte LeftPage { get; set; }    // $02
    public byte RightPage { get; set; }   // $03
    public byte UpPage { get; set; }      // $04
    public byte DownPage { get; set; }    // $05
    public byte FrontPage { get; set; }   // $06
    public byte BackPage { get; set; }    // $07

    public byte ScrollLeft { get; set; }  // $08
    public byte ScrollRight { get; set; } // $09
    public byte ScrollUp { get; set; }    // $0A
    public byte ScrollDown { get; set; }  // $0B

    public byte Z { get; set; }           // $0C

    public PageFlags Flags { get; set; }  // $0D

    public byte Reserved { get; set; }    // $0E 予約領域

    public byte MagicEnd { get; set; }    // $0F 固定値。PageHeaderMagic.End を使うこと

    public static PageHeader CreateDefault()
    {
        return new PageHeader
        {
            MagicStart = PageHeaderMagic.Start,
            MagicEnd   = PageHeaderMagic.End,

            RoomId    = 0xFF,
            LeftPage  = 0xFF,
            RightPage = 0xFF,
            UpPage    = 0xFF,
            DownPage  = 0xFF,
            FrontPage = 0xFF,
            BackPage  = 0xFF,

            ScrollLeft  = (byte)ScrollType.None,
            ScrollRight = (byte)ScrollType.None,
            ScrollUp    = (byte)ScrollType.None,
            ScrollDown  = (byte)ScrollType.None,

            Z     = 0,
            Flags = PageFlags.None,
        };
    }

    public readonly byte[] ToBytes() =>
    [
        MagicStart,  // $00
        RoomId,      // $01

        LeftPage,    // $02
        RightPage,   // $03
        UpPage,      // $04
        DownPage,    // $05
        FrontPage,   // $06
        BackPage,    // $07

        ScrollLeft,  // $08
        ScrollRight, // $09
        ScrollUp,    // $0A
        ScrollDown,  // $0B

        Z,           // $0C
        (byte)Flags, // $0D
        Reserved,    // $0E
        MagicEnd,    // $0F
    ];

    /// <summary>
    /// このヘッダの複製を返す。
    /// struct の値コピーなので全フィールドがそのままコピーされる。
    /// </summary>
    public readonly PageHeader Clone() => this;

    /// <summary>
    /// 隣接部屋（左右上下）が「未接続(0xFF) → 接続済み」へ変わった方向について、
    /// その方向のスクロール種別が None のままなら <paramref name="autoType"/> を設定した
    /// ヘッダーを返す（エディタ専用の入力補助。.bin/.def の仕様には影響しない）。
    ///
    /// ・接続先を別の部屋に付け替えただけの場合は何もしない（意図的な None を壊さないため）。
    /// ・スクロールが None 以外に設定済みの場合は上書きしない。
    /// ・<paramref name="autoType"/> が None の場合は機能OFFとして何もしない。
    /// </summary>
    /// <param name="before">変更前のヘッダー（接続状態の比較元）。</param>
    /// <param name="autoType">補完するスクロール種別。</param>
    public readonly PageHeader WithAutoScrollForNewConnections(in PageHeader before, ScrollType autoType)
    {
        var h = this;
        if (autoType == ScrollType.None) return h;

        var value = (byte)autoType;
        if (before.LeftPage  == 0xFF && h.LeftPage  != 0xFF && h.ScrollLeft  == (byte)ScrollType.None) h.ScrollLeft  = value;
        if (before.RightPage == 0xFF && h.RightPage != 0xFF && h.ScrollRight == (byte)ScrollType.None) h.ScrollRight = value;
        if (before.UpPage    == 0xFF && h.UpPage    != 0xFF && h.ScrollUp    == (byte)ScrollType.None) h.ScrollUp    = value;
        if (before.DownPage  == 0xFF && h.DownPage  != 0xFF && h.ScrollDown  == (byte)ScrollType.None) h.ScrollDown  = value;
        return h;
    }
}
