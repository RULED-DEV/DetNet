using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

// client and lobby both share several similarities, the NetObject helps when changes are made to both classes

// make temp list of recieved IDs to better ensure we dont acknowledge a Message twice
// lobby allows users to leave
// lobby ownership can transfer correctly

public abstract class NetObject{

    // dafault Message codes
    public const byte Blank = 0; // no function, used for keepalives and initial connection
    public const byte Ack = 1; // acknowledge prior Message, packets sent with this type need to include the Message ID they acknowledge
    public const byte Disconnect = 2; // Client wishes to leave the Lobby
    public const byte Connect = 3; // client wants to connect to server
    public const byte LobbResponse = 4; // used for when the lobby needs to return player data

    // LobbResponse codes
    public const byte SetID = 1; // sets user ID
    public const byte AddClients = 2; // list of clients to be added

    // list of messages
    public List<MessageData> MessageList = new List<MessageData>(); // list of all outgoing messages
    public List<MessageData> Recieved = new List<MessageData>(); // any commands the Object has to act upon (such as Disconnects or changing host)
    public List<MessageData> Inbound = new List<MessageData>(); // any recieved messages which are not commands for the client

    public long ResendTime = 200;
    public int MaxSends = 150; // max tries for sending data (tries to send about for about 30 seconds);

    public readonly CancellationTokenSource cts = new();
    public UdpClient udp; // points to self, used for routing packets

    // ID info
    public const byte AllSend = 0; // used when a Message is to be sent to every Client on the Lobby
    public const byte LobbyID = 1; // the lobbies ID, used if a Message is intended for the Lobby only
    public ClientInfo ID = new ClientInfo(); // objects ID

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

            DisconnectManager();

