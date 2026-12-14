using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

public class NetClient : NetObject{

    // networking info
    public string ClientCode = ""; // Client code, used for networking to the Client (is passed to Lobby)

    public IPEndPoint IP; // points to lobby

    public NetClient(string LobbCode,string ClieCode){
        // initialises Client variables
        ClientCode = ClieCode;
        // gets users IP and encodes it
        udp = new UdpClient(IPEncoder.DecodeAddr(ClieCode)); // makes new client based off ClientCode
        JoinLobby(LobbCode);
        ClientInfo C = new ClientInfo();
        C.ID = LobbyID;
        C.code = LobbyCode;
        C.Addr = IPEncoder.DecodeAddr(LobbyCode);
        Clients.Add(C); // adds lobby as a client so we can correctly send data
    }

    public void JoinLobby(string code){
        LobbyCode = code;
        SendData(ClientCode,Connect,LobbyID);
        // begins process of connecting to the lobby
    }
}