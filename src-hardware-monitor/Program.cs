using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;

namespace QJMemory.HardwareMonitor
{
    internal static class Program
    {
        private static volatile bool _stopRequested;
        private const int DefaultIntervalMilliseconds = 1000;

        private static int Main(string[] args)
        {
            bool once;
            int intervalMilliseconds;
            string argumentError;

            if (!TryParseArguments(args, out once, out intervalMilliseconds, out argumentError))
            {
                Console.Error.WriteLine(argumentError);
                Console.Error.WriteLine("Usage: QjMemory.HardwareMonitor.exe [--once] [--interval-ms <100..60000>]");
                return 2;
            }

            Console.OutputEncoding = new UTF8Encoding(false);
            Console.CancelKeyPress += OnCancelKeyPress;

            Computer computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true
            };

            try
            {
                computer.Open();
                JavaScriptSerializer serializer = new JavaScriptSerializer
                {
                    MaxJsonLength = int.MaxValue
                };

                do
                {
                    UpdateAll(computer.Hardware);
                    Dictionary<string, object> snapshot = CreateSnapshot(computer);
                    Console.WriteLine(serializer.Serialize(snapshot));
                    Console.Out.Flush();

                    if (once || _stopRequested)
                        break;

                    Thread.Sleep(intervalMilliseconds);
                }
                while (!_stopRequested);

                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("LHM monitor failed: " + exception.GetType().Name + ": " + exception.Message);
                return 1;
            }
            finally
            {
                try
                {
                    computer.Close();
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine("LHM cleanup failed: " + exception.GetType().Name + ": " + exception.Message);
                }
            }
        }

        private static bool TryParseArguments(string[] args, out bool once, out int intervalMilliseconds, out string error)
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
                    if (index + 1 >= args.Length)
                    {
                        error = "Missing value after --interval-ms.";
                        return false;
                    }

                    int parsed;
                    if (!int.TryParse(args[++index], NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) || parsed < 100 || parsed > 60000)
                    {
                        error = "--interval-ms must be an integer from 100 to 60000.";
                        return false;
                    }

                    intervalMilliseconds = parsed;
                    continue;
                }

                error = "Unknown argument: " + args[index];
                return false;
            }

            return true;
        }

        private static void OnCancelKeyPress(object sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            _stopRequested = true;
        }

        private static void UpdateAll(IEnumerable<IHardware> hardwareItems)
        {
            foreach (IHardware hardware in hardwareItems)
            {
                hardware.Update();
                UpdateAll(hardware.SubHardware);
            }
        }

        private static Dictionary<string, object> CreateSnapshot(Computer computer)
        {
            List<object> hardware = new List<object>();
            foreach (IHardware item in computer.Hardware)
                hardware.Add(CreateHardwareRecord(item));

            Dictionary<string, object> pawnIo = new Dictionary<string, object>
            {
                { "installed", PawnIo.IsInstalled },
                { "version", PawnIo.Version == null ? null : PawnIo.Version.ToString() }
            };

            return new Dictionary<string, object>
            {
                { "schemaVersion", 1 },
                { "capturedAt", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) },
                { "pawnIo", pawnIo },
                { "hardware", hardware }
            };
        }

        private static Dictionary<string, object> CreateHardwareRecord(IHardware hardware)
        {
            List<object> sensors = new List<object>();
            foreach (ISensor sensor in hardware.Sensors)
                sensors.Add(CreateSensorRecord(sensor));

            List<object> subHardware = new List<object>();
            foreach (IHardware child in hardware.SubHardware)
                subHardware.Add(CreateHardwareRecord(child));

            return new Dictionary<string, object>
            {
                { "id", hardware.Identifier == null ? null : hardware.Identifier.ToString() },
                { "name", hardware.Name },
                { "type", hardware.HardwareType.ToString() },
                { "sensors", sensors },
                { "subHardware", subHardware }
            };
        }

        private static Dictionary<string, object> CreateSensorRecord(ISensor sensor)
        {
            object value = null;
            if (sensor.Value.HasValue && !float.IsNaN(sensor.Value.Value) && !float.IsInfinity(sensor.Value.Value))
                value = sensor.Value.Value;

            return new Dictionary<string, object>
            {
                { "name", sensor.Name },
                { "type", sensor.SensorType.ToString() },
                { "value", value }
            };
        }
    }
}
