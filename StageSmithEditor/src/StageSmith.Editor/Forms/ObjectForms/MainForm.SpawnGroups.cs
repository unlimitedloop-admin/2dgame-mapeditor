using StageSmith.Application.Commands;
using StageSmith.Core.Models;
using StageSmith.Editor.Forms;

namespace StageSmith.Editor;

// 敵出現グループ（.def の spawnGroups）の管理ダイアログ連携用partial。
// 一覧の編集は SpawnGroupManagerDialog が行い、ここでは適用結果を1つの Undo 操作としてステージへ反映する。
public partial class MainForm
{
    private const string SpawnGroupCaption = "敵出現グループ";

    private void BindSpawnGroups()
    {
        _menuToolsSpawnGroups.Click += (_, _) => OpenSpawnGroupManager(null);
        _propertyWindow.ManageSpawnGroupsRequested += OpenSpawnGroupManager;
    }

    /// <summary>
    /// 管理ダイアログを開く。entity を渡すと、ダイアログ内で新規作成して選択中のグループを、その敵の所属にする
    /// （プロパティウィンドウの「管理...」から作成したグループをその場で選べるようにするため）。
    /// </summary>
    private void OpenSpawnGroupManager(EntityPlacement? entity)
    {
        var stage = _context.CurrentStage;
        if (stage == null) return;
        if (BlockIfReadOnly(SpawnGroupCaption)) return;

        using var dialog = new SpawnGroupManagerDialog(
            stage,
            _config.NumberDisplayFormat,
            entity?.Properties.SpawnGroup,
            JumpToEntity);

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var assignments = dialog.ResultAssignments.ToDictionary(kv => kv.Key, kv => kv.Value);

        if (entity != null && dialog.SelectedGroupId is { } selected && dialog.SelectedGroupIsNew)
            assignments[entity] = new SpawnGroupsEditCommand.Assignment(selected, null);

        var command = new SpawnGroupsEditCommand(stage, dialog.ResultGroups, assignments);
        if (!command.HasChanges) return;

        _commandManager.Execute(command);
        ShowStatusMessage($"敵出現グループを更新しました（{stage.SpawnGroups.Count} 件）");
    }
}
