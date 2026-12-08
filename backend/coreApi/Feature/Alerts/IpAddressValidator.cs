using System.Net;
using System.Net.Sockets;

namespace CoreApi.Features.Alerts;

public static class IpAddressValidator
{
    public static bool IsValidExternalIpv4OrIpv6(string value)
    {
        if (!IPAddress.TryParse(value.Trim(), out var address) || !IsPublicAddress(address))
            return false;

        return true;
    }

    private static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            return IsPublicAddress(address.MapToIPv4());

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            if (bytes[0] is 10 or 127)
                return false;
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                return false;
            if (bytes[0] == 192 && bytes[1] == 168)
                return false;
            if (bytes[0] == 169 && bytes[1] == 254)
                return false;
            if (bytes[0] == 0 || bytes[0] >= 224)
                return false;
            if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                return false;
            if (bytes[0] == 192 && bytes[1] == 0)
                return false;
            if (bytes[0] == 198
                && ((bytes[1] == 18 || bytes[1] == 19) || (bytes[1] == 51 && bytes[2] == 100)))
                return false;
            if (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113)
                return false;
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();
            return (bytes[0] & 0xFE) != 0xFC
                && !(bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8)
                && !IPAddress.IsLoopback(address)
                && !address.IsIPv6LinkLocal
                && !address.IsIPv6SiteLocal
                && !address.IsIPv6Multicast
                && !address.IsIPv6UniqueLocal;
        }

        return false;
    }
}
