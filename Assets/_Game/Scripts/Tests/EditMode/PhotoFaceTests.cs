using System;
using NUnit.Framework;
using UnityEngine;

public class PhotoFaceTests
{
    private static PhotoFaceAssets Assets => Resources.Load<PhotoFaceAssets>(PhotoFaceAssets.ResourcePath);

    [Test]
    public void AssetsMatchTheCurrentModelAndHairStyles()
    {
        PhotoFaceAssets assets = Assets;

        Assert.IsNotNull(assets.faceDetector);
        Assert.IsNotNull(assets.faceLandmarks);
        Assert.IsNotNull(assets.photoParts);
        Assert.AreEqual(assets.measured.Length, assets.rest.Length);
        Assert.AreEqual(HairStyles.All.Length * HairSilhouette.CellCount, assets.hairSilhouettes.Length,
            "머리 스타일을 바꾸면 Tools/Futsal/Appearance/Build Photo Face Assets를 다시 실행한다.");
    }

    [Test]
    public void AlignmentUndoesTurnScaleAndMove()
    {
        Vector3[] target = Assets.measured;
        Quaternion turn = Quaternion.Euler(8f, -14f, 5f);
        Vector3[] source = Array.ConvertAll(target, point => turn * point * 2300f + new Vector3(-400f, -300f, 20f));

        PhotoAlignment alignment = PhotoAlignment.Between(source, target, Assets.weights);

        for (int i = 0; i < target.Length; i += 20)
        {
            Assert.Less(Vector3.Distance(target[i], alignment.Apply(source[i])), 1e-4f);
            Assert.Less(Vector3.Distance(source[i], alignment.Invert(target[i])), .3f);
        }
    }

    [Test]
    public void UnchangedFaceStaysNeutralAndWiderFaceBecomesWider()
    {
        var fit = new PhotoFaceFit(Assets);
        var same = new FaceSculpt();
        var wide = new FaceSculpt();
        PhotoFace neutral = Face(point => point);
        PhotoFace wider = Face(point => new Vector3(point.x * 1.12f, point.y, point.z));

        fit.Apply(neutral, fit.Align(neutral), same);
        fit.Apply(wider, fit.Align(wider), wide);

        int cheek = Farthest();
        Assert.Less(MoveAt(same, Assets.rest[cheek]).magnitude, .0003f);
        Vector3 move = MoveAt(wide, Assets.rest[cheek]);
        Assert.Greater(move.x * Mathf.Sign(Assets.rest[cheek].x), .001f);
        Vector3 opposite = MoveAt(wide, Vector3.Scale(Assets.rest[cheek], new Vector3(-1f, 1f, 1f)));
        Assert.AreEqual(-move.x, opposite.x, .0003f, "한 장의 사진으로는 좌우를 똑같이 맞춘다.");
    }

    [Test]
    public void EachHairSilhouettePicksAStyleThatLooksTheSame()
    {
        byte[] styles = Assets.hairSilhouettes;
        for (int style = 0; style < HairStyles.All.Length; style++)
        {
            byte[] silhouette = styles.AsSpan(style * HairSilhouette.CellCount, HairSilhouette.CellCount).ToArray();
            int picked = PhotoLook.NearestHairStyle(silhouette, styles);
            if (HairSilhouette.Area(silhouette) < PhotoLook.BaldArea)
            {
                Assert.AreEqual(0, picked, HairStyles.Names[style]);
                continue;
            }
            float overlap = HairSilhouette.Overlap(silhouette,
                styles.AsSpan(picked * HairSilhouette.CellCount, HairSilhouette.CellCount));
            // 드문 결의 머리는 윤곽이 비슷한 흔한 머리로 대신 골라도 된다.
            bool rare = HairStyles.All[style].Category is HairCategory.Braided or HairCategory.Curly or HairCategory.Tied;
            Assert.Greater(overlap, rare ? .83f : .97f, HairStyles.Names[style]);
        }
    }

    [Test]
    public void TurningAPhotoMovesItsCornersClockwise()
    {
        var photo = new PhotoPixels(new Color32[] { Color.red, Color.green, Color.blue, Color.white, Color.black, Color.gray }, 3, 2);

        PhotoPixels turned = photo.Turned(1);

        Assert.AreEqual(2, turned.Width);
        Assert.AreEqual(3, turned.Height);
        Assert.AreEqual(Color.red, turned.Sample(new Vector2(1.5f, .5f)));
        Assert.AreEqual(Color.white, turned.Sample(new Vector2(.5f, .5f)));
        Assert.AreEqual(Color.red, photo.Turned(4).Sample(new Vector2(.5f, .5f)));
    }

    [TestCase(0f, 0)]
    [TestCase(20f, 0)]
    [TestCase(-90f, 1)]
    [TestCase(180f, 2)]
    [TestCase(90f, 3)]
    public void LyingFaceTellsHowToStandItUp(float roll, int turns)
    {
        Quaternion lying = Quaternion.Euler(0f, 0f, roll);

        Assert.AreEqual(turns, Face(point => lying * point).TurnsToUpright);
    }

    [Test]
    public void PhotoWithoutAFaceGivesNothing()
    {
        var plain = new Texture2D(64, 48);
        using var matcher = new PhotoFaceMatcher();
        int turns = 0;
        try
        {
            Assert.IsNull(matcher.Match(plain, new CharacterAppearance(), ref turns));
            Assert.AreEqual(0, turns);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(plain);
        }
    }

    /// <summary>기본 얼굴의 점을 바꿔 사진에서 읽은 것처럼 만든다.</summary>
    private static PhotoFace Face(Func<Vector3, Vector3> change)
    {
        var landmarks = new Vector3[PhotoFace.LandmarkCount];
        for (int i = 0; i < Assets.measured.Length; i++)
            landmarks[i] = new Vector3(400f, 500f, 0f) - change(Assets.measured[i]) * 2000f;
        var photo = new PhotoPixels(new Color32[1], 1, 1);
        return new PhotoFace(photo, landmarks, new PhotoCrop(Vector2.zero, 1f, 0f),
            new PhotoPart[PhotoFace.PartResolution * PhotoFace.PartResolution]);
    }

    private static int Farthest()
    {
        int best = 0;
        for (int i = 0; i < Assets.rest.Length; i++)
            if (Assets.weights[i] > 0f && Assets.rest[i].x > Assets.rest[best].x)
                best = i;
        return best;
    }

    private static Vector3 MoveAt(FaceSculpt sculpt, Vector3 position)
    {
        Vector3 move = Vector3.zero;
        for (int i = 0; i < FaceSculptLayout.Count; i++)
            move += sculpt.GetOffset(i) * FaceSculptLayout.Weight(i, position);
        return move;
    }
}
