public sealed class RingBuffer
{
    private readonly double[] _data;
    private int _index;
    private bool _filled;
    public RingBuffer(int capacity)
    {
        _data = new double[capacity];
    }
    public void Add(double value)
    {
        _data[_index++] = value;
        if (_index >= _data.Length) { _index = 0; _filled = true; }
    }
    public int Count => _filled ? _data.Length : _index;
    public double this[int idx]
    {
        get
        {
            if (!_filled) return _data[idx];
            int i = (_index + idx) % _data.Length; // ældst→nyest
            return _data[i];
        }
    }
    public int Capacity => _data.Length;
}