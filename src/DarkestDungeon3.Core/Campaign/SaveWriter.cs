using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// Puts saved campaigns on the disk on a thread of its own. The game's frame only turns the campaign into text; the disk, the
/// swap with the backup and whatever inspects new files take their time elsewhere. The texts of a file are written in the
/// order they came, and one that a newer text has overtaken is not written at all.
/// </summary>
public sealed class SaveWriter
{
    private readonly object _gate = new();
    private readonly List<(string Path, string Text)> _waiting = new();
    private readonly Action<string, string> _put;
    private bool _working;
    private Exception _failure;

    public SaveWriter(Action<string, string> put = null) => _put = put ?? SaveFile.Put;

    /// <summary>Why the last text is not on the disk; null again once one is.</summary>
    public Exception Failure { get { lock (_gate) return _failure; } }

    /// <summary>The text will be there soon.</summary>
    public void Write(string path, string text)
    {
        lock (_gate)
        {
            _waiting.RemoveAll(one => one.Path == path);
            _waiting.Add((path, text));
            if (_working) return;
            _working = true;
        }
        ThreadPool.QueueUserWorkItem(_ => Work());
    }

    /// <summary>The text is there when this returns, and so is all that waited; else this throws what kept it from getting there.</summary>
    public void WriteNow(string path, string text)
    {
        Write(path, text);
        Settle();
        if (Failure is { } why) ExceptionDispatchInfo.Capture(why).Throw();
    }

    /// <summary>Waits until nothing is on its way any more.</summary>
    public void Settle()
    {
        lock (_gate)
            while (_working) Monitor.Wait(_gate);
    }

    /// <summary>Another campaign is chosen: what became of the last one's text is not its concern.</summary>
    public void Forget()
    {
        Settle();
        lock (_gate) _failure = null;
    }

    private void Work()
    {
        while (true)
        {
            (string Path, string Text) one;
            lock (_gate)
            {
                if (_waiting.Count == 0)
                {
                    _working = false;
                    Monitor.PulseAll(_gate);
                    return;
                }
                one = _waiting[0];
                _waiting.RemoveAt(0);
            }
            Exception why = null;
            try { _put(one.Path, one.Text); }
            catch (Exception error) { why = error; }
            lock (_gate) _failure = why;
        }
    }
}
