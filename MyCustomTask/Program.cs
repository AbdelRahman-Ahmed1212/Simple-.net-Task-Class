using MyCustomTask;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;


static async MyTask printAsync()
{
    for (int i = 0; i < 10; i++) {
        await MyTask.Delay(1000);
        Console.WriteLine(i);

    }
}
await printAsync();
Console.ReadLine();
static class MyThreadPool
{
    private static readonly BlockingCollection<(Action , ExecutionContext)> _workItems = new BlockingCollection<(Action, ExecutionContext)>();
    public static void QueueUserWorkItem(Action action)
    {
        _workItems.Add((action, ExecutionContext.Capture()));
    }
    static MyThreadPool()
    {
        for(int i = 0; i < Environment.ProcessorCount; i++)
        {
            new Thread(() =>
            {
                while (true) 
                {
                    (Action workItem, ExecutionContext context) = _workItems.Take();
                    if(context != null)
                    {
                        // why doing this here  
                        ExecutionContext.Run(context, state => ((Action)state!).Invoke(), workItem);
                    }
                    else
                    {
                        workItem();

                    }

                }
            })
            { IsBackground = true }.Start();
        }


    }
}
[AsyncMethodBuilder(typeof(MyAsyncTaskMethodBuilder))]

public class MyTask
{
    private bool _completed;
    private Exception? _exception;
    private Action? _continuation;
    private ExecutionContext? _executionContext;
    public bool IsCompleted { 
        get 
        { 
            lock (this)
            {
                return _completed;
            }
        }
    }
    public struct Awaiter(MyTask t) : INotifyCompletion
    {

        public Awaiter GetAwaiter() => this;
        public bool IsCompleted => t.IsCompleted;
        public void OnCompleted(Action continuation)
        {
            t.ContinueWith(continuation);
        }
        public void GetResult()
        {
            t.Wait();
        }

    }
    public Awaiter GetAwaiter() => new Awaiter(this);
    public void SetResult()
    {
        Complete(null);
    }
    public void SetException (Exception ex)
    {
        Complete(ex);
    }
    private void Complete(Exception? ex)
    {
        lock (this)
        {
            if (_completed) throw new InvalidOperationException("Task already completed.");
            _completed = true;
            _exception = ex;

            if (_continuation is not null)
            {
                MyThreadPool.QueueUserWorkItem(delegate
                {
                  _continuation();   
                });
            }
        }
    }
    public void Wait()
    {
        ManualResetEventSlim? mres = null;
        lock (this)
        {
            if (!_completed)
            {
                mres = new ManualResetEventSlim(false);
                ContinueWith(mres.Set);
            }
        }
        mres?.Wait();
        if (_exception is not null) {
            ExceptionDispatchInfo.Throw(_exception);
            //throw new AggregateException(_exception);

        }
    }
    public MyTask ContinueWith(Action continuation)
    {
        var task = new MyTask();
        Action callBack = () =>
        {
            try
            {
                continuation();
                task.SetResult();
            }
            catch (Exception ex)
            {
                task.SetException(ex);
            }
        };
        lock (this)
        {
            if (_completed)
                MyThreadPool.QueueUserWorkItem(callBack);
            else
                _continuation = callBack;
                _executionContext = ExecutionContext.Capture();
        }
        return task;
    }
    public MyTask ContinueWith(Func<MyTask> continuation)
    {
        var task = new MyTask();
        Action callBack = () =>
        {
            try
            {
               var next =  continuation();
               next.ContinueWith(() =>
               {
                   if (next._exception is not null)
                   {
                       task.SetException(next._exception);
                   }
                   else
                   {
                       task.SetResult();
                   }
               });
            }
            catch (Exception ex)
            {
                task.SetException(ex);
            }
        };
        lock (this)
        {
            if (_completed)
                MyThreadPool.QueueUserWorkItem(callBack);
            else
                _continuation = callBack;
            _executionContext = ExecutionContext.Capture();
        }
        return task;
    }

    public static MyTask Run(Action value)
    {
        MyTask t= new MyTask();
        MyThreadPool.QueueUserWorkItem(
        delegate
        {
            try
            {
                value();
            }
            catch (Exception ex)
            {
                t.SetException(ex);
            }
            t.SetResult();
        });
        return t;

    }

    public static MyTask WhenAll(List<MyTask> tasks)
    {
        MyTask t = new MyTask();
        if(tasks.Count == 0)
        {
            t.SetResult();
        }
        else
        {
            int remaining = tasks.Count;
            Action Continuation = () =>
            {
                if(Interlocked.Decrement(ref remaining) == 0)
                {
                    t.SetResult();
                }
            };
            foreach (var task in tasks)
            {
                task.ContinueWith(Continuation);
            }
        }
            return t;

    }
    public static MyTask Delay(int timeout)
    {
        var task = new MyTask();  
        new Timer(_ => task.SetResult()).Change(timeout, -1);
        return task;
    }
    public static MyTask Iterate(IEnumerable<MyTask> tasks)
    {
        MyTask t = new MyTask();

        IEnumerator<MyTask> enumerator = tasks.GetEnumerator();
        void moveNext()
        {
            try
            {
                if (enumerator.MoveNext())
                {
                    MyTask current = enumerator.Current;
                    current.ContinueWith(moveNext);
                }
                else
                {
                    t.SetResult();
                }
            }
            catch (Exception ex)
            {
                t.SetException(ex);
            }
        }
        moveNext();

        return t;
    }
}