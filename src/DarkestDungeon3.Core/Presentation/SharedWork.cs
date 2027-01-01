using System;
using System.Threading;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// Work of one frame that is cut into shares: the processor's other threads begin with them at once, and whoever needs the result
/// helps with what is left. Begun early in a frame, it is mostly done by the time it is asked for. One thread begins and finishes it.
/// </summary>
public sealed class SharedWork
{
    private readonly Action<int> _share;
    private readonly int _shares, _helpers;
    private readonly WaitCallback _help;
    private int _next, _left;
    private Exception _failed;

    /// <param name="shares">How many shares there are, each time.</param>
    /// <param name="share">Does the share with this number. Several are done at the same time.</param>
    /// <param name="helpers">So many other threads are asked to help.</param>
    public SharedWork(int shares, Action<int> share, int helpers)
    {
        _share = share ?? throw new ArgumentNullException(nameof(share));
        (_shares, _next) = (shares, shares);
        _helpers = Math.Max(0, Math.Min(helpers, shares));
        _help = _ => Take();
    }

    /// <summary>It was begun, and nobody has asked for the result yet.</summary>
    public bool Open { get; private set; }

    public void Begin()
    {
        if (Open) throw new InvalidOperationException("The last work was never finished");
        Open = true;
        _failed = null;
        // Whoever was asked last time and comes only now finds no share, or one of the new ones: both are right.
        Volatile.Write(ref _left, _shares);
        Volatile.Write(ref _next, 0);
        for (int i = 0; i < _helpers; i++) ThreadPool.UnsafeQueueUserWorkItem(_help, null);
    }

    /// <summary>When this returns every share is done.</summary>
    public void Finish()
    {
        if (!Open) return;
        Take();
        // The others are in the middle of their last shares: too short a time to go to sleep for.
        while (Volatile.Read(ref _left) > 0) Thread.SpinWait(40);
        Open = false;
        if (_failed is { } failed) throw new InvalidOperationException("A share of the work failed: " + failed.Message, failed);
    }

    private void Take()
    {
        while (true)
        {
            int share = Interlocked.Increment(ref _next) - 1;
            if (share >= _shares) return;
            try { _share(share); }
            catch (Exception e) { Interlocked.CompareExchange(ref _failed, e, null); }
            finally { Interlocked.Decrement(ref _left); }
        }
    }
}
