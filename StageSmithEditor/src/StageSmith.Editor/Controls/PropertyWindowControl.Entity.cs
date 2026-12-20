using System.ComponentModel;
using StageSmith.Application.Commands;
using StageSmith.Core.Constants;
using StageSmith.Core.Models;
using StageSmith.Editor.Utilities;

namespace StageSmith.Editor.Controls;

// PropertyWindowControl のエンティティ配置関連partial。
//   - Stage  : Player Start（.def の stage.start）の表示とクリア
//   - Page   : Enemy Respawn（.def の nodes[].enemyRespawn）
//   - Entity : オブジェクトツールで選択中のエンティティ（.def の entities[] の1件）
public sealed partial class PropertyWindowControl
{
    private const string EntityCaption = "Entity";

    private Label _playerStartLabel = null!;
    private Button _playerStartClearButton = null!;
    private Label _continueRespawnLabel = null!;
    private Button _continueRespawnClearButton = null!;
    private ComboBox _pageEnemyRespawnCombo = null!;

    private TextBox _entityIdTextBox = null!;
    private TextBox _entityTypeTextBox = null!;
    private ComboBox _entityKindCombo = null!;
    private NumericUpDown _entityXNumeric = null!;
    private NumericUpDown _entityYNumeric = null!;
    private ComboBox _entityPaletteCombo = null!;
    private ComboBox _entityFacingCombo = null!;
    private ComboBox _entityRespawnCombo = null!;
    private ComboBox _entityDespawnCombo = null!;

    // 出現設定（.def の properties.spawnGroup / spawnIntervalFrames）
    private ComboBox _entitySpawnGroupCombo = null!;
    private Button _entitySpawnManageButton = null!;
    private Label _entitySpawnMaxLabel = null!;
    private CheckBox _entitySpawnOverrideCheck = null!;
    private NumericUpDown _entitySpawnIntervalNumeric = null!;
    private Label _entitySpawnInfoLabel = null!;

    private const int SpawnIntervalMaximum = 99999;

    private Control[] _entityEditors = [];

    /// <summary>
    /// 敵出現グループの管理ダイアログを開く要求。引数は表示中のエンティティ（無ければ null）。
    /// 管理画面で新規作成したグループは、このエンティティの所属として選ばれる。
    /// </summary>
    public event Action<EntityPlacement?>? ManageSpawnGroupsRequested;

    /// <summary>プロパティ表示中のエンティティ（オブジェクトツールの選択）。</summary>
    private EntityPlacement? _entity;

    /// <summary>
    /// 読み込み済みの敵定義（kind の候補・palette プリセットの選択肢に使う）。未設定なら自由入力のみ。
    /// </summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<EnemyDefinitionCatalog?>? EnemyDefinitions { get; set; }

    private EnemyDefinitionCatalog Catalog => EnemyDefinitions?.Invoke() ?? EnemyDefinitionCatalog.Empty;

    /// <summary>
    /// オブジェクトツールの選択を反映する。
    /// 切り替える前に、表示中エンティティへの未確定の編集を確定させる
    /// （フォーカスアウトより先に選択が変わった場合に、編集が別のエンティティへ書き込まれるのを防ぐ）。
    /// </summary>
    public void SetSelectedEntity(EntityPlacement? entity)
    {
        if (ReferenceEquals(_entity, entity))
        {
            RefreshEntitySection();
            return;
        }

        CommitEntityEdits();
        _entity = entity;
        RefreshEntitySection();
    }

    //========================
    // 構築
    //========================

    private Label AddPlayerStartRow(string labelText)
    {
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
        };

        var valueLabel = new Label
        {
            AutoSize = true,
            Padding = new Padding(0, 6, 6, 0),
            Text = "-",
        };

        _playerStartClearButton = new Button
        {
            Text = "クリア",
            AutoSize = true,
        };
        _playerStartClearButton.Click += (_, _) => ClearPlayerStart();

        row.Controls.Add(valueLabel);
        row.Controls.Add(_playerStartClearButton);

