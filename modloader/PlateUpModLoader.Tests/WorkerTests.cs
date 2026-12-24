using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class WorkerTests
    {
        private static void DrainUntil(Worker w, Func<bool> finished)
        {
            Assert.True(SpinWait.SpinUntil(() => { w.Drain(); return finished(); }, 5000), "the worker did not finish");
        }

        [Fact]
        public void RunsJobsInOrderOffTheCallingThread()
        {
            var w = new Worker();
            var order = new List<int>();
            var threads = new HashSet<int>();
            var done = 0;
            for (var i = 0; i < 20; i++)
            {
                var n = i;
                w.Enqueue(() => { order.Add(n); threads.Add(Thread.CurrentThread.ManagedThreadId); }, e => done++);
            }
            DrainUntil(w, () => done == 20);
            for (var i = 0; i < 20; i++) Assert.Equal(i, order[i]);
            Assert.Single(threads);
            Assert.DoesNotContain(Thread.CurrentThread.ManagedThreadId, threads);
        }

        [Fact]
        public void DoneRunsOnlyInDrain()
        {
            var w = new Worker();
            var doneThread = 0;
            var second = new ManualResetEventSlim();
            w.Enqueue(() => { }, e => doneThread = Thread.CurrentThread.ManagedThreadId);
            w.Enqueue(second.Set, null);
            Assert.True(second.Wait(5000)); // the first job is over by now
            Assert.Equal(0, doneThread);
            DrainUntil(w, () => doneThread != 0);
            Assert.Equal(Thread.CurrentThread.ManagedThreadId, doneThread);
        }

        [Fact]
        public void FailedJobReportsItsExceptionAndTheNextOneRuns()
        {
            var w = new Worker();
            Exception first = null;
            var next = false;
            w.Enqueue(() => throw new InvalidOperationException("boom"), e => first = e);
            w.Enqueue(() => { }, e => next = e == null);
            DrainUntil(w, () => next);
            Assert.Equal("boom", first.Message);
        }
    }
}
