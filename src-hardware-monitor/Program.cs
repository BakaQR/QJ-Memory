using System;
using System.Globalization;
using System.Text;
using System.Threading;
using System.ServiceProcess;

namespace QJMemory.HardwareMonitor
{
    internal static class Program
    {
        private const int DefaultIntervalMilliseconds = 1000;

        private static int Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "--service", StringComparison.OrdinalIgnoreCase))
                return RunService(args);

            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length > 0 && string.Equals(args[0], "--pipe-console", StringComparison.OrdinalIgnoreCase))
                return RunPipeConsole(args);

            return RunConsoleSnapshots(args);
        }

        private static int RunService(string[] args)
        {
            if (args.Length != 1)
            {
                WriteUsage();
                return 2;
            }

            try
            {
                ServiceBase.Run(new HardwareMonitorWindowsService());
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Service host failed: " + exception.GetType().Name + ": " + exception.Message);
                return 1;
            }
        }

        private static int RunPipeConsole(string[] args)
        {
            string pipeName;
            int intervalMilliseconds;
            string argumentError;
            if (!TryParsePipeArguments(args, out pipeName, out intervalMilliseconds, out argumentError))
            {
                Console.Error.WriteLine(argumentError);
                WriteUsage();
                return 2;
            }

            using (CancellationTokenSource stopSource = new CancellationTokenSource())
            {
                ConsoleCancelEventHandler cancelHandler = delegate(object sender, ConsoleCancelEventArgs eventArgs)
                {
                    eventArgs.Cancel = true;
                    stopSource.Cancel();
                };
                Console.CancelKeyPress += cancelHandler;

                HardwareMonitorPipeServer server = new HardwareMonitorPipeServer(pipeName, intervalMilliseconds, stopSource.Token);
                try
                {
                    server.Run();
                    return 0;
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine("Pipe console failed: " + exception.GetType().Name + ": " + exception.Message);
                    return 1;
                }
                finally
                {
                    server.Stop();
                    Console.CancelKeyPress -= cancelHandler;
                }
            }
        }

        private static int RunConsoleSnapshots(string[] args)
        {
            bool once;
            int intervalMilliseconds;
            string argumentError;
            if (!TryParseSnapshotArguments(args, out once, out intervalMilliseconds, out argumentError))
            {
                Console.Error.WriteLine(argumentError);
                WriteUsage();
                return 2;
            }

            bool stopRequested = false;
            ConsoleCancelEventHandler cancelHandler = delegate(object sender, ConsoleCancelEventArgs eventArgs)
            {
                eventArgs.Cancel = true;
                stopRequested = true;
            };
            Console.CancelKeyPress += cancelHandler;

            try
            {
                using (HardwareMonitorSnapshotReader reader = new HardwareMonitorSnapshotReader())
                {
                    do
                    {
                        Console.WriteLine(reader.CaptureJson());
                        Console.Out.Flush();

                        if (once || stopRequested)
                            break;

                        Thread.Sleep(intervalMilliseconds);
                    }
                    while (!stopRequested);
                }

                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("LHM monitor failed: " + exception.GetType().Name + ": " + exception.Message);
                return 1;
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
            }
        }

        private static bool TryParseSnapshotArguments(string[] args, out bool once, out int intervalMilliseconds, out string error)
        {
            once = false;
            intervalMilliseconds = DefaultIntervalMilliseconds;
            error = null;

            for (int index = 0; index < args.Length; index++)
            {
                if (string.Equals(args[index], "--once", StringComparison.OrdinalIgnoreCase))
                {
                    once = true;
                    continue;
                }

                if (string.Equals(args[index], "--interval-ms", StringComparison.OrdinalIgnoreCase))
                {
                    if (index + 1 >= args.Length || !TryParseInterval(args[++index], out intervalMilliseconds))
                    {
                        error = "--interval-ms must be an integer from 100 to 60000.";
                        return false;
                    }
                    continue;
                }

                error = "Unknown argument: " + args[index];
                return false;
            }

            return true;
        }

        private static bool TryParsePipeArguments(string[] args, out string pipeName, out int intervalMilliseconds, out string error)
        {
            pipeName = null;
            intervalMilliseconds = DefaultIntervalMilliseconds;
            error = null;

            for (int index = 1; index < args.Length; index++)
            {
                if (string.Equals(args[index], "--pipe-name", StringComparison.OrdinalIgnoreCase))
                {
                    if (index + 1 >= args.Length)
                    {
                        error = "Missing value after --pipe-name.";
                        return false;
                    }

                    pipeName = args[++index];
                    if (!IsValidPipeName(pipeName))
                    {
                        error = "--pipe-name may contain only letters, digits, dot, underscore, and hyphen.";
                        return false;
                    }
                    continue;
                }

                if (string.Equals(args[index], "--interval-ms", StringComparison.OrdinalIgnoreCase))
                {
                    if (index + 1 >= args.Length || !TryParseInterval(args[++index], out intervalMilliseconds))
                    {
                        error = "--interval-ms must be an integer from 100 to 60000.";
                        return false;
                    }
                    continue;
                }

                error = "Unknown argument: " + args[index];
                return false;
            }

            if (string.IsNullOrEmpty(pipeName))
            {
                error = "Missing required --pipe-name argument.";
                return false;
            }

            return true;
        }

        private static bool TryParseInterval(string value, out int intervalMilliseconds)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intervalMilliseconds)
                && intervalMilliseconds >= 100
                && intervalMilliseconds <= 60000;
        }

        private static bool IsValidPipeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 128)
                return false;

            foreach (char character in name)
            {
                if (!char.IsLetterOrDigit(character) && character != '.' && character != '_' && character != '-')
                    return false;
            }

            return true;
        }

        private static void WriteUsage()
        {
            Console.Error.WriteLine("Usage:");
            Console.Error.WriteLine("  QjMemory.HardwareMonitor.exe [--once] [--interval-ms <100..60000>]");
            Console.Error.WriteLine("  QjMemory.HardwareMonitor.exe --service");
            Console.Error.WriteLine("  QjMemory.HardwareMonitor.exe --pipe-console --pipe-name <name> [--interval-ms <100..60000>]");
        }
    }
}
