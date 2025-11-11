using System;
using System.Threading;
using nanoFramework.Device.OneWire;  // pakke: nanoFramework.Device.OneWire (v1.4.x)

public sealed class SensorReader : IDisposable
{
    private readonly AppConfig _config;     // <-- nyt navn, undgår konflikt
    private readonly OneWireHost _oneWire;

    private const byte CMD_SKIP_ROM = 0xCC;
    private const byte CMD_CONVERT_T = 0x44;
    private const byte CMD_READ_SCRATCH = 0xBE;

    public SensorReader(AppConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));

        // OneWireHost v1.4.x: ctor uden pin
        _oneWire = new OneWireHost();
    }

    public bool TryReadTemperature(out double temperatureC)
    {
        temperatureC = double.NaN;

        try
        {
            // Reset -> start konvertering
            if (!_oneWire.TouchReset()) return false;
            _oneWire.WriteByte(CMD_SKIP_ROM);
            _oneWire.WriteByte(CMD_CONVERT_T);

            // 12-bit konvertering ~750 ms
            Thread.Sleep(750);

            // Reset -> læs scratchpad
            if (!_oneWire.TouchReset()) return false;
            _oneWire.WriteByte(CMD_SKIP_ROM);
            _oneWire.WriteByte(CMD_READ_SCRATCH);

            byte lsb = _oneWire.ReadByte();
            byte msb = _oneWire.ReadByte();

            // tøm resten (TH, TL, config, 3x reserved, CRC)
            for (int i = 0; i < 7; i++) _oneWire.ReadByte();

            short raw = (short)((msb << 8) | lsb);
            temperatureC = raw / 16.0;    // DS18B20: 0.0625°C per count
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        try { _oneWire?.Dispose(); } catch { }
    }
}
