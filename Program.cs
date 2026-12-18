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

async Task MainLoop(NetClient C){
    string inp = Console.ReadLine();
    C.SendData(inp,6,0);
    foreach(MessageData M in C.Inbound){
        Console.WriteLine(NetSerializer.FromBytes<string>(M.Message)); 
    }
    C.Inbound = new List<MessageData>();
}