            try { await Task.Delay(25, cts.Token); }   // pause briefly so the loop doesn't eat the CPU
            catch (OperationCanceledException) { break; }
        }

        await Recieve;
    }

    void JoinClient(string code){
        // used when recieving a connect request
        ClientInfo client = null;

        try{
            client = Clients.Find(p => p.code == code);
        }
        catch(NullReferenceException){}

        if(client == null){
            Console.WriteLine("user code not found.");
            return;
        }
        else{
            Console.WriteLine($"beginning new client connection");
        }
        byte[] data = [AddClients,..Clients.Select(c => c.ID)];
        MessageList.Add(SendData(data,LobbResponse,client.ID));
        // used to add list of clients (addclients was added first, all other IDs come after)
        data = [SetID,client.ID];
        MessageList.Add(SendData(data,LobbResponse,client.ID));
        // used to set joining clients ID
        
        data = [AddClients,client.ID];
        Recieved.Add(SendData(data,LobbResponse,AllSend));
        // adds joining cline to other clients Clients list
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
                MessageData D = null;
                try{
                    D = MessageList.Find(p => p.MessageID == M.Message[0]); 
                    // the packet content is the acknowledged packet ID
                }
                catch(NullReferenceException){}
                if(D != null){
                    // we found a message
                    MessageList.Remove(D); // removes Message after it has been acknowledged
                    Console.WriteLine($"client Message {M.Message[0]} acknowledged");
                }
                // sends a response packet back to Ack the Ack
                if(M.Message[1] == 0){
                    // message should be responded to
                    ClientInfo C = null;
                    try{
                        C = Clients.Find(p => p.ID == M.SenderID); 
                        // the packet content is the acknowledged packet ID
                    }
                    catch(NullReferenceException){}

                    if(C != null){
                        D = ResponsePacket(M.MessageID,C);
                        D.Message[1] = 1; // denotes packet shouldnt be responded to
                        D.MessageID = AssignNewMessID();
                        SendPacket(D,C); // sends one packet every time it recieves an ACK intended for an ACK
                    }
                    else{
                        Console.WriteLine("user not found");
                    }
                }
                Recieved.Remove(rec[i]);
            }
            else if(M.type == Disconnect){
                if(ID.ID == LobbyID){
                    // lobby functionality for disconnects
                    ClientInfo C = Clients.Find(p => p.ID == M.Message[0]);

                    MessageData D = MessageList.Find(p => 
                        p.Message[0] == M.MessageID && 
                        p.type == Ack &&
                        p.recieverID == C.ID
                    );
                    C.DisconnectID = D.MessageID; // begins tracking the disconnects Ack

                    Console.WriteLine($"client {C.ID} is leaving the lobby");
                }
                else{
                    // clients remove disconnected user
                    ClientInfo C = Clients.Find(p => p.ID == M.Message[0]);
                    Console.WriteLine($"disconnection of client {C.ID} confirmed by {ID.ID}");
                    Clients.Remove(C);
                    Recieved.Remove(rec[i]);
                }
                Recieved.Remove(rec[i]);
            }
            else if(M.type == Connect){
                string code = Encoding.UTF8.GetString(M.Message);
                JoinClient(code); // client wants to join, opens Join process
                Recieved.Remove(rec[i]);
            }
            else if(M.type == LobbResponse){
                LobbResponseCommands(M);
                
                Recieved.Remove(rec[i]);
            }
            else{
                // non-special messages
                if(ID.ID == LobbyID){
                    // the lobby passes these messages along
                    if(M.recieverID == AllSend){
                        // passes Message to all users excluding the lobby
                        foreach(ClientInfo C in Clients){
                            if(C.ID != ID.ID && C.ID != M.SenderID){
                                MessageList.Add(SendData(M.Message,M.type,C.ID));
                            }
                        }
                    }
                    else{
                        // passes it to a specific user
                        MessageList.Add(SendData(M.Message,M.type,M.recieverID));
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
            byte[] buffer = r.Buffer;
            
            if(buffer[0] == Blank) continue; // skips blanks

            // security checks for data go here

            MessageData M = new MessageData();
            M.type = buffer[0];
            M.MessageID = buffer[1];
            M.SenderID = buffer[2];
            M.recieverID = buffer[3];
            M.Message = buffer[4..];
            // inbound packet is deconstructed into original data

            List<MessageData> MDList = MessageList.FindAll(p => p.type == Ack);
            // pulls all Ack messages
            MDList = MDList.FindAll(p => p.recieverID == M.SenderID);
            // trims list down to messages sent by this user
            MessageData D = null;
            try{
                D = MDList.Find(p => p.Message[0] == M.Message[0]);
                // checks to see if we have an ACK for the recieved message
                if(D == null){
                    D = Recieved.Find(p => p.MessageID == M.MessageID);
                    // checks to see if we have already recieved the message and havent processed it
                }
            }
            catch(NullReferenceException){}

            if(D != null){
                // matches message, duplicates dont get added
                
                if(M.type == Ack) Recieved.Add(M); // Acks always go through
                else Console.WriteLine($"duplicate message {M.MessageID} of type {M.type} recieved from {M.SenderID}");
                continue;
            }
            
            Recieved.Add(M);
            if(M.type != Ack){
                ClientInfo? C = null;
                try{
                    if(M.type != Connect){
                        C = Clients.Find(p => p.ID == M.SenderID);
                    }
                    else{
                        C = Clients.Find(p => p.code == Encoding.UTF8.GetString(M.Message));
                    }
                }
                catch(NullReferenceException){}
                    
                M = ResponsePacket(M.MessageID, C);
                MessageList.Add(M); // adds response
            }
        }
    }

    public async Task SendManager(){
        // handles sending messages from the MessageList
        for(int i = 0; i < MessageList.Count; i++){
            // goes through each Message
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
                await SendPacket(M,C);

                M.LastSent = Environment.TickCount64;
                M.tries ++;
                // updates Message
            }
            if(M.tries > MaxSends){
                // connection issue, need to try and reconnect
            }
        }
    }

    public MessageData SendData<T>(T data, byte type = Blank, byte recipient = AllSend){ 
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
        M.SenderID = ID.ID;
        M.recieverID = recipient;

        return M;
    }

    public async Task SendPacket(MessageData data, ClientInfo reciever){ // sends one instance of a message to a client
        // type, ID, sender, reciever, content
        byte[] packet = [data.type,data.MessageID,data.SenderID,data.recieverID, .. data.Message];
        // builds packet

        try{
            await udp.SendAsync(packet, packet.Length, reciever.Addr);
            // sends data to reciever
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    public MessageData ResponsePacket(byte PackID, ClientInfo C){

        if(C == null){Console.WriteLine("error, no client info passed."); return null;}
        // if C fails to initialise or isnt passed we should quit out

        // creates a response packet and sends it
        MessageData M = new MessageData();
        M.type = Ack;
        byte[] b = new byte[2];
        b[0] = PackID;
        b[1] = 0; // not partial response
        M.Message = b;
        M.MessageID = AssignNewMessID();
        M.recieverID = C.ID;
        M.SenderID = ID.ID;
        M.FullSend = false;

        Console.WriteLine($"{ID.ID} is responding to {C.ID}'s Message");

        return M;
    }

    public void LobbResponseCommands(MessageData M){
        // used to handle lobby commands
        if(M.Message[0] == SetID){
            // lobby is setting our ID
            ID.ID = M.Message[1];
            Console.WriteLine($"you have joined as user {ID.ID}");
            
            foreach(MessageData D in MessageList){
                D.SenderID = ID.ID;
                // as we have an updated ID, we need to update all prior outbound messages to be correct
            }

            Clients.RemoveAll(c => c.ID == ID.ID);
        }
        else if(M.Message[0] == AddClients){
            for(int i = 1; i < M.Message.Length; i++){
                if(M.Message[i] == ID.ID || Clients.Any(p => p.ID == M.Message[i])) continue; 
                // skips duplicates

                Clients.Add(new ClientInfo{
                    ID = M.Message[i], // sets ID
                    code = LobbyCode,
                    Addr = IPEncoder.DecodeAddr(LobbyCode),
                }); // for the client each client is just the lobby with the clients ID
            }
        }
    }

    public void DisconnectManager(){
        for(int i = 0; i < Clients.Count + 1; i++){

            ClientInfo? C = null;
            if(i == Clients.Count || ID.ID != LobbyID)C = ID; // clients dont need to check everyone
            else{C = Clients[i];} // lobbies need to check everyone
            // checks everyone including self

            if(C.DisconnectID != 0){
                // user is disconnecting
                Console.WriteLine("a");
                // find MessageData with the Disconnect's ID
                MessageData M = null;
                try{
                    M = MessageList.Find(p => p.MessageID == C.DisconnectID);
                }
                catch(NullReferenceException){}

                if(M == null){
                    // DisconnectID's tracked message is gone, we can safely disconnect
                    if(ID.ID == LobbyID){
                        MessageList.RemoveAll(p => p.recieverID == C.ID);
                        Inbound.RemoveAll(p => p.SenderID == C.ID);
                        Recieved.RemoveAll(p => p.SenderID == C.ID);
                        // remove all outgoing messages to client

                        // foreach(ClientInfo L in Clients){
                        //     if(L.ID != C.ID && L.ID != ID.ID){
                        //         // isnt us or disconnecting user
                        //         // MessageList.Add(SendData(C.ID,Disconnect,L.ID));
                        //         // we need to make newly joined clients be shared among the already joined clients
                        //     }
                        // } // not needed apparantly, keeping it here just in case it can help down the line

                        // send disconnect messages to all other clients
                        Console.WriteLine($"{C.ID} has left the lobby");
                        // remove client
                        Clients.Remove(C);
                    }
                    else{
                        Recieved = new List<MessageData>();
                        Inbound = new List<MessageData>();
                        MessageList = new List<MessageData>();
                        Clients = new List<ClientInfo>();
                        string code = ID.code;
                        ID = new ClientInfo();
                        ID.code = code;
                        Console.WriteLine($"you have left the lobby");
                        // ID, client and MessageData lists are reset
                    }
                    C.DisconnectID = 0;
                    // resets so it doesnt loop
                }
            }
        }
        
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