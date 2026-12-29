using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

/// <summary>
/// 커스터마이징 화면. 저장된 얼굴이나 평범한 얼굴에서 바로 빚기 시작하고, 나머지 탭은 필요할 때만 쓴다.
/// 1600x900 페이지 하나를 통째로 그리며, 페이지가 사라지면 미리보기도 함께 정리한다.
/// </summary>
internal sealed class AppearanceScreen : MonoBehaviour
{
    private enum CustomizeTab { Sculpt, Examples, Face, Eyes, Nose, Mouth, Hair, Beard, Colors, Body }

    private static readonly Dictionary<CustomizeTab, (AppearanceSlider slider, string label)[]> TabSliders =
        new Dictionary<CustomizeTab, (AppearanceSlider, string)[]>
    {
        [CustomizeTab.Face] = new[]
        {
            (AppearanceSlider.HeadWidth, "얼굴 너비"), (AppearanceSlider.HeadLength, "얼굴 길이"),
            (AppearanceSlider.Cheekbones, "광대"), (AppearanceSlider.CheekFullness, "볼살"),
            (AppearanceSlider.JawWidth, "턱 너비"), (AppearanceSlider.JawHeight, "턱 각도"),
            (AppearanceSlider.ChinLength, "턱끝 길이"), (AppearanceSlider.ChinWidth, "턱끝 너비"),
            (AppearanceSlider.ChinForward, "턱끝 돌출"), (AppearanceSlider.EarSize, "귀 크기"),
            (AppearanceSlider.EarAngle, "귀 벌어짐")
        },
        [CustomizeTab.Eyes] = new[]
        {
            (AppearanceSlider.EyeSize, "눈 크기"), (AppearanceSlider.EyeSpacing, "눈 사이"),
            (AppearanceSlider.EyeHeight, "눈 높이"), (AppearanceSlider.EyeTilt, "눈꼬리"),
            (AppearanceSlider.EyeOpen, "눈 뜨기"), (AppearanceSlider.BrowHeight, "눈썹 높이"),
            (AppearanceSlider.BrowTilt, "눈썹 기울기"), (AppearanceSlider.BrowDepth, "눈썹뼈 돌출")
        },
        [CustomizeTab.Nose] = new[]
        {
            (AppearanceSlider.NoseWidth, "코 너비"), (AppearanceSlider.NoseLength, "코 길이"),
            (AppearanceSlider.NoseProjection, "코 높이"), (AppearanceSlider.BridgeHeight, "콧대 높이"),
            (AppearanceSlider.BridgeWidth, "콧대 너비"), (AppearanceSlider.NoseTip, "코끝 각도"),
            (AppearanceSlider.NostrilSize, "콧볼 크기")
        },
        [CustomizeTab.Mouth] = new[]
        {
            (AppearanceSlider.MouthWidth, "입 너비"), (AppearanceSlider.MouthHeight, "입 위치"),
            (AppearanceSlider.UpperLip, "윗입술"), (AppearanceSlider.LowerLip, "아랫입술"),
            (AppearanceSlider.MouthCorners, "입꼬리"), (AppearanceSlider.LipForward, "입 돌출")
        },
        [CustomizeTab.Body] = new[]
        {
            (AppearanceSlider.BodyHeight, "키"), (AppearanceSlider.BodyBuild, "체격"),
            (AppearanceSlider.ShoulderWidth, "어깨"), (AppearanceSlider.ChestSize, "가슴"),
            (AppearanceSlider.WaistSize, "허리"), (AppearanceSlider.ArmThickness, "팔"),
            (AppearanceSlider.LegThickness, "다리"), (AppearanceSlider.NeckThickness, "목"),
            (AppearanceSlider.HeadSize, "머리 크기"), (AppearanceSlider.HipSize, "골반"),
            (AppearanceSlider.ForearmSize, "팔뚝"), (AppearanceSlider.CalfSize, "종아리"),
            (AppearanceSlider.HandSize, "손 크기")
        }
    };

    private const float PanelWidth = 800;

