using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static PregameControls;

public sealed partial class PregameMenu : MonoBehaviour
{
    private enum Page { Main, Online, Create, Code, Room, Settings, LegacyLan, Customize }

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
            SetOverlayVisible(false);
        }
        else if (inRoom && (!wasInRoom || wasPlaying || page != Page.Room))
        {
            Show(Page.Room);
        }
        else if (!inRoom && (wasInRoom || wasPlaying || page == Page.Room) && !lobby.IsRoomBusy)
        {
            if (page == Page.Room)
                Show(Page.Online);
            else if (page == Page.LegacyLan)
                Show(Page.Main);
        }

        wasInRoom = inRoom;
        wasPlaying = playing;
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
            case Page.Online:
            case Page.Settings:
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
            case Page.Customize: firstControl = AppearanceScreen.Open(pageRoot, ui, ShowMain); break;
        }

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
        RectTransform rail = Rect(pageRoot, "Menu panel", -95, -40, 740, 980);
        Shape(rail, new Color32(8, 16, 22, 248), new Color32(8, 16, 22, 222), 105);
        Text title = ui.Label(pageRoot, "Futsal Brawl", "FUTSAL\nBRAWL", 90, 102, 520, 296, 113, true);
        title.lineSpacing = 0.86f;
        Shape(Rect(pageRoot, "Accent", 94, 407, 350, 9), Orange, new Color32(230, 92, 17, 255), 7);

        firstControl = ui.Button(pageRoot, "PLAY ONLINE", 71, 462, 472, 88, () =>
        {
            Show(Page.Online);
            _ = lobby.FindOnlineRoomsAsync();
        }, true, 37);
        ui.Button(pageRoot, "내 선수", 71, 562, 440, 68, () => Show(Page.Customize), size: 30);
        ui.Button(pageRoot, "PRACTICE", 71, 641, 412, 62, () =>
        {
            lobby.StartPractice();
            practice = true;
            SetOverlayVisible(false);
        }, size: 28);
        ui.Button(pageRoot, "SETTINGS", 71, 714, 384, 56, () => Show(Page.Settings), size: 26);
        bool hasLan = openLan != null && (Debug.isDebugBuild || Application.isEditor);
        if (hasLan)
            ui.Button(pageRoot, "LAN TEST", 71, 780, 183, 46, () => Show(Page.LegacyLan), size: 19);
#if UNITY_STANDALONE
        ui.Button(pageRoot, "EXIT", hasLan ? 271 : 71, 780, 112, 46, () => Application.Quit(), size: 19);
#endif
    }

    private void BuildSettings()
    {
        firstControl = Header("SETTINGS", ShowMain);
        RectTransform panel = Frame(pageRoot, "Settings", 90, 200, 700, 265);
        ui.Label(panel, "Master volume", "MASTER VOLUME", 30, 28, 370, 61, 29, true);
        Text volume = ui.Label(panel, "Volume", "", 482, 28, 121, 61, 29,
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

        ui.Label(panel, "Display mode", "DISPLAY MODE", 30, 130, 320, 61, 29, true);
        Button mode = null;
        mode = ui.Button(panel, UnityEngine.Screen.fullScreen ? "FULLSCREEN" : "WINDOWED",
            406, 136, 264, 59, () =>
            {
                bool fullscreen = !UnityEngine.Screen.fullScreen;
                UnityEngine.Screen.fullScreen = fullscreen;
                mode.GetComponentInChildren<Text>().text = fullscreen ? "FULLSCREEN" : "WINDOWED";
            }, size: 22);
    }

    private void OnDestroy()
    {
        if (canvas != null)
            Destroy(canvas.gameObject);
    }
}
