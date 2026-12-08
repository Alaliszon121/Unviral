using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationGame
{
    /// <summary>
    /// Executes a transition's nested coroutines while preserving Unity yield instructions.
    /// An exception in a nested fade or cinematic must not strand the director's busy latch.
    /// </summary>
    public static class GuardedRoutine
    {
        public static IEnumerator Run(IEnumerator routine, Action<Exception> onFailure)
        {
            if (routine == null) throw new ArgumentNullException(nameof(routine));
            if (onFailure == null) throw new ArgumentNullException(nameof(onFailure));

            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            try
            {
                while (stack.Count > 0)
                {
                    IEnumerator current = stack.Peek();
                    bool moved = false;
                    object yielded = null;
                    Exception failure = null;

                    try
                    {
                        moved = current.MoveNext();
                        if (moved) yielded = current.Current;
                    }
                    catch (Exception exception) { failure = exception; }

                    if (failure != null)
                    {
                        DisposeAll(stack);
                        onFailure(failure);
                        yield break;
                    }

                    if (!moved)
                    {
                        stack.Pop();
                        try { (current as IDisposable)?.Dispose(); }
                        catch (Exception exception) { failure = exception; }
                        if (failure != null)
                        {
                            DisposeAll(stack);
                            onFailure(failure);
                            yield break;
                        }
                        continue;
                    }

                    // Unity owns CustomYieldInstruction polling and AsyncOperation scheduling.
                    if (yielded is IEnumerator nested && !(yielded is CustomYieldInstruction))
                        stack.Push(nested);
                    else
                        yield return yielded;
                }
            }
            finally { DisposeAll(stack); }
        }

        private static void DisposeAll(Stack<IEnumerator> stack)
        {
            while (stack.Count > 0)
            {
                try { (stack.Pop() as IDisposable)?.Dispose(); }
                catch (Exception exception) { Debug.LogWarning("Transition cleanup: " + exception.Message); }
            }
        }
    }
}
