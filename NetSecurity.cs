// handles encryption and any other device/network defence

using System.Security.Cryptography;
using System.Text;

public class NetSec : IDisposable{

    readonly AesGcm aesDecrypt;
    readonly AesGcm aesEncrypt;

    // packet Mod data
    const int NumOnce = 12; // a set of random bytes so the code is always different
    const int TagSize = 16; // a set of not random bytes so we can infer tampering
    public const int Overhead = NumOnce + TagSize;

    // we need a more cohesive packet system where tags/IDs can be any length and the packet persists anyways
    // especially as now this code adds a bunch of extra bytes

    public NetSec(string password, string salt){
        // takes in password and salt and makes encrypter
        byte[] saltBytes = SHA256.HashData(Encoding.UTF8.GetBytes("DetNet|" + salt));
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, saltBytes, 200_000, HashAlgorithmName.SHA256, 32);
        aesDecrypt = new AesGcm(key, TagSize);
        aesEncrypt = new AesGcm(key, TagSize);
        // by having 2 AesGcms we dont run into the issue of their uses overlapping
    }

    public byte[] EncryptPacket(byte[] packet){
        // takes in a packet, encrypts and returns it
        byte[] RandByte = new byte[NumOnce];
        RandomNumberGenerator.Fill(RandByte);
        byte[] ret = new byte[TagSize+packet.Length];
        ret = [..RandByte,..ret];

        aesEncrypt.Encrypt(
            RandByte,
            packet,
            ret.AsSpan(NumOnce + TagSize, packet.Length),
            ret.AsSpan(NumOnce, TagSize)
            // NumOnce(random bytes), tag, actual message
        );

        return ret;
    }

    public byte[]? DecryptPacket(byte[] packet){
        // takes in packet, checks if its secure and returns decrypted packet
        if(packet.Length < Overhead)return null;

        int PackLen = packet.Length - Overhead;
        byte[] result = new byte[PackLen];
        try
        {
            aesDecrypt.Decrypt(
                packet.AsSpan(0, NumOnce),
                packet.AsSpan(NumOnce + TagSize, PackLen),
                packet.AsSpan(NumOnce, TagSize),
                result
            );
        }
        catch (CryptographicException)
        {
            return null;
        }
        return result;
    }

    public void Dispose(){aesDecrypt.Dispose(); aesEncrypt.Dispose();}
}