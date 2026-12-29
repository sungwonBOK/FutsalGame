using System;
using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

/// <summary>얼굴을 직접 빚는 탭. 참고 사진과 붓 크기, 좌우 대칭, 보는 방향을 고른다.</summary>
internal sealed class FaceSculptPanel
{
    private static readonly string[] LayerNames = { "크게", "보통", "세밀하게" };
    private static readonly string[] LayerHints =
    {
        "얼굴 길이·폭, 이마, 턱처럼 큰 비율", "광대, 볼, 코, 눈 위치", "눈꺼풀, 콧볼, 입술 선"
    };

    private readonly PregameControls ui;
    private readonly RectTransform root;
    private readonly FaceSculptTool tool;
    private readonly ReferencePhoto photo;
    private readonly Button[] layerButtons = new Button[3];
    private readonly Text layerHint;
    private readonly Text symmetryCaption;
    private readonly ReferencePhotoView photoView;
    private readonly Text photoMessage;
    private readonly Button turnPhoto, removePhoto, matchPhoto;
    private readonly Text guide;
    private readonly Action<Action<string>> matchFace;

    public FaceSculptPanel(PregameControls ui, RectTransform root, FaceSculptTool tool, ReferencePhoto photo,
        AppearancePreviewStage stage, Action clearSculpt, Action<Action<string>> matchFace)
    {
        this.matchFace = matchFace;
        this.ui = ui;
        this.root = root;
        this.tool = tool;
        this.photo = photo;

        photoView = ReferencePhotoView.Create(Rect(root, "Photo frame", 20, 20, 400, 400), photo);
        photoMessage = ui.Label(root, "Photo message", "", 40, 100, 360, 240, 20, alignment: TextAnchor.MiddleCenter);
        photoMessage.color = Muted;
        if (WindowsImageDialog.Supported)
            ui.Button(root, "사진 불러오기", 20, 492, 190, 48, ChoosePhoto, size: 20);
        turnPhoto = ui.Button(root, "돌리기", 220, 492, 95, 48, () => { photo.Turn(); ShowPhoto(null); }, size: 18);
        removePhoto = ui.Button(root, "빼기", 325, 492, 95, 48, () => { photo.Dispose(); ShowPhoto(null); }, size: 18);
        matchPhoto = ui.Button(root, "이 사진으로 얼굴 맞추기", 20, 432, 400, 50, MatchPhoto, true, 21);
        guide = ui.Label(root, "Guide",
            "얼굴을 잡고 끌면 그 자리가 따라와요.\n빈 곳을 끌면 돌아가고, 휠로 확대해요.\n코나 턱의 높이는 옆모습에서 끌어 주세요.",
            444, 344, 352, 130, 19);
        guide.lineSpacing = 1.15f;
        ShowPhoto(null);

        Heading("붓 크기", 16);
        for (int i = 0; i < layerButtons.Length; i++)
        {
            var layer = (FaceSculptLayer)i;
            layerButtons[i] = ui.Button(root, LayerNames[i], 444 + i * 120, 52, 112, 52, () => PickLayer(layer), size: 20);
        }
        layerHint = ui.Label(root, "Layer hint", "", 444, 106, 356, 34, 17);
        layerHint.color = Muted;
        PickLayer(tool.Layer);

        Heading("좌우", 146);
        Button symmetry = ui.Button(root, "Symmetry", 444, 182, 352, 50, ToggleSymmetry, size: 20);
        symmetryCaption = symmetry.GetComponentInChildren<Text>();
        ShowSymmetry();

        Heading("보는 방향", 242);
        View("정면", 0f, 0, stage);
        View("반측면", 35f, 1, stage);
        View("옆모습", 90f, 2, stage);

        ui.Button(root, "빚은 모양 지우기", 444, 492, 352, 48, () => clearSculpt(), size: 20);
    }

    private void Heading(string title, float y) => ui.Label(root, title, title, 444, y, 300, 34, 22, true);

    private void View(string name, float yaw, int column, AppearancePreviewStage stage) =>
        ui.Button(root, name, 444 + column * 120, 278, 112, 50, () => stage.LookFrom(yaw), size: 20);

    private void PickLayer(FaceSculptLayer layer)
    {
        tool.Layer = layer;
        layerHint.text = LayerHints[(int)layer];
        for (int i = 0; i < layerButtons.Length; i++)
            layerButtons[i].GetComponentInChildren<Text>().color = i == (int)layer ? Orange : TextColor;
    }

    private void ToggleSymmetry()
    {
        tool.Symmetric = !tool.Symmetric;
        ShowSymmetry();
    }

    private void ShowSymmetry()
    {
        symmetryCaption.text = tool.Symmetric ? "양쪽 똑같이 바꾸기" : "잡은 쪽만 바꾸기";
        symmetryCaption.color = tool.Symmetric ? TextColor : Orange;
    }

    private void ChoosePhoto() => ShowPhoto(photo.Choose());

    private void MatchPhoto()
    {
        matchPhoto.interactable = false;
        guide.text = "사진에서 얼굴을 찾고 있어요…";
        matchFace(result =>
        {
            guide.text = result;
            ShowPhoto(null);
        });
    }

    private void ShowPhoto(string problem)
    {
        photoView.Show();
        bool has = photo.Texture != null;
        turnPhoto.interactable = removePhoto.interactable = has;
        matchPhoto.interactable = has && PhotoFaceMatcher.Supported;
        photoMessage.gameObject.SetActive(!has || problem != null);
        photoMessage.text = problem ?? (WindowsImageDialog.Supported
            ? "보면서 맞출 사진을 불러올 수 있어요.\n\n사진은 이 PC에서만 보이고,\n저장하거나 다른 사람에게 보내지 않아요.\n친구 사진은 허락을 받고 써 주세요."
            : "이 기기에서는 사진을 불러올 수 없어요.");
    }
}
