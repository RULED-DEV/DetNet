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

    // packet sending logic variables
    public long ResendTime = 200;
    public int MaxSends = 150; // max tries for sending data (tries to send about for about 30 seconds);

    readonly object IDLock = new(); // used to make AssignNewMessID threadsafe
    ushort LastUsedID = 1;

    // used to actually route packets
    public readonly CancellationTokenSource cts = new();
    public UdpClient udp;

    // ID info
    public const byte AllSend = 0; // used when a Message is to be sent to every Client on the Lobby
    public const byte LobbyID = 1; // the lobbies ID, used if a Message is intended for the Lobby only
    public ClientInfo ID = new ClientInfo(); // objects ID

    public string LobbyCode = ""; // Lobby code, used to send data to the Lobby
    
    // Client info
    public List<ClientInfo> Clients = new List<ClientInfo>(); // list of all connected Client IDs and codes

    // security
    public NetSec Sec;

    public async Task Handler(){
        // main loop, handles sending messages from MessageList and recieving messages from Lobby
        
        DisableConnReset();
        // prevents windows error

        Task Recieve = ReceiveLoop(cts.Token);
        // recieves inbound data

        while (!cts.IsCancellationRequested){
            GenRecieveManager();
            // acts on recieved messages

            await SendManager();
            // sends messages in MessageList

            DisconnectManager();

            try { await Task.Delay(25, cts.Token); }   // pause briefly so the loop doesn't eat the CPU
            catch (OperationCanceledException) { break; }
        }

        await Recieve;
    }

    public void GenRecieveManager(){
        // Ack, Lobbresponse and Blank packets are handled the same across all NetObjects
        for(int i = 0; i < Recieved.Count; i++){
            MessageData M = Recieved[0];
            if(M.MessageID == 0){
                Console.WriteLine($"invalid message ID from {M.SenderID}");
                Recieved.Remove(M);
                M.MessageID = AssignNewMessID();
                Recieved.Add(M);
                continue; // moves Message to the back of the queue, tries to reassign a valid ID
            } 
            if(M.type == Blank){
                // blank messages do nothing
            }
            else if(M.type == Ack){
                MessageData D = null;
                try{
                    D = MessageList.Find(p => 
                        p.SenderID == M.RecieverID &&
                        p.MessageID == NetSerializer.FromBytes<ushort>(M.Message[0..2])
                    ); 
                    // the packet content is the acknowledged packet's ID
                }
                catch(NullReferenceException){}
                if(D != null){
                    // we found a message
                    MessageList.Remove(D); // removes Message after it has been acknowledged
                    Console.WriteLine($"client Message {M.Message[0]} acknowledged");
                }
                // sends a response packet back to Ack the Ack
                if(M.Message[2] == 0){
                    // message should be responded to
                    ClientInfo C = null;
                    try{
                        C = Clients.Find(p => p.ID == M.SenderID); 
                        // the packet content is the acknowledged packet ID
                    }
                    catch(NullReferenceException){}

                    if(C != null){
                        D = ResponsePacket(M.MessageID,C);
                        D.Message[2] = 1; // denotes packet shouldnt be responded to
                        D.MessageID = AssignNewMessID();
                        SendPacket(D,C); // sends one packet every time it recieves an ACK intended for an ACK
                    }
                    else{
                        Console.WriteLine("user not found");
                    }
                }
            }
            else if(M.type == LobbResponse){
                LobbResponseCommands(M);
            }
            else{
                // specific inheritors handle other packet types differently, 
                // hence we handle them in a function they can ovverride
                RecieveManager(M);
            }
            Recieved.Remove(M);
            // removes message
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

            byte[]? buffer = Sec.DecryptPacket(r.Buffer);
            // decrypts recieved packet

            if(buffer == null) continue; // potentially send fail message back?
            // if it fails decryption we skip it

            if(buffer.Length < 5 || buffer[0] == Blank) continue;
            // if it is too short or blank we skip it

            MessageData M = new MessageData();
            M.type = buffer[0];
            M.MessageID = NetSerializer.FromBytes<ushort>(buffer[1..3]);
            M.SenderID = buffer[3];
            M.RecieverID = buffer[4];
            M.Message = buffer[5..];
            // inbound packet is deconstructed into original data

            List<MessageData> MDList = MessageList.FindAll(p => p.type == Ack);
            // pulls all Ack messages
            MDList = MDList.FindAll(p => p.RecieverID == M.SenderID);
            // trims list down to messages sent by this user
            MessageData D = null;
            try{
                D = MDList.Find(p => 
                    NetSerializer.FromBytes<ushort>(p.Message[0..2])
                     == 
                    NetSerializer.FromBytes<ushort>(M.Message[0..2])
                );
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
                    if(M.type == Connect){
                        C = Clients.Find(p => p.code == Encoding.UTF8.GetString(M.Message));
                    }
                    else{
                        C = Clients.Find(p => p.ID == M.SenderID);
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

                ClientInfo C = new ClientInfo();
                C = Clients.Find(p => p.ID == M.RecieverID);
                if(M.RecieverID == AllSend){C = Clients.Find(p => p.ID == LobbyID);}
                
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

        M.LastSent = Environment.TickCount64;
        M.tries = 0;

        M.MessageID = AssignNewMessID();
        M.SenderID = ID.ID;
        M.RecieverID = recipient;

        return M;
    }

    public async Task SendPacket(MessageData data, ClientInfo reciever){ // sends one instance of a message to a client
        // type, ID, sender, reciever, content
        byte[] packet = [data.type,..NetSerializer.ToBytes(data.MessageID),data.SenderID,data.RecieverID,..data.Message];
        // builds packet

        packet = Sec.EncryptPacket(packet);

        try{
            await udp.SendAsync(packet, packet.Length, reciever.Addr);
            // sends data to reciever
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    public MessageData ResponsePacket(ushort? PackID, ClientInfo C){

        if(C == null){Console.WriteLine("error, no client info passed."); return null;}
        // if C fails to initialise or isnt passed we should quit out

        // creates a response packet and sends it
        MessageData M = new MessageData();
        M.type = Ack;
        M.Message = [..NetSerializer.ToBytes(PackID),(byte)0]; // not partial response
        M.MessageID = AssignNewMessID();
        M.RecieverID = C.ID;
        M.SenderID = ID.ID;

        Console.WriteLine($"{ID.ID} is responding to {C.ID}'s Message");

        return M;
    }

    public virtual void LobbResponseCommands(MessageData M){
        // handled by inheritors just like DisconnectManager
    }

    public virtual void RecieveManager(MessageData M){
        // by default does nothing, is ovverriden by inheriting classes
    }

    public virtual void DisconnectManager(){
        // handled by inheritors just like RecieveManager
    }

    public ushort AssignNewMessID(){
        ushort retID = 0;
        lock(IDLock){
            // we start from the last used ID so that we dont Ack a message that we dont want Acked
            for(ushort i = LastUsedID; i < 65534; i++){ // loops through every valid ID (1-65,535)
                MessageData M = null;
                try{
                    M = MessageList.Find(p => p.MessageID == i); // sees if there is a message to be sent to this user with the same ID
                }
                catch(NullReferenceException){}
                if(M == null){
                    retID = i;

                    LastUsedID = retID;
                    LastUsedID++ ;
                    if(LastUsedID >= 65534) LastUsedID = 1;
                    // updates and loops LastUsedID
                    break;
                }
            }
            return retID;
        }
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