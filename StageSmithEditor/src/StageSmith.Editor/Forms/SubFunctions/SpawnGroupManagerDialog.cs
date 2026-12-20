using StageSmith.Application.Commands;
using StageSmith.Application.Services;
using StageSmith.Core.Constants;
using StageSmith.Core.Models;
using StageSmith.Editor.Utilities;

namespace StageSmith.Editor.Forms;

/// <summary>
/// 敵出現グループ（.def の spawnGroups）の管理ダイアログ。
/// 作業用のコピーを編集し、「適用」で呼び出し側が1つの Undo 操作としてステージへ反映する
/// （このダイアログはステージを書き換えない。キャンセルすると未適用の編集は破棄される）。
/// </summary>
public sealed class SpawnGroupManagerDialog : Form
{
    private const int MaxActiveMaximum = 9999;
    private const int IntervalMaximum = 99999;

    private readonly NumberDisplayFormat _format;
    private readonly Action<EntitySearchHit>? _showOnMap;

    // 作業用コピー
    private readonly List<SpawnGroup> _groups;
    private readonly Dictionary<EntityPlacement, SpawnGroupsEditCommand.Assignment> _assignments = [];
    private readonly Dictionary<EntityPlacement, (int PageIndex, Page Page)> _locations = [];
    private readonly HashSet<SpawnGroup> _createdGroups = new(ReferenceEqualityComparer.Instance);

    private readonly ListView _groupList = new();
    private readonly TextBox _idTextBox = new();
    private readonly Label _idErrorLabel = new();
    private readonly NumericUpDown _maxActiveNumeric = new();
    private readonly NumericUpDown _intervalNumeric = new();
    private readonly ListView _memberList = new();
    private readonly Button _addButton = new();
    private readonly Button _duplicateButton = new();
    private readonly Button _deleteButton = new();
    private readonly Button _showButton = new();
    private readonly Button _applyButton = new();

    private bool _loading;
    private bool _hasError;

    /// <summary>適用後のグループ一覧。</summary>
    public IReadOnlyList<SpawnGroup> ResultGroups => _groups;

    /// <summary>適用後の出現設定（変更の有無にかかわらず、元から所属していた地点すべてを含む）。</summary>
    public IReadOnlyDictionary<EntityPlacement, SpawnGroupsEditCommand.Assignment> ResultAssignments => _assignments;

    /// <summary>ダイアログを閉じた時点で選ばれていたグループの Id（無ければ null）。</summary>
    public string? SelectedGroupId => Selected?.Id;

    /// <summary>選択中のグループが、このダイアログ内で新規作成（追加・複製）されたものか。</summary>
    public bool SelectedGroupIsNew => Selected is { } group && _createdGroups.Contains(group);

    private SpawnGroup? Selected
        => _groupList.SelectedIndices.Count > 0 ? _groups[_groupList.SelectedIndices[0]] : null;

    public SpawnGroupManagerDialog(
        Stage stage,
        NumberDisplayFormat format,
        string? initialGroupId,
        Action<EntitySearchHit>? showOnMap)
    {
        _format = format;
        _showOnMap = showOnMap;

        _groups = [.. stage.SpawnGroups.Select(g => g.Clone())];

        for (var i = 0; i < stage.Pages.Count; i++)
        {
            foreach (var entity in stage.Pages[i].Entities)
            {
                _locations[entity] = (i, stage.Pages[i]);

                if (entity.Properties.SpawnGroup != null)
                {
                    _assignments[entity] = new SpawnGroupsEditCommand.Assignment(
                        entity.Properties.SpawnGroup, entity.Properties.SpawnIntervalFrames);
                }
            }
        }

        BuildLayout();
        Reload(initialGroupId);
    }

    //========================
    // レイアウト
    //========================

