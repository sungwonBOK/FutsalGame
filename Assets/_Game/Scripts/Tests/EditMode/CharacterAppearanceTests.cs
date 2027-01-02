using System.Collections.Generic;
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
        Assert.IsTrue(CharacterAppearance.TryDecode(new byte[] { 3, 1, 3, 1, 255 }, out CharacterAppearance decoded));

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
    public void DataOfTheOldModelIsRejected()
    {
        byte[] data = new CharacterAppearance().Encode();
        data[0] = 2;

        Assert.IsFalse(CharacterAppearance.TryDecode(data, out _));
    }

    [Test]
    public void EveryShapeSliderAndChoiceMovesTheModelAndNeutralDoesNot()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        AppearanceMorphs morphs = AppearanceMorphs.From(assets.morphs);
        var shift = new Vector3[morphs.PointCount];
        Assert.IsEmpty(morphs.UnknownNames);

        morphs.Blend(new CharacterAppearance(), shift);
        Assert.IsFalse(System.Array.Exists(shift, each => each != Vector3.zero));

        var sliders = new List<AppearanceSlider>();
        foreach ((AppearanceSlider first, AppearanceSlider last) in new[]
        {
            (AppearanceSlider.HeadWidth, AppearanceSlider.EarAngle), (AppearanceSlider.BodyBuild, AppearanceSlider.NeckThickness),
            (AppearanceSlider.ChestSize, AppearanceSlider.LegThickness), (AppearanceSlider.HipSize, AppearanceSlider.HandSize),
            (AppearanceSlider.EyeInnerCorner, AppearanceSlider.EarLobe)
        })
            for (int i = (int)first; i <= (int)last; i++)
                sliders.Add((AppearanceSlider)i);
        foreach (AppearanceSlider slider in sliders)
            foreach (float value in new[] { -1f, 1f })
            {
                var appearance = new CharacterAppearance();
                appearance.SetSlider(slider, value);
                morphs.Blend(appearance, shift);
                Assert.IsTrue(System.Array.Exists(shift, each => each.sqrMagnitude > 1e-8f), slider + " " + value);
            }

        foreach (AppearanceChoice choice in new[] { AppearanceChoice.FaceBase, AppearanceChoice.FaceShape, AppearanceChoice.BodyType, AppearanceChoice.Sex })
            for (int option = 1; option < AppearanceOptions.CountOf(choice); option++)
            {
                var appearance = new CharacterAppearance();
                appearance.SetChoice(choice, option);
                morphs.Blend(appearance, shift);
                Assert.IsTrue(System.Array.Exists(shift, each => each.sqrMagnitude > 1e-8f), choice + " " + option);
            }
    }

    [Test]
    public void HeightAndHeadSizeChangeTheSkeletonAndNeutralRestoresIt()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            Transform body = model.transform.Find("PlayerBody");
            var rig = new AppearanceBoneRig(body);
            Assert.IsEmpty(rig.MissingBones);
            rig.Apply(new CharacterAppearance());
            string neutral = Describe(body);

            foreach (AppearanceSlider slider in new[] { AppearanceSlider.BodyHeight, AppearanceSlider.HeadSize })
            {
                var appearance = new CharacterAppearance();
                appearance.SetSlider(slider, 1f);
                rig.Apply(appearance);
                Assert.AreNotEqual(neutral, Describe(body), slider.ToString());
                rig.Apply(new CharacterAppearance());
                Assert.AreEqual(neutral, Describe(body), slider.ToString());
            }
        }
        finally
        {
            Object.DestroyImmediate(model);
        }
    }

    [Test]
    public void ClothesAndFaceFollowTheBodyShape()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        GameObject model = Object.Instantiate(assets.previewPrefab);
        try
        {
            var view = model.GetComponent<CharacterAppearanceView>();
            var shirt = System.Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(), each => each.name == "Shirt");
            var lashes = System.Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(), each => each.name == "Lashes");
            view.Apply(new CharacterAppearance());
            Vector3[] shirtBefore = shirt.sharedMesh.vertices, lashBefore = lashes.sharedMesh.vertices;

            var appearance = new CharacterAppearance();
            appearance.SetChoice(AppearanceChoice.BodyType, 1);
            appearance.SetSlider(AppearanceSlider.EyeHeight, 1f);
            view.Apply(appearance);

            Assert.Greater(Largest(shirtBefore, shirt.sharedMesh.vertices), .005f);
            Assert.Greater(Largest(lashBefore, lashes.sharedMesh.vertices), .0005f);
            view.Apply(new CharacterAppearance());
            Assert.Less(Largest(shirtBefore, shirt.sharedMesh.vertices), 1e-6f);
        }
        finally
        {
            Object.DestroyImmediate(model);
        }

        static float Largest(Vector3[] before, Vector3[] after)
        {
            Assert.AreEqual(before.Length, after.Length);
            float largest = 0f;
            for (int i = 0; i < before.Length; i++)
                largest = Mathf.Max(largest, (after[i] - before[i]).magnitude);
            return largest;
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
