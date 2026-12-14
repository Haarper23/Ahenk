using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

namespace Ahenk.Services.Displays
{
    // One monotonic deadline for all windows. Never queue a backlog after a slow frame.
    internal sealed class PanoramaClock : IDisposable
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWaitableTimerExW", ExactSpelling = true)]
        static extern SafeWaitHandle CreateTimer(IntPtr attributes, string name, uint flags, uint access);
        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long relativeTime, int period,
            IntPtr callback, IntPtr state, bool resume);

        readonly EventWaitHandle timer;
        readonly Dispatcher dispatcher;
        readonly Action tick;
        readonly Action dispatch;
        volatile bool stopped;
        int pending;

        PanoramaClock(SafeWaitHandle handle, Dispatcher ui, Action callback)
        {
            timer = new EventWaitHandle(false,EventResetMode.AutoReset);
            timer.SafeWaitHandle = handle;
            dispatcher = ui;
            tick = callback;
            dispatch = delegate {
                try { if (!stopped) tick(); }
                finally { Interlocked.Exchange(ref pending,0); }
            };
        }

        internal static PanoramaClock Start(Dispatcher dispatcher, Action callback)
        {
            SafeWaitHandle handle;
            try { handle = CreateTimer(IntPtr.Zero,null,2,0x100002); }
            catch (EntryPointNotFoundException) { return null; }
            if (handle.IsInvalid) { handle.Dispose(); return null; }
            var clock = new PanoramaClock(handle,dispatcher,callback);
            new Thread(clock.Run) { IsBackground = true, Name = "AHENK panorama" }.Start();
            return clock;
        }

        void Run()
        {
            using (timer)
            {
                var time = Stopwatch.StartNew();
                const double step = 1000.0/60;
                double next = step;
                while (!stopped && !dispatcher.HasShutdownStarted)
                {
                    double wait = next - time.Elapsed.TotalMilliseconds;
                    long due = -(long)Math.Max(1,wait*10000);
                    if (SetWaitableTimer(timer.SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                        timer.WaitOne(60);
                    else Thread.Sleep(Math.Max(1,(int)wait));
                    if (stopped || dispatcher.HasShutdownStarted) break;
                    if (Interlocked.CompareExchange(ref pending,1,0) == 0)
                        dispatcher.BeginInvoke(DispatcherPriority.Render,dispatch);
                    double now = time.Elapsed.TotalMilliseconds;
                    next += step * Math.Max(1, Math.Floor((now-next)/step)+1);
                }
            }
        }

        public void Dispose() { stopped = true; }
    }
}
