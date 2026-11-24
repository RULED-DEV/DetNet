// STUN test: finds your public IP and port, and checks whether your NAT
// is likely to allow UDP hole punching.
//
// Run with:  dotnet run

// goes to each STUN server, grabs the first IPv4 address, creates a binding request packet and sends it to the found address
// it then awaits a response for 2 seconds, it then checks the returned token
// if its valid it returns the IPEndPoint else null is returned

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

public static class IPGetter{

    public static async Task<IPEndPoint?> getPubIP(UdpClient udp){
        // returns the public IP address

        var servers = new (string host, int port)[]
        {
            ("stun.l.google.com", 19302),
            ("stun.cloudflare.com", 3478),
            ("stun1.l.google.com", 19302),
        };
        // list of servers to contact

        IPEndPoint? returnIP = null;

        foreach (var (host, port) in servers){
            // loops through each STUN server until we get a response
            IPEndPoint? mapped = await checkStun(udp, host, port);

            if (mapped != null){
                // we have recieved a valid response
                returnIP = mapped;
                break;
            }
        }
        if(returnIP == null){
            Console.WriteLine("no server responded");
        }
        return returnIP;
    }

    public static async Task<IPEndPoint?> checkStun(UdpClient udp, string ip, int port){
        try{
            IPAddress[] addrs = await Dns.GetHostAddressesAsync(ip);
            IPAddress? server = addrs.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            if(server == null) return null;
            // pulls the first valid IP address from the checked server

            byte[] packetID = RandomNumberGenerator.GetBytes(12);
            byte[] packet = new byte[20];
            packet[0] = 0x00; packet[1] = 0x01; // type : binding request                               
            packet[4] = 0x21; packet[5] = 0x12; packet[6] = 0xA4; packet[7] = 0x42; // magic cookie 
            Array.Copy(packetID, 0, packet, 8, 12);
            // builds the UPD packet we are going to send

            await udp.SendAsync(packet, packet.Length, new IPEndPoint(server, port));
            // sends packet

            using var cts = new CancellationTokenSource(2000);
            while (true){
                // waits 2 seconds for a reply
                UdpReceiveResult reply = await udp.ReceiveAsync(cts.Token);
                IPEndPoint? parsed = parseResponse(reply.Buffer, packetID);
                if (parsed != null) return parsed;
                // reply is checked, if valid we return it
            }
        }
        catch (OperationCanceledException) { return null; }
        catch (SocketException) { return null; }
        // error handling
    }

    public static IPEndPoint? parseResponse(byte[] d, byte[] packetID){
        if (d.Length < 20) return null;
        if (d[0] != 0x01 || d[1] != 0x01) return null;                              // Binding Success Response
        if (d[4] != 0x21 || d[5] != 0x12 || d[6] != 0xA4 || d[7] != 0x42) return null; // magic cookie
        for (int i = 0; i < 12; i++)
            if (d[8 + i] != packetID[i]) return null;                                   // must match our request
        // checks its the right length
        // checks its the right response
        // checks the cookie matches
        // checks the ID is correct
        
        int messageLength = (d[2] << 8) | d[3];
        int end = Math.Min(d.Length, 20 + messageLength);
        int pos = 20;
        // extracts the size of the message
        IPEndPoint? fallback = null;

        while (pos + 4 <= end)
        {
            int type = (d[pos] << 8) | d[pos + 1];
            int len = (d[pos + 2] << 8) | d[pos + 3];
            int v = pos + 4; // start of attribute value
            if (v + len > d.Length) break;

            // 0x0020 = XOR-MAPPED-ADDRESS (preferred), 0x0001 = MAPPED-ADDRESS (old servers)
            if ((type == 0x0020 || type == 0x0001) && len >= 8 && d[v + 1] == 0x01){ // 0x01 = IPv
                int p = (d[v + 2] << 8) | d[v + 3];
                byte[] ip = { d[v + 4], d[v + 5], d[v + 6], d[v + 7] };

                if (type == 0x0020){
                    // The address is XORed with the magic cookie so NATs can't rewrite it.
                    p ^= 0x2112;
                    ip[0] ^= 0x21; ip[1] ^= 0x12; ip[2] ^= 0xA4; ip[3] ^= 0x42;
                    return new IPEndPoint(new IPAddress(ip), p);
                }

                fallback = new IPEndPoint(new IPAddress(ip), p);
            }

            pos = v + ((len + 3) & ~3); // attributes are padded to 4 bytes
        }

        return fallback;
    }
}