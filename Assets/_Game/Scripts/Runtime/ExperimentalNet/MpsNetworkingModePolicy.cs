public static class MpsNetworkingModePolicy
{
    public static bool RequiresDirectP2p(bool isMpsRelaySession)
    {
        // Every pair tries a direct link first, including in public MPS sessions.
        // P2pMeshController relays only the pairs whose direct link fails.
        return true;
    }
}
