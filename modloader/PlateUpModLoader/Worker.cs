using System;
using System.Collections.Generic;
using System.Threading;

namespace PlateUpModLoader
{
    /// <summary>One background thread that runs disk jobs in order; their results come back in Drain().</summary>
    public sealed class Worker
    {
        private readonly Queue<(Action Job, Action<Exception> Done)> _jobs = new Queue<(Action, Action<Exception>)>();
        private readonly Queue<(Action<Exception> Done, Exception Error)> _results = new Queue<(Action<Exception>, Exception)>();
        private Thread _thread;

        /// <summary>Queues a job. <paramref name="done"/> gets its exception, or null, on the thread that calls Drain.</summary>
        public void Enqueue(Action job, Action<Exception> done)
        {
            lock (_jobs)
            {
                _jobs.Enqueue((job, done));
                Monitor.Pulse(_jobs);
                if (_thread != null) return;
                // Background: quitting the game must not wait for a job. ModsFolder.Recover repairs a cut-off install.
                _thread = new Thread(Loop) { IsBackground = true, Name = "PlateUpModLoader worker" };
                _thread.Start();
            }
        }

        /// <summary>Runs the callbacks of finished jobs. Call it from the main thread.</summary>
        public void Drain()
        {
            while (true)
            {
                (Action<Exception> Done, Exception Error) result;
                lock (_results)
                {
                    if (_results.Count == 0) return;
                    result = _results.Dequeue();
                }
                result.Done?.Invoke(result.Error);
            }
        }

        private void Loop()
        {
            while (true)
            {
                (Action Job, Action<Exception> Done) item;
                lock (_jobs)
                {
                    while (_jobs.Count == 0) Monitor.Wait(_jobs);
                    item = _jobs.Dequeue();
                }
                Exception error = null;
                try { item.Job(); }
                catch (Exception e) { error = e; }
                lock (_results) _results.Enqueue((item.Done, error));
            }
        }
    }
}