    private PregameControls ui;
    private RectTransform pageRoot;
    private AppearancePreviewStage previewStage;
    private AppearanceEditSession editSession;
    private FaceSculptTool sculptTool;
    private readonly ReferencePhoto photo = new ReferencePhoto();
    private readonly PhotoFaceMatcher photoMatcher = new PhotoFaceMatcher();
    private RectTransform brushRing;
    private Vector2? pointer;
    private Text previewHint;
    private RectTransform tabRoot;
    private Button[] tabButtons;
    private Button undoButton;
    private Text saveCaption;
    private CustomizeTab tab;
    private AppearanceThumbnails thumbnails;
    private AppearanceLookTabs lookTabs;
    private readonly List<Texture> bodyPictures = new List<Texture>();

    /// <summary>페이지에 화면을 그리고 처음 선택할 버튼을 돌려준다.</summary>
    public static Selectable Open(RectTransform pageRoot, PregameControls ui, Action onClose)
    {
        var screen = pageRoot.gameObject.AddComponent<AppearanceScreen>();
        screen.ui = ui;
        screen.pageRoot = pageRoot;
        Button back = ui.Button(pageRoot, "‹", 90, 64, 86, 66, () => onClose(), size: 48);
        back.GetComponentInChildren<Text>().color = Orange;
        ui.Label(pageRoot, "Title", "내 선수", 207, 47, 1190, 98, 63, true);
        screen.Build();
        return back;
    }

    private void Build()
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        if (assets == null || assets.previewPrefab == null)
        {
            ui.Label(pageRoot, "Missing assets", "이 빌드에서는 캐릭터를 꾸밀 수 없습니다.", 90, 200, 900, 60, 27);
            Debug.LogError("[AppearanceScreen] 외형 에셋이 없습니다. Tools/Futsal/Appearance/Build Assets를 실행하세요.");
            return;
        }

        editSession = new AppearanceEditSession(AppearanceStorage.Load());
        previewStage = new AppearancePreviewStage(assets.previewPrefab, 1120, 1240);
        sculptTool = new FaceSculptTool(previewStage, editSession);
        thumbnails = new AppearanceThumbnails(assets.previewPrefab);
        lookTabs = new AppearanceLookTabs(ui, editSession, thumbnails, ShowEdited);
        BuildPreview();

        string[] names = { "빚기", "예시", "얼굴형", "눈", "코", "입", "머리", "수염·눈썹", "피부·색", "체형" };
        tabButtons = new Button[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var target = (CustomizeTab)i;
            tabButtons[i] = ui.Button(pageRoot, names[i], 690 + i * 82, 160, 78, 50,
                () => ShowTab(target), size: 16);
        }

