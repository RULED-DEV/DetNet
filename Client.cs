using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

public class NetClient : NetObject{

    // networking info
    public string ClientCode = ""; // Client code, used for networking to the Client (is passed to Lobby)

    public NetClient(string Code){
        // initialises Client variables
        ClientCode = Code;
        // gets users IP and encodes it
        udp = new UdpClient(IPEncoder.DecodeAddr(Code)); // makes new client based off ClientCode
    }

    public void JoinLobby(string code){
        LobbyCode = code;
        
        ClientInfo C = new ClientInfo();
        C.ID = LobbyID;
        C.code = LobbyCode;
        C.Addr = IPEncoder.DecodeAddr(LobbyCode);
        Clients.Add(C); // adds lobby as a client so we can correctly send data
        
        SendData(ClientCode,Connect,LobbyID);
        // begins process of connecting to the lobby
        Console.WriteLine("joining lobby");
    }

    public void LeaveLobby(){ // issue, removing all the users means we cannot send the disconnect message. 
        // also should clear MessageList
        SendData(ID,Disconnect,LobbyID);
        LobbyCode = "";
        Clients = new List<ClientInfo>();
        Console.WriteLine("leaving the lobby");
    }
}