using System.Security.Cryptography;
using System.Text;

namespace LumaFlow.Security;

public record PairedDevice(string Name, string TokenHash, DateTimeOffset Created);
public record PairingClaim(string Key, string? Name);

/// <summary>Short-lived, one-use QR tickets create independently revocable device credentials.</summary>
public sealed class PairingService(Settings settings)
{
    private readonly Dictionary<string, DateTimeOffset> tickets = new();
    private readonly object gate = new();

    public string Ticket()
    {
        lock (gate)
        {
            foreach (var key in tickets.Where(p => p.Value <= DateTimeOffset.UtcNow).Select(p => p.Key).ToArray())
                tickets.Remove(key);
            if (tickets.Count >= 16)
                tickets.Remove(tickets.First().Key);
            var ticket = Secret();
            tickets.Add(Hash(ticket), DateTimeOffset.UtcNow.AddMinutes(10));
            return ticket;
        }
    }

    public object Claim(PairingClaim claim)
    {
        if (claim.Key is not { Length: 64 })
            throw new ArgumentException("The pairing link is invalid or expired.");
        lock (gate)
        {
            if (!tickets.Remove(Hash(claim.Key), out var expires) || expires <= DateTimeOffset.UtcNow)
                throw new ArgumentException("The pairing link has expired or was used. Scan a new QR code.");
        }
        var token = Secret();
        var id = Guid.NewGuid().ToString("N");
        var name = string.IsNullOrWhiteSpace(claim.Name) ? "Phone browser" : claim.Name.Trim();
        if (name.Length > 64)
            name = name[..64];
        lock (settings)
        {
            if (settings.PairedDevices.Count >= 32)
                throw new ArgumentException("Remove an old paired browser before adding another.");
            settings.PairedDevices.Add(id, new(name, Hash(token), DateTimeOffset.UtcNow));
            settings.Save();
        }
        return new
        {
            id,
            token
        };
    }

    public bool Authorize(string token, bool local)
    {
        if (token.Length != 64)
            return false;
        if (local && Equal(token, settings.Token))
            return true;
        var hash = Hash(token);
        lock (settings)
            return settings.PairedDevices.Values.Any(device => device is not null && Equal(hash, device.TokenHash));
    }

    public object[] Devices()
    {
        lock (settings)
            return settings.PairedDevices.Select(p => (object)new { id = p.Key, p.Value.Name, p.Value.Created }).ToArray();
    }

    public void Revoke(string id)
    {
        lock (settings)
        {
            settings.PairedDevices.Remove(id);
            settings.Save();
        }
    }

    private static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static bool Equal(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
