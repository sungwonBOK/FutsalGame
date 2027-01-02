/// <summary>
/// 연속으로 조절하는 외형 항목. 저장 데이터와 네트워크가 이 순서를 그대로 쓰므로 값은 맨 뒤(Count 앞)에만 추가한다.
/// </summary>
public enum AppearanceSlider : byte
{
    HeadWidth, HeadLength, Cheekbones, CheekFullness, JawWidth, JawHeight, ChinLength, ChinWidth, ChinForward,
    BrowHeight, BrowTilt, BrowDepth,
    EyeSize, EyeSpacing, EyeHeight, EyeTilt, EyeOpen,
    NoseWidth, NoseLength, NoseProjection, BridgeHeight, BridgeWidth, NoseTip, NostrilSize,
    MouthWidth, MouthHeight, UpperLip, LowerLip, MouthCorners, LipForward,
    EarSize, EarAngle,
    BodyHeight, BodyBuild, ShoulderWidth, NeckThickness, HeadSize,
    ChestSize, WaistSize, ArmThickness, LegThickness,
    // 뼈가 아니라 피부 텍스처를 바꾸며 0~1만 쓴다.
    Wrinkles, Freckles, LipColor, EyeShade,
    // 머리와 수염의 모양을 바꾼다. Hairline은 0~1만 쓴다.
    HairLength, HairVolume, HairCurl, Hairline, BeardLength,
    // 피부색을 고른 뒤 밝기와 붉은 기, 윤기를 조금씩 옮긴다.
    SkinLightness, SkinWarmth, Blush, SkinShine, BrowStrength,
    // 몸
    HipSize, CalfSize, ForearmSize, HandSize,
    // 새 모델에서 늘어난 얼굴 조절. 눈
    EyeInnerCorner, EyeInnerHeight, EyeOuterHeight, EyeFold, EyelidCrease, EyelidFullness, EyeDepth, EyeBags,
    // 이마와 얼굴형
    ForeheadHeight, ForeheadSlope, Temples, HeadDepth, FaceAge, FaceFat, CheekInner, CheekHeight, ChinBones, ChinCleft, ChinJut,
    // 코
    NoseHump, NoseCurve, NoseTipWidth, NoseBase, NoseHeight, NoseVolume, NostrilWidth, NoseMidWidth, NoseLowWidth, NoseDepth, NosePinch,
    // 입
    UpperLipFullness, LowerLipFullness, UpperLipWidth, LowerLipWidth, UpperLipMiddle, LowerLipMiddle, UpperLipEdge, LowerLipEdge,
    CupidsBow, CupidsBowWidth, MouthTall, MouthDepth,
    // 귀
    EarHeight, EarLobe,
    // 고른 얼굴형을 얼마나 강하게 줄지. 0이 절반이다.
    FaceShapeAmount,
    // 눈썹은 피부와 따로 움직인다. 속눈썹 길이
    BrowSpacing, BrowThickness, BrowLength, LashLength,
    Count
}

/// <summary>목록에서 하나를 고르는 외형 항목. AppearanceSlider와 같은 이유로 맨 뒤에만 추가한다.</summary>
public enum AppearanceChoice : byte
{
    SkinTone, EyeColor, HairStyle, HairColor, BrowStyle, BeardStyle, BeardColor, BootColor,
    FaceBase, FaceShape, BodyType, Sex,
    Count
}
