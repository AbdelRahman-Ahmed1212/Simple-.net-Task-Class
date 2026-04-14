using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace MyCustomTask
{
    public class MyAsyncTaskMethodBuilder
    {
        public MyTask Task { get; } = new MyTask();
        public static MyAsyncTaskMethodBuilder Create() => new();
        public void SetResult() => Task.SetResult();
        public void SetException(Exception ex) => Task.SetException(ex);
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            var capturedStateMachine = stateMachine;
            awaiter.OnCompleted(() => capturedStateMachine.MoveNext());
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            var capturedStateMachine = stateMachine;
            awaiter.UnsafeOnCompleted(() => capturedStateMachine.MoveNext());
        }

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

    }
}
