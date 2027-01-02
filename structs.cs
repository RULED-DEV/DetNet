using System.Net;
using System.Net.Sockets;

public class ClientInfo{
    // holds each clients networking info
    public byte ID; // clients ID
    public string code; // clients code
    public IPEndPoint Addr; // used to network
    public ushort DisconnectID; // each user tracks their disconnect status
}

public class MessageData{
    // this is used to record an outgoing Message

    // Message info : 
    public byte[] Message; // Message to be sent
    public byte type; // what type of Message this is

    // sending information : 
    public long LastSent; // last time the Message was sent
    public int tries; // how many times we try to send the Message

    // IDs : 
    public ushort MessageID; // copy of the messages ID
    public byte SenderID; // ID of the sender
    public byte RecieverID; // ID of client who will recieve Message
}