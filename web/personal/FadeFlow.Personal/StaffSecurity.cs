using System.Security.Cryptography;
using System.Text;

namespace FadeFlow.Personal;

public static class StaffRoles
{
    public const string Administrador = "ADMINISTRADOR";
    public const string Encargado = "ENCARGADO";
    public const string Recepcionista = "RECEPCIONISTA";
    public const string Barbero = "BARBERO";

    public static bool IsKnown(string role) => role is Administrador or Encargado or Recepcionista or Barbero;

    public static bool CanSeeAllAppointments(string role) => role is Administrador or Encargado or Recepcionista;
}

public sealed class StaffVault
{
    private readonly byte[] key;

    public StaffVault(string base64Key)
    {
        key = Convert.FromBase64String(base64Key);
        if (key.Length != 32) throw new ArgumentException("La clave 2FA debe tener 32 bytes.");
    }

    // Mismo formato que Vault.java: IV de 12 bytes + cifrado + etiqueta GCM de 16 bytes.
    public string Decrypt(string encrypted)
    {
        var data = Convert.FromBase64String(encrypted);
        if (data.Length < 29) throw new CryptographicException("Secreto 2FA inválido.");
        var plain = new byte[data.Length - 28];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(data.AsSpan(0, 12), data.AsSpan(12, plain.Length), data.AsSpan(data.Length - 16), plain);
        return Encoding.UTF8.GetString(plain);
    }
}

public static class StaffTotp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static long Verify(string secret, string? value, long unixSeconds, long lastStep)
    {
        if (value is null || value.Length != 6 || value.Any(c => c < '0' || c > '9')) return -1;
        long current = unixSeconds / 30;
        for (long step = current - 1; step <= current + 1; step++)
        {
            if (step <= lastStep) continue;
            var expected = Code(secret, step);
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(value)))
                return step;
        }
        return -1;
    }

    public static string Code(string secret, long step)
    {
        var key = DecodeBase32(secret);
        Span<byte> counter = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key, counter);
        int offset = hash[^1] & 15;
        int number = ((hash[offset] & 127) << 24) | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8) | hash[offset + 3];
        return (number % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] DecodeBase32(string value)
    {
        var output = new List<byte>();
        int bits = 0, buffer = 0;
        foreach (char c in value.TrimEnd('=').ToUpperInvariant())
        {
            int digit = Alphabet.IndexOf(c);
            if (digit < 0) throw new FormatException("Secreto 2FA inválido.");
            buffer = (buffer << 5) | digit;
            bits += 5;
            if (bits >= 8) output.Add((byte)(buffer >> (bits -= 8)));
        }
        return output.ToArray();
    }
}
