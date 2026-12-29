using NUnit.Framework;
using Unity.WebRTC;

public sealed class IceConfigurationTests
{
    [Test]
    public void LanUsesOnlyLocalIce()
    {
        RTCConfiguration configuration = WebRtcIceConfiguration.Lan;

        Assert.That(configuration.iceServers, Is.Empty);
        Assert.That(configuration.iceTransportPolicy, Is.EqualTo(RTCIceTransportPolicy.All));
    }

    [TestCase(false, RTCIceTransportPolicy.All, 2)]
    [TestCase(true, RTCIceTransportPolicy.Relay, 1)]
    public void OnlineSuppliesTurnToTheIceAgent(bool forceRelay, RTCIceTransportPolicy policy, int serverCount)
    {
        Assert.That(WebRtcIceConfiguration.TryCreateOnline(
            "turn:turn.example.org:3478, turns:turn.example.org:5349?transport=tcp",
            "test-user", "test-password", forceRelay, out RTCConfiguration configuration, out string error),
            Is.True, error);

        Assert.That(configuration.iceTransportPolicy, Is.EqualTo(policy));
        Assert.That(configuration.iceServers, Has.Length.EqualTo(serverCount));
        Assert.That(configuration.iceServers[serverCount - 1].urls, Is.EqualTo(new[]
        {
            "turn:turn.example.org:3478",
            "turns:turn.example.org:5349?transport=tcp"
        }));
        Assert.That(configuration.iceServers[serverCount - 1].username, Is.EqualTo("test-user"));
        Assert.That(configuration.iceServers[serverCount - 1].credential, Is.EqualTo("test-password"));
    }

    [Test]
    public void OnlineWithoutTurnKeepsStun()
    {
        Assert.That(WebRtcIceConfiguration.TryCreateOnline(null, null, null, false,
            out RTCConfiguration configuration, out string error), Is.True, error);
        Assert.That(configuration.iceTransportPolicy, Is.EqualTo(RTCIceTransportPolicy.All));
        Assert.That(configuration.iceServers, Has.Length.EqualTo(1));
        Assert.That(configuration.iceServers[0].urls, Has.Length.EqualTo(2));
        Assert.That(configuration.iceServers[0].urls, Has.All.StartsWith("stun:"));
    }

    [TestCase(null, null, null, true)]
    [TestCase("turn:turn.example.org", "test-user", null, false)]
    [TestCase("stun:stun.example.org", "test-user", "test-password", true)]
    [TestCase("turn:", "test-user", "test-password", false)]
    [TestCase("turn:user@turn.example.org", "test-user", "test-password", false)]
    public void RejectsIncompleteOrInvalidTurnSettings(string urls, string user, string password, bool forceRelay)
    {
        Assert.That(WebRtcIceConfiguration.TryCreateOnline(urls, user, password, forceRelay,
            out _, out string error), Is.False);
        Assert.That(error, Is.Not.Empty);
        if (password != null)
            Assert.That(error, Does.Not.Contain(password));
    }
}
