using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

public class NetClient : NetObject{

    // networking info
    public string ClientCode = ""; // Client code, used for networking to the Client (is passed to Lobby)
    string LobbyCode = ""; // Lobby code, used to send data to the Lobby

    public IPEndPoint IP; // points to lobby

    public NetClient(string LobbCode,string ClieCode){
        // initialises Client variables
        ClientCode = ClieCode;
        // gets users IP and encodes it
        udp = new UdpClient(IPEncoder.DecodeAddr(ClieCode)); // makes new client based off ClientCode
        JoinLobby(LobbCode);
    }

    public void JoinLobby(string code){
        LobbyCode = code;
        SendData(ClientCode,Connect,LobbyID);
        // begins process of connecting to the lobby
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
                ID = BitConverter.GetBytes((ushort)int.Parse(IDs[0]))[0];

                for(int I = 1; I < IDs.Length; I++){
                    ClientInfo C = new ClientInfo();
                    C.ID = BitConverter.GetBytes(int.Parse(IDs[I]))[0]; // extracts ID from IDs
                    C.code = LobbyCode;
                    C.Addr = IPEncoder.DecodeAddr(LobbyCode);
                    Clients.Add(C); // for the client each client is just the lobby with the clients ID
                }

                Console.WriteLine($"you have joined as user {ID}");
                foreach(ClientInfo C in Clients){
                    Console.WriteLine($"this lobby also contains user {C.ID}");
                }
                // LobbResponse always contains ID data
                Recieved.Remove(rec[i]);
            }
            // change for switch case
        }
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