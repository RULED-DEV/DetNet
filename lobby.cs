// lobbies manage information between players

// a Lobby will need : 
// lobbies need a set of security information for sending data to each Client

// a Lobby will do : 
// lobbies need to be able to listen for new connecting clients
// lobbies need to be able to add new clients to the Client list
// lobbies need to be able to be able to remove clients from the Lobby
// lobbies need to be able to change the host if they leave
// lobbies need to be able to recieve messages from clients
// lobbies need to be able to verify messages from clients
// lobbies need to be able to pass along messages from a Client to another set of clients
// lobbies need to be able to complete message acknowledgement cycles

// (connect users, disconnect users, recieve/pass along messages)

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

public class NetLobby{

    // Client info
    List<ClientInfo> PIDs = new List<ClientInfo>(); // list of all connected Client IDs and codes

    // Lobby info
    const byte AllSend = 0; // used when a message is to be sent to every Client on the Lobby
    const byte LobbyID = 1; // the lobbies ID, used if a message is intended for the Lobby only
    string? LobbyCode = null; // code for the Lobby, used for networking
    byte? HostID = null; // Client ID for the user hosting the Lobby

    // dafault message codes
    const byte Blank = 1; // no function, used for keepalives and initial connection
    const byte Ack = 2; // acknowledge prior message, packets sent with this type need to include the message ID they acknowledge
    const byte Disconnect = 3; // Client wishes to leave the Lobby
    const byte Connect = 4; // client wants to connect to server
    const byte LobbResponse = 5; // used for when the lobby needs to return player data

    // supplied message codes
    List<byte> MessageCodes = new List<byte>(); // lists all other valid message codes
    
    // list of messages
    List<MessageData> MessageList = new List<MessageData>(); // list of all outgoing messages
    List<MessageData> Recieved = new List<MessageData>(); // any commands the Lobby has to act upon (such as Disconnects or changing host)

    readonly UdpClient udp; // points to self, used for routing packets

    public NetClient HostClient; // so the host can retrieve their client

    public double ResendTime = 0.02;
    public int MaxSends = 1500; // max tries for sending data (tries to send about for about 30 seconds);

    readonly CancellationTokenSource cts = new();

    public NetLobby(string LobbCode){
        // initialises Lobby values
        udp = new UdpClient(IPEncoder.DecodeAddr(LobbCode));
        LobbyCode = LobbCode;
        
        // the port the lobby is hosted on
        int port = IPEncoder.DecodeAddr(LobbCode).Port;
        // IP address to be passed to host for the lobby. as its hosted on the same machine we use Loopback
        string PassLobbIPCode = IPEncoder.EncodeAddr(new IPEndPoint(IPAddress.Loopback, port));
        
        var hostSocket = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        port = ((IPEndPoint)hostSocket.Client.LocalEndPoint!).Port;
        // opens new port for lobby

        // IP address to be passed to host for their client. opens new address for host
        IPEndPoint IP = new IPEndPoint(IPAddress.Loopback, port);
        string PassHostIPCode = IPEncoder.EncodeAddr(IP);

        HostClient = new NetClient(PassLobbIPCode,PassHostIPCode);

        StartListening(PassHostIPCode);
        // prepares slot for host, starts listening
    }

    public void StartListening(string code){
        // used to prepare for an inbound client, gives them a prospective ID and starts listening for them
        ClientInfo host = new ClientInfo();
        host.ID = NewClientID(); // assign ID
        host.code = code; // code pointing to host
        host.Addr = IPEncoder.DecodeAddr(code); // used to navigate to host

        // adds host to PIDs
        PIDs.Add(host);

        // function needed to assign user as host

        SendData(LobbyCode,Connect,host.ID);
        // lobby sends a connect request
    }

    void JoinClient(string code){
        // used when recieving a connect request
        ClientInfo client = new ClientInfo();
        string cont = "";
        foreach(ClientInfo C in PIDs){
            if(C.code == code){
                client = C;
            }
            cont += $"|{Convert.ToInt32(C.ID)}";
        }
        // grabs the client info for the connected user

        if(client == null){
            Console.WriteLine("user code not found.");
            return;
        }
        else{
            Console.WriteLine($"beginning new client connection");
        }

        // send client ID and list of IDs
        string message = Convert.ToInt32(client.ID.ToString()) + cont;
        SendData(message,LobbResponse,client.ID);
    }

    public async Task LobbyHandler(){
        // main loop, handles sending messages from MessageList and recieving messages from Lobby
        
        DisableConnReset();
        // prevents windows error

        Task Recieve = ReceiveLoop(cts.Token);
        // recieves inbound data

        while (!cts.IsCancellationRequested){
            RecieveManager();
            // acts on recieved messages

            await SendManager();
            // sends messages in MessageList

            try { await Task.Delay(25, cts.Token); }   // pause briefly so the loop doesn't eat the CPU
            catch (OperationCanceledException) { break; }
        }

        await Recieve;
    }

    void RecieveManager(){
        List<MessageData> rec = new List<MessageData>(Recieved);
        for(int i = 0; i < rec.Count; i++){
            MessageData M = rec[i];
            if(M.type == Ack){ // fix acknowledge, out of range error thrown
                MessageData m = new MessageData();
                foreach(MessageData D in MessageList){if(D.MessageID == M.Message[0])m = D;}
                MessageList.Remove(m); // removes Message after it has been acknowledged
                Console.WriteLine($"message {M.Message[0]} acknowledged");
                Recieved.Remove(rec[i]);
            }
            if(M.type == Connect){
                string code = Encoding.UTF8.GetString(M.Message);
                JoinClient(code); // client wants to join, opens Join process
                Recieved.Remove(rec[i]);
            }
        }
    }

