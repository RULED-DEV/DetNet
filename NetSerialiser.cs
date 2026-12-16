using System.Text;
using System.Text.Json;

public static class NetSerializer
{
    // IncludeFields lets JSON handle public fields as well as properties,
    // which your ClientInfo / MessageData style structs use.
    static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true };

    public static byte[] ToBytes(object? data) => data switch
    {
        null           => Array.Empty<byte>(),
        byte[] bytes   => bytes,
        string text    => Encoding.UTF8.GetBytes(text),
        char ch        => Encoding.UTF8.GetBytes(ch.ToString()),
        bool flag      => new[] { (byte)(flag ? 1 : 0) },
        byte b         => new[] { b },
        sbyte sb       => new[] { (byte)sb },
        short s        => BitConverter.GetBytes(s),
        ushort us      => BitConverter.GetBytes(us),
        int i          => BitConverter.GetBytes(i),
        uint ui        => BitConverter.GetBytes(ui),
        long l         => BitConverter.GetBytes(l),
        ulong ul       => BitConverter.GetBytes(ul),
        float f        => BitConverter.GetBytes(f),
        double d       => BitConverter.GetBytes(d),
        _              => JsonSerializer.SerializeToUtf8Bytes(data, data.GetType(), JsonOptions)
    };

    // The reverse. T must match what the sender passed in.
    // Numbers need enough bytes; a short or corrupt packet will throw, so call this inside a try/catch
    // (your RecieveManager already wraps handlers).
    public static T FromBytes<T>(byte[] data)
    {
        Type t = typeof(T);

        if (t == typeof(byte[])) return (T)(object)data;
        if (t == typeof(string)) return (T)(object)Encoding.UTF8.GetString(data);
        if (t == typeof(char))   return (T)(object)Encoding.UTF8.GetString(data)[0];
        if (t == typeof(bool))   return (T)(object)(data[0] != 0);
        if (t == typeof(byte))   return (T)(object)data[0];
        if (t == typeof(sbyte))  return (T)(object)(sbyte)data[0];
        if (t == typeof(short))  return (T)(object)BitConverter.ToInt16(data);
        if (t == typeof(ushort)) return (T)(object)BitConverter.ToUInt16(data);
        if (t == typeof(int))    return (T)(object)BitConverter.ToInt32(data);
        if (t == typeof(uint))   return (T)(object)BitConverter.ToUInt32(data);
        if (t == typeof(long))   return (T)(object)BitConverter.ToInt64(data);
        if (t == typeof(ulong))  return (T)(object)BitConverter.ToUInt64(data);
        if (t == typeof(float))  return (T)(object)BitConverter.ToSingle(data);
        if (t == typeof(double)) return (T)(object)BitConverter.ToDouble(data);

        return JsonSerializer.Deserialize<T>(data, JsonOptions)!;
    }
}