    private void BuildLayout()
    {
        Text = "敵出現グループ";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(620, 560);

        // --- グループ一覧 ---
        Controls.Add(new Label { Text = "敵出現グループ", Location = new Point(12, 10), AutoSize = true });

        _addButton.Text = "＋追加";
        _addButton.SetBounds(350, 6, 80, 26);
        _duplicateButton.Text = "複製";
        _duplicateButton.SetBounds(436, 6, 80, 26);
        _deleteButton.Text = "削除";
        _deleteButton.SetBounds(522, 6, 80, 26);

        SetupList(_groupList, new Rectangle(12, 36, 590, 130));
        _groupList.Columns.Add("グループID", 250);
        _groupList.Columns.Add("同時上限", 100, HorizontalAlignment.Right);
        _groupList.Columns.Add("基本間隔", 110, HorizontalAlignment.Right);
        _groupList.Columns.Add("参照地点数", 110, HorizontalAlignment.Right);

        // --- 選択中のグループ ---
        Controls.Add(new Label { Text = "選択中のグループ", Location = new Point(12, 178), AutoSize = true });

        Controls.Add(new Label { Text = "ID", Location = new Point(12, 206), AutoSize = true });
        _idTextBox.SetBounds(100, 202, 260, 24);
        _idErrorLabel.SetBounds(100, 228, 500, 18);
        _idErrorLabel.ForeColor = Color.Firebrick;

        Controls.Add(new Label { Text = "同時上限", Location = new Point(12, 258), AutoSize = true });
        _maxActiveNumeric.SetBounds(100, 254, 80, 24);
        _maxActiveNumeric.Minimum = 1;
        _maxActiveNumeric.Maximum = MaxActiveMaximum;
        Controls.Add(new Label { Text = "体", Location = new Point(186, 258), AutoSize = true });

        Controls.Add(new Label { Text = "基本間隔", Location = new Point(250, 258), AutoSize = true });
        _intervalNumeric.SetBounds(320, 254, 80, 24);
        _intervalNumeric.Minimum = 1;
        _intervalNumeric.Maximum = IntervalMaximum;
        Controls.Add(new Label { Text = "F（同じ地点から次に出現するまで）", Location = new Point(406, 258), AutoSize = true });

        // --- 参照地点 ---
        Controls.Add(new Label { Text = "参照地点", Location = new Point(12, 296), AutoSize = true });

        SetupList(_memberList, new Rectangle(12, 318, 590, 180));
        _memberList.Columns.Add("地点", 190);
        _memberList.Columns.Add("ROOM", 70, HorizontalAlignment.Right);
        _memberList.Columns.Add("X", 60, HorizontalAlignment.Right);
        _memberList.Columns.Add("Y", 60, HorizontalAlignment.Right);
        _memberList.Columns.Add("有効間隔", 190);

        _showButton.Text = "選択地点をマップで表示";
        _showButton.SetBounds(12, 510, 170, 28);

        _applyButton.Text = "適用";
        _applyButton.SetBounds(440, 510, 75, 28);
        var cancelButton = new Button
        {
            Text = "キャンセル",
            DialogResult = DialogResult.Cancel,
            Location = new Point(525, 510),
            Size = new Size(77, 28),
        };

        Controls.AddRange(
        [
            _addButton, _duplicateButton, _deleteButton,
            _idTextBox, _idErrorLabel, _maxActiveNumeric, _intervalNumeric,
            _showButton, _applyButton, cancelButton,
        ]);

        CancelButton = cancelButton;

        _groupList.SelectedIndexChanged += (_, _) => OnGroupSelectionChanged();
        _idTextBox.TextChanged += (_, _) => OnIdTextChanged();
        _maxActiveNumeric.ValueChanged += (_, _) => OnValuesChanged();
        _intervalNumeric.ValueChanged += (_, _) => OnValuesChanged();
        _memberList.SelectedIndexChanged += (_, _) => UpdateButtons();
        _memberList.DoubleClick += (_, _) => ShowSelectedMemberOnMap();

        _addButton.Click += (_, _) => AddGroup();
        _duplicateButton.Click += (_, _) => DuplicateGroup();
        _deleteButton.Click += (_, _) => DeleteGroup();
        _showButton.Click += (_, _) => ShowSelectedMemberOnMap();
        _applyButton.Click += (_, _) =>
        {
            if (_hasError) return;
            DialogResult = DialogResult.OK;
            Close();
        };
    }

    private void SetupList(ListView list, Rectangle bounds)
    {
        list.Bounds = bounds;
        list.View = View.Details;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        list.GridLines = true;
        Controls.Add(list);
    }

    //========================
    // 表示更新
    //========================

    /// <summary>一覧全体を作業コピーから作り直す。selectId があればそのグループを選ぶ。</summary>
    private void Reload(string? selectId)
    {
        _loading = true;
        try
        {
            _groupList.BeginUpdate();
            _groupList.Items.Clear();
            foreach (var group in _groups)
                _groupList.Items.Add(CreateGroupItem(group));
            _groupList.EndUpdate();

            var index = selectId == null ? -1 : _groups.FindIndex(g => g.Id == selectId);
            if (index < 0 && _groups.Count > 0) index = 0;
            if (index >= 0) _groupList.Items[index].Selected = true;
        }
        finally
        {
            _loading = false;
        }

        OnGroupSelectionChanged();
    }