    public async Task ReceiveLoop(CancellationToken ct){
        while (!ct.IsCancellationRequested){
            // while not cancelled
            UdpReceiveResult r;
            try
            {
                r = await udp.ReceiveAsync(ct);
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; }
            // try to recieve any inbound UDP data

            // security checks for data go here

            byte[] buffer = r.Buffer;

            MessageData M = new MessageData();
            M.type = buffer[0];
            M.MessageID = buffer[1];
            M.SenderID = buffer[2];
            M.recieverID = buffer[3];
            M.Message = buffer[4..];
            // inbound packet is deconstructed into original data

            Console.WriteLine($"recieved {M.type}");
            
            Recieved.Add(M);
            // adds inbound message data to Recieved to be acted upon later
            if(M.type != Ack){
                if(M.type == Connect){
                    ResponsePacket(M.MessageID,M.Message);
                    // ID of 0 means user hasnt been assigned, search by code instead (only happens for connect whose message is code)
                }
                else{
                    ResponsePacket(M.MessageID,new byte[0]);
                }
            }
        }
    }

    public async Task SendManager(){
        // handles sending messages from the MessageList
        for(int i = 0; i < MessageList.Count; i++){
            // goes through each message
            MessageData M = MessageList[i];
            
            // any security nonsense goes here
            if(Environment.TickCount64 - M.LastSent >= ResendTime || M.tries == 0){ // after packet has waited we send

                // type, ID, sender, reciever, content
                byte[] packet = [M.type,M.MessageID,M.SenderID,M.recieverID, .. M.Message];
                // builds packet

                ClientInfo C = PIDs.Find(p => p.ID == M.recieverID);
                // pulls client info of the reciever
                    
                try{
                    await udp.SendAsync(packet, packet.Length, C.Addr);
                    // sends data to Lobby
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
                M.LastSent = Environment.TickCount64;
                M.tries ++;
                // updates Message
            }
            if(M.tries > MaxSends){
                // connection issue, need to try and reconnect
            }
        }
    }

    public void SendData(string data, byte type, byte recipient){ 
        // purpose : adds a new Message to the MessageList with data/recipients/type
        
        // detect var data type
        byte[] ContentBytes;
        if(data is string || data is char){ // for text
            ContentBytes = Encoding.UTF8.GetBytes(data);
        }
        // else if(data is int || data is float || data is bool || data is double || data is long){ // for numbers
        //     ContentBytes = BitConverter.GetBytes(data);
        // }
        // else if(data.IsClass){ // for classes/objects
        //     ContentBytes = JsonSerializer.SerializeToUtf8Bytes(data);
        // }
        // else if(data.IsValueType && !type.IsEnum){ // for structs
        //     ContentBytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref data, 1)).ToArray();
        // }
        else{
            // in case an unsupported data type is passed
            Console.WriteLine("data type not supported");
            return;
        }
        // data is now an array of bytes

        MessageData M = new MessageData();
        M.Message = ContentBytes;
        M.type = type;

        M.FullSend = true;
        M.LastSent = Environment.TickCount64;
        M.tries = 0;

        M.MessageID = AssignNewMessID();
        M.SenderID = LobbyID;
        M.recieverID = recipient;


        MessageList.Add(M);
    }

    async Task ResponsePacket(byte ID, byte[] code){
        // creates a response packet and sends it
        MessageData M = new MessageData();
        M.type = Ack;
        byte[] b = new byte[1];
        b[0] = ID;
        M.Message = b;
        M.MessageID = AssignNewMessID();
        M.recieverID = 0;
        M.SenderID = LobbyID;
        M.FullSend = false;

        // we also send the packet from here as response packets should only send in response to recieving the data
        byte[] packet = [M.type,M.MessageID,M.SenderID,M.recieverID, .. M.Message];
        // builds packet
        

        ClientInfo C = null;
        if(code.Length == 0){
            C = PIDs.Find(p => p.ID == M.recieverID);
            // uses ID
        }
        else{
            C = PIDs.Find(p => p.code == Encoding.UTF8.GetString(code)); // FIX
            // uses code if code is passed
        }
        // pulls client info of the reciever
        
        
        try{
            await udp.SendAsync(packet, packet.Length, C.Addr);
            // sends data to Lobby
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    byte AssignNewMessID(){
        byte ID = 1;
        for(int i = 0; i < MessageList.Count; i++){
            if(MessageList[i].MessageID == ID){
                ID = MessageList[i].MessageID;
                ID ++;
            }
        }
        // goes through all sent messages, ensures no 2 IDs are the same

        // additional check so byte doesnt overflow would be good
        return ID;
    }

    byte NewClientID(){
        byte ID = 2; // IDs start at 2 going up
        for(int i = 0; i < PIDs.Count; i++){
            if(PIDs[i].ID == ID){
                ID = PIDs[i].ID;
                ID ++;
            }
        }
        // goes through all users and ensure no 2 IDs are the same

        // additional check so byte doesnt overflow would be good
        return ID;
    }

    void DisableConnReset(){
        if (!OperatingSystem.IsWindows()) return;
        try{
            const int SIO_UDP_CONNRESET = -1744830452; // 0x9800000C
            udp.Client.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0 }, null);
        }
        catch { }
    }
}