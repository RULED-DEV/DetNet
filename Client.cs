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

    public void JoinLobby(string code){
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
}