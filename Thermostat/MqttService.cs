using System;
using System.Text;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using nanoFramework.M2Mqtt;
using nanoFramework.M2Mqtt.Messages;

public sealed class MqttService
{
    private readonly AppConfig _cfg;
    private MqttClient _cli;

    public event Action<string> CommandReceived;

    public string TopicTele => _cfg.mqtt.topicBase + "/telemetry";
    public string TopicCmd => _cfg.mqtt.topicBase + "/cmd";
    public string TopicStat => _cfg.mqtt.topicBase + "/status";

    public MqttService(AppConfig cfg)
    {
        _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
    }

    public void Connect()
    {
        if (_cli != null)
        {
            try { _cli.Disconnect(); } catch { }
        }

        // TLS/CA (valgfri)
        X509Certificate ca = null;
        bool secure = _cfg.mqtt.useTls;
        int port = _cfg.mqtt.port;

        if (secure && !string.IsNullOrEmpty(_cfg.mqtt.caCertPath) && File.Exists(_cfg.mqtt.caCertPath))
        {
            try { ca = new X509Certificate(File.ReadAllBytes(_cfg.mqtt.caCertPath)); } catch { }
        }

        _cli = new MqttClient(
            _cfg.mqtt.host,
            port,
            secure,
            ca,
            clientCert: null,
            secure ? MqttSslProtocols.TLSv1_2 : MqttSslProtocols.None);

        _cli.MqttMsgPublishReceived += (s, e) =>
        {
            var msg = e.Message == null ? string.Empty : new string(Encoding.UTF8.GetChars(e.Message));
            if (e.Topic == TopicCmd) CommandReceived?.Invoke(msg);
        };

        _cli.ConnectionClosed += (s, e) =>
        {
            // Simpel reconnect-loop
            for (; ; )
            {
                try { Connect(); return; }
                catch { System.Threading.Thread.Sleep(2000); }
            }
        };

        // Unikt clientId
        var clientId = $"nf-{_cfg.deviceId}-{(int)(DateTime.UtcNow.Ticks & 0xFFFF)}";

        // Last Will (retained offline)
        string willTopic = TopicStat;
        string willMsg = "offline";
        var willQos = MqttQoSLevel.AtLeastOnce;
        bool willRetain = true;

        // Connect – lang overload i M2Mqtt 5.x
        _cli.Connect(
            clientId,
            _cfg.mqtt.username,
            _cfg.mqtt.password,
            cleanSession: true,
            keepAlivePeriod: 30,
            willFlag: true,
            willTopic: willTopic,
            willMessage: willMsg,
            willQosLevel: willQos,
            willRetain: willRetain
        );

        if (_cli.IsConnected)
        {
            // 'online' behøver ikke være retained – Will er retained og dækker 'offline'
            Publish(TopicStat, "online");

            // Subscribe – enum array
            _cli.Subscribe(
                new string[] { TopicCmd },
                new MqttQoSLevel[] { MqttQoSLevel.AtLeastOnce }
            );
        }
    }

    // Mest kompatible Publish – kun topic + bytes
    public void Publish(string topic, string payload)
    {
        if (_cli == null || !_cli.IsConnected) return;
        var bytes = Encoding.UTF8.GetBytes(payload);
        _cli.Publish(topic, bytes);
    }

    public bool IsConnected => _cli != null && _cli.IsConnected;

    public void Disconnect()
    {
        try { _cli?.Disconnect(); } catch { }
    }
}
