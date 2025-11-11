using System;
using System.IO;
using System.Text;


public sealed class DataLogger
{
    private readonly string _path;


    public DataLogger(string path)
    {
        _path = path;
        if (!File.Exists(_path))
        {
            File.WriteAllText(_path, "ts,temperature\n");
        }
    }


    public void Append(DateTime ts, double temperature)
    {
        var line = ts.ToString("O") + "," + temperature.ToString("F2");
        try
        {
            using (var fs = new FileStream(_path, FileMode.Append))
            {
                var bytes = Encoding.UTF8.GetBytes(line + "\n");
                fs.Write(bytes, 0, bytes.Length);
            }
        }
        catch { }
    }
}