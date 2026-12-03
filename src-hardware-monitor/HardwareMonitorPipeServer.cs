using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace QJMemory.HardwareMonitor
{
    internal enum PipeSessionEnd
    {
        StopRequested,
        ClientDisconnected,
        ClientConnectionTimedOut
    }

    internal sealed class HardwareMonitorPipeServer
    {
        internal const string DefaultPipeName = "QjMemoryHardwareMonitor";
        private const int ClientConnectionTimeoutMilliseconds = 30000;
        private const int PipeBufferSize = 4096;
        private const uint PipeAccessOutbound = 0x00000002;
        private const uint FileFlagOverlapped = 0x40000000;
        private const uint FileFlagFirstPipeInstance = 0x00080000;
        private const uint PipeRejectRemoteClients = 0x00000008;
        private const string PipeNamespace = @"\\.\pipe\";

        [StructLayout(LayoutKind.Sequential)]
        private struct SecurityAttributes
        {
            public int Length;
            public IntPtr SecurityDescriptor;
            [MarshalAs(UnmanagedType.Bool)]
            public bool InheritHandle;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern SafePipeHandle CreateNamedPipeW(
            string name,
            uint openMode,
            uint pipeMode,
            uint maxInstances,
            uint outBufferSize,
            uint inBufferSize,
            uint defaultTimeout,
            ref SecurityAttributes securityAttributes);

        private readonly string _pipeName;
        private readonly int _intervalMilliseconds;
        private readonly CancellationToken _stopToken;
        private readonly object _pipeLock = new object();
        private NamedPipeServerStream _activePipe;

        internal HardwareMonitorPipeServer(string pipeName, int intervalMilliseconds, CancellationToken stopToken)
        {
            _pipeName = pipeName;
            _intervalMilliseconds = intervalMilliseconds;
            _stopToken = stopToken;
        }

        internal PipeSessionEnd Run()
        {
            using (NamedPipeServerStream pipe = CreatePipe())
            {
                SetActivePipe(pipe);
                try
                {
                    IAsyncResult pendingConnection = pipe.BeginWaitForConnection(null, null);
                    int waitResult = WaitHandle.WaitAny(
                        new[] { _stopToken.WaitHandle, pendingConnection.AsyncWaitHandle },
                        ClientConnectionTimeoutMilliseconds);

                    if (waitResult == WaitHandle.WaitTimeout)
                        return PipeSessionEnd.ClientConnectionTimedOut;
                    if (waitResult == 0)
                        return PipeSessionEnd.StopRequested;

                    pipe.EndWaitForConnection(pendingConnection);

                    using (HardwareMonitorSnapshotReader reader = new HardwareMonitorSnapshotReader())
                    using (StreamWriter writer = new StreamWriter(pipe, new UTF8Encoding(false), PipeBufferSize, true))
                    {
                        writer.NewLine = "\n";
                        while (!_stopToken.IsCancellationRequested)
                        {
                            writer.WriteLine(reader.CaptureJson());
                            writer.Flush();

                            if (_stopToken.WaitHandle.WaitOne(_intervalMilliseconds))
                                break;
                        }
                    }

                    return PipeSessionEnd.StopRequested;
                }
                catch (IOException)
                {
                    return _stopToken.IsCancellationRequested
                        ? PipeSessionEnd.StopRequested
                        : PipeSessionEnd.ClientDisconnected;
                }
                catch (ObjectDisposedException)
                {
                    if (_stopToken.IsCancellationRequested)
                        return PipeSessionEnd.StopRequested;
                    throw;
                }
                finally
                {
                    ClearActivePipe(pipe);
                }
            }
        }

        internal void Stop()
        {
            lock (_pipeLock)
            {
                if (_activePipe != null)
                {
                    _activePipe.Dispose();
                    _activePipe = null;
                }
            }
        }

        private NamedPipeServerStream CreatePipe()
        {
            PipeSecurity security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
                PipeAccessRights.Read,
                AccessControlType.Allow));

            byte[] securityDescriptor = security.GetSecurityDescriptorBinaryForm();
            GCHandle descriptorHandle = GCHandle.Alloc(securityDescriptor, GCHandleType.Pinned);
            try
            {
                SecurityAttributes attributes = new SecurityAttributes
                {
                    Length = Marshal.SizeOf(typeof(SecurityAttributes)),
                    SecurityDescriptor = descriptorHandle.AddrOfPinnedObject(),
                    InheritHandle = false
                };
                SafePipeHandle pipeHandle = CreateNamedPipeW(
                    PipeNamespace + _pipeName,
                    PipeAccessOutbound | FileFlagOverlapped | FileFlagFirstPipeInstance,
                    PipeRejectRemoteClients,
                    1,
                    PipeBufferSize,
                    0,
                    0,
                    ref attributes);

                if (pipeHandle.IsInvalid)
                {
                    int errorCode = Marshal.GetLastWin32Error();
                    pipeHandle.Dispose();
                    throw new IOException(
                        "Could not create the hardware monitor named pipe.",
                        new Win32Exception(errorCode));
                }

                return new NamedPipeServerStream(PipeDirection.Out, true, false, pipeHandle);
            }
            finally
            {
                descriptorHandle.Free();
            }
        }

        private void SetActivePipe(NamedPipeServerStream pipe)
        {
            lock (_pipeLock)
                _activePipe = pipe;
        }

        private void ClearActivePipe(NamedPipeServerStream pipe)
        {
            lock (_pipeLock)
            {
                if (ReferenceEquals(_activePipe, pipe))
                    _activePipe = null;
            }
        }
    }
}
