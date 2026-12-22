using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

// client and lobby both share several similarities, the NetObject helps when changes are made to both classes

// make temp list of recieved IDs to better ensure we dont acknowledge a message twice
// lobby allows users to leave
// lobby ownership can transfer correctly

public abstract class NetObject{

    // dafault message codes
    public const byte Blank = 0; // no function, used for keepalives and initial connection
    public const byte Ack = 1; // acknowledge prior message, packets sent with this type need to include the message ID they acknowledge
    public const byte Disconnect = 2; // Client wishes to leave the Lobby
    public const byte Connect = 3; // client wants to connect to server
    public const byte LobbResponse = 4; // used for when the lobby needs to return player data

    // supplied message codes
    public List<byte> MessageCodes = new List<byte>(); // lists all other valid message codes
    
    // list of messages
    public List<MessageData> MessageList = new List<MessageData>(); // list of all outgoing messages
    public List<MessageData> Recieved = new List<MessageData>(); // any commands the Object has to act upon (such as Disconnects or changing host)
    public List<MessageData> Inbound = new List<MessageData>(); // any recieved messages which are not commands for the client

    public long ResendTime = 200;
    public int MaxSends = 150; // max tries for sending data (tries to send about for about 30 seconds);

    public readonly CancellationTokenSource cts = new();
    public UdpClient udp; // points to self, used for routing packets

    // ID info
    public const byte AllSend = 0; // used when a message is to be sent to every Client on the Lobby
    public const byte LobbyID = 1; // the lobbies ID, used if a message is intended for the Lobby only
    public byte ID = 0; // objects ID

    public string LobbyCode = ""; // Lobby code, used to send data to the Lobby
    
    // Client info
    public List<ClientInfo> Clients = new List<ClientInfo>(); // list of all connected Client IDs and codes

    public async Task Handler(){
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

    void JoinClient(string code){
        // used when recieving a connect request
        ClientInfo client = new ClientInfo();
        string cont = "";
        foreach(ClientInfo C in Clients){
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
        SendData(client.ID.ToString() + cont,LobbResponse,client.ID);
    }

    public virtual void RecieveManager(){
        List<MessageData> rec = new List<MessageData>(Recieved);
        for(int i = 0; i < rec.Count; i++){
            MessageData M = rec[i];
            if(M.type == Blank){
                Recieved.Remove(rec[i]);
                // blank messages do nothing
            }
            else if(M.type == Ack){ // fix acknowledge, out of range error thrown
                MessageData D = MessageList.Find(p => p.MessageID == M.Message[0]); // the packet content is the acknowledged packet ID
                MessageList.Remove(D); // removes Message after it has been acknowledged
                Console.WriteLine($"client message {M.Message[0]} acknowledged");
                Recieved.Remove(rec[i]);
            }
            else if(M.type == Disconnect){
                if(ID == LobbyID){
                    // lobby functionality
                    ClientInfo C = Clients.Find(p => p.ID == M.Message[0]);
                    
                    // if(C.ID == HostID){ // to be added
                    //     // move lobby to new host
                    // }
                    
                    Clients.Remove(C);
                    SendData(M.Message,Disconnect,AllSend); // resends disconnect to all connected users
                    Recieved.Remove(rec[i]);
                }
                else{
                    // clients remove disconnected user
                    ClientInfo C = Clients.Find(p => p.ID == M.Message[0]);
                    Clients.Remove(C);
                    Recieved.Remove(rec[i]);
                }
            }
            else if(M.type == Connect){
                string code = Encoding.UTF8.GetString(M.Message);
                JoinClient(code); // client wants to join, opens Join process
                Recieved.Remove(rec[i]);
            }
            else if(M.type == LobbResponse){
                string[] IDs = Encoding.UTF8.GetString(M.Message).Split("|");
                ID = BitConverter.GetBytes((ushort)int.Parse(IDs[0]))[0];

                for(int I = 1; I < IDs.Length; I++){
                    ClientInfo C = new ClientInfo();
                    C.ID = BitConverter.GetBytes(int.Parse(IDs[I]))[0]; // extracts ID from IDs
                    C.code = LobbyCode;
                    C.Addr = IPEncoder.DecodeAddr(LobbyCode);
                    Clients.Add(C); // for the client each client is just the lobby with the clients ID
                }
                
                Console.WriteLine($"you have joined as user {ID}");
                // LobbResponse always contains ID data
                Recieved.Remove(rec[i]);
            }
            else{
                // non-special messages
                if(ID == LobbyID){
                    // the lobby passes these messages along
                    if(M.recieverID == AllSend){
                        // passes message to all users excluding the lobby
                        foreach(ClientInfo C in Clients){
                            if(C.ID != ID && C.ID != M.SenderID){
                                SendData(M.Message,M.type,C.ID);
                            }
                        }
                    }
                    else{
                        // passes it to a specific user
                        SendData(M.Message,M.type,M.recieverID);
                    }
                    Recieved.Remove(rec[i]);
                }
                else{
                    Inbound.Add(M);
                    Recieved.Remove(rec[i]);
                }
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

            Recieved.Add(M);
            // adds inbound message data to Recieved to be acted upon later
            if(M.type != Ack){
                ClientInfo C = new ClientInfo();
                try{
                    if(M.type != Connect){
                        C = Clients.Find(p => p.ID == M.SenderID);
                    }
                    else{
                        C = Clients.Find(p => p.code == Encoding.UTF8.GetString(M.Message));
                    }
                }
                catch(NullReferenceException){}
                
                ResponsePacket(M.MessageID, C);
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
                
                ClientInfo C = new ClientInfo();
                C = Clients.Find(p => p.ID == M.recieverID);
                if(M.recieverID == AllSend){C = Clients.Find(p => p.ID == LobbyID);}
                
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

    public void SendData<T>(T data, byte type = Blank, byte recipient = AllSend){ 
        // purpose : adds a new Message to the MessageList with data/recipients/type
        
        // detect var data type
        byte[] ContentBytes = NetSerializer.ToBytes(data);
        // data is now an array of bytes

        MessageData M = new MessageData();
        M.Message = ContentBytes;
        M.type = type;

        M.FullSend = true;
        M.LastSent = Environment.TickCount64;
        M.tries = 0;

        M.MessageID = AssignNewMessID();
        M.SenderID = ID;
        M.recieverID = recipient;

        MessageList.Add(M);
    }

    public async Task ResponsePacket(byte PackID, ClientInfo C){

        if(C.code == null){Console.WriteLine("error, no client info passed."); return;}
        // if C fails to initialise or isnt passed we should quit out

        // creates a response packet and sends it
        MessageData M = new MessageData();
        M.type = Ack;
        byte[] b = new byte[1];
        b[0] = PackID;
        M.Message = b;
        M.MessageID = AssignNewMessID();
        M.recieverID = 0;
        M.SenderID = ID;
        M.FullSend = false;

        // we also send the packet from here as response packets should only send in response to recieving the data
        byte[] packet = [M.type,M.MessageID,M.SenderID,M.recieverID, .. M.Message];
        // builds packet
        
        Console.WriteLine($"{ID} is responding to {C.ID}'s message");

        try{
            await udp.SendAsync(packet, packet.Length, C.Addr);
            // sends data to Lobby
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }
    
    public byte AssignNewMessID(){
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

    public void DisableConnReset(){
        if (!OperatingSystem.IsWindows()) return;
        try{
            const int SIO_UDP_CONNRESET = -1744830452; // 0x9800000C
            udp.Client.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0 }, null);
        }
        catch { }
    }
}