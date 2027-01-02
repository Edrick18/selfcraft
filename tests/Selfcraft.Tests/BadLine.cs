using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Selfcraft.Tests;

/// <summary>Wie schlecht eine Leitung ist: Verzögerung je Richtung, Schwankung, kurze Aussetzer und höchstens so viele Bytes je Sekunde (0: unbegrenzt).</summary>
internal sealed record LineQuality(string Name, double Delay = 0, double Jitter = 0, double StallEvery = 0, double Stall = 0, long Rate = 0)
{
    public static readonly LineQuality Good = new("gut"), Far = new("fern", 0.06, 0.02), Radio = new("Funk", 0.12, 0.1, 8, 0.8), Narrow = new("schmal", 0.04, 0.02, 20, 1.5, 250_000);
}

/// <summary>
/// Eine schlechte Leitung zwischen Spiel und Server, nur auf 127.0.0.1: reicht alles in derselben Reihenfolge weiter, aber später, ungleichmäßig und mit
/// Aussetzern. Verloren geht nichts, denn darum kümmert sich TCP; ein verlorenes Paket ist hier ein Aussetzer. Zählt nebenbei die Bytes.
/// </summary>
internal sealed class BadLine : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly LineQuality _quality;
    private readonly int _target, _seed;
    private readonly ConcurrentBag<Socket> _sockets = [];
    private volatile bool _closed, _frozen;
    private long _up, _down;

    public BadLine(int target, LineQuality quality, int seed)
    {
        (_target, _quality, _seed) = (target, quality, seed);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        new Thread(Accept) { IsBackground = true, Name = "Leitung" }.Start();
    }

    public int Port { get; }
    public long Up => Interlocked.Read(ref _up);
    public long Down => Interlocked.Read(ref _down);

    /// <summary>Kabel gezogen: Es kommt nichts mehr an, aber niemand erfährt es (keine Seite schließt).</summary>
    public bool Frozen { get => _frozen; set => _frozen = value; }

    private void Accept()
    {
        try
        {
            while (!_closed)
            {
                var near = _listener.AcceptSocket();
                var far = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                if (_quality.Rate > 0) far.ReceiveBufferSize = 32 * 1024; // vor dem Verbinden, sonst hält Windows selbst Megabytes davon fest
                far.Connect(IPAddress.Loopback, _target);
                near.NoDelay = far.NoDelay = true;
                _sockets.Add(near);
                _sockets.Add(far);
                Carry(near, far, true);
                Carry(far, near, false);
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException) { }
    }

    private void Carry(Socket from, Socket to, bool up)
    {
        // Wie ein Zwischenspeicher im Netz: Ist er voll, nimmt die Leitung nichts mehr an, und der Absender merkt es
        var way = new BlockingCollection<(byte[] Data, long Due)>(256);
        var rng = new Random(_seed * 2 + (up ? 1 : 0));
        var clock = Stopwatch.StartNew();
        // Was eine schmale Leitung unterwegs höchstens festhält; den Rest behält der Absender
        int held = 0, most = _quality.Rate > 0 ? 64 * 1024 : int.MaxValue;
        if (_quality.Rate > 0) to.SendBufferSize = 32 * 1024;
        new Thread(() =>
        {
            var buffer = new byte[16384];
            double free = 0, stallAt = _quality.StallEvery > 0 ? _quality.StallEvery * (0.5 + rng.NextDouble()) : double.MaxValue;
            try
            {
                while (true)
                {
                    while (Volatile.Read(ref held) > most && !_closed && !way.IsAddingCompleted) Thread.Sleep(2);
                    int n = from.Receive(buffer);
                    if (n <= 0) break;
                    double now = clock.Elapsed.TotalSeconds, due = now + _quality.Delay + _quality.Jitter * rng.NextDouble();
                    if (now > stallAt)
                    {
                        due += _quality.Stall * (0.5 + rng.NextDouble());
                        stallAt = now + _quality.StallEvery * (0.5 + rng.NextDouble());
                    }
                    due = Math.Max(due, free);
                    free = due + (_quality.Rate > 0 ? n / (double)_quality.Rate : 0);
                    Interlocked.Add(ref held, n);
                    way.Add((buffer[..n], (long)(due * 1000)));
                }
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException) { }
            way.CompleteAdding();
        }) { IsBackground = true, Name = "Leitung" }.Start();
        new Thread(() =>
        {
            try
            {
                foreach (var (data, due) in way.GetConsumingEnumerable())
                {
                    while (due - clock.ElapsedMilliseconds is > 0 and var wait) Thread.Sleep((int)wait);
                    while (_frozen && !_closed) Thread.Sleep(20);
                    to.Send(data);
                    Interlocked.Add(ref held, -data.Length);
                    if (up) Interlocked.Add(ref _up, data.Length);
                    else Interlocked.Add(ref _down, data.Length);
                }
                to.Shutdown(SocketShutdown.Send);
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                try { from.Close(); } catch (SocketException) { }
                way.CompleteAdding(); // nicht Dispose: Der andere Faden legt vielleicht gerade etwas hinein
            }
        }) { IsBackground = true, Name = "Leitung" }.Start();
    }

    public void Dispose()
    {
        _closed = true;
        _listener.Stop();
        foreach (var s in _sockets) s.Close();
    }
}
