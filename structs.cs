using System.Net;
using System.Net.Sockets;

public struct ClientInfo{
    // holds each clients networking info
    public byte ID; // clients ID
    public string code; // clients code
    public IPEndPoint Addr;
}

public struct MessageData{
    // this is used to record an outgoing message

    // message info : 
    public byte[] Message; // message to be sent
    public byte type; // what type of message this is

    // sending information : 
    public bool FullSend; // determines if message will resend periodically or only when recieving a message
    public long LastSent; // last time the message was sent
    public int tries; // how many times we try to send the message

    // IDs : 
    public byte MessageID; // copy of the messages ID
    public byte SenderID; // ID of the sender
    public byte recieverID; // ID of client who will recieve message
}