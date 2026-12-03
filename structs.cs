public struct ClientInfo{
    // holds each clients networking info
    byte ID; // clients ID
    string code; // clients code
}

public struct MessageData{
    // this is used to record an outgoing message

    // message info : 
    byte[] Message; // message to be sent
    byte type; // what type of message this is

    // sending information : 
    bool FullSend; // determines if message will resend periodically or only when recieving a message
    long LastSent; // last time the message was sent
    int tries; // how many times we try to send the message

    // IDs : 
    byte MessageID; // copy of the messages ID
    byte SenderID; // ID of the sender
    byte recieverID; // ID of client who will recieve message
}