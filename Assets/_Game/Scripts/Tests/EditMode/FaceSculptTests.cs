using System;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class FaceSculptTests
{
    private static readonly Vector3 NoseTip = new Vector3(0f, .0229f, .1155f);
    private static readonly Vector3 Cheek = new Vector3(.0502f, .03f, .0904f);

    [Test]
    public void EveryPointHasAMirrorOnTheOtherSide()
    {
        for (int i = 0; i < FaceSculptLayout.Count; i++)
        {
            int mirror = FaceSculptLayout.Mirror(i);
            Vector3 position = FaceSculptLayout.Position(i);
            Assert.AreEqual(i, FaceSculptLayout.Mirror(mirror));
            Assert.AreEqual(new Vector3(-position.x, position.y, position.z), FaceSculptLayout.Position(mirror));
        }
        Assert.LessOrEqual(FaceSculptLayout.Count, 255, "점 개수는 1바이트로 보낸다.");
    }

    [Test]
    public void FullySculptedFaceRoundTripsAndFitsNetworkPayload()
    {
        var random = new System.Random(3);
        var original = new CharacterAppearance();
        for (int i = 0; i < FaceSculptLayout.Count; i++)
            original.Sculpt.SetOffset(i, new Vector3(Next(random), Next(random), Next(random)));

        byte[] data = original.Encode();

        Assert.LessOrEqual(data.Length, CharacterAppearance.MaxEncodedLength);
        Assert.IsTrue(CharacterAppearance.TryDecode(data, out CharacterAppearance decoded));
        Assert.AreEqual(original, decoded);
        CollectionAssert.AreEqual(data, decoded.Encode());
    }

    [Test]
    public void BrokenSculptDataIsRejected()
    {
        var appearance = new CharacterAppearance();
        appearance.Sculpt.SetOffset(0, Vector3.one);
        byte[] valid = appearance.Encode();
        byte[] cut = valid.AsSpan(0, valid.Length - 1).ToArray();
        byte[] extra = new byte[valid.Length + 1];
        valid.CopyTo(extra, 0);

        Assert.IsTrue(CharacterAppearance.TryDecode(valid, out _));
        Assert.IsFalse(CharacterAppearance.TryDecode(cut, out _));
        Assert.IsFalse(CharacterAppearance.TryDecode(extra, out _));
    }

    [TestCase(FaceSculptLayer.Large, true)]
    [TestCase(FaceSculptLayer.Medium, true)]
    [TestCase(FaceSculptLayer.Fine, true)]
    [TestCase(FaceSculptLayer.Large, false)]
    [TestCase(FaceSculptLayer.Medium, false)]
    public void GrabbedPlaceFollowsThePull(FaceSculptLayer layer, bool symmetric)
    {
        var sculpt = new FaceSculpt();
        var pulled = new Vector3(.001f, .002f, .003f);

        new FaceSculptPull(sculpt, Cheek, layer, symmetric).Apply(sculpt, pulled);

        Assert.Less(Vector3.Distance(pulled, MoveAt(sculpt, Cheek)), .0006f);
        Vector3 other = MoveAt(sculpt, new Vector3(-Cheek.x, Cheek.y, Cheek.z));
        if (symmetric)
            Assert.Less(Vector3.Distance(new Vector3(-pulled.x, pulled.y, pulled.z), other), .0006f);
        else
            Assert.Less(other.magnitude, .001f);
    }

    [Test]
    public void SymmetricPullKeepsTheNoseInTheMiddle()
    {
        var sculpt = new FaceSculpt();

        new FaceSculptPull(sculpt, NoseTip, FaceSculptLayer.Medium, true).Apply(sculpt, new Vector3(.004f, 0f, .004f));

        Vector3 move = MoveAt(sculpt, NoseTip);
        Assert.AreEqual(0f, move.x, .0002f);
        Assert.AreEqual(.004f, move.z, .0005f);
    }

    [Test]
    public void SculptingMovesTheFaceButNotTheEyeballShapeOrTheBody()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            var skin = Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "Body");
            var eyes = Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "Eyes");
            Mesh source = skin.sharedMesh;
            Vector3[] before = source.vertices, eyeBefore = eyes.sharedMesh.vertices;
            var view = model.GetComponent<CharacterAppearanceView>();
            var appearance = new CharacterAppearance();
            for (int i = 0; i < FaceSculptLayout.Count; i++)
                appearance.Sculpt.SetOffset(i, new Vector3(0f, .004f, .004f));

            view.Apply(appearance);

            Assert.AreNotSame(source, skin.sharedMesh);
            Vector3[] after = skin.sharedMesh.vertices, eyeAfter = eyes.sharedMesh.vertices;
            int[] eye = eyes.sharedMesh.triangles;
            float restWidth = Vector3.Distance(eyeBefore[eye[0]], eyeBefore[eye[1]]);
            Assert.AreEqual(restWidth, Vector3.Distance(eyeAfter[eye[0]], eyeAfter[eye[1]]), 1e-5f);
            Assert.Greater(Vector3.Distance(eyeBefore[eye[0]], eyeAfter[eye[0]]), .002f);
            // 얼굴에서 가장 먼 정점(손이나 발)은 움직이지 않는다.
            Vector3 face = before[source.GetTriangles(0)[0]];
            int foot = 0;
            for (int i = 1; i < before.Length; i++)
                if ((before[i] - face).sqrMagnitude > (before[foot] - face).sqrMagnitude)
                    foot = i;
            Assert.Less(Vector3.Distance(before[foot], after[foot]), 1e-6f);

            view.Apply(new CharacterAppearance());
            Vector3[] restored = skin.sharedMesh.vertices;
            for (int i = 0; i < before.Length; i++)
                Assert.Less(Vector3.Distance(before[i], restored[i]), 1e-5f);
        }
        finally
        {
            Object.DestroyImmediate(model);
        }
    }

    [Test]
    public void RayAtTheFaceFindsThePlaceItTouches()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            var view = model.GetComponent<CharacterAppearanceView>();
            view.Apply(new CharacterAppearance());
            Vector3 nose = view.Head.TransformPoint(NoseTip);

            Assert.IsTrue(view.TryGrabFace(new Ray(nose + Vector3.forward, Vector3.back), out FaceGrab grab));
            Assert.Less(Vector3.Distance(NoseTip, grab.Rest), .004f);
            Assert.Less(Vector3.Distance(nose, grab.World), .004f);
            Assert.IsFalse(view.TryGrabFace(new Ray(nose + Vector3.forward + Vector3.up, Vector3.back), out _));
        }
        finally
        {
            Object.DestroyImmediate(model);
        }
    }

    private static float Next(System.Random random) => (float)(random.NextDouble() * 2 - 1) * .04f;

    private static Vector3 MoveAt(FaceSculpt sculpt, Vector3 position)
    {
        Vector3 move = Vector3.zero;
        for (int i = 0; i < FaceSculptLayout.Count; i++)
            move += sculpt.GetOffset(i) * FaceSculptLayout.Weight(i, position);
        return move;
    }
}
