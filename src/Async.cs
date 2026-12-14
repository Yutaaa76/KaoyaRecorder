using System;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using Windows.Foundation;
static class AsyncOps {
    public static TaskAwaiter<T> GetAwaiter<T>(this IAsyncOperation<T> op) {
        var task=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        op.Completed=(sender,status)=>{try{task.TrySetResult(sender.GetResults());}catch(Exception e){task.TrySetException(e);}};
        return task.Task.GetAwaiter();
    }
    public static TaskAwaiter GetAwaiter<T>(this IAsyncActionWithProgress<T> op){
        var task=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        op.Completed=(sender,status)=>{try{sender.GetResults();task.TrySetResult(true);}catch(Exception e){task.TrySetException(e);}};
        return ((Task)task.Task).GetAwaiter();
    }
}
