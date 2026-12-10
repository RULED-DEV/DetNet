// clients are our players/users

// things clients will need : 
// clients need a Lobby passcode so the Lobby can verify the inbound messages are valid
// clients need a Client passcode so they know when data is coming from the Lobby

// things a Client will do : 
// clients need to be able to compose messages with a recipient ID('s), message code, content and security information
// clients need to be able to send messages to the Lobby
// clients need to be able to wait for the lobbies response, and send a new message if one doesnt come in time
// clients need to be able to finish a message/acknowledgement cycle once final confirmation comes from the Lobby
// clients need to be able to recieve information from other users
// clients need to be able to parse information from recieved messages
// clients need to be able to verify recieved messages as genuine

// (send messages, recieve messages, verify messages, message acknoledgement cycle)

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

public class NetClient{

    // dafault message codes
    const byte Blank = 1; // no function, used for keepalives and initial connection
    const byte Ack = 2; // acknowledge prior message, packets sent with this type need to include the message ID they acknowledge
    const byte Disconnect = 3; // Client wishes to leave the Lobby
    const byte Connect = 4; // client wants to connect to server
    const byte LobbResponse = 5; // used for when the lobby needs to return player data

    // supplied message codes
    List<byte> MessageCodes = new List<byte>(); // lists all other valid message codes

    // list of messages
    List<MessageData> MessageList = new List<MessageData>(); // list of messages being sent/acknowledged
    public List<MessageData> Recieved = new List<MessageData>(); // list of recieved messages that are to be acted upon

    // networking info
    public byte PID = 0; // players ID, used to identify the Client
    public string ClientCode = ""; // Client code, used for networking to the Client (is passed to Lobby)
    string LobbyCode = ""; // Lobby code, used to send data to the Lobby
    List<byte> PlayerIDs = new List<byte>(); // list of other Client IDs, used to dictate who recieves messages

    UdpClient udp; // has our IP address, used to route packets
    public IPEndPoint IP; // points to lobby

    public double ResendTime = 0.02;
    public int MaxSends = 1500; // max tries for sending data (tries to send about for about 30 seconds)

    readonly CancellationTokenSource cts = new();

    public NetClient(string LobbCode,string ClieCode){
        // initialises Client variables
        ClientCode = ClieCode;
        // gets users IP and encodes it
        udp = new UdpClient(IPEncoder.DecodeAddr(ClieCode)); // makes new client based off ClientCode
        JoinLobby(LobbCode);
    }

    public void JoinLobby(string code){
        LobbyCode = code;
        this.IP = IPEncoder.DecodeAddr(code);
        // LobbyCode is used to get an endpoint which leads to the lobby
        SendData(ClientCode,Connect,1);
        // begins process of connecting to the lobby
    }

    public async Task ClientHandler(){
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
            
            Console.WriteLine($"client recieved {M.type}");

            if(M.type != Ack){
                // sends acknowledgement packet
                await ResponsePacket(M.MessageID);
            }
        }
    }

    void RecieveManager(){
        List<MessageData> rec = new List<MessageData>(Recieved);
        for(int i = 0; i < rec.Count; i++){
            MessageData M = rec[i];
            if(M.type == Ack){
                MessageData D = MessageList.Find(p => p.MessageID == M.Message[0]); // the packet content is the acknowledged packet ID
                MessageList.Remove(D); // removes Message after it has been acknowledged
                Console.WriteLine($"client message {M.Message[0]} acknowledged");
                Recieved.Remove(rec[i]);
            }
            if(M.type == LobbResponse){
                string[] IDs = Encoding.UTF8.GetString(M.Message).Split("|");
                PID = BitConverter.GetBytes((ushort)int.Parse(IDs[0]))[0];

                for(int I = 1; I < IDs.Length; I++){
                    PlayerIDs.Add(BitConverter.GetBytes(int.Parse(IDs[I]))[0]);
                }
                Console.WriteLine($"you have joined as user {PID}");
                foreach(byte P in PlayerIDs){
                    Console.WriteLine($"this lobby also contains user {P}");
                }
                // LobbResponse always contains PID data
                Recieved.Remove(rec[i]);
            }

            // change for switch case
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
                    
                try{
                    await udp.SendAsync(packet, packet.Length, IP);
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
        M.SenderID = PID;
        M.recieverID = recipient;


        MessageList.Add(M);
    }

    async Task ResponsePacket(byte content){
        // creates a response packet and sends it
        MessageData M = new MessageData();
        M.type = Ack;
        byte[] b = new byte[1];
        b[0] = content;
        M.Message = b;
        M.MessageID = AssignNewMessID();
        M.recieverID = M.SenderID;
        M.SenderID = PID;
        M.FullSend = false;

        // we also send the packet from here as response packets should only send in response to recieving the data
        byte[] packet = [M.type,M.MessageID,M.SenderID,M.recieverID, .. M.Message];
        // builds packet
        try{
            await udp.SendAsync(packet, packet.Length, IP);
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

    void DisableConnReset(){
        if (!OperatingSystem.IsWindows()) return;
        try{
            const int SIO_UDP_CONNRESET = -1744830452; // 0x9800000C
            udp.Client.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0 }, null);
        }
        catch { }
    }

    async Task KeepAliveLoop(CancellationToken ct){

    }

    // Functions : 
    // a send funtion that makes a message and adds it to the MessageList
    // a recieve handling function that resolves the MessageList
    // the program will pull from and manage the Recieved list

}