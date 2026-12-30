using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public class CharacterAppearanceTests
{
    [Test]
    public void EncodedAppearanceRoundTripsAndFitsNetworkPayload()
    {
        CharacterAppearance original = AppearancePresets.CreateRandom(new System.Random(5));

        byte[] data = original.Encode();

        Assert.LessOrEqual(data.Length, CharacterAppearance.MaxEncodedLength);
        Assert.IsTrue(CharacterAppearance.TryDecode(data, out CharacterAppearance decoded));
        Assert.AreEqual(original, decoded);
    }

    [Test]
    public void BrokenDataIsRejected()
    {
        byte[] valid = new CharacterAppearance().Encode();
        byte[] wrongVersion = (byte[])valid.Clone();
        wrongVersion[0] = 99;
        byte[] wrongLength = (byte[])valid.Clone();
        wrongLength[1] = 200;

        Assert.IsFalse(CharacterAppearance.TryDecode(null, out _));
        Assert.IsFalse(CharacterAppearance.TryDecode(Array.Empty<byte>(), out _));
        Assert.IsFalse(CharacterAppearance.TryDecode(wrongVersion, out _));
        Assert.IsFalse(CharacterAppearance.TryDecode(wrongLength, out _));
        Assert.IsFalse(CharacterAppearance.TryDecode(new byte[CharacterAppearance.MaxEncodedLength + 1], out _));
    }

    [Test]
    public void UnknownChoiceFallsBackToFirstOption()
    {
        byte[] data = new CharacterAppearance().Encode();
        data[2 + (int)AppearanceChoice.HairStyle] = 250;

        Assert.IsTrue(CharacterAppearance.TryDecode(data, out CharacterAppearance decoded));
        Assert.AreEqual(0, decoded.GetChoice(AppearanceChoice.HairStyle));
    }

    [Test]
    public void OlderDataWithFewerItemsKeepsMissingItemsNeutral()
    {
        // 버전, 선택 1개(피부 3), 슬라이더 1개(최대)
        Assert.IsTrue(CharacterAppearance.TryDecode(new byte[] { 1, 1, 3, 1, 255 }, out CharacterAppearance decoded));

        Assert.AreEqual(3, decoded.GetChoice(AppearanceChoice.SkinTone));
        Assert.AreEqual(1f, decoded.GetSlider((AppearanceSlider)0));
        Assert.AreEqual(0f, decoded.GetSlider(AppearanceSlider.LegThickness));
    }

    [Test]
    public void NewPlayerStartsFromAnUnshapedFace()
    {
        CharacterAppearance face = AppearancePresets.CreateDefault();

        for (int i = 0; i < (int)AppearanceSlider.Count; i++)
            Assert.AreEqual(0f, face.GetSlider((AppearanceSlider)i));
        Assert.IsTrue(face.Sculpt.IsNeutral);
    }

    [Test]
    public void PickingBodyKeepsFaceAndPickingFaceKeepsBody()
    {
        CharacterAppearance current = AppearancePresets.CreateStarter(1);
        float nose = current.GetSlider(AppearanceSlider.NoseWidth);

        AppearancePresets.ApplyBody(current, 5);
        Assert.AreEqual(nose, current.GetSlider(AppearanceSlider.NoseWidth));

        CharacterAppearance next = AppearancePresets.WithBodyOf(AppearancePresets.CreateStarter(2), current);
        Assert.AreEqual(current.GetSlider(AppearanceSlider.ArmThickness), next.GetSlider(AppearanceSlider.ArmThickness));
    }

    [Test]
    public void DraggingOneSliderIsUndoneInOneStep()
    {
        var session = new AppearanceEditSession(new CharacterAppearance());
        for (int i = 1; i <= 5; i++)
        {
            float value = i * 0.1f;
            session.Edit(AppearanceSlider.NoseWidth, a => a.SetSlider(AppearanceSlider.NoseWidth, value));
        }

        session.Undo();

        Assert.AreEqual(0f, session.Current.GetSlider(AppearanceSlider.NoseWidth));
        Assert.IsFalse(session.CanUndo);
        Assert.IsFalse(session.HasUnsavedChanges);
    }

    [Test]
    public void EverySliderChangesTheModelAndNeutralRestoresIt()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            Transform body = model.transform.Find("AfricanFootballPlayerVisual");
            var rig = new AppearanceBoneRig(body);
            Assert.IsEmpty(rig.MissingBones);
            rig.Apply(new CharacterAppearance());
            string neutral = Describe(body);

            for (int i = 0; i <= (int)AppearanceSlider.LegThickness; i++)
            {
                var appearance = new CharacterAppearance();
                appearance.SetSlider((AppearanceSlider)i, 1f);
                rig.Apply(appearance);
                Assert.AreNotEqual(neutral, Describe(body), ((AppearanceSlider)i).ToString());
                rig.Apply(new CharacterAppearance());
                Assert.AreEqual(neutral, Describe(body), ((AppearanceSlider)i).ToString());
            }
        }
        finally
        {
            Object.DestroyImmediate(model);
        }
    }

    [Test]
    public void LimbThicknessKeepsHandPosition()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            Transform body = model.transform.Find("AfricanFootballPlayerVisual");
            Transform hand = System.Array.Find(body.GetComponentsInChildren<Transform>(), t => t.name == "lHand");
            var appearance = new CharacterAppearance();
            var rig = new AppearanceBoneRig(body);
            rig.Apply(appearance);
            Vector3 before = hand.position, size = hand.lossyScale;

            appearance.SetSlider(AppearanceSlider.ArmThickness, 1f);
            rig.Apply(appearance);

            Assert.Less(Vector3.Distance(before, hand.position), 0.001f);
            Assert.Less(Vector3.Distance(size, hand.lossyScale), 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(model);
        }
    }

    [Test]
    public void EveryHairAndBeardStyleGrowsStrandsUnlessItIsPainted()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            var view = model.GetComponent<CharacterAppearanceView>();
            for (int style = 0; style < HairStyles.All.Length; style++)
            {
                CharacterAppearance appearance = AppearancePresets.CreateDefault();
                appearance.SetChoice(AppearanceChoice.HairStyle, style);
                view.Apply(appearance);
                var hair = view.Head.Find("Hair");
                Assert.AreEqual(!HairStyles.All[style].PaintOnly, hair.GetComponent<MeshRenderer>().enabled, HairStyles.Names[style]);
                if (!HairStyles.All[style].PaintOnly)
                    Assert.Greater(hair.GetComponent<MeshFilter>().sharedMesh.vertexCount, 500, HairStyles.Names[style]);
            }
        }
        finally
        {
            Object.DestroyImmediate(model);
        }
    }

    [Test]
    public void NetPlayerPrefabCanShowAndSendAppearance()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/NetPlayer.prefab");

        Assert.IsNotNull(prefab.GetComponentInChildren<CharacterAppearanceView>(true));
        Assert.IsNotNull(prefab.GetComponent("NetworkPlayerAppearance"));
    }

    private static string Describe(Transform root)
    {
        var text = new System.Text.StringBuilder();
        foreach (Transform item in root.GetComponentsInChildren<Transform>())
            text.Append(item.localPosition.ToString("F5")).Append(item.localRotation.ToString("F5"))
                .Append(item.localScale.ToString("F5"));
        return text.ToString();
    }
}
