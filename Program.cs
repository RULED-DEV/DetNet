using System.Net;
using System.Net.Sockets;

UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Any,0));
// creates UDP client with a local port and local address
Console.WriteLine("1: local");
Console.WriteLine("2: over network");
string choice1 = Console.ReadLine();
string ClientCode = "";
if(choice1 == "2"){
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
string choice2 = Console.ReadLine();

NetLobby? N = null;
NetClient? C = null;

if(choice2 == "1"){
    string pass = "aaa";
    Console.WriteLine("please input the password : ");
    pass = Console.ReadLine();
    N =  new NetLobby(ClientCode,pass);
    C = N.HostClient;
}
if(choice2 == "2"){
    C = new NetClient(ClientCode);
}

ChatRoom Chat = new ChatRoom(C,ClientCode,N);
if(choice1 == "1"){Chat.IsLocal = true;}
await Chat.MainLoop();

public class ChatRoom{

    string ChatCode;
    NetLobby? N = null;
    NetClient? C = null;
    bool IsLobby = false;
    public bool IsLocal = false;

    public ChatRoom(NetClient client, string InpCode, NetLobby lobby = null){
        C = client;
        N = lobby;
        if(N != null){IsLobby = true;}
        ChatCode = InpCode;
    }

    public async Task MainLoop(){
        Config("/ip"); // prints networking info like ChatCode  
        if(C.LobbyCode == ""){
            // we have not joined a lobby (I.E we are a new user)
            Join();
        }
        await TASK();
    }

    async Task TASK(){
        // handles all the tasks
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
            if(Config(line)){continue;}
            C.MessageList.Add(C.SendData(line, 6, 0));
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

    public bool Config(string inp){
        // reads commands
        inp = inp.ToLower();
        if(inp.Contains("/ip")){
            IPEndPoint IP = IPEncoder.DecodeAddr(ChatCode);
            Console.WriteLine($"your address is {IP.Address}");
            Console.WriteLine($"your port is {IP.Port}");
            Console.WriteLine($"your code is {ChatCode}");
        }
        else if(inp.Contains("/join")){
            Join();
        }
        else if(inp.Contains("/leave")){
            C.LeaveLobby();
        }
        else{
            return false; // if we reach here then its a regular Message
        }
        // if(inp.Contains("/")){
            
        // }
        return true; // if we reach here then a command was inputted
    }

    void Join(){
        if(IsLocal){Console.WriteLine("input the code : 9rqqlq-");}
        else{
            Console.WriteLine("input the code : ");
        }
        
        string code = Console.ReadLine();
        if(IsLocal){code = "9rqqlq" + code;}
        if(code.Length != 10){
            Console.WriteLine("code of invalid length");
            return;
        }

        if(IsLobby){
            N.StartListening(code);
        }
        else{
            string pass = "aaa";
            Console.WriteLine("please input the password : ");
            pass = Console.ReadLine();
            // clients need password passed through on join

            C.JoinLobby(code,pass);
        }
    }
}