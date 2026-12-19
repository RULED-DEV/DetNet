using System.Net;
using System.Net.Sockets;

UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Any,0));
// creates UDP client with a local port and local address
Console.WriteLine("1: local");
Console.WriteLine("2: over network");
string choice = Console.ReadLine();
string ClientCode = "";
if(choice == "2"){
    IPEndPoint IP = await IPGetter.getPubIP(udp);
    if(IP == null){
        Console.WriteLine("failed connection");
        return;
    }
    ClientCode = IPEncoder.EncodeAddr(IP);
}
else{
    int port = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    ClientCode = IPEncoder.EncodeAddr(new IPEndPoint(IPAddress.Loopback, port));
    // makes code for local client
}


Console.WriteLine("1: lobby host");
Console.WriteLine("2: client");
choice = Console.ReadLine();

if(choice == "1"){
    Console.WriteLine($"the Lobby Code is: {ClientCode}");

    Console.Write("Client code:");
    string LobbyCode = Console.ReadLine();
    if(LobbyCode.Length != 8 && LobbyCode.Length != 10){
        Console.WriteLine("invalid code length");
        //return;
    }
    NetLobby N =  new NetLobby(ClientCode);
    NetClient C = N.HostClient;
    N.StartListening(LobbyCode);
    Task lobbyTask  = Task.Run(() => N.Handler());
    Task clientTask = Task.Run(() => C.Handler());
    Task MainTask = Task.Run(() => MainLoop(C));
    await Task.WhenAll(lobbyTask, clientTask, MainTask);
}
if(choice == "2"){
    Console.WriteLine($"Your code is: {ClientCode}");

    Console.Write("Lobby code:");
    string LobbyCode = Console.ReadLine();
    if(LobbyCode.Length != 8 && LobbyCode.Length != 10){
        Console.WriteLine("invalid code length");
        return;
    }
    NetClient C = new NetClient(LobbyCode,ClientCode);
    Task clientTask = Task.Run(() => C.Handler());
    Task MainTask = Task.Run(() => MainLoop(C));
    await Task.WhenAll(clientTask, MainTask);
}

// async Task MainLoop(NetClient C){
//     Task INPTask = Task.Run(() => INP(C));
//     Task OUTTask = OUT(C);
//     await Task.WhenAll(INPTask, OUTTask);
// }

// void INP(NetClient C){
//     string inp = Console.ReadLine();
//     C.SendData(inp,6,0);
//     // sends client inputs to all users on the lobby
// }

// async Task OUT(NetClient C){
//     while (!C.cts.IsCancellationRequested)
//     {
//         while(C.Inbound.Count > 0){
//             MessageData M = C.Inbound[0];
//             Console.WriteLine(NetSerializer.FromBytes<string>(M.Message)); 
//             C.Inbound.Remove(M);
//         }
//         // if we have inbound messges, print them and then remove it
//     }
// }

async Task MainLoop(NetClient C)
{
    Task input  = Task.Run(() => InputLoop(C));   // blocking ReadLine lives on its own thread
    Task output = OutputLoop(C);                  // async, never blocks

    await Task.WhenAny(input, output);
}

void InputLoop(NetClient C)
{
    string? line;
    while ((line = Console.ReadLine()) != null)
    {
        if (line == "/quit") { C.cts.Cancel(); return; }
        if (line.Length == 0) continue;
        C.SendData(line, 6, 0);
    }
}

async Task OutputLoop(NetClient C)
{
    while (!C.cts.IsCancellationRequested)
    {
        while (C.Inbound.Count > 0){
            MessageData M = C.Inbound[0];
            Console.WriteLine(NetSerializer.FromBytes<string>(M.Message));
            C.Inbound.Remove(M);
        }
        try { await Task.Delay(50, C.cts.Token); }
        catch (OperationCanceledException) { break; }
    }
}