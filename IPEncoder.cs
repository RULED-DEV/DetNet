using System.Net;
using System.Text;
using System.Collections;

public static class IPEncoder{

    const string CodeList = "qwertyuiopasdfghjklzxcvbnmQWERTYUIPASDFGHJKLZXCVBNM123456789,.+-";
    // 64 characters long, 6 bytes

    static bool DEBUG = false;

    public static string EncodeAddr(IPEndPoint ip){
        // checks may need to be made if system ever needs to accept IPv6 addresses
        if(DEBUG){
            Console.WriteLine(ip.Address);
            Console.WriteLine(ip.Port);
            // writes our public IP/port so we can verify that code is encoded/decoded properly
        }
        
        BitArray BitList = new BitArray([.. ip.Address.GetAddressBytes(), .. BitConverter.GetBytes((ushort)ip.Port)]);
        // ip address and port number are converted to a 48 bit array, 32 to ip, 16 to port

        string output = "";
        for(int i = 0; i < 8; i++){ 
            // 48/6 = 8, so we need to loop 8 times to convert the BitList

            output += CodeList[ArrayRangeToInt(BitList,i*6,6)];
            // array is converted to character position in CodeList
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
                IP += ArrayRangeToInt(BitList,i*8,8).ToString();
                IP += ".";
                // converts array to IP, adds . to make it legable
            }
            else{
                // port
                port = ArrayRangeToInt(BitList,i*8,16);
                // bits are converted to port number
            }
        }

        IP = IP[..^1];
        // removes hanging dot

        IPEndPoint RetIP = new IPEndPoint(IPAddress.Parse(IP), port);
        // takes IP and port values and applies them to a IPEndPoint

        return RetIP;
    }

    public static int ArrayRangeToInt(BitArray arr, int pos, int range){
        // pos is where we start from
        // range is how many bits we extract
        BitArray LocArr = new BitArray(range);
        for(int i = 0; i < range; i++){
            LocArr[i] = arr[pos+i];
        }
        // peels of a number of bits from arr
        int[] copy = new int[1];
        LocArr.CopyTo(copy,0);
        // LocArr is then converted to an integer
        return copy[0];
    }
}