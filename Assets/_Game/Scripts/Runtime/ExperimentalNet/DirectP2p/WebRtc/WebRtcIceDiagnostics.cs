using System;
using Unity.WebRTC;

public static class WebRtcIceDiagnostics
{
    public const string UnknownPath = "local=unknown remote=unknown protocol=unknown turn_transport=unknown";

    public static string DescribeSelectedPath(RTCStatsReport report, bool isLan)
    {
        if (report == null)
            return UnknownPath;

        // The peer connection has one SCTP/DTLS transport for its gameplay channel.
        // Only a transport's selected pair is authoritative. A nominated pair can be idle.
        foreach (RTCStats stat in report.Stats.Values)
        {
            if (stat is RTCTransportStats transport
                && !string.IsNullOrEmpty(transport.selectedCandidatePairId)
                && report.TryGetValue(transport.selectedCandidatePairId, out RTCStats selected)
                && selected is RTCIceCandidatePairStats pair
                && TryGetCandidate(report, pair.localCandidateId, out RTCIceCandidateStats local)
                && TryGetCandidate(report, pair.remoteCandidateId, out RTCIceCandidateStats remote))
            {
                string path = $"local={CandidateType(local.candidateType)} remote={CandidateType(remote.candidateType)} "
                    + $"protocol={Protocol(local.protocol)} turn_transport={Protocol(local.relayProtocol)}";
                // libwebrtc can create a peer-reflexive candidate on a TURN allocation.
                // relayProtocol is set on that local candidate even when its type is prflx.
                if (local.candidateType == "relay" || remote.candidateType == "relay" || Protocol(local.relayProtocol) != "unknown")
                    path += " uses_turn=true";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (isLan)
                    path += DescribeLanInterface(local);
#endif
                return path;
            }
        }

        return UnknownPath;
    }

    private static bool TryGetCandidate(RTCStatsReport report, string id, out RTCIceCandidateStats candidate)
    {
        candidate = !string.IsNullOrEmpty(id) && report.TryGetValue(id, out RTCStats stat)
            ? stat as RTCIceCandidateStats
            : null;
        return candidate != null;
    }

    private static string CandidateType(string type) =>
        type == "host" || type == "srflx" || type == "prflx" || type == "relay" ? type : "unknown";

    private static string Protocol(string type) =>
        type == "udp" || type == "tcp" || type == "tls" ? type : "unknown";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private static string DescribeLanInterface(RTCIceCandidateStats local)
    {
        string expected = Environment.GetEnvironmentVariable("FUTSAL_LAN_EXPECTED_IP");
        string address = string.IsNullOrEmpty(local.address) ? local.ip : local.address;
        string match = "unknown";
        if (local.candidateType == "host"
            && System.Net.IPAddress.TryParse(expected, out var expectedIp)
            && System.Net.IPAddress.TryParse(address, out var selectedIp))
        {
            match = expectedIp.Equals(selectedIp) ? "match" : "mismatch";
        }

        return " lan_interface=" + match;
    }
#endif
}