        ui.Button(pageRoot, "무작위", 690, 800, 170, 62, () =>
        {
            editSession.Replace(null, AppearancePresets.CreateRandom(new System.Random()));
            Refresh();
        }, size: 24);
        undoButton = ui.Button(pageRoot, "되돌리기", 875, 800, 150, 62, () =>
        {
            editSession.Undo();
            Refresh();
        }, size: 24);
        Button save = ui.Button(pageRoot, "저장", 1230, 794, 270, 72, () =>
        {
            editSession.Save();
            ShowEdited();
        }, true, 31);
        saveCaption = save.GetComponentInChildren<Text>();
        ShowTab(CustomizeTab.Sculpt);
    }

    private void BuildPreview()
    {
        RectTransform frame = Frame(pageRoot, "Preview", 90, 160, 564, 624);
        RectTransform view = Rect(frame, "Character", 2, 2, 560, 620);
        var image = view.gameObject.AddComponent<RawImage>();
        image.texture = previewStage.Texture;
        var input = view.gameObject.AddComponent<AppearancePreviewInput>();
        input.Grabbed = sculptTool.TryGrab;
        input.Pulled = point =>
        {
            sculptTool.PullTo(point);
            ShowEdited();
        };
        input.Released = sculptTool.Release;
        input.Turned = delta =>
        {
            previewStage?.Turn(-delta.x * 0.5f);
            previewStage?.Tilt(delta.y * 0.3f);
        };
        input.Scrolled = delta => previewStage?.Zoom(delta * 0.05f);
        input.Hovered = point => pointer = point;
        view.gameObject.AddComponent<RectMask2D>();
        brushRing = Rect(view, "Brush", 0, 0, 0, 0);
        brushRing.anchorMin = brushRing.anchorMax = Vector2.zero;
        brushRing.pivot = new Vector2(0.5f, 0.5f);
        brushRing.gameObject.AddComponent<BrushRing>().raycastTarget = false;

        ui.Button(pageRoot, "‹ 돌리기", 90, 800, 130, 50, () => previewStage.Turn(30f), size: 20);
        ui.Button(pageRoot, "돌리기 ›", 230, 800, 130, 50, () => previewStage.Turn(-30f), size: 20);
        previewHint = ui.Label(pageRoot, "Preview hint", "", 372, 800, 290, 50, 17);
        previewHint.color = Muted;
    }

    private void Update()
    {
        if (previewStage == null)
            return;
        previewStage.Tick(Time.unscaledDeltaTime);
        ShowBrush();
        thumbnails.Tick();
    }

    /// <summary>끌면 따라올 넓이를 마우스 둘레에 원으로 보여준다.</summary>
    private void ShowBrush()
    {
        bool visible = pointer.HasValue && sculptTool.Enabled;
        brushRing.gameObject.SetActive(visible);
        if (!visible)
            return;
        Vector2 size = ((RectTransform)brushRing.parent).rect.size;
        // 가장자리는 거의 움직이지 않으므로 절반 넘게 따라오는 범위만 그린다.
        float reach = FaceSculptLayout.Radius(sculptTool.Layer) * 0.45f;
        brushRing.sizeDelta = Vector2.one * (previewStage.ShareOfHeight(reach) * 2f * size.y);
        brushRing.anchoredPosition = Vector2.Scale(pointer.Value, size);
    }

    private void OnDestroy()
    {
        previewStage?.Dispose();
        previewStage = null;
        thumbnails?.Dispose();
        photo.Dispose();
        photoMatcher.Dispose();
    }

    private void ShowTab(CustomizeTab next)
    {
        tab = next;
        previewStage.FocusOnFace(tab != CustomizeTab.Body);
        sculptTool.Enabled = tab == CustomizeTab.Sculpt;
        previewStage.HoldStill(sculptTool.Enabled);
        previewHint.text = sculptTool.Enabled ? "얼굴을 끌어서 빚기 · 휠로 확대" : "끌어서 돌리기 · 휠로 확대";
        for (int i = 0; i < tabButtons.Length; i++)
            tabButtons[i].GetComponentInChildren<Text>().color = i == (int)tab ? Orange : TextColor;
        Refresh();
    }

    /// <summary>값이 한꺼번에 바뀌는 동작(탭, 프리셋, 되돌리기) 뒤에 현재 탭을 다시 그린다.</summary>
    private void Refresh()
    {
        thumbnails.CancelPending();
        if (tabRoot != null)
        {
            tabRoot.gameObject.SetActive(false);
            Destroy(tabRoot.gameObject);
        }

        tabRoot = Frame(pageRoot, "Tab " + tab, 690, 222, PanelWidth + 20, 562);
        switch (tab)
        {
            case CustomizeTab.Sculpt:
                _ = new FaceSculptPanel(ui, tabRoot, sculptTool, photo, previewStage, ClearSculpt,
                    finished => StartCoroutine(MatchPhoto(finished)));
                break;
            case CustomizeTab.Examples: BuildExamplesTab(); break;
            case CustomizeTab.Hair: lookTabs.BuildHair(tabRoot); break;
            case CustomizeTab.Beard: lookTabs.BuildBeard(tabRoot); break;
            case CustomizeTab.Colors: lookTabs.BuildColors(tabRoot); break;
            default: BuildSliders(TabSliders[tab]); break;
        }
        ShowEdited();
    }

    private void ShowEdited()
    {
        previewStage.Show(editSession.Current);
        undoButton.interactable = editSession.CanUndo;
        saveCaption.text = editSession.HasUnsavedChanges ? "저장" : "저장됨";
    }

    private void ClearSculpt()
    {
        editSession.Edit(null, appearance => appearance.Sculpt.Clear());
        ShowEdited();
    }

    /// <summary>계산하는 동안 화면이 잠깐 멈추므로 안내 글이 먼저 보이게 한 프레임 기다린다.</summary>
    private IEnumerator MatchPhoto(Action<string> finished)
    {
        yield return null;
        yield return null;
        if (photo.Texture == null)
        {
            finished("사진을 먼저 불러와 주세요.");
            yield break;
        }

        int turns = photo.QuarterTurns;
        CharacterAppearance matched = photoMatcher.Match(photo.Texture, editSession.Current, ref turns);
        if (matched != null)
        {
            photo.QuarterTurns = turns;
            editSession.Replace(null, matched);
            previewStage.LookFrom(0f);
            ShowEdited();
        }
        // 기다리는 사이 다른 탭으로 옮겼으면 안내 글이 이미 사라졌다.
        if (tab == CustomizeTab.Sculpt)
            finished(matched != null
                ? "사진과 비슷하게 맞췄어요.\n이제 끌어서 다듬어 주세요.\n되돌리기를 누르면 전 얼굴로 돌아가요."
                : "얼굴을 찾지 못했어요.\n얼굴이 크고 밝게 나온\n정면 사진을 써 주세요.");
    }

    private void BuildExamplesTab()
    {
        lookTabs.BuildFaces(tabRoot, index =>
        {
            editSession.Replace(null, AppearancePresets.WithBodyOf(AppearancePresets.CreateStarter(index), editSession.Current));
            previewStage.FocusOnFace(true);
            ShowEdited();
        });

        foreach (Texture picture in bodyPictures)
            previewStage.ReleaseCapture(picture);
        bodyPictures.Clear();
        ui.Label(tabRoot, "Body title", "체형 예시", 20, 302, 500, 36, 22, true);
        for (int i = 0; i < AppearancePresets.BodyNames.Length; i++)
        {
            int index = i;
            CharacterAppearance example = editSession.Current.Clone();
            AppearancePresets.ApplyBody(example, i);
            Texture picture = previewStage.Capture(example, false, 160, 280);
            bodyPictures.Add(picture);
            float x = 20 + i * 98;
            Picture(AppearancePresets.BodyNames[i], picture, x, 340, 92, 160, () =>
            {
                editSession.Edit(null, appearance => AppearancePresets.ApplyBody(appearance, index));
                previewStage.FocusOnFace(false);
                ShowEdited();
            });
            ui.Label(tabRoot, "Body name", AppearancePresets.BodyNames[i], x, 500, 92, 24, 15, true, TextAnchor.MiddleCenter);
        }

        ui.Label(tabRoot, "Next step", "고르지 않아도 돼요. 고르면 지금 얼굴이나 체형을 대신하고, 이어서 빚을 수 있어요.", 20, 526, 780, 32, 16).color = Muted;
    }

    private void Picture(string name, Texture texture, float x, float y, float width, float height, Action pick)
    {
        RectTransform frame = Rect(tabRoot, name, x, y, width, height);
        Image border = Solid(frame, Color.white);
        border.raycastTarget = true;
        var image = Rect(frame, "Picture", 3, 3, width - 6, height - 6).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = border;
        ColorBlock states = button.colors;
        states.normalColor = Border;
        states.highlightedColor = states.selectedColor = states.pressedColor = Orange;
        button.colors = states;
        button.onClick.AddListener(() => pick());
    }

    private void BuildSliders((AppearanceSlider slider, string label)[] items)
    {
        int columns = items.Length > 11 ? 2 : 1;
        AppearanceSliderControl.CreateGrid(ui, tabRoot, items, 16, columns > 1 ? 70 : Mathf.Min(60f, 540f / items.Length), columns,
            editSession, ShowEdited);
    }
}
