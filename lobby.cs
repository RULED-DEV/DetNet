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

    public override void RecieveManager(MessageData M){
        if(M.type == Disconnect){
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
        else if(M.type == Connect){
            string code = Encoding.UTF8.GetString(M.Message);
            JoinClient(code); // client wants to join, opens Join process
        }
        else{
            // non-special messages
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
        }
    }

    public override void DisconnectManager(){
        for(int i = 0; i < Clients.Count + 1; i++){
            ClientInfo? C = null;
            if(i == Clients.Count)C = ID;
            else{C = Clients[i];} // lobbies need to check everyone
            // checks everyone including self

            if(C.DisconnectID != 0){
                // client is disconnecting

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
                    C.DisconnectID = 0;
                    // resets so it doesnt loop
                }
            }
        }
    }

        public override void LobbResponseCommands(MessageData M){
        // used to handle lobby commands
        // lobby doesnt use this for now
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