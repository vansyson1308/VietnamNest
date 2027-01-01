#nullable enable
using System;
using System.Collections.Generic;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Steps back and forward through what was typed. Typing on in one box counts as one step.</summary>
public sealed class InputHistory<T>(T start, TimeProvider? clock = null) where T : class
{
    private const int MostSteps = 200;
    private static readonly TimeSpan SameStep = TimeSpan.FromSeconds(1.5);

    private readonly TimeProvider clock = clock ?? TimeProvider.System;
    private readonly List<T> back = [];
    private readonly Stack<T> forward = new();
    private string? lastField;
    private DateTimeOffset lastChange;

    public T Current { get; private set; } = start;
    public bool CanUndo => back.Count > 0;
    public bool CanRedo => forward.Count > 0;

    /// <param name="field">Names the box being typed in; null always starts a new step.</param>
    public void Push(T next, string? field = null)
    {
        if (ReferenceEquals(next, Current))
            return;
        var now = clock.GetUtcNow();
        var goesOn = field is not null && field == lastField && now - lastChange < SameStep && CanUndo;
        if (!goesOn)
            back.Add(Current);
        if (back.Count > MostSteps)
            back.RemoveAt(0);
        (Current, lastField, lastChange) = (next, field, now);
        forward.Clear();
    }

    /// <summary>Changes the present without a step to go back to, such as which sign is shown.</summary>
    public void Replace(T next) => Current = next;

    public void Undo()
    {
        if (!CanUndo)
            return;
        forward.Push(Current);
        Current = back[^1];
        back.RemoveAt(back.Count - 1);
        lastField = null;
    }

    public void Redo()
    {
        if (!forward.TryPop(out var next))
            return;
        back.Add(Current);
        Current = next;
        lastField = null;
    }
}
