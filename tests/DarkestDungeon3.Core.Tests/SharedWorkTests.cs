using System;
using System.Linq;
using System.Threading;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class SharedWorkTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void Every_share_is_done_once_each_time(int helpers)
    {
        var done = new int[12];
        var work = new SharedWork(done.Length, share => Interlocked.Increment(ref done[share]), helpers);
        for (int time = 1; time <= 400; time++)
        {
            work.Begin();
            Assert.True(work.Open);
            work.Finish();
            Assert.False(work.Open);
            Assert.All(done, count => Assert.Equal(time, count));
        }
    }

    [Fact]
    public void Nobody_waits_for_helpers_who_never_come()
    {
        // With every thread of the pool taken, whoever needs the result does all of it.
        var gate = new ManualResetEventSlim();                    // some of them only come to it after the test
        ThreadPool.GetMinThreads(out int threads, out _);
        for (int i = 0; i < threads * 2; i++) ThreadPool.UnsafeQueueUserWorkItem(_ => gate.Wait(), null);
        int sum = 0;
        var work = new SharedWork(8, share => Interlocked.Add(ref sum, share), 8);
        work.Begin();
        work.Finish();
        gate.Set();
        Assert.Equal(28, sum);
    }

    [Fact]
    public void A_share_that_fails_is_told_when_the_result_is_asked_for_and_the_next_time_is_a_new_one()
    {
        bool breaks = true;
        int done = 0;
        var work = new SharedWork(6, share => { if (breaks && share == 3) throw new FormatException("torn"); Interlocked.Increment(ref done); }, 2);
        work.Begin();
        var told = Assert.Throws<InvalidOperationException>(work.Finish);
        Assert.IsType<FormatException>(told.InnerException);
        Assert.Equal(5, done);
        breaks = false;
        work.Begin();
        work.Finish();
        Assert.Equal(11, done);
    }

    [Fact]
    public void It_is_begun_once_and_finishing_twice_does_nothing()
    {
        var work = new SharedWork(3, _ => { }, 1);
        work.Finish();
        work.Begin();
        Assert.Throws<InvalidOperationException>(work.Begin);
        work.Finish();
        work.Finish();
    }
}
