namespace Unified.Launcher.Shared;

// The original Lidgren transport accepts IPv4 or DNS, optionally with one UDP port.
internal static class RoomAddress
{
    public static bool IsValid(string? address)
    {
        if (string.IsNullOrEmpty(address) || address.Length > 259 || address.Any(char.IsWhiteSpace)) return false;
        int colon = address.IndexOf(':');
        string host = colon < 0 ? address : address[..colon];
        if (host.Length is 0 or > 253 || Uri.CheckHostName(host) is not (UriHostNameType.Dns or UriHostNameType.IPv4)) return false;
        if (colon < 0) return true;
        var port = address[(colon + 1)..];
        return port.Length is > 0 and <= 5 && port.All(c => c is >= '0' and <= '9')
            && ushort.TryParse(port, out var value) && value != 0;
    }
}
