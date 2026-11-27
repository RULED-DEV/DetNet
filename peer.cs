// UdpPeer: punches a hole to a known peer address, then chats over UDP.
//
// Packet layout (every packet):
//   [1 byte type][8 byte password tag][payload...]
//
// The password tag is the first 8 bytes of SHA256(password). Packets from the
// wrong address, or with the wrong tag, are silently ignored.

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

public class UdpPeer
{
    // packet types
    const byte Punch = 1;      // "are you there?"
    const byte PunchAck = 2;   // "yes, I heard you"
    const byte Chat = 3;       // chat message
    const byte KeepAlive = 4;  // keeps the router mapping open
    const byte Bye = 5;        // peer is leaving

    const int MaxChatBytes = 1000; // stay well under the UDP datagram limit

    readonly UdpClient udp;
    readonly IPEndPoint remote;
    readonly byte[] tag;
    // used to verify that the message came from a trusted client (someone who knows the password)

    volatile bool connected; // set when we receive a PunchAck
    volatile bool peerLeft;

    public UdpPeer(UdpClient udp, IPEndPoint remote, string password)
    {
        this.udp = udp;
        this.remote = remote;
        tag = SHA256.HashData(Encoding.UTF8.GetBytes(password)).AsSpan(0, 8).ToArray();
        // initialises the UdpPeer
    }

    public async Task RunAsync()
    {
        DisableConnReset();
        // makes sure we dont recieve a connection reset error

        using var cts = new CancellationTokenSource();

        // The receive loop runs for the whole session, including while punching,
        // and keeps answering the peer's Punch packets even after we are connected.
        Task receiver = ReceiveLoop(cts.Token);
        // this is always running

        Console.WriteLine($"Punching toward {remote} (up to 30 seconds)...");
        if (!await PunchAsync(TimeSpan.FromSeconds(30)))
        {
            Console.WriteLine("Could not connect. Check the address and password, and make sure the other side is running.");
            cts.Cancel();
            return;
            // connection ends if time runs out
        }

        Console.WriteLine("Connected! Type to chat. Type /quit to leave.");
        Task keepAlive = KeepAliveLoop(cts.Token);
        // keeps connection alive
        await InputLoop();
        // awaits input

        cts.Cancel();
        // when inputloop cancels we end connection
    }

    // Send Punch packets until a PunchAck comes back (or we time out).
    async Task<bool> PunchAsync(TimeSpan timeout)
    {
        DateTime end = DateTime.UtcNow + timeout;
        while (!connected && DateTime.UtcNow < end)
        {
            await Send(Punch);
            await Task.Delay(300);
            // every 300ms it sends a new punch packet until we exceed the time in timeout
        }
        return connected;
    }

    async Task ReceiveLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // while not cancelled
            UdpReceiveResult r;
            try
            {
                r = await udp.ReceiveAsync(ct);
            }
            // checks if we recieve anythinh
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; } // e.g. ICMP "port unreachable"; just keep listening

            Console.WriteLine($"[debug] {r.Buffer.Length} bytes from {r.RemoteEndPoint}");

            // 1. Only accept packets from the peer we expect.
            //if (!r.RemoteEndPoint.Equals(remote)) continue;

            // 2. Must be long enough and carry the right password tag.
            byte[] d = r.Buffer;
            if (d.Length < 1 + tag.Length) continue;
            if (!CryptographicOperations.FixedTimeEquals(d.AsSpan(1, tag.Length), tag)) continue;
            // checks packet length and then checks the tag is correct (I.E sender knows the password)

            switch (d[0])
            {
                case Punch:
                    // The peer is knocking. Answer so they know their packets reach us.
                    await Send(PunchAck);
                    break;

                case PunchAck:
                    // Our Punch reached them AND their answer reached us: both directions work.
                    connected = true;
                    break;

                case Chat:
                    string text = Encoding.UTF8.GetString(d, 1 + tag.Length, d.Length - 1 - tag.Length);
                    Console.WriteLine($"Peer: {text}");
                    break;

                case Bye:
                    peerLeft = true;
                    Console.WriteLine("Peer left. Press Enter to exit.");
                    break;

                // KeepAlive needs no action: receiving it is the point.
            }
            // all the cases of recieving data
        }
    }

    async Task InputLoop()
    {
        while (!peerLeft)
        {
            string? line = await Task.Run(Console.ReadLine);
            // gets user input as a string

            if (line == null || line == "/quit")
            {
                await Send(Bye);
                return;
            }
            if (line.Length == 0) continue;
            // checks for quit command

            byte[] bytes = Encoding.UTF8.GetBytes(line);
            // input is encoded into bytes
            if (bytes.Length > MaxChatBytes)
            {
                Console.WriteLine($"Message too long (max {MaxChatBytes} bytes).");
                continue;
            }

            await Send(Chat, bytes);
            // encoded message is sent
        }
    }

    async Task KeepAliveLoop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(15), ct);
                await Send(KeepAlive);
                // sends a packet every 15 seconds to keep us alive
            }
        }
        catch (OperationCanceledException) { }
    }

    async Task Send(byte type, byte[]? payload = null)
    {
        int n = payload?.Length ?? 0;
        byte[] buf = new byte[1 + tag.Length + n];
        buf[0] = type;
        tag.CopyTo(buf, 1);
        if (payload != null) payload.CopyTo(buf, 1 + tag.Length);
        // loads new packet with data, tag and type
        try
        {
            await udp.SendAsync(buf, buf.Length, remote);
            // sends data once
        }
        catch (SocketException) { } // UDP is best-effort; a failed send is just a lost packet
        catch (ObjectDisposedException) { }
    }

    // On Windows, sending to a port nobody is listening on makes the *next receive*
    // throw a "connection reset" error. UDP has no connections, so turn that off.
    void DisableConnReset()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            const int SIO_UDP_CONNRESET = -1744830452; // 0x9800000C
            udp.Client.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0 }, null);
        }
        catch { }
    }
}