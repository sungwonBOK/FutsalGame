using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static PregameControls;

public sealed partial class PregameMenu : MonoBehaviour
{
    private enum Page { Main, Online, Create, Code, Room, Settings, LegacyLan, Customize, QuickMatch }

    private const float Width = 1600;
    private const float Height = 900;
    private const string VolumeKey = "futsal.masterVolume";

    private LobbyController lobby;
    private Action openLan;
    private PregameControls ui;
    private Texture2D backdrop;
    private RectTransform canvas;
    private RectTransform pageRoot;
    private Image shade;
    private EventSystem events;
    private Page page;
    private Selectable firstControl;
    private Selectable lastSelection;
    private bool inputWasFocused;
    private bool wasInRoom;
    private bool wasPlaying;
    private bool practice;

    public void Initialize(LobbyController controller, Action openLan = null)
    {
        if (lobby != null)
            return;

        lobby = controller;
        this.openLan = openLan;
        ui = new PregameControls();
        backdrop = Resources.Load<Texture2D>("Pregame/WarehouseBackdrop");
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, AudioListener.volume);

        canvas = Rect(transform, "Pre-game Canvas", 0, 0, 0, 0);
        Canvas overlay = canvas.gameObject.AddComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 100;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(Width, Height);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvas.gameObject.AddComponent<GraphicRaycaster>();

        RectTransform baseLayer = Rect(canvas, "Opaque menu background", 0, 0, 0, 0);
        Fill(baseLayer);
        Solid(baseLayer, new Color32(5, 11, 16, 255));

        if (backdrop != null)
        {
            RectTransform art = Rect(canvas, "Warehouse backdrop", 0, 0, 0, 0);
            Fill(art);
            AddWarehouseImage(art);
        }

        RectTransform scrim = Rect(canvas, "Backdrop shade", 0, 0, 0, 0);
        Fill(scrim);
        shade = Solid(scrim, Color.black);
        shade.raycastTarget = true;

        events = EventSystem.current ?? FindAnyObjectByType<EventSystem>();
        if (events == null)
        {
            var eventHost = new GameObject("Pre-game Input");
            eventHost.transform.SetParent(canvas, false);
            events = eventHost.AddComponent<EventSystem>();
            eventHost.AddComponent<InputSystemUIInputModule>();
        }
        else if (!events.TryGetComponent(out InputSystemUIInputModule _))
        {
            if (events.TryGetComponent(out StandaloneInputModule legacyInput))
                legacyInput.enabled = false;
            events.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        ShowMain();
    }

    public void ShowMain()
    {
        if (lobby != null)
            Show(Page.Main);
    }

    private void Update()
    {
        if (lobby == null)
            return;

        bool inRoom = lobby.IsInRoom;
        bool playing = lobby.IsMatchPlaying;
        if (playing || practice)
        {
            if (!wasPlaying)
                PregameMatchIntro.Play(transform, ui, lobby, practice);
            SetOverlayVisible(false);
        }
        else if (inRoom && (!wasInRoom || wasPlaying || page != Page.Room))
        {
            Show(Page.Room);
        }
        else if (!inRoom && (wasInRoom || wasPlaying || page == Page.Room) && !lobby.IsRoomBusy)
        {
            if (page == Page.Room)
                OpenOnline();
            else if (page == Page.LegacyLan)
                Show(Page.Main);
        }

        wasInRoom = inRoom;
        wasPlaying = playing || practice;
        if (!canvas.gameObject.activeSelf)
            return;

        switch (page)
        {
            case Page.Online:
                UpdateOnline();
                break;
            case Page.Create:
                UpdateCreate();
                break;
            case Page.Code:
                UpdateCode();
                break;
            case Page.Room:
                UpdateRoom();
                break;
            case Page.QuickMatch:
                UpdateQuickMatch();
                break;
        }

        if (!lobby.IsRoomBusy)
            RestoreNavigationFocus();

        GameObject selected = events.currentSelectedGameObject;
        InputField input = selected != null ? selected.GetComponent<InputField>() : null;
        bool inputFocused = input != null && input.isFocused;
        bool keyboardCancel = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
        bool gamepadCancel = Gamepad.current?.buttonEast.wasPressedThisFrame == true;
        if (!lobby.IsRoomBusy && (keyboardCancel || gamepadCancel))
        {
            if (gamepadCancel && inputFocused)
                input.DeactivateInputField();
            else if (!inputFocused && !(keyboardCancel && inputWasFocused))
                NavigateBack();
        }
        inputWasFocused = inputFocused;
    }

