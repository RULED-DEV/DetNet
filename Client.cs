using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

public class NetClient : NetObject{

    // networking info
    public NetClient(string Code){
        // initialises Client variables
        ID.code = Code;
        // gets users IP and encodes it
        udp = new UdpClient(IPEncoder.DecodeAddr(Code)); // makes new client based off Client Code
    }
    
    public void JoinLobby(string code, string pass){
        Sec = new NetSec(pass,code); // creates Sec based on password
        // if the password is correct we will be able to decrypt/send info
        
        LobbyCode = code;
        Clients = new List<ClientInfo>();
        
        ClientInfo C = new ClientInfo();
        C.ID = LobbyID;
        C.code = LobbyCode;
        C.Addr = IPEncoder.DecodeAddr(LobbyCode);
        Clients.Add(C); // adds lobby as a client so we can correctly send data
        
        MessageList.Add(SendData(ID.code,Connect,LobbyID));
        // begins process of connecting to the lobby
        Console.WriteLine("joining lobby");
    }

    public void LeaveLobby(){
        LobbyCode = "";

        MessageData M = SendData(ID.ID,Disconnect,LobbyID);
        ID.DisconnectID = M.MessageID;
        MessageList.Add(M);
        // sends disconnect message and tracks it via DisconnectID
        Console.WriteLine("leaving the lobby");
    }

    public override void RecieveManager(MessageData M){
        if(M.type == Disconnect){
            // client remove disconnected user
            ClientInfo C = Clients.Find(p => p.ID == M.Message[0]);
            Console.WriteLine($"disconnection of client {C.ID} confirmed by {ID.ID}");
            Clients.Remove(C);
        }
        if(M.type == Connect){
            // clients dont do anything with connect messages for now
        }
        else{
            Inbound.Add(M);
        }
    }

    public override void DisconnectManager(){
        if(ID.DisconnectID != 0){
            // client is disconnecting

            // find MessageData with the Disconnect's ID
            MessageData M = null;
            try{
                M = MessageList.Find(p => p.MessageID == ID.DisconnectID);
            }
            catch(NullReferenceException){}

            if(M == null){
                // DisconnectID's tracked message is gone, we can safely disconnect

                Recieved = new List<MessageData>();
                Inbound = new List<MessageData>();
                MessageList = new List<MessageData>();
                Clients = new List<ClientInfo>();
                string code = ID.code;
                ID = new ClientInfo();
                ID.code = code;
                Console.WriteLine($"you have left the lobby");
                // ID, client and MessageData lists are reset
                ID.DisconnectID = 0;
                // resets so it doesnt loop
            }
        }
    }

    public override void LobbResponseCommands(MessageData M){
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
}