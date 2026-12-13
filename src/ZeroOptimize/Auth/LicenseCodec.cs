using System.Security.Cryptography;

namespace ZeroOptimize.Auth;

public sealed record LicenseInfo(int Version, int Edition, DateTime Issued, DateTime? Expires, uint Serial, string Licensee)
{
    public bool IsExpired => Expires.HasValue && Expires.Value.Date < DateTime.UtcNow.Date;
    public string EditionName => Edition == 2 ? "Pro" : "Standard";
}

/// <summary>
/// Offline pruefbare Lizenzschluessel: Nutzdaten + ECDSA-P256-Signatur, Crockford-Base32 kodiert.
/// Pruefung nur mit dem oeffentlichen Schluessel; erzeugen kann nur, wer den (verschluesselten) privaten Schluessel entsperrt.
/// </summary>
public static class LicenseCodec
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private static readonly DateTime Epoch = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    public const string Prefix = "ZERO";

    public static string Create(ECDsa privateKey, string licensee, DateTime? expires, int edition = 1)
    {
        var name = Encoding.UTF8.GetBytes(licensee.Trim());
        if (name.Length > 24) name = name.Take(24).ToArray();
        var payload = new byte[11 + name.Length];
        payload[0] = 1;
        payload[1] = (byte)edition;
        WriteU16(payload, 2, (ushort)(DateTime.UtcNow - Epoch).TotalDays);
        WriteU16(payload, 4, expires.HasValue ? (ushort)Math.Max(1, (expires.Value.ToUniversalTime() - Epoch).TotalDays) : (ushort)0);
        RandomNumberGenerator.Fill(payload.AsSpan(6, 4));
        payload[10] = (byte)name.Length;
        name.CopyTo(payload, 11);
        var sig = privateKey.SignData(payload, HashAlgorithmName.SHA256);
        var raw = payload.Concat(sig).ToArray();
        var b32 = Base32(raw);
        var groups = Enumerable.Range(0, (b32.Length + 4) / 5).Select(i => b32.Substring(i * 5, Math.Min(5, b32.Length - i * 5)));
        return Prefix + "-" + string.Join("-", groups);
    }

    public static bool TryVerify(string key, ECDsa publicKey, out LicenseInfo? info, out string error)
    {
        info = null; error = "";
        try
        {
            var s = (key ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("\r", "").Replace("\n", "");
            if (s.StartsWith(Prefix + "-")) s = s[(Prefix.Length + 1)..];
            s = s.Replace("-", "").Replace('O', '0').Replace('I', '1').Replace('L', '1');
            var raw = FromBase32(s);
            if (raw == null || raw.Length < 11 + 64) { error = "Auth.Err.Format"; return false; }
            int n = raw[10];
            if (raw.Length != 11 + n + 64) { error = "Auth.Err.Format"; return false; }
            var payload = raw.AsSpan(0, 11 + n).ToArray();
            var sig = raw.AsSpan(11 + n, 64).ToArray();
            if (!publicKey.VerifyData(payload, sig, HashAlgorithmName.SHA256)) { error = "Auth.Err.Signature"; return false; }
            var exp = ReadU16(payload, 4);
            info = new LicenseInfo(payload[0], payload[1], Epoch.AddDays(ReadU16(payload, 2)),
                exp == 0 ? null : Epoch.AddDays(exp), BitConverter.ToUInt32(payload, 6), Encoding.UTF8.GetString(payload, 11, n));
            if (info.IsExpired) { error = "Auth.Err.Expired"; return false; }
            return true;
        }
        catch { error = "Auth.Err.Format"; return false; }
    }

    private static void WriteU16(byte[] b, int o, ushort v) { b[o] = (byte)(v >> 8); b[o + 1] = (byte)v; }
    private static ushort ReadU16(byte[] b, int o) => (ushort)((b[o] << 8) | b[o + 1]);

    private static string Base32(byte[] data)
    {
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b; bits += 8;
            while (bits >= 5) { sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]); bits -= 5; }
        }
        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    private static byte[]? FromBase32(string s)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in s)
        {
            int v = Alphabet.IndexOf(c);
            if (v < 0) return null;
            buffer = (buffer << 5) | v; bits += 5;
            if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return bytes.ToArray();
    }
}
