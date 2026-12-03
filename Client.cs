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
    public byte? PID = null; // players ID, used to identify the Client
    public string? ClientCode = null; // Client code, used for networking to the Client (is passed to Lobby)
    string? LobbyCode = null; // Lobby code, used to send data to the Lobby
    List<byte> PlayerIDs = new List<byte>(); // list of other Client IDs, used to dictate who recieves messages

    readonly UdpClient udp;
    readonly public IPEndPoint IP;

    public double ResendTime = 0.02;
    public int MaxSends = 1500; // max tries for sending data (tries to send about for about 30 seconds);

    public NetClient(UdpClient upd, string code){
        // initialises Client variables
        LobbyCode = code;
        IPEndPoint? userIP = await IPGetter.getPubIP(udp);
        ClientCode = IPEncoder.EncodeAddr(userIP);
        // gets users IP and encodes it
        
        this.udp = udp;
        this.IP = IPEncoder.DecodeAddr(LobbyCode);
        // LobbyCode is used to get an endpoint which leads to the lobby
        
        // connection message to lobby is added to MessageList
        SendData(ClientCode, Connect, (byte)1); // ID 1 is the lobby ID
    }

    public async Task ClientHandler(){
        // main loop, handles sending messages from MessageList and recieving messages from Lobby

        DisableConnReset();
        // prevents windows error

        using var cts = new CancellationTokenSource();
        Task receiver = RecieveLoop(cts.Token);
        // recieves inbound data

        RecieveManager();
        // manages the Recieved List

        await SendManager();
        // sends messages in MessageList

        if(PlayerIDs.Count > 0){
            // we are connected to a lobby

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

            MessageData M = MemoryMarshal.Read<MessageData>(r.buffer);
            Recieved.Add(M);
            // adds inbound message data to Recieved to be acted upon later
        }
    }

    RecieveManager(){
        foreach(MessageData D in Recieved){
            // acts on recieved data
        }
    }

    public async Task SendManager(){
        // handles sending messages from the MessageList
        foreach(MessageData M in MessageList){
            // goes through each message
            
            // any security nonsense goes here
            if(M.fullSend || M.tries == 0){ // only fullsend packets resend, if tries is 0 we havent sent yet
                if(Environment.TickCount64 - M.LastSent >= ResendTime || M.tries == 0){ // after packet has waited we send

                    // type, ID, sender, reciever, content
                    byte[] packet = [.. M.type, .. M.MessageID, .. M.SenderID, .. M.recieverID, M.Message];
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
            }
            if(M.tries > MaxSends){
                // connection issue, need to try and reconnect
            }
        }
    }

    public void SendData(var data, byte type, byte recipient){ 
        // purpose : adds a new Message to the MessageList with data/recipients/type
        
        // detect var data type
        byte[] ContentBytes;
        if(data is string || data is char){ // for text
            ContentBytes = Encoding.UTF8.GetBytes(data);
        }
        else if(data is int || data is float || data is bool || data is double || data is long){ // for numbers
            ContentBytes = BitConverter.GetBytes(data);
        }
        else if(data.IsClass){ // for classes/objects
            ContentBytes = JsonSerializer.SerializeToUtf8Bytes(data);
        }
        else if(data.IsValueType && !type.IsEnum){ // for structs
            ContentBytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref data, 1)).ToArray();
        }
        else{
            // in case an unsupported data type is passed
            Console.WriteLine("data type not supported");
            return;
        }
        // data is now an array of bytes

        MessageData M = new MessageData(
            Message = ContentBytes;
            type = type;

            FullSend = true;
            LastSent = Environment.TickCount64;
            tries = 0;

            MessageID = AssignNewMessID();
            SenderID = PID;
            recieverID = recipient;
        );

        MessageList.Add();
    }

    byte AssignNewMessID(){
        byte ID = 1;
        for(int i = 0; i < MessageList.Count; i++){
            if(MessageList[i].MessageID == ID){
                ID = MessageList[i].MessageID + 1;
            }
        }
        // goes through all sent messages, ensures no 2 IDs are the same

        // additional check so byte doesnt overflow would be good
        return byte;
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
        try{
            while (!ct.IsCancellationRequested){
                await Task.Delay(TimeSpan.FromSeconds(15), ct);
                await Send(KeepAlive);
                // sends a packet every 15 seconds to keep us alive
            }
        }
        catch (OperationCanceledException) { }
    }

    // Functions : 
    // a send funtion that makes a message and adds it to the MessageList
    // a recieve handling function that resolves the MessageList
    // the program will pull from and manage the Recieved list

}