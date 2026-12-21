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

NetLobby? N = null;
NetClient? C = null;

if(choice == "1"){
    Console.WriteLine($"the Lobby Code is: {ClientCode}");

    Console.Write("Client code:");
    string LobbyCode = Console.ReadLine();
    if(LobbyCode.Length != 8 && LobbyCode.Length != 10){
        Console.WriteLine("invalid code length");
        //return;
    }
    N =  new NetLobby(ClientCode);
    C = N.HostClient;
    N.StartListening(LobbyCode);
}
if(choice == "2"){
    Console.WriteLine($"Your code is: {ClientCode}");

    Console.Write("Lobby code:");
    string LobbyCode = Console.ReadLine();
    if(LobbyCode.Length != 8 && LobbyCode.Length != 10){
        Console.WriteLine("invalid code length");
        return;
    }
    C = new NetClient(LobbyCode,ClientCode);
}

ChatRoom Chat = new ChatRoom(C,ClientCode,N);
await Chat.MainLoop();

public class ChatRoom{

    public ChatRoom(NetClient client, string InpCode, NetLobby lobby = null){
        C = client;
        N = lobby;
        if(N != null){IsLobby = true;}
        code = InpCode;
    }

    string code;
    NetLobby? N = null;
    NetClient? C = null;
    bool IsLobby = false;

    public async Task MainLoop()
    {
        Task input  = Task.Run(() => InputLoop()); // reads user inputs
        Task output = OutputLoop(); // reads inbound messages   
        Task ClientTask = Task.Run(() => C.Handler()); // 
        if(IsLobby){
            Task lobbyTask = Task.Run(() => N.Handler());
            await Task.WhenAll(input, output, ClientTask, lobbyTask);
            // runs lobby and all other tasks
        } 
        else{
            await Task.WhenAll(input, output, ClientTask);
            // doesnt run lobby but does run other tasks
        }
    }

    async Task InputLoop()
    {
        string? line;
        while ((line = Console.ReadLine()) != null)
        {
            Config(line);
            if (line == "/quit") { C.cts.Cancel(); return; }
            if (line.Length == 0) continue;
            C.SendData(line, 6, 0);
        }
    }

    async Task OutputLoop()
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

    void Config(string inp){
        // reads commands
        inp = inp.ToLower();
        if(inp.Contains("/ip")){
            IPEndPoint IP = IPEncoder.DecodeAddr(code);
            Console.WriteLine($"your address is {IP.Address}");
            Console.WriteLine($"your port is {IP.Port}");
            Console.WriteLine($"your code is {code}");
        }
        if(inp.Contains("/join")){
            
        }
        if(inp.Contains("leave")){
            
        }
        // if(inp.Contains("/")){
            
        // }
    }
}