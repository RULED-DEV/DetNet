public struct ClientInfo{
    // holds each clients networking info
    byte ID; // clients ID
    string code; // clients code
}

public struct Message{
    // this is used to record an outgoing message

    byte[] Message; // message to be sent
    bool FullSend; // determines if message will resend periodically or only when recieving a message
    byte MessageID; // copy of the messages ID
    byte ClientID; // recipients client ID
}