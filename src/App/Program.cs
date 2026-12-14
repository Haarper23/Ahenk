using System;
using System.Net;
using System.Threading;
using System.Windows;

namespace Ahenk.App
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Ahenk.Studio.Activate", out first))
            {
                if (!first)
                {
                    signal.Set();
                    return;
                }

                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var coordinator = new StudioCoordinator();
                var panel = coordinator.MainWindow;

                var listener = ThreadPool.RegisterWaitForSingleObject(signal, delegate
                {
                    if (!app.Dispatcher.HasShutdownStarted)
                    {
                        app.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            panel.Show();
                            panel.WindowState = WindowState.Normal;
                            panel.Activate();
                        }));
                    }
                }, null, -1, false);

                try
                {
                    app.Run(panel);
                }
                finally
                {
                    listener.Unregister(null);
                }
            }
        }
    }
}