        AddRow(CreateLabel(labelText), row);
        return valueLabel;
    }

    private Label AddContinueRespawnRow(string labelText)
    {
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
        };

        var valueLabel = new Label
        {
            AutoSize = true,
            Padding = new Padding(0, 6, 6, 0),
            Text = "-",
        };

        _continueRespawnClearButton = new Button
        {
            Text = "クリア",
            AutoSize = true,
        };
        _continueRespawnClearButton.Click += (_, _) => ClearContinueRespawn();

        row.Controls.Add(valueLabel);
        row.Controls.Add(_continueRespawnClearButton);

        AddRow(CreateLabel(labelText), row);
        return valueLabel;
    }

    private ComboBox AddChoiceRow(string labelText, Action<ComboBox> fill)
    {
        var combo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };
        fill(combo);
        combo.SelectedIndex = 0;

        AddRow(CreateLabel(labelText), combo);
        return combo;
    }

    /// <summary>候補から選べるが自由入力もできるコンボ（kind / palette 用）。</summary>
    private ComboBox AddEditableComboRow(string labelText)
    {
        var combo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
        };

        AddRow(CreateLabel(labelText), combo);
        return combo;
    }

    private TextBox AddEntityTextRow(string labelText, string? placeholder = null, bool readOnly = false)
    {
        var textBox = AddTextRow(labelText);
        textBox.ReadOnly = readOnly;
        if (placeholder != null) textBox.PlaceholderText = placeholder;
        return textBox;
    }

    private NumericUpDown AddPixelRow(string labelText, int maximum)
    {
        // エンティティ座標は部屋内ピクセルなので、Hex表示設定に関わらず10進で扱う
        var numeric = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = maximum,
        };

        AddRow(CreateLabel(labelText), numeric);
        EnableValidatedPaste(numeric);
        return numeric;
    }

    private void AddSpawnRows()
    {
        // 出現グループ: コンボは行幅いっぱいに広げ（長い ID を切らない）、管理ボタンは下の行に置く
        _entitySpawnGroupCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DropDownWidth = 240,
        };
        AddRow(CreateLabel("Spawn Group"), _entitySpawnGroupCombo);

        _entitySpawnManageButton = new Button
        {
            Text = "グループを管理...",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 2, 3, 2),
        };
        _entitySpawnManageButton.Click += (_, _) =>
        {
            CommitEntityEdits();
            ManageSpawnGroupsRequested?.Invoke(_entity);
        };
        AddRow(new Label(), _entitySpawnManageButton);

        // 同時上限（グループ共通。ここでは編集しない）
        _entitySpawnMaxLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Text = "-" };
        AddRow(CreateLabel("Max Active"), _entitySpawnMaxLabel);

        // 間隔の上書き（チェック + 数値）
        var intervalRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
        };

        _entitySpawnOverrideCheck = new CheckBox
        {
            Text = "上書き",
            AutoSize = true,
            Margin = new Padding(0, 5, 4, 0),
        };

        _entitySpawnIntervalNumeric = new NumericUpDown
        {
            Minimum = 1,
            Maximum = SpawnIntervalMaximum,
            Value = 1,
            Width = 70,
            Margin = new Padding(0, 3, 4, 3),
        };
        EnableValidatedPaste(_entitySpawnIntervalNumeric);

        intervalRow.Controls.Add(_entitySpawnOverrideCheck);
        intervalRow.Controls.Add(_entitySpawnIntervalNumeric);
        intervalRow.Controls.Add(new Label { Text = "F", AutoSize = true, Margin = new Padding(0, 7, 0, 0) });
        AddRow(CreateLabel("Interval"), intervalRow);

        // 有効間隔・再出現条件に応じた注記
        _entitySpawnInfoLabel = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(170, 0),
            ForeColor = Color.DimGray,
            Padding = new Padding(0, 4, 0, 4),
        };
        AddRow(new Label(), _entitySpawnInfoLabel);
    }

    private void InitializeEntitySection()
    {
        AddHeader(EntityCaption, Color.FromArgb(170, 215, 255));

        _entityIdTextBox = AddEntityTextRow("ID");
        _entityTypeTextBox = AddEntityTextRow("Type", readOnly: true);
        _entityKindCombo = AddEditableComboRow("Kind");
        _entityXNumeric = AddPixelRow("X", EntityConstants.RoomPixelWidth - 1);
        _entityYNumeric = AddPixelRow("Y", EntityConstants.RoomPixelHeight - 1);
        _entityPaletteCombo = AddEditableComboRow("Palette");
        _entityFacingCombo = AddChoiceRow("Facing", ChoiceItem.FillFacing);
        _entityRespawnCombo = AddChoiceRow("Respawn", c => ChoiceItem.FillRespawn(c));
        _entityDespawnCombo = AddChoiceRow("Despawn", ChoiceItem.FillDespawn); // despawnOffscreen（ラベル列の幅に収めるため短縮）
        AddSpawnRows();

        _entityEditors =
        [
            _entityIdTextBox, _entityTypeTextBox, _entityKindCombo,
            _entityXNumeric, _entityYNumeric, _entityPaletteCombo,
            _entityFacingCombo, _entityRespawnCombo, _entityDespawnCombo,
            _entitySpawnGroupCombo, _entitySpawnOverrideCheck, _entitySpawnIntervalNumeric,
        ];

        // テキスト・数値はフォーカスアウトで、コンボは選択確定で1操作として確定する
        foreach (var control in _entityEditors)
            control.Leave += (_, _) => CommitEntityEdits();

        foreach (var combo in new[] { _entityFacingCombo, _entityRespawnCombo, _entityDespawnCombo, _entitySpawnGroupCombo })
            combo.SelectionChangeCommitted += (_, _) => CommitEntityEdits();

        // 間隔の上書きは ON/OFF の切り替えで確定する（OFF にすると基本間隔の継承に戻る）
        _entitySpawnOverrideCheck.CheckedChanged += (_, _) =>
        {
            if (_isRefreshing) return;

            _entitySpawnIntervalNumeric.Enabled = _entitySpawnOverrideCheck.Checked;
            CommitEntityEdits();
        };

        // 自由入力可のコンボは SelectionChangeCommitted の時点で Text がまだ古いので、処理の後に確定する
        foreach (var combo in new[] { _entityKindCombo, _entityPaletteCombo })
            combo.SelectionChangeCommitted += (_, _) =>
            {
                if (IsHandleCreated) BeginInvoke(CommitEntityEdits);
                else CommitEntityEdits();
            };

        // kind を変えたら、palette の選択肢をその kind のプリセットに入れ替える
        _entityKindCombo.TextChanged += (_, _) =>
        {
            if (_isRefreshing) return;
            ChoiceItem.FillPalette(_entityPaletteCombo, Catalog, _entityKindCombo.Text.Trim());
        };

        _pageEnemyRespawnCombo.SelectionChangeCommitted += (_, _) => CommitPageEnemyRespawn();

        RefreshEntitySection();
    }

    //========================
    // 表示更新
    //========================

    private void RefreshPlayerStart()
    {
        var stage = _context?.CurrentStage;
        var start = stage?.PlayerStart;

        if (stage == null || start == null)
        {
            _playerStartLabel.Text = "-";
            _playerStartClearButton.Enabled = false;
            return;
        }

        var page = stage.FindPage(start.PageId);
        _playerStartLabel.Text = page == null
            ? $"(ページなし) ({start.X}, {start.Y})"
            : $"{page.Name} ({start.X}, {start.Y})";
        _playerStartClearButton.Enabled = true;
    }

    private void RefreshContinueRespawn()
    {
        var page = _context?.CurrentPage;
        var point = page?.ContinueRespawn;

        if (page == null || point == null)
        {
            _continueRespawnLabel.Text = "-";
            _continueRespawnClearButton.Enabled = false;
            return;
        }

        // Continue Point フラグが OFF の部屋では .def に出力されない（誤解を避けるため明示する）
        var flagOn = page.Header.Flags.HasFlag(PageFlags.ContinuePoint);
        _continueRespawnLabel.Text = flagOn
            ? $"({point.X}, {point.Y})"
            : $"({point.X}, {point.Y}) ※Continue Point OFFのため出力されません";
        _continueRespawnClearButton.Enabled = true;
    }

    private void RefreshEntitySection()
    {
        // Undoで配置が取り消された等、表示中のエンティティがページから消えていたら表示をやめる
        if (_entity != null && _context?.CurrentPage?.Entities.Contains(_entity) != true)
            _entity = null;

        var wasRefreshing = _isRefreshing;
        _isRefreshing = true;

        try
        {
            var entity = _entity;
            var enabled = entity != null;

            foreach (var control in _entityEditors)
                control.Enabled = enabled;

            _entityIdTextBox.Text = entity?.EntityId ?? "";
            _entityTypeTextBox.Text = entity?.Type ?? "";
            var catalog = Catalog;
            var kind = entity?.Properties.Kind ?? "";

            _entityKindCombo.BeginUpdate();
            _entityKindCombo.Items.Clear();
            foreach (var definition in catalog.Definitions)
                _entityKindCombo.Items.Add(definition.Id);
            _entityKindCombo.EndUpdate();
            _entityKindCombo.Text = kind;

            _entityXNumeric.Value = Math.Clamp(entity?.X ?? 0, 0, (int)_entityXNumeric.Maximum);
            _entityYNumeric.Value = Math.Clamp(entity?.Y ?? 0, 0, (int)_entityYNumeric.Maximum);

            ChoiceItem.FillPalette(_entityPaletteCombo, catalog, kind);
            ChoiceItem.SetEditableValue(_entityPaletteCombo, entity?.Properties.Palette);
            ChoiceItem.Select(_entityFacingCombo, entity?.Properties.Facing);
            ChoiceItem.Select(_entityRespawnCombo, entity?.Properties.Respawn);
            ChoiceItem.Select(_entityDespawnCombo, ChoiceItem.FromBool(entity?.Properties.DespawnOffscreen));

            RefreshSpawnSection(entity);
        }
        finally
        {
            _isRefreshing = wasRefreshing;
        }
    }

    /// <summary>
    /// 出現設定（所属グループ・間隔の上書き）の表示を更新する。
    /// 呼び出し側で _isRefreshing を立てておくこと。
    /// </summary>
    private void RefreshSpawnSection(EntityPlacement? entity)
    {
        var stage = _context?.CurrentStage;
        var current = entity?.Properties.SpawnGroup;
        var group = stage?.FindSpawnGroup(current);

        _entitySpawnGroupCombo.BeginUpdate();
        _entitySpawnGroupCombo.Items.Clear();
        _entitySpawnGroupCombo.Items.Add(new ChoiceItem("(なし)", null));
        foreach (var g in stage?.SpawnGroups ?? [])
            _entitySpawnGroupCombo.Items.Add(new ChoiceItem(g.Id, g.Id));

        // 定義が無いグループを参照している場合も、値を失わないよう選択肢に残す
        if (current != null && group == null)
            _entitySpawnGroupCombo.Items.Add(new ChoiceItem($"{current} (未定義)", current));
        _entitySpawnGroupCombo.EndUpdate();
        ChoiceItem.Select(_entitySpawnGroupCombo, current);

        _entitySpawnManageButton.Enabled = stage != null;

        var hasGroup = entity != null && current != null;
        var overrideOn = hasGroup && entity!.Properties.SpawnIntervalFrames != null;

        _entitySpawnMaxLabel.Text = group != null ? $"{group.MaxActive} 体（グループ共通）" : "-";

        _entitySpawnOverrideCheck.Checked = overrideOn;
        _entitySpawnOverrideCheck.Enabled = hasGroup;

        var interval = entity?.Properties.SpawnIntervalFrames ?? group?.IntervalFrames ?? 1;
        _entitySpawnIntervalNumeric.Value = Math.Clamp(interval, 1, SpawnIntervalMaximum);
        _entitySpawnIntervalNumeric.Enabled = overrideOn;

        _entitySpawnInfoLabel.Text = BuildSpawnInfo(entity, group);
    }

    private string BuildSpawnInfo(EntityPlacement? entity, SpawnGroup? group)
    {
        var current = entity?.Properties.SpawnGroup;
        if (entity == null || current == null) return string.Empty;

        if (group == null)
            return $"グループ「{current}」が定義されていません（.def を出力できません）。";

        var interval = _context?.CurrentStage?.ResolveSpawnInterval(entity) ?? group.IntervalFrames;
        var lines = new List<string> { $"有効間隔 {interval}F" };

        // 実効 respawn：地点の指定 → 部屋の既定
        var respawn = entity.Properties.Respawn ?? _context?.CurrentPage?.EnemyRespawn;
        if (respawn == EntityConstants.RespawnOnce)
            lines.Add("初回のみ。間隔は使用しません");
        else if (respawn == EntityConstants.RespawnUntilDefeated)
            lines.Add("この地点の敵を1体倒すと発生停止");

        return string.Join(Environment.NewLine, lines);
    }

    //========================
    // 編集の確定
    //========================

    private void CommitEntityEdits()
    {
        if (_isRefreshing || _entity == null) return;

        var entity = _entity;
        var before = EntitySnapshot.Capture(entity);

        // 未所属の地点は間隔を持てない。所属していても上書き OFF なら継承（null）
        var spawnGroup = ChoiceItem.GetValue(_entitySpawnGroupCombo);
        int? spawnInterval = spawnGroup != null && _entitySpawnOverrideCheck.Checked
            ? (int)_entitySpawnIntervalNumeric.Value
            : null;

        var after = new EntitySnapshot(
            _entityIdTextBox.Text.Trim(),
            (int)_entityXNumeric.Value,
            (int)_entityYNumeric.Value,
            new EntityProperties
            {
                Kind             = _entityKindCombo.Text.Trim(),
                Palette          = ChoiceItem.GetEditableValue(_entityPaletteCombo),
                Facing           = ChoiceItem.GetValue(_entityFacingCombo),
                Respawn          = ChoiceItem.GetValue(_entityRespawnCombo),
                DespawnOffscreen = ChoiceItem.ToBool(ChoiceItem.GetValue(_entityDespawnCombo)),
                SpawnGroup          = spawnGroup,
                SpawnIntervalFrames = spawnInterval,
            });

        if (before.SameAs(after)) return;

        var error = ValidateEntityEdit(entity, after);
        if (error != null)
        {
            MessageBox.Show(FindForm(), error, EntityCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RefreshEntitySection();
            return;
        }

        CommandRequested?.Invoke(new ActionCommand(
            () => after.ApplyTo(entity),
            () => before.ApplyTo(entity)));
    }

    /// <summary>
    /// .def 出力時にエラーになる入力（id 空・重複、kind 空）をその場で弾く。
    /// </summary>
    private string? ValidateEntityEdit(EntityPlacement entity, EntitySnapshot after)
    {
        if (string.IsNullOrEmpty(after.EntityId))
            return "ID を入力してください。";

        if (string.IsNullOrEmpty(after.Properties.Kind))
            return "Kind（敵定義の id）を入力してください。";

        var duplicated = _context?.CurrentStage?.EnumerateEntities()
            .Any(x => !ReferenceEquals(x.Entity, entity) && x.Entity.EntityId == after.EntityId) == true;

        return duplicated
            ? $"ID「{after.EntityId}」はこのステージ内で既に使われています。"
            : null;
    }

    private void CommitPageEnemyRespawn()
    {
        if (_isRefreshing) return;

        var page = _context?.CurrentPage;
        if (page == null) return;

        var oldValue = page.EnemyRespawn;
        var newValue = ChoiceItem.GetValue(_pageEnemyRespawnCombo);
        if (oldValue == newValue) return;

        CommandRequested?.Invoke(new ActionCommand(
            () => page.EnemyRespawn = newValue,
            () => page.EnemyRespawn = oldValue));
    }

    private void ClearContinueRespawn()
    {
        var page = _context?.CurrentPage;
        if (page?.ContinueRespawn == null) return;

        CommandRequested?.Invoke(new ContinueRespawnSetCommand(page, null));
    }

    private void ClearPlayerStart()
    {
        var stage = _context?.CurrentStage;
        if (stage?.PlayerStart == null) return;

        CommandRequested?.Invoke(new PlayerStartSetCommand(stage, null));
    }

    /// <summary>エンティティの編集対象値のスナップショット（Undo/Redo用）。</summary>
    private sealed record EntitySnapshot(string EntityId, int X, int Y, EntityProperties Properties)
    {
        public static EntitySnapshot Capture(EntityPlacement e)
            => new(e.EntityId, e.X, e.Y, e.Properties.Clone());

        public void ApplyTo(EntityPlacement e)
        {
            e.EntityId = EntityId;
            e.X = X;
            e.Y = Y;
            e.Properties = Properties.Clone();
        }

        public bool SameAs(EntitySnapshot other)
            => EntityId == other.EntityId
            && X == other.X
            && Y == other.Y
            && Properties.SameAs(other.Properties);
    }
}
