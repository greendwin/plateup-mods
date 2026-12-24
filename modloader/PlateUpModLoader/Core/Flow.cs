using System;
using System.Collections;
using System.Collections.Generic;

namespace PlateUpModLoader.Core
{
    /// <summary>
    /// Runs a coroutine and its nested steps as one. Unity never resumes a coroutine whose nested coroutine threw;
    /// here an exception anywhere unwinds every step, so their finally blocks run.
    /// </summary>
    public static class Flow
    {
        public static IEnumerator Run(IEnumerator root, Action<Exception> failed)
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(root);
            Exception error = null;
            try
            {
                while (steps.Count > 0)
                {
                    object current = null;
                    var moved = false;
                    try
                    {
                        moved = steps.Peek().MoveNext();
                        if (moved) current = steps.Peek().Current;
                    }
                    catch (Exception e) { error = e; }
                    if (error != null) break;
                    if (!moved) steps.Pop();
                    else if (current is IEnumerator nested) steps.Push(nested);
                    else yield return current;
                }
            }
            finally
            {
                while (steps.Count > 0) (steps.Pop() as IDisposable)?.Dispose();
            }
            if (error != null) failed(error);
        }
    }
}
