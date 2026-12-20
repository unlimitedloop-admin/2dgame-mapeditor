using StageSmith.Core.Models;

namespace StageSmith.Application.Commands;

/// <summary>
/// ステージの敵出現グループ定義と、敵配置からの参照（所属・間隔の上書き）をまとめて変更するコマンド。
/// グループの追加・改名・削除・値の変更・地点の付け替えを、1回の Undo/Redo で戻せる。
/// </summary>
public sealed class SpawnGroupsEditCommand : ICommand
{
    /// <summary>1地点分の出現設定。</summary>
    public readonly record struct Assignment(string? SpawnGroup, int? SpawnIntervalFrames);

    private readonly Stage _stage;
    private readonly List<SpawnGroup> _oldGroups;
    private readonly List<SpawnGroup> _newGroups;
    private readonly Dictionary<EntityPlacement, Assignment> _oldAssignments;
    private readonly Dictionary<EntityPlacement, Assignment> _newAssignments;

    /// <param name="newGroups">適用後のグループ一覧（コピーして保持する）</param>
    /// <param name="newAssignments">
    /// 適用後の出現設定。ここに含まれない敵配置は変更しない。
    /// </param>
    public SpawnGroupsEditCommand(
        Stage stage,
        IEnumerable<SpawnGroup> newGroups,
        IReadOnlyDictionary<EntityPlacement, Assignment> newAssignments)
    {
        _stage = stage;
        _oldGroups = [.. stage.SpawnGroups.Select(g => g.Clone())];
        _newGroups = [.. newGroups.Select(g => g.Clone())];

        _newAssignments = new Dictionary<EntityPlacement, Assignment>(newAssignments);
        _oldAssignments = _newAssignments.Keys.ToDictionary(
            e => e,
            e => new Assignment(e.Properties.SpawnGroup, e.Properties.SpawnIntervalFrames));
    }

    public bool HasChanges =>
        !GroupsEqual(_oldGroups, _newGroups) ||
        _newAssignments.Any(kv => _oldAssignments[kv.Key] != kv.Value);

    public void Execute() => Apply(_newGroups, _newAssignments);

    public void Undo() => Apply(_oldGroups, _oldAssignments);

    private void Apply(List<SpawnGroup> groups, Dictionary<EntityPlacement, Assignment> assignments)
    {
        _stage.SpawnGroups = [.. groups.Select(g => g.Clone())];

        foreach (var (entity, assignment) in assignments)
        {
            entity.Properties.SpawnGroup = assignment.SpawnGroup;
            entity.Properties.SpawnIntervalFrames = assignment.SpawnIntervalFrames;
        }
    }

    private static bool GroupsEqual(List<SpawnGroup> a, List<SpawnGroup> b)
        => a.Count == b.Count
        && a.Zip(b).All(p => p.First.Id == p.Second.Id
                          && p.First.MaxActive == p.Second.MaxActive
                          && p.First.IntervalFrames == p.Second.IntervalFrames);
}
