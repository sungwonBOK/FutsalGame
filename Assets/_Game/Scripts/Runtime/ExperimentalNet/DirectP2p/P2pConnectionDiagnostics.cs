using System;

public readonly struct P2pDiagnosticEvent
{
    public P2pSessionKey Session { get; }
    public ulong RemotePeerId { get; }
    public bool IsOfferer { get; }
    public string Event { get; }
    public string Operation { get; }
    public string Reason { get; }

    public P2pDiagnosticEvent(P2pSessionKey session, ulong remotePeerId, bool isOfferer, string eventName, string operation, string reason)
    {
        Session = session;
        RemotePeerId = remotePeerId;
        IsOfferer = isOfferer;
        Event = eventName;
        Operation = operation;
        Reason = reason;
    }

    public override string ToString()
    {
        return $"session={Session.RoomId}; remote={RemotePeerId}; role={(IsOfferer ? "offerer" : "answerer")}; event={Event}; operation={Operation}; reason={Reason}";
    }
}