    private ListViewItem CreateGroupItem(SpawnGroup group)
    {
        // 体数・フレーム数は番号表示設定にかかわらず常に10進
        var item = new ListViewItem(group.Id);
        item.SubItems.Add($"{group.MaxActive}体");
        item.SubItems.Add($"{group.IntervalFrames}F");
        item.SubItems.Add(CountMembers(group.Id).ToString());
        return item;
    }

    private void RefreshGroupRow(int index)
    {
        if (index < 0 || index >= _groups.Count) return;

        var fresh = CreateGroupItem(_groups[index]);
        var item = _groupList.Items[index];
        item.Text = fresh.Text;
        for (var i = 0; i < fresh.SubItems.Count; i++)
        {
            if (i < item.SubItems.Count) item.SubItems[i].Text = fresh.SubItems[i].Text;
        }
    }

    private int CountMembers(string id)
        => _assignments.Values.Count(a => a.SpawnGroup == id);

    private void OnGroupSelectionChanged()
    {
        if (_loading) return;

        var group = Selected;

        _loading = true;
        try
        {
            _idTextBox.Enabled = group != null;
            _maxActiveNumeric.Enabled = group != null;
            _intervalNumeric.Enabled = group != null;

            _idTextBox.Text = group?.Id ?? string.Empty;
            _maxActiveNumeric.Value = Math.Clamp(group?.MaxActive ?? 1, 1, MaxActiveMaximum);
            _intervalNumeric.Value = Math.Clamp(group?.IntervalFrames ?? 1, 1, IntervalMaximum);
            SetError(null);
        }
        finally
        {
            _loading = false;
        }

        RefreshMembers();
        UpdateButtons();
    }

    private void RefreshMembers()
    {
        _memberList.BeginUpdate();
        _memberList.Items.Clear();

        var group = Selected;
        if (group != null)
        {
            foreach (var (entity, assignment) in _assignments.Where(kv => kv.Value.SpawnGroup == group.Id))
            {
                var (_, page) = _locations[entity];

                var item = new ListViewItem(entity.EntityId) { Tag = entity };
                item.SubItems.Add(NumberFormatHelper.FormatByte(page.Header.RoomId, _format));
                item.SubItems.Add(entity.X.ToString());
                item.SubItems.Add(entity.Y.ToString());
                item.SubItems.Add(assignment.SpawnIntervalFrames is { } own
                    ? $"{own}F（上書き）"
                    : $"{group.IntervalFrames}F（継承）");

                _memberList.Items.Add(item);
            }
        }

        _memberList.EndUpdate();
    }

    private void UpdateButtons()
    {
        var has = Selected != null;
        _duplicateButton.Enabled = has;
        _deleteButton.Enabled = has;
        _showButton.Enabled = has && _memberList.SelectedItems.Count > 0 && _showOnMap != null;
        _applyButton.Enabled = !_hasError;
    }

    private void SetError(string? message)
    {
        _hasError = message != null;
        _idErrorLabel.Text = message ?? string.Empty;
        _idTextBox.BackColor = _hasError ? Color.MistyRose : SystemColors.Window;
        _applyButton.Enabled = !_hasError;
    }

    //========================
    // 編集
    //========================

    private void OnIdTextChanged()
    {
        if (_loading) return;

        var group = Selected;
        if (group == null) return;

        var others = _groups.Where(g => !ReferenceEquals(g, group)).Select(g => g.Id);
        var error = Stage.ValidateSpawnGroupId(_idTextBox.Text, others);
        SetError(error);
        if (error != null) return;

        // 有効な ID の場合だけ作業コピーへ反映し、参照元も一括で更新する
        RenameGroup(group, _idTextBox.Text.Trim());
    }

    private void RenameGroup(SpawnGroup group, string newId)
    {
        if (group.Id == newId) return;

        var oldId = group.Id;
        group.Id = newId;

        foreach (var entity in _assignments.Where(kv => kv.Value.SpawnGroup == oldId).Select(kv => kv.Key).ToList())
            _assignments[entity] = _assignments[entity] with { SpawnGroup = newId };

        RefreshGroupRow(_groups.IndexOf(group));
        RefreshMembers();
    }

    private void OnValuesChanged()
    {
        if (_loading) return;

        var group = Selected;
        if (group == null) return;

        group.MaxActive = (int)_maxActiveNumeric.Value;
        group.IntervalFrames = (int)_intervalNumeric.Value;

        RefreshGroupRow(_groups.IndexOf(group));
        RefreshMembers(); // 継承している地点の有効間隔が変わる
    }

    private string CreateUniqueId(string baseName)
    {
        var used = _groups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        for (var n = 1; ; n++)
        {
            var candidate = $"{baseName}_{n:D2}";
            if (!used.Contains(candidate)) return candidate;
        }
    }

