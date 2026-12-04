// lobbies manage information between players

// a Lobby will need : 
// lobbies need a set of security information for sending data to each Client

// a Lobby will do : 
// lobbies need to be able to listen for new connecting clients
// lobbies need to be able to add new clients to the Client list
// lobbies need to be able to be able to remove clients from the Lobby
// lobbies need to be able to change the host if they leave
// lobbies need to be able to recieve messages from clients
// lobbies need to be able to verify messages from clients
// lobbies need to be able to pass along messages from a Client to another set of clients
// lobbies need to be able to complete message acknowledgement cycles

// (connect users, disconnect users, recieve/pass along messages)

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

public class NetLobby{

    // Client info
    List<ClientInfo> PIDs = new List<ClientInfo>(); // list of all connected Client IDs and codes

    // Lobby info
    const byte AllSend = 0; // used when a message is to be sent to every Client on the Lobby
    const byte LobbyID = 1; // the lobbies ID, used if a message is intended for the Lobby only
    string? LobbyCode = null; // code for the Lobby, used for networking
    byte? HostID = null; // Client ID for the user hosting the Lobby

    // dafault message codes
    const byte Blank = 1; // no function, used for keepalives and initial connection
    const byte Ack = 2; // acknowledge prior message, packets sent with this type need to include the message ID they acknowledge
    const byte Disconnect = 3; // Client wishes to leave the Lobby

    // supplied message codes
    List<byte> MessageCodes = new List<byte>(); // lists all other valid message codes
    
    // list of messages
    List<MessageData> MessageList = new List<MessageData>(); // list of all outgoing messages
    List<MessageData> Recieved = new List<MessageData>(); // any commands the Lobby has to act upon (such as Disconnects or changing host)

    readonly UdpClient udp;
    readonly IPEndPoint IP;

    public NetClient HostClient; // so the host can retrieve their client

    public NetLobby(UdpClient upd){
        // initialises Lobby values
        this.udp = udp;
        //this.IP = host.IP;

        // open port for lobby
        // open port for client
        // create local codes for both lobby and client and pass them

        // connect client to lobby
    }
}