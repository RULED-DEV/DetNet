using System.Net;
using System.Text;
using System.Collections;

public static class IPEncoder{

    const string CodeList = "qwertyuiopasdfghjklzxcvbnmQWERTYUIPASDFGHJKLZXCVBNM123456789,.+-";
    // 64 characters long, 6 bytes

    public static string EncodeAddr(IPEndPoint ip){
        // checks may need to be made if system ever needs to accept IPv6 addresses

        BitArray BitList = new BitArray([.. ip.Address.GetAddressBytes(), .. BitConverter.GetBytes((ushort)ip.Port)]);
        // ip address and port number are converted to a 48 bit array, 32 to ip, 16 to port

        string output = "";
        for(int i = 0; i < 8; i++){ 
            // 48/6 = 8, so we need to loop 8 times to convert the BitList
            BitArray LocArr = new BitArray([
                BitList[i*6],
                BitList[(i*6)+1],
                BitList[(i*6)+2],
                BitList[(i*6)+3],
                BitList[(i*6)+4],
                BitList[(i*6)+5],
            ]);
            // grabs 6 bits from BitList

            int[] copy = new int[1];
            LocArr.CopyTo(copy,0);
            // 6 bits are converted to an integer

            output += CodeList[copy[0]];
            // integer is used to add character to the output.
        }

        return output;
    }

    public static IPEndPoint DecodeAddr(string code){
        BitArray BitList = new BitArray(48);
        int BitPos = 0;
        for(int i = 0; i < 8; i++){
            // code is 8 characers long so we loop 8 times

            int pos = CodeList.IndexOf(code[i]);
            // turns character back into integer

            BitArray b = new BitArray(BitConverter.GetBytes((ushort)pos));
            for(int p = 0; p < 6; p ++){
                // only the first 6 bits matter
                BitList[BitPos] = b[p];
                BitPos++;
            }
            // turns pos into an array of bits and copies it to BitList
        }

        // we now have reconstructed the code into a list of bits comperable to the original IP/port

        string IP = "";
        int port = 0;

        for(int i = 0; i < 5; i ++){
            // we now convert sets of 8 bits into bytes
            if(i < 4){
                // IP
                BitArray LocArr = new BitArray([
                    BitList[i*8],
                    BitList[(i*8)+1],
                    BitList[(i*8)+2],
                    BitList[(i*8)+3],
                    BitList[(i*8)+4],
                    BitList[(i*8)+5],
                    BitList[(i*8)+6],
                    BitList[(i*8)+7],
                ]);
                // aquires our 8 bits

                int[] copy = new int[1];
                LocArr.CopyTo(copy,0);
                // bits converted to number

                IP += copy[0].ToString();
                IP += ".";
                // adds number to IP, adds . to make it legable
            }
            else{
                // port
                BitArray LocArr = new BitArray([
                    BitList[i*8],
                    BitList[(i*8)+1],
                    BitList[(i*8)+2],
                    BitList[(i*8)+3],
                    BitList[(i*8)+4],
                    BitList[(i*8)+5],
                    BitList[(i*8)+6],
                    BitList[(i*8)+7],
                    BitList[(i*8)+8],
                    BitList[(i*8)+9],
                    BitList[(i*8)+10],
                    BitList[(i*8)+11],
                    BitList[(i*8)+12],
                    BitList[(i*8)+13],
                    BitList[(i*8)+14],
                    BitList[(i*8)+15],
                ]);
                // aquires 16 bits for the port

                int[] copy = new int[1];
                LocArr.CopyTo(copy,0);
                // converts bits to integer

                port = copy[0];
                // integer is converted to port
            }
        }

        //IP.RemoveAt(IP.Length-1);
        // removes hanging dot

        IPEndPoint RetIP = new IPEndPoint(IPAddress.Parse(IP), port);
        // takes IP and port values and applies them to a IPEndPoint

        return RetIP;
    }
}