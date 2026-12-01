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

public class NetClient{

    // dafault message codes
    const byte Blank = 1; // no function, used for keepalives and initial connection
    const byte Ack = 2; // acknowledge prior message, packets sent with this type need to include the message ID they acknowledge
    const byte Disconnect = 3; // Client wishes to leave the Lobby

    // supplied message codes
    List<byte> MessageCodes = new List<byte>(); // lists all other valid message codes

    // list of messages
    List<Message> MessageList = new List<Message>(); // list of messages being sent/acknowledged
    public List<Message> Recieved = new List<Message>(); // list of recieved messages that are to be acted upon

    // networking info
    public byte? PID = null; // players ID, used to identify the Client
    public string? PCode = null; // Client code, used for networking to the Client (is passed to Lobby)
    string? LobbyCode = null; // Lobby code, used to send data to the Lobby
    List<byte> PlayerIDs = new List<byte>(); // list of other Client IDs, used to dictate who recieves messages

    readonly UdpClient udp;
    readonly IPEndPoint IP;

    public NetClient(UdpClient upd, IPEndPoint IP){
        // initialises Client values
        this.udp = udp;
        this.IP = IP;
    }

    // Functions : 
    // a send funtion that makes a message and adds it to the MessageList
    // a recieve handling function that resolves the MessageList
    // the program will pull from and manage the Recieved list

}