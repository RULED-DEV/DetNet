// Entry point for the UDP chat.
//
// Mode 1 (local test): run two copies on one PC, each with its own local port,
//                      and point each at 127.0.0.1:<the other's port>.
// Mode 2 (internet):   uses your IPGetter.GetPubIP(udp) to find your public address.
//                      Swap addresses with the other user, then both press Enter.

using System.Net;
using System.Net.Sockets;

Console.WriteLine("1: local test (two copies on this PC)");
Console.WriteLine("2: internet (uses STUN)");
string? mode = Console.ReadLine();

int localPort = 0; // 0 = let the OS pick

if (mode == "1")
{
    Console.Write("your local port (e.g. 6001 for one copy, 6002 for the other): ");
    if (!int.TryParse(Console.ReadLine(), out localPort))
    {
        Console.WriteLine("Invalid port.");
        return;
    }
}

// This one socket is used for STUN *and* for the chat, so the router mapping stays valid.
using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, localPort));

if (mode == "2")
{
    IPEndPoint? userIP = await IPGetter.getPubIP(udp);

    if (userIP == null)
    {
        Console.WriteLine("No STUN server responded.");
        return;
    }
    Console.WriteLine($"Your code is: {IPEncoder.EncodeAddr(userIP)}  <- send this to the other user");
}

Console.Write("peer code:");
string peer = Console.ReadLine();
if(peer.Length != 8 && peer.Length != 10){
    Console.WriteLine("invalid code length");
    return;
}

Console.Write("password: ");
string password = Console.ReadLine() ?? "";

await new UdpPeer(udp, IPEncoder.DecodeAddr(peer), password).RunAsync();