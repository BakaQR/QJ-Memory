using System;
using System.Diagnostics;
using System.ServiceProcess;
using System.Threading;

namespace QJMemory.HardwareMonitor
{
    internal sealed class HardwareMonitorWindowsService : ServiceBase
    {
        private const int DefaultIntervalMilliseconds = 1000;
        private CancellationTokenSource _stopSource;
        private HardwareMonitorPipeServer _pipeServer;
        private Thread _worker;

        internal HardwareMonitorWindowsService()
        {
            ServiceName = "QJMemoryHardwareMonitor";
            CanStop = true;
            AutoLog = false;
        }

        protected override void OnStart(string[] args)
        {
            CancellationTokenSource stopSource = new CancellationTokenSource();
            HardwareMonitorPipeServer pipeServer = new HardwareMonitorPipeServer(
                HardwareMonitorPipeServer.DefaultPipeName,
                DefaultIntervalMilliseconds,
                stopSource.Token);
            Thread worker = new Thread(() => RunWorker(pipeServer, stopSource))
            {
                IsBackground = true,
                Name = "QJ Memory hardware monitor pipe"
            };

            _stopSource = stopSource;
            _pipeServer = pipeServer;
            _worker = worker;
            worker.Start();
        }

        protected override void OnStop()
        {
            CancellationTokenSource stopSource = _stopSource;
            HardwareMonitorPipeServer pipeServer = _pipeServer;
            Thread worker = _worker;
            _stopSource = null;
            _pipeServer = null;
            _worker = null;

            if (stopSource != null)
                stopSource.Cancel();
            if (pipeServer != null)
                pipeServer.Stop();

            if (worker != null && worker != Thread.CurrentThread)
                worker.Join(TimeSpan.FromSeconds(5));
        }

        private void RunWorker(HardwareMonitorPipeServer pipeServer, CancellationTokenSource stopSource)
        {
            try
            {
                PipeSessionEnd end = pipeServer.Run();
                if (end != PipeSessionEnd.StopRequested && !stopSource.IsCancellationRequested)
                    Stop();
            }
            catch (Exception exception)
            {
                Trace.TraceError("Hardware monitor service failed: {0}: {1}", exception.GetType().Name, exception.Message);
                if (!stopSource.IsCancellationRequested)
                    Stop();
            }
        }
    }
}