    private void AddGroup()
    {
        var group = new SpawnGroup { Id = CreateUniqueId("spawn_group") };
        _groups.Add(group);
        _createdGroups.Add(group);

        Reload(group.Id);
        FocusIdBox();
    }

    private void DuplicateGroup()
    {
        var source = Selected;
        if (source == null) return;

        // 設定値だけをコピーし、参照地点は引き継がない。新しい ID は続けて入力してもらう
        var copy = source.Clone();
        copy.Id = CreateUniqueId(source.Id);
        _groups.Add(copy);
        _createdGroups.Add(copy);

        Reload(copy.Id);
        FocusIdBox();
    }

    private void FocusIdBox()
    {
        _idTextBox.Focus();
        _idTextBox.SelectAll();
    }

    private void DeleteGroup()
    {
        var group = Selected;
        if (group == null) return;

        var members = _assignments.Where(kv => kv.Value.SpawnGroup == group.Id).Select(kv => kv.Key).ToList();

        if (members.Count > 0)
        {
            // 参照中の削除は止めて、移し先か解除かを選んでもらう
            var choice = PromptForReferencedDelete(group, members);
            if (choice == null) return;

            foreach (var entity in members)
            {
                _assignments[entity] = choice.MoveToGroupId == null
                    ? new SpawnGroupsEditCommand.Assignment(null, null) // 所属と上書き値を解除
                    : _assignments[entity] with { SpawnGroup = choice.MoveToGroupId };
            }
        }

        var index = _groups.IndexOf(group);
        _groups.Remove(group);

        // 移し先・解除後の参照数を反映するため一覧を作り直す
        var nextId = _groups.Count == 0 ? null : _groups[Math.Min(index, _groups.Count - 1)].Id;
        Reload(nextId);
    }

    private sealed record DeleteChoice(string? MoveToGroupId);

    private DeleteChoice? PromptForReferencedDelete(SpawnGroup group, List<EntityPlacement> members)
    {
        using var form = new Form
        {
            Text = "グループの削除",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(440, 300),
        };

        const int preview = 8;
        var names = string.Join("\n", members.Take(preview).Select(e => $"・{e.EntityId}"));
        if (members.Count > preview) names += $"\n…ほか {members.Count - preview} 件";

        var message = new Label
        {
            Text = $"グループ「{group.Id}」は {members.Count} 件の地点から参照されています。\n" +
                   "削除する前に、これらの地点の扱いを選んでください。",
            Location = new Point(12, 12),
            Size = new Size(416, 40),
        };

        var list = new Label
        {
            Text = names,
            Location = new Point(24, 56),
            Size = new Size(404, 120),
            BorderStyle = BorderStyle.FixedSingle,
        };

        var others = _groups.Where(g => !ReferenceEquals(g, group)).Select(g => g.Id).ToList();

        var moveRadio = new RadioButton
        {
            Text = "別のグループへ移す:",
            Location = new Point(12, 188),
            AutoSize = true,
            Checked = others.Count > 0,
            Enabled = others.Count > 0,
        };
        var moveCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(160, 185),
            Width = 260,
            Enabled = others.Count > 0,
        };
        moveCombo.Items.AddRange([.. others]);
        if (others.Count > 0) moveCombo.SelectedIndex = 0;

        var clearRadio = new RadioButton
        {
            Text = "所属と間隔の上書き値を解除する（グループなしにする）",
            Location = new Point(12, 218),
            AutoSize = true,
            Checked = others.Count == 0,
        };

        var ok = new Button { Text = "削除", DialogResult = DialogResult.OK, Location = new Point(270, 260), Size = new Size(75, 28) };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Location = new Point(353, 260), Size = new Size(75, 28) };

        moveRadio.CheckedChanged += (_, _) => moveCombo.Enabled = moveRadio.Checked;
        moveCombo.Enabled = moveRadio.Checked;

        form.Controls.AddRange([message, list, moveRadio, moveCombo, clearRadio, ok, cancel]);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(this) != DialogResult.OK) return null;

        return moveRadio.Checked && moveCombo.SelectedItem is string target
            ? new DeleteChoice(target)
            : new DeleteChoice(null);
    }

    private void ShowSelectedMemberOnMap()
    {
        if (_showOnMap == null) return;
        if (_memberList.SelectedItems.Count == 0) return;
        if (_memberList.SelectedItems[0].Tag is not EntityPlacement entity) return;

        var (pageIndex, page) = _locations[entity];
        _showOnMap(new EntitySearchHit(pageIndex, page, entity));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // 入力エラーが残ったまま「適用」で閉じることはできない
        if (DialogResult == DialogResult.OK && _hasError)
            e.Cancel = true;

        base.OnFormClosing(e);
    }
}
