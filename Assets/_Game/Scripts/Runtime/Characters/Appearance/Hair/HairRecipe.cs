using UnityEngine;

/// <summary>머리 고르기 화면에서 묶어 보여주는 분류.</summary>
public enum HairCategory : byte { Short, Medium, Long, Curly, Braided, Tied, Shaved }

/// <summary>윗머리를 어느 쪽으로 빗는지.</summary>
public enum HairComb : byte { Down, Forward, Back, Side, Middle, Up }

/// <summary>가닥 하나의 생김새.</summary>
public enum HairStrandKind : byte { Card, Loc, Braid, Twist }

/// <summary>
/// 머리 모양 하나의 설계값. HairBuilder가 이 값대로 두피에서 가닥을 길러 메시를 만들므로,
/// 새 머리 모양은 메시 파일 없이 여기에 값만 추가하면 된다. 길이 단위는 m이다.
/// </summary>
public sealed class HairRecipe
{
    public string Name;
    public HairCategory Category;

    // 자리마다의 길이
    public float Top = .03f, Front = .03f, Side = .012f, Back = .012f;
    /// <summary>옆·뒤를 이 높이(0 목덜미 ~ 1 정수리 옆)까지 민다. From부터 자라기 시작해 To에서 제 길이가 된다.</summary>
    public float FadeFrom, FadeTo;
    /// <summary>짧게 민 자리에 남는 털의 진하기. 옆, 위.</summary>
    public float SideShadow = .85f, TopShadow = .9f;

    // 자라는 방향
    public HairComb Comb = HairComb.Down;
    /// <summary>가르마 위치(머리 가운데에서 오른쪽으로).</summary>
    public float PartX;
    /// <summary>옆머리도 윗머리와 같은 방향으로 빗는다.</summary>
    public bool CombSides;
    /// <summary>뿌리에서 얼마나 서서 나오는지(0 눕기 ~ 1 곧게 서기).</summary>
    public float Lift = .5f;
    /// <summary>앞머리에만 더하는 서는 정도.</summary>
    public float FrontLift;
    public float CombPull = .35f, Gravity = .12f;
    /// <summary>겹겹이 쌓여 두피에서 떠오르는 높이.</summary>
    public float Volume = .008f;

    // 질감
    public float Curl, CurlPitch = .02f, Clump = .5f, Mess = .15f;
    public bool CurlyTexture;
    public float Spacing = .0062f, Width = .0095f;
    public HairStrandKind Kind;
    public float Thickness = .0045f;

    /// <summary>가운데 줄만 남기는 모히칸의 반너비. 0이면 쓰지 않는다.</summary>
    public float Ridge;
    /// <summary>두피가 비치지 않도록 속을 채우는 높이.</summary>
    public float Core = .0025f;
    /// <summary>윗면을 평평하게 자르는 높이(머리 뼈 기준). 0이면 쓰지 않는다.</summary>
    public float FlatTop;

    // 묶은 머리
    public bool Gathered;
    public Vector3 Knot;
    /// <summary>묶은 자리에 말아 올린 머리의 반지름.</summary>
    public float BunSize;
    /// <summary>묶은 자리에서 늘어지는 머리의 길이.</summary>
    public float TailLength;

    // 벗겨진 자리
    /// <summary>이마선과 정수리가 벗겨진 정도(0~1).</summary>
    public float Receding, BaldCrown;

    /// <summary>메시 없이 두피에 칠하기만 하는 스타일.</summary>
    public bool PaintOnly => Top <= 0f && Side <= 0f && Back <= 0f;
    public bool Bald => PaintOnly && TopShadow <= 0f && SideShadow <= 0f;
}
