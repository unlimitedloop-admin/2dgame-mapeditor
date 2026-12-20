using StageSmith.Core.Models;

namespace StageSmith.Application.Commands;

/// <summary>
/// ページのコンティニュー復帰位置（.def の stage.continues[]）を設定・解除するコマンド。
/// null を渡すと解除する。
/// </summary>
public sealed class ContinueRespawnSetCommand : ICommand
{
    private readonly Page _page;
    private readonly ContinueRespawn? _oldValue;
    private readonly ContinueRespawn? _newValue;

    public ContinueRespawnSetCommand(Page page, ContinueRespawn? newValue)
    {
        _page = page;
        _oldValue = page.ContinueRespawn?.Clone();
        _newValue = newValue?.Clone();
    }

    public bool HasChanges =>
        (_oldValue == null) != (_newValue == null) ||
        _oldValue?.X != _newValue?.X ||
        _oldValue?.Y != _newValue?.Y;

    public void Execute() => _page.ContinueRespawn = _newValue?.Clone();

    public void Undo() => _page.ContinueRespawn = _oldValue?.Clone();
}
