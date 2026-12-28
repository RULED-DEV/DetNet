using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

public class NetLobby : NetObject{
    
    byte? HostID = null; // Client ID for the user hosting the Lobby

    public NetClient HostClient; // so the host can retrieve their client

    public NetLobby(string LobbCode){
        ID.ID = LobbyID;
        // initialises Lobby values
        udp = new UdpClient(IPEncoder.DecodeAddr(LobbCode));
        LobbyCode = LobbCode;
        
        // the port the lobby is hosted on
        int port = IPEncoder.DecodeAddr(LobbCode).Port;
        // IP address to be passed to host for the lobby. as its hosted on the same machine we use Loopback
        string PassLobbIPCode = IPEncoder.EncodeAddr(new IPEndPoint(IPAddress.Loopback, port));
        
        var hostSocket = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        port = ((IPEndPoint)hostSocket.Client.LocalEndPoint!).Port;
        // opens new port for lobby

        // IP address to be passed to host for their client. opens new address for host
        IPEndPoint IP = new IPEndPoint(IPAddress.Loopback, port);
        string PassHostIPCode = IPEncoder.EncodeAddr(IP);

        HostClient = new NetClient(PassHostIPCode);
        HostClient.JoinLobby(PassLobbIPCode);

        StartListening(PassHostIPCode);
        // prepares slot for host, starts listening
    }

    public void StartListening(string code){
        // used to prepare for an inbound client, gives them a prospective ID and starts listening for them
        try{ // checks if we already have a user with this code
            ClientInfo C = new ClientInfo();
            C = Clients.Find(p => p.code == code);
            if(C.code != null){
                Console.WriteLine($"user with code {code} already exists");                
                return;
            }
        }
        catch(NullReferenceException){}

        ClientInfo host = new ClientInfo();
        host.ID = NewClientID(); // assign ID
        host.code = code; // code pointing to host
        host.Addr = IPEncoder.DecodeAddr(code); // used to navigate to host

        // adds host to Clients
        Clients.Add(host);

        // function needed to assign user as host

        MessageList.Add(SendData(LobbyCode,Blank,host.ID));
        // lobby doesnt connect to client, this message is only needed to hold open the router so the client can send a packet through

        Console.WriteLine("connecting to new client");
    }

    byte NewClientID(){
        byte ID = 2; // IDs start at 2 going up
        for(int i = 0; i < Clients.Count; i++){
            if(Clients[i].ID == ID){
                ID = Clients[i].ID;
                ID ++;
            }
        }
        // goes through all users and ensure no 2 IDs are the same

        // additional check so byte doesnt overflow would be good
        return ID;
    }
}