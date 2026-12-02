public struct ClientInfo{
    // holds each clients networking info
    byte ID; // clients ID
    string code; // clients code
}

public struct MessageData{
    // this is used to record an outgoing message

    byte[] Message; // message to be sent
    bool FullSend; // determines if message will resend periodically or only when recieving a message
    byte type; // what type of message this is
    byte MessageID; // copy of the messages ID
    byte SenderID; // ID of the sender
    byte recieverID; // ID of client who will recieve message
}