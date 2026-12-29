using System;
using Unity.WebRTC;

public static class WebRtcIceConfiguration
{
    // 공인 주소를 알려 주는 무료 서버. 하나가 막히거나 답하지 않아도 연결할 수 있게 운영사가 다른 둘을 쓴다.
    private static readonly string[] StunServerUrls =
    {
        "stun:stun.l.google.com:19302",
        "stun:stun.cloudflare.com:3478"
    };

    public static RTCConfiguration Lan => new RTCConfiguration
    {
        iceServers = Array.Empty<RTCIceServer>(),
        iceTransportPolicy = RTCIceTransportPolicy.All
    };

    public static bool TryLoadOnline(out RTCConfiguration configuration, out string error)
    {
        return TryCreateOnline(
            Environment.GetEnvironmentVariable("FUTSAL_TURN_URLS"),
            Environment.GetEnvironmentVariable("FUTSAL_TURN_USERNAME"),
            Environment.GetEnvironmentVariable("FUTSAL_TURN_CREDENTIAL"),
            Environment.GetEnvironmentVariable("FUTSAL_TURN_FORCE_RELAY") == "1",
            out configuration, out error);
    }

    public static bool TryCreateOnline(string urls, string username, string credential, bool forceRelay,
        out RTCConfiguration configuration, out string error)
    {
        configuration = default;
        error = null;
        var stun = new RTCIceServer { urls = StunServerUrls };
        if (string.IsNullOrWhiteSpace(urls) && string.IsNullOrEmpty(username) && string.IsNullOrEmpty(credential))
        {
            if (forceRelay)
            {
                error = "Relay-only ICE requires a TURN URL, username and credential.";
                return false;
            }

            configuration = new RTCConfiguration
            {
                iceServers = new[] { stun },
                iceTransportPolicy = RTCIceTransportPolicy.All
            };
            return true;
        }

        if (string.IsNullOrWhiteSpace(urls) || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(credential))
        {
            error = "TURN requires a URL, username and credential.";
            return false;
        }

        string[] turnUrls = urls.Split(',');
        for (int i = 0; i < turnUrls.Length; i++)
        {
            turnUrls[i] = turnUrls[i].Trim();
            if (!IsTurnUrl(turnUrls[i]))
            {
                error = "Invalid TURN URL. Use turn: or turns: and supply credentials separately.";
                return false;
            }
        }

        var turn = new RTCIceServer { urls = turnUrls, username = username, credential = credential };
        configuration = new RTCConfiguration
        {
            iceServers = forceRelay ? new[] { turn } : new[] { stun, turn },
            iceTransportPolicy = forceRelay ? RTCIceTransportPolicy.Relay : RTCIceTransportPolicy.All
        };
        return true;
    }

    private static bool IsTurnUrl(string url)
    {
        int schemeEnd = url.IndexOf(':');
        if (schemeEnd < 0)
            return false;

        string scheme = url.Substring(0, schemeEnd);
        string server = url.Substring(schemeEnd + 1);
        // TURN URIs use an authority without the usual // prefix.
        return (scheme == "turn" || scheme == "turns")
            && server.IndexOfAny(new[] { '/', '\\', '@', '#', ' ', '\t', '\r', '\n' }) < 0
            && Uri.TryCreate("http://" + server, UriKind.Absolute, out Uri parsed)
            && parsed.HostNameType != UriHostNameType.Unknown
            && parsed.Port != 0
            && (parsed.Query == "" || parsed.Query == "?transport=udp" || parsed.Query == "?transport=tcp");
    }
}