    private void RestoreNavigationFocus()
    {
        GameObject selected = events.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(pageRoot)
            && selected.TryGetComponent(out Selectable focused) && focused.IsActive() && focused.IsInteractable())
        {
            lastSelection = focused;
            return;
        }

        Selectable fallback = lastSelection != null && lastSelection.IsActive() && lastSelection.IsInteractable()
            ? lastSelection
            : firstControl;
        if (fallback == null || !fallback.IsActive() || !fallback.IsInteractable())
            fallback = page == Page.Room ? leaveButton : null;
        if (fallback != null && fallback.IsInteractable())
            events.SetSelectedGameObject(fallback.gameObject);
    }

    private void NavigateBack()
    {
        switch (page)
        {
            case Page.QuickMatch when IsQuickMatchSearching:
                break;
            case Page.Online:
            case Page.Settings:
            case Page.QuickMatch:
            case Page.Customize:
                ShowMain();
                break;
            case Page.Create:
            case Page.Code:
                Show(Page.Online);
                break;
        }
    }

    private void SetOverlayVisible(bool visible)
    {
        if (canvas.gameObject.activeSelf != visible)
            canvas.gameObject.SetActive(visible);
    }

    private void Show(Page next)
    {
        SetOverlayVisible(next != Page.LegacyLan);
        if (pageRoot != null)
        {
            pageRoot.gameObject.SetActive(false);
            Destroy(pageRoot.gameObject);
        }

        page = next;
        if (page == Page.LegacyLan)
        {
            openLan?.Invoke();
            return;
        }

        float opacity = page == Page.Main ? 0.07f : 0.80f;
        shade.color = new Color(0.02f, 0.045f, 0.06f, opacity);
        pageRoot = Rect(canvas, page.ToString(), 0, 0, Width, Height);
        pageRoot.anchorMin = pageRoot.anchorMax = pageRoot.pivot = new Vector2(0.5f, 0.5f);
        pageRoot.anchoredPosition = Vector2.zero;
        firstControl = null;
        lastSelection = null;
        inputWasFocused = false;

        switch (page)
        {
            case Page.Main: BuildMain(); break;
            case Page.Online: BuildOnline(); break;
            case Page.Create: BuildCreate(); break;
            case Page.Code: BuildCode(); break;
            case Page.Room: BuildRoom(); break;
            case Page.Settings: BuildSettings(); break;
            case Page.QuickMatch: BuildQuickMatch(); break;
            case Page.Customize: firstControl = AppearanceScreen.Open(pageRoot, ui, ShowMain); break;
        }

        pageRoot.gameObject.AddComponent<PregamePageTransition>();
        if (firstControl != null)
            events.SetSelectedGameObject(firstControl.gameObject);
    }

    private void AddWarehouseImage(RectTransform target)
    {
        RawImage image = target.gameObject.AddComponent<RawImage>();
        image.texture = backdrop;
        image.raycastTarget = false;
        var fit = target.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)backdrop.width / backdrop.height;
    }

    private Button Header(string title, Action back)
    {
        Button button = ui.Button(pageRoot, "‹", 90, 64, 86, 66, () => back(), size: 48);
        button.GetComponentInChildren<Text>().color = Orange;
        ui.Label(pageRoot, "Title", title, 207, 47, 1190, 98, 63, true);
        return button;
    }

    private void BuildMain()
    {
        RectTransform rail = Rect(pageRoot, "Menu panel", -95, -40, 790, 980);
        Shape(rail, new Color32(8, 16, 22, 248), new Color32(8, 16, 22, 222), 105);
        Text title = ui.Label(pageRoot, "Futsal Brawl", "FUTSAL BRAWL", 90, 62, 560, 84, 60, true);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        Shape(Rect(pageRoot, "Accent", 94, 150, 210, 7), Orange, new Color32(230, 92, 17, 255), 5);

        firstControl = ui.MenuItem(pageRoot, "빠른 시작", "열린 방에 바로 들어가고, 없으면 새 방을 엽니다",
            71, 196, 560, 128, OpenQuickMatch, true);
        ui.MenuItem(pageRoot, "친구와 하기", "방 만들기 · 코드로 참가 · 공개방 목록", 71, 344, 530, 88, OpenOnline);
        ui.MenuItem(pageRoot, "연습 경기", "AI를 상대로 바로 시작", 71, 446, 508, 88, StartPractice);
        ui.MenuItem(pageRoot, "내 선수", "얼굴 · 체형 · 머리 꾸미기", 71, 548, 486, 88, () => Show(Page.Customize));
        ui.MenuItem(pageRoot, "설정", "소리 · 화면 · 조작법", 71, 650, 464, 88, () => Show(Page.Settings));

        bool hasLan = openLan != null && (Debug.isDebugBuild || Application.isEditor);
        if (hasLan)
            ui.Button(pageRoot, "LAN 테스트", 71, 780, 183, 46, () => Show(Page.LegacyLan), size: 18);
#if UNITY_STANDALONE
        ui.Button(pageRoot, "종료", hasLan ? 271 : 71, 780, 112, 46, () => Application.Quit(), size: 18);
#endif
        BuildPlayerCard();
    }

    private void BuildPlayerCard()
    {
        bool hasHero = PregameHeroCard.TryCreate(pageRoot, 1040, 96, 470, 580);
        float top = hasHero ? 676 : 700;
        RectTransform plate = Frame(pageRoot, "Player plate", 1040, top, 470, 124);
        ui.Label(plate, "Nickname label", "닉네임", 24, 8, 300, 32, 18, true).color = Muted;
        InputField nickname = ui.Input(plate, "Nickname", "닉네임 입력", 22, 44, 426, PlayerNickname.MaximumLength);
        nickname.SetTextWithoutNotify(PlayerNickname.Load());
        nickname.onEndEdit.AddListener(value => nickname.SetTextWithoutNotify(PlayerNickname.Save(value)));
    }

    private void StartPractice()
    {
        lobby.StartPractice();
        practice = true;
    }

    private void OpenOnline()
    {
        Show(Page.Online);
        // 연결이 끊긴 이유가 표시 중이면 새로고침 문구로 덮지 않는다.
        if (string.IsNullOrEmpty(lobby.RoomStatus))
            _ = lobby.FindOnlineRoomsAsync();
    }

    private void BuildSettings()
    {
        firstControl = Header("설정", ShowMain);
        RectTransform panel = Frame(pageRoot, "Settings", 90, 200, 700, 265);
        ui.Label(panel, "Master volume", "전체 소리", 30, 28, 370, 61, 27, true);
        Text volume = ui.Label(panel, "Volume", "", 482, 28, 121, 61, 27,
            alignment: TextAnchor.MiddleCenter);
        void SetVolume(float value)
        {
            value = Mathf.Clamp01(Mathf.Round(value * 10) / 10);
            AudioListener.volume = value;
            volume.text = $"{value * 100:0}%";
            PlayerPrefs.SetFloat(VolumeKey, value);
            PlayerPrefs.Save();
        }

        volume.text = $"{AudioListener.volume * 100:0}%";
        ui.Button(panel, "−", 424, 38, 53, 42, () => SetVolume(AudioListener.volume - 0.1f), size: 27);
        ui.Button(panel, "+", 617, 38, 53, 42, () => SetVolume(AudioListener.volume + 0.1f), size: 27);

        ui.Label(panel, "Display mode", "화면 모드", 30, 130, 320, 61, 27, true);
        Button mode = null;
        mode = ui.Button(panel, UnityEngine.Screen.fullScreen ? "전체 화면" : "창 모드",
            406, 136, 264, 59, () =>
            {
                bool fullscreen = !UnityEngine.Screen.fullScreen;
                UnityEngine.Screen.fullScreen = fullscreen;
                mode.GetComponentInChildren<Text>().text = fullscreen ? "전체 화면" : "창 모드";
            }, size: 22);

        RectTransform guide = Frame(pageRoot, "Controls", 820, 200, 690, 400);
        ui.Label(guide, "Controls title", "조작법", 30, 18, 400, 56, 29, true);
        PregameControlsGuide.Build(ui, guide, 30, 90, 640, 2, 56);
    }

    private void OnDestroy()
    {
        if (canvas != null)
            Destroy(canvas.gameObject);
    }
}
