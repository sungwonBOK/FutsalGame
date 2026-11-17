using System;
using System.Collections.Generic;
using System.Text;

public sealed class P2pSignalInbox
{
    public const int MaxSessionKeys = 15;
    public const int MaxSignalsPerSession = 32;
    public const int MaxBytesPerSession = 64 * 1024;

    private readonly Dictionary<P2pSessionKey, PendingSession> sessions = new Dictionary<P2pSessionKey, PendingSession>();
    private readonly LinkedList<P2pSessionKey> sessionOrder = new LinkedList<P2pSessionKey>();

    public bool TryStore(DirectP2pSignal signal, out string reason)
    {
        reason = null;
        if (!signal.IsValid)
        {
            reason = "signal envelope is invalid";
            return false;
        }

        int signalBytes = Encoding.UTF8.GetByteCount(signal.Payload);
        if (signalBytes > MaxBytesPerSession)
        {
            reason = "signal payload exceeds inbox capacity";
            return false;
        }

        if (!sessions.TryGetValue(signal.Session, out PendingSession pending))
        {
            if (sessions.Count == MaxSessionKeys)
                RemoveOldestSession();

            LinkedListNode<P2pSessionKey> orderNode = sessionOrder.AddLast(signal.Session);
            pending = new PendingSession(orderNode);
            sessions.Add(signal.Session, pending);
        }

        while (pending.Signals.Count >= MaxSignalsPerSession || pending.TotalBytes + signalBytes > MaxBytesPerSession)
            pending.RemoveOldest();

        pending.Add(signal, signalBytes);
        return true;
    }

    public IReadOnlyList<DirectP2pSignal> Drain(P2pSessionKey session, ulong localPeerId)
    {
        if (!session.Contains(localPeerId) || !sessions.TryGetValue(session, out PendingSession pending))
            return Array.Empty<DirectP2pSignal>();

        List<DirectP2pSignal> result = new List<DirectP2pSignal>(pending.Signals.Count);
        foreach (StoredSignal stored in pending.Signals)
        {
            if (stored.Signal.RecipientId == localPeerId)
                result.Add(stored.Signal);
        }

        Remove(session);
        return result;
    }

    public void Remove(P2pSessionKey session)
    {
        if (!sessions.TryGetValue(session, out PendingSession pending))
            return;

        sessionOrder.Remove(pending.OrderNode);
        sessions.Remove(session);
    }

    private void RemoveOldestSession()
    {
        LinkedListNode<P2pSessionKey> oldest = sessionOrder.First;
        if (oldest != null)
            Remove(oldest.Value);
    }

    private sealed class PendingSession
    {
        public readonly LinkedListNode<P2pSessionKey> OrderNode;
        public readonly Queue<StoredSignal> Signals = new Queue<StoredSignal>();
        public int TotalBytes { get; private set; }

        public PendingSession(LinkedListNode<P2pSessionKey> orderNode)
        {
            OrderNode = orderNode;
        }

        public void Add(DirectP2pSignal signal, int byteCount)
        {
            Signals.Enqueue(new StoredSignal(signal, byteCount));
            TotalBytes += byteCount;
        }

        public void RemoveOldest()
        {
            StoredSignal oldest = Signals.Dequeue();
            TotalBytes -= oldest.ByteCount;
        }
    }

    private readonly struct StoredSignal
    {
        public DirectP2pSignal Signal { get; }
        public int ByteCount { get; }

        public StoredSignal(DirectP2pSignal signal, int byteCount)
        {
            Signal = signal;
            ByteCount = byteCount;
        }
    }
}
