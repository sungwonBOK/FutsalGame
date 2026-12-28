using NUnit.Framework;

public class RelayRoutePolicyTests
{
    [Test]
    public void StartsWithUdpAndFallsBackOnceWhenTheConnectionFails()
    {
        RelayRoutePolicy route = new RelayRoutePolicy(null);
        Assert.That(route.UseWebSocket, Is.False);
        Assert.That(route.ConnectAttempts, Is.EqualTo(RelayRoutePolicy.UdpConnectAttempts));

        Assert.That(route.TryFallBack(connectionFailed: true), Is.True);
        Assert.That(route.UseWebSocket, Is.True);
        Assert.That(route.ConnectAttempts, Is.EqualTo(RelayRoutePolicy.WebSocketConnectAttempts));
        Assert.That(route.TryFallBack(connectionFailed: true), Is.False);
    }

    [Test]
    public void OtherRoomErrorsDoNotChangeTheRoute()
    {
        RelayRoutePolicy route = new RelayRoutePolicy(null);

        Assert.That(route.TryFallBack(connectionFailed: false), Is.False);
        Assert.That(route.UseWebSocket, Is.False);
    }

    [Test]
    public void ReturnsToUdpWhenWebSocketAlsoFails()
    {
        RelayRoutePolicy route = new RelayRoutePolicy(null);
        route.TryFallBack(connectionFailed: true);

        route.ReportFailure();

        Assert.That(route.UseWebSocket, Is.False);
    }

    [TestCase("wss")]
    [TestCase(" WSS ")]
    public void ForcedWebSocketStaysOnWebSocket(string requested)
    {
        RelayRoutePolicy route = new RelayRoutePolicy(requested);
        Assert.That(route.UseWebSocket, Is.True);

        route.ReportFailure();

        Assert.That(route.UseWebSocket, Is.True);
        Assert.That(route.TryFallBack(connectionFailed: true), Is.False);
    }
}
