using UnityEngine;
using UnityEngine.UI;
using static PregameControls;

/// <summary>저장한 내 캐릭터를 보여 주는 카드. 외형을 새로 저장하면 바로 다시 입힌다.</summary>
internal sealed class PregameHeroCard : MonoBehaviour
{
    private AppearancePreviewStage stage;

    /// <summary>외형 에셋이 없는 빌드에서는 카드를 만들지 않고 false를 돌려준다.</summary>
    public static bool TryCreate(RectTransform parent, float x, float y, float width, float height)
    {
        AppearanceAssets assets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        if (assets == null || assets.previewPrefab == null)
            return false;

        RectTransform frame = Frame(parent, "My player", x, y, width, height);
        RectTransform view = Rect(frame, "Character", 2, 2, width - 4, height - 4);
        var card = view.gameObject.AddComponent<PregameHeroCard>();
        card.stage = new AppearancePreviewStage(assets.previewPrefab, (int)(width - 4) * 2, (int)(height - 4) * 2);
        var image = view.gameObject.AddComponent<RawImage>();
        image.texture = card.stage.Texture;
        image.raycastTarget = false;
        card.ShowSaved();
        AppearanceStorage.Saved += card.ShowSaved;
        return true;
    }

    private void ShowSaved() => stage?.Show(AppearanceStorage.Load());

    private void Update() => stage?.Tick(Time.unscaledDeltaTime);

    // 페이지가 바뀌면 파괴를 기다리지 않고 바로 치운다. 늦으면 다음 화면의 미리보기에 이 캐릭터가 겹쳐 찍힌다.
    private void OnDisable()
    {
        AppearanceStorage.Saved -= ShowSaved;
        stage?.Dispose();
        stage = null;
    }
}
