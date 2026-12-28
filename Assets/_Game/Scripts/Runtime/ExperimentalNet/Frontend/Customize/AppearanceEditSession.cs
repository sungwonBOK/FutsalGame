using System;
using System.Collections.Generic;

/// <summary>저장하기 전까지 편집 중인 외형과 되돌리기 기록을 가진다.</summary>
public sealed class AppearanceEditSession
{
    private const int HistoryLimit = 50;

    private readonly List<CharacterAppearance> history = new List<CharacterAppearance>();
    private readonly CharacterAppearance saved;
    private object lastSource;

    public CharacterAppearance Current { get; private set; }
    public bool CanUndo => history.Count > 0;
    public bool HasUnsavedChanges => !Current.Equals(saved);

    public AppearanceEditSession(CharacterAppearance saved)
    {
        this.saved = saved.Clone();
        Current = saved.Clone();
    }

    /// <param name="source">같은 조절 항목을 이어서 움직이면 되돌리기 한 번으로 묶는다. null이면 항상 새 기록이다.</param>
    public void Edit(object source, Action<CharacterAppearance> change)
    {
        CharacterAppearance next = Current.Clone();
        change(next);
        Replace(source, next);
    }

    public void Replace(object source, CharacterAppearance next)
    {
        if (next.Equals(Current))
            return;
        if (source == null || !source.Equals(lastSource))
        {
            history.Add(Current);
            if (history.Count > HistoryLimit)
                history.RemoveAt(0);
        }
        lastSource = source;
        Current = next;
    }

    public void Undo()
    {
        if (!CanUndo)
            return;
        Current = history[history.Count - 1];
        history.RemoveAt(history.Count - 1);
        lastSource = null;
    }

    public void Save()
    {
        AppearanceStorage.Save(Current);
        saved.CopyFrom(Current);
    }
}
