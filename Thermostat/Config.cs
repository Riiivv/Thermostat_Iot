using System;
using System.IO;
using nanoFramework.Json;

public sealed class AppConfig
{
    public string deviceId;
    public WifiConfig wifi;
    public MqttConfig mqtt;
    public SamplingConfig sampling;
    public OledConfig oled;
    public GpioConfig gpio;
    public SensorConfig sensor;   // <-- NY
    public sealed class SensorConfig { public string type; public int dataPin; public int i2cBusId; public int i2cAddress; }

    public static string ConfigPath = @"appsettings.json";

    public static AppConfig LoadOrCreate()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                return (AppConfig)JsonConvert.DeserializeObject(json, typeof(AppConfig));
            }
        }
        catch { }

        var def = new AppConfig
        {
            deviceId = "esp32-01",
            wifi = new WifiConfig { ssid = "YOUR_WIFI_SSID", password = "YOUR_WIFI_PASSWORD" },
            mqtt = new MqttConfig { host = "broker.example.com", port = 8883, username = "", password = "", topicBase = "devices/esp32-01", useTls = true, caCertPath = "certs/ca.der" },
            sampling = new SamplingConfig { telemetryIntervalMs = 5000, logIntervalMs = 30000 },
            oled = new OledConfig { i2cBusId = 1, address = 60, width = 128, height = 64 },
            gpio = new GpioConfig { ledPin = 2, heatRelayPin = 5 },
            sensor = new SensorConfig { type = "DHT22", dataPin = 4, i2cBusId = 1, i2cAddress = 0x76 }
        };

        try { File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(def)); } catch { }
        return def;
    }
}

public sealed class WifiConfig { public string ssid; public string password; }
public sealed class MqttConfig { public string host; public int port; public string username; public string password; public string topicBase; public bool useTls; public string caCertPath; }
public sealed class SamplingConfig { public int telemetryIntervalMs; public int logIntervalMs; }
public sealed class OledConfig { public int i2cBusId; public int address; public int width; public int height; }
public sealed class GpioConfig { public int ledPin; public int heatRelayPin; }

// <-- NY
public sealed class SensorConfig
{
    // "DHT22" eller senere "BME280" hvis du vil skifte
    public string type;
    // til DHT22:
    public int dataPin;
    // til BME280 (hvis du senere bruger den):
    public int i2cBusId;
    public int i2cAddress;
}
