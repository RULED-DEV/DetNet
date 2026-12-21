using System.Net;
using System.Text;
using System.Collections;

public static class IPEncoder{

    const string CodeList = "qwertyuipasdfghjlzcvbnm123456789kxQWERTYUIPASDFGHJKLZXCVBNMo,.+-";
    // Code List is 64 characters long, long codes use first 32, short codes use all the letters
    // all the easy to type characters are at the front

    static bool DEBUG = false;

    public static string EncodeAddr(IPEndPoint ip, bool isShort = false){
        // isShort set to false by default, if not specified always uses long codes

        // checks may need to be made if system ever needs to accept IPv6 addresses
        
        if(DEBUG){
            Console.WriteLine(ip.Address);
            Console.WriteLine(ip.Port);
            // writes our public IP/port so we can verify that code is encoded/decoded properly
        }
        
        BitArray BitList = new BitArray([.. ip.Address.GetAddressBytes(), .. BitConverter.GetBytes((ushort)ip.Port)]);
        // ip address and port number are converted to a 48 bit array, 32 to ip, 16 to port

        int LoopNum = 10; // how many times we loop
        int CountNum = 5; // how many bits we peel off
        if(isShort){
            LoopNum = 8;
            CountNum = 6;
        }

        string output = "";
        for(int i = 0; i < LoopNum; i++){ 
            // 48/6 = 8, so we need to loop 8 times to convert the BitList

            output += CodeList[ArrayRangeToInt(BitList,i*CountNum,CountNum)];
            // array is converted to character position in CodeList
        }

        return output;
    }

    public static IPEndPoint DecodeAddr(string code){
        BitArray BitList = new BitArray(48);
        
        int LoopNum = 10;
        int CountNum = 5;
        // long code values
        if(code.Length == 8){
            LoopNum = 8;
            CountNum = 6;
            // short code values
        } 

        int BitPos = 0;
        for(int i = 0; i < LoopNum; i++){
            // loops for code length

            int pos = CodeList.IndexOf(code[i]);
            // turns character back into integer

            BitArray b = new BitArray(BitConverter.GetBytes((ushort)pos));
            for(int p = 0; p < CountNum; p ++){
                // reassembles IP address and port num
                if(BitPos == 48) break;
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
            if(pos+i < arr.Length) LocArr[i] = arr[pos+i];
        }
        // peels of a number of bits from arr
        int[] copy = new int[1];
        LocArr.CopyTo(copy,0);
        // LocArr is then converted to an integer
        return copy[0];
    }
}