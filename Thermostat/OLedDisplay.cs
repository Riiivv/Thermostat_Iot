using System;
using System.Device.I2c;
using Iot.Device.Ssd13xx;

public sealed class OledDisplay : IDisposable
{
    private readonly Ssd1306 _screen;

    public OledDisplay(int busId, int addr, int width = 128, int height = 64)
    {
        var dev = I2cDevice.Create(new I2cConnectionSettings(busId, addr));

        // Brug overload UDEN orientation:
        _screen = new Ssd1306(
            dev,
            Ssd1306.DisplayResolution.OLED128x64
        );

        _screen.ClearScreen();
    }

    public void DrawStatus(string line1, string line2)
    {
        _screen.ClearScreen();
        _screen.DrawString(0, 0, line1 ?? string.Empty);
        _screen.DrawString(0, 16, line2 ?? string.Empty);
        _screen.Display();
    }

    public void DrawTelemetry(double temperature, int rssi, string state)
    {
        _screen.ClearScreen();
        _screen.DrawString(0, 0, $"Temp: {temperature:0.0}C");
        _screen.DrawString(0, 16, $"RSSI: {rssi} dBm");
        _screen.DrawString(0, 32, state ?? string.Empty);
        _screen.Display();
    }

    public void Dispose()
    {
        try { _screen?.ClearScreen(); } catch { }
        try { _screen?.Dispose(); } catch { }
    }
}
