using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Flameworks.Runtime.Utils
{
    public class Scheduler
    {
        private static async UniTask SetTimeoutAsync(Action action, float seconds, bool ignoreTimeScale, CancellationToken token)
        {
            if (ignoreTimeScale)
            {
                await UniTask.Delay((int)(seconds * 1000), ignoreTimeScale: true, cancellationToken: token);
            }
            else
            {
                await UniTask.Delay((int)(seconds * 1000), cancellationToken: token);
            }
            
            if (token.IsCancellationRequested)
                return;
            
            action?.Invoke();
        }
        
        private static async UniTask SetIntervalAsync(Action action, float seconds, bool ignoreTimeScale, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (ignoreTimeScale)
                {
                    await UniTask.Delay((int)(seconds * 1000), ignoreTimeScale: true, cancellationToken: token);
                }
                else
                {
                    await UniTask.Delay((int)(seconds * 1000), cancellationToken: token);
                }
                
                if (token.IsCancellationRequested)
                    return;
                
                action?.Invoke();
            }
        }

        /// <summary>
        /// This method will execute the action after a delay of seconds (Main Thread).
        /// </summary>
        public static CancellationTokenSource SetTimeout(Action action, float seconds, bool ignoreTimeScale = false)
        {
            var cts = new CancellationTokenSource();
            SetTimeoutAsync(action, seconds, ignoreTimeScale, cts.Token).Forget();
            return cts;
        }
        
        /// <summary>
        /// This method will execute the action every <paramref name="seconds"/> seconds (Main Thread).
        /// </summary>
        /// <returns>Cancellation token to stop the loop</returns>
        public static CancellationTokenSource SetInterval(Action action, float seconds, bool ignoreTimeScale = false)
        {
            var cts = new CancellationTokenSource();
            SetIntervalAsync(action, seconds, ignoreTimeScale, cts.Token).Forget();
            return cts;
        }
    }
}