using System;
using System.Collections.Generic;
using System.Globalization;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;
using System.Web.Script.Serialization;

namespace QJMemory.HardwareMonitor
{
    internal sealed class HardwareMonitorSnapshotReader : IDisposable
    {
        private readonly Computer _computer;
        private readonly JavaScriptSerializer _serializer;
        private bool _disposed;

        internal HardwareMonitorSnapshotReader()
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true,
                IsStorageEnabled = true
            };
            _serializer = new JavaScriptSerializer
            {
                MaxJsonLength = int.MaxValue
            };
            _computer.Open();
        }

        internal string CaptureJson()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(HardwareMonitorSnapshotReader));

            UpdateAll(_computer.Hardware);
            return _serializer.Serialize(CreateSnapshot(_computer));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _computer.Close();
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
