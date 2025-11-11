using System;
using System.Device.Gpio;
using System.Threading;
using System.Collections;
using nanoFramework.Json;

public class Program
{
    // === Felter ===
    static AppConfig _cfg;
    static OledDisplay _oled;
    static MqttService _mqtt;
    static DataLogger _log;
    static RingBuffer _rb = new RingBuffer(128);
    static GpioController _gpio;
    static SensorReader _sensor;

    // Control defaults (hvis AppConfig ikke har "control")
    static double _setpoint = 21.0;
    static double _hyst = 0.5;

    static int _heatPin;

    // nanoFramework har ikke Environment.TickCount → brug tidsstempel i ms
    static long NowMs() => DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;

    public static void Main()
    {
        // 1) Config
        _cfg = AppConfig.LoadOrCreate();
        TryLoadControlFromConfig(); // indlæs evt. setpoint/hysteresis
        _heatPin = _cfg.gpio.heatRelayPin;

        // 2) Wi-Fi (skippet i denne build for at undgå ekstra afhængigheder)

        // 3) GPIO
        _gpio = new GpioController();
        _gpio.OpenPin(_cfg.gpio.ledPin, PinMode.Output);
        _gpio.OpenPin(_heatPin, PinMode.Output);
        _gpio.Write(_heatPin, PinValue.Low); // varme OFF ved boot

        // 4) OLED
        _oled = new OledDisplay(_cfg.oled.i2cBusId, _cfg.oled.address, _cfg.oled.width, _cfg.oled.height);
        _oled.DrawStatus("Booting...", _cfg.deviceId);

        // 5) Sensor (DS18B20 via din SensorReader.cs)
        _sensor = new SensorReader(_cfg);

        // 6) MQTT
        _mqtt = new MqttService(_cfg);
        _mqtt.CommandReceived += OnCmdJson;
        _mqtt.Connect();

        // 7) Logger
        _log = new DataLogger("thermostat_log.csv");

        // 8) Main-loop
        var lastTele = NowMs();
        var lastLog = NowMs();

        while (true)
        {
            if (_sensor.TryReadTemperature(out var temp))
            {
                _rb.Add(temp);
                ControlHeat(temp);

                if (NowMs() - lastTele >= _cfg.sampling.telemetryIntervalMs)
                {
                    lastTele = NowMs();
                    var json = $"{{\"temp\":{temp:0.00},\"setpoint\":{_setpoint:0.00},\"heat\":{(_gpio.Read(_heatPin) == PinValue.High ? 1 : 0)},\"uptime_ms\":{NowMs()}}}";
                    _mqtt.Publish(_mqtt.TopicTele, json);

                    _oled.DrawTelemetry(temp, 0, _gpio.Read(_heatPin) == PinValue.High ? "HEAT ON" : "HEAT OFF");
                }

                if (NowMs() - lastLog >= _cfg.sampling.logIntervalMs)
                {
                    lastLog = NowMs();
                    _log.Append(DateTime.UtcNow, temp);
                }
            }

            Thread.Sleep(500);
        }
    }

    static void ControlHeat(double temp)
    {
        // Enkel hysterese: tænd når under (setpoint - h/2), sluk når over (setpoint + h/2)
        double low = _setpoint - (_hyst * 0.5);
        double high = _setpoint + (_hyst * 0.5);
        if (temp < low) _gpio.Write(_heatPin, PinValue.High);
        else if (temp > high) _gpio.Write(_heatPin, PinValue.Low);
    }

    static void OnCmdJson(string msg)
    {
        try
        {
            var m = (msg ?? string.Empty).Trim();
            if (m.StartsWith("{"))
            {
                // Korrekt nanoFramework-signatur: (json, typeof(T))
                var obj = (Hashtable)JsonConvert.DeserializeObject(m, typeof(Hashtable));

                if (obj != null)
                {
                    if (obj.Contains("setpoint"))
                    {
                        _setpoint = ParseDouble(obj["setpoint"], _setpoint);
                        var sp = ToDotString(_setpoint, 1); // "F1" med punktum
                        _mqtt.Publish(_mqtt.TopicStat, "setpoint:" + sp);
                    }
                    if (obj.Contains("hysteresis"))
                    {
                        _hyst = ParseDouble(obj["hysteresis"], _hyst);
                        var hy = ToDotString(_hyst, 2); // "F2" med punktum
                        _mqtt.Publish(_mqtt.TopicStat, "hysteresis:" + hy);
                    }
                    if (obj.Contains("heat"))
                    {
                        var v = ParseInt(obj["heat"], 0);
                        _gpio.Write(_heatPin, v != 0 ? PinValue.High : PinValue.Low);
                        _mqtt.Publish(_mqtt.TopicStat, v != 0 ? "heat:on" : "heat:off");
                    }
                }
            }
            else
            {
                switch (m.ToLower())
                {
                    case "led_on":
                        _gpio.Write(_cfg.gpio.ledPin, PinValue.High);
                        _mqtt.Publish(_mqtt.TopicStat, "led:on");
                        break;
                    case "led_off":
                        _gpio.Write(_cfg.gpio.ledPin, PinValue.Low);
                        _mqtt.Publish(_mqtt.TopicStat, "led:off");
                        break;
                }
            }
        }
        catch { }
    }

    // === Helpers ===

    // Byt komma -> punktum uden at bruge string.Replace (kompatibelt med nanoFramework)
    static string ReplaceCommaWithDot(string s)
    {
        if (s == null) return null;
        var arr = s.ToCharArray();
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] == ',') arr[i] = '.';
        }
        return new string(arr);
    }

    static string ToDotString(double value, int decimals)
    {
        var fmt = "F" + decimals;
        var s = value.ToString(fmt);
        return ReplaceCommaWithDot(s);
    }

    static double ParseDouble(object o, double fallback)
    {
        try
        {
            if (o == null) return fallback;
            var s = o.ToString();
            if (s == null) return fallback;

            s = s.Trim();
            s = ReplaceCommaWithDot(s); // normalisér
            return double.Parse(s);
        }
        catch { return fallback; }
    }

    static int ParseInt(object o, int fallback)
    {
        try
        {
            if (o == null) return fallback;
            return int.Parse(o.ToString());
        }
        catch { return fallback; }
    }

    static void TryLoadControlFromConfig()
    {
        try
        {
            // Forsøger reflektivt: _cfg.control.setpoint / .hysteresis (hvis de findes)
            var cfgType = _cfg.GetType();
            var controlField = cfgType.GetField("control");
            if (controlField != null)
            {
                var controlObj = controlField.GetValue(_cfg);
                if (controlObj != null)
                {
                    var spField = controlObj.GetType().GetField("setpoint");
                    var hyField = controlObj.GetType().GetField("hysteresis");
                    if (spField != null)
                    {
                        var spVal = spField.GetValue(controlObj);
                        _setpoint = ParseDouble(spVal, _setpoint);
                    }
                    if (hyField != null)
                    {
                        var hyVal = hyField.GetValue(controlObj);
                        _hyst = ParseDouble(hyVal, _hyst);
                    }
                }
            }
        }
        catch
        {
            // behold defaults hvis ikke tilgængeligt
        }
    }
}
