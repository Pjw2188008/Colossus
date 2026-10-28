using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public partial class LobbySettingsUI
{
    private static readonly Color Ink = new Color(0.85f, 0.89f, 0.92f);
    private static readonly Color Muted = new Color(0.52f, 0.60f, 0.67f);
    private static readonly Color Gold = new Color(0.72f, 0.80f, 0.83f);
    private static readonly Color Violet = new Color(0.16f, 0.23f, 0.29f);
    private TMP_FontAsset font;

    private void ImproveLobby()
    {
        Canvas canvas = lobby.statusText.GetComponentInParent<Canvas>();
        font = lobby.statusText.font;
        lobbyGroup = canvas.GetComponent<CanvasGroup>();
        if (lobbyGroup == null)
            lobbyGroup = canvas.gameObject.AddComponent<CanvasGroup>();
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        // A quiet scrim preserves the forest while giving the lettering room to breathe.
        Image shade = MakeImage(canvas.transform, "TitleShade", new Color(0.015f, 0.025f, 0.04f, 0.56f), Vector2.zero, Vector2.zero);
        Stretch(shade.rectTransform);
        shade.raycastTarget = false;
        shade.transform.SetAsFirstSibling();
        Transform menu = lobby.createRoomBtn.transform.parent;
        Image oldPanel = menu.GetComponent<Image>();
        if (oldPanel != null)
        {
            oldPanel.sprite = null;
            oldPanel.color = Color.clear;
            oldPanel.raycastTarget = false;
        }
        RectTransform menuRect = (RectTransform)menu;
        menuRect.anchorMin = menuRect.anchorMax = new Vector2(0.5f, 0.5f);
        menuRect.anchoredPosition = Vector2.zero;
        menuRect.localScale = Vector3.one;

        StyleTitleButton(lobby.createRoomBtn, "방 만들기", new Vector2(0, 50));
        StyleTitleButton(lobby.joinRoomBtn, "방 입장", new Vector2(0, -22));
        StyleTitleButton(settingsButton, "설정", new Vector2(0, -94));
        settingsButton.onClick = new Button.ButtonClickedEvent();
        settingsButton.onClick.AddListener(Open);
        Button help = MakeButton(menu, "ControlsButton", "조작법", Vector2.zero, new Vector2(400, 62), () =>
        {
            if (controlsPanel != null)
                controlsPanel.SetActive(true);
        }, false);
        StyleTitleButton(help, "조작법", new Vector2(0, -166));
        StyleTitleButton(exitButton, "게임 종료", new Vector2(0, -238));
        MakeTitleRule(menu, "TitleRule", 145, 410);
        MakeTitleRule(menu, "MenuRule", -302, 220);
        MakeText(menu, "CoopCaption", "TWO SOULS  /  ONE JOURNEY", new Vector2(0, 105), new Vector2(700, 30), 17, Muted).characterSpacing = 5;

        RectTransform code = lobby.roomCodeText.rectTransform;
        code.SetParent(menu, false);
        Place(code, new Vector2(0, -352), new Vector2(780, 48));
        lobby.roomCodeText.fontSize = 25;
        lobby.roomCodeText.fontStyle = FontStyles.Normal;
        lobby.roomCodeText.color = Ink;
        lobby.roomCodeText.alignment = TextAlignmentOptions.Center;
        lobby.roomCodeText.raycastTarget = false;
        // The old illustrated code plaque has no remaining content.
        Transform plaque = menu.Find("RoomCodeText_img");
        if (plaque != null)
            plaque.gameObject.SetActive(false);

        RectTransform status = lobby.statusText.rectTransform;
        Place(status, new Vector2(0, -430), new Vector2(1260, 72));
        lobby.statusText.fontStyle = FontStyles.Normal;
        lobby.statusText.color = Muted;
        lobby.statusText.alignment = TextAlignmentOptions.Center;
        lobby.statusText.raycastTarget = false;
        lobby.statusText.enableAutoSizing = true;
        lobby.statusText.fontSizeMin = 18;
        lobby.statusText.fontSizeMax = 23;
        MakeText(canvas.transform, "NavigationHint", "↑ ↓  메뉴 이동     ENTER  선택", new Vector2(0, -492), new Vector2(900, 32), 17, Muted);

        BuildJoinPrompt(menu);
        Selectable[] navigation = { lobby.createRoomBtn, lobby.joinRoomBtn, settingsButton, help, exitButton };
        for (int i = 0; i < navigation.Length; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = navigation[(i + navigation.Length - 1) % navigation.Length];
            nav.selectOnDown = navigation[(i + 1) % navigation.Length];
            navigation[i].navigation = nav;
        }
        // Settings stays available while matchmaking connects.
        settingsButton.Select();
    }

    private GameObject joinPrompt;

    private void BuildJoinPrompt(Transform menu)
    {
        // Reuse the existing input and matchmaking callbacks, with a focused code-entry screen.
        Image backdrop = MakeImage(menu, "JoinPrompt", new Color(0.02f, 0.035f, 0.055f, 1f), new Vector2(0, -74), new Vector2(700, 450));
        joinPrompt = backdrop.gameObject;
        MakeText(backdrop.transform, "Heading", "동료의 방으로", new Vector2(0, 155), new Vector2(600, 60), 35, Ink);
        MakeText(backdrop.transform, "Hint", "동료에게 받은 5자리 방 코드를 입력하세요", new Vector2(0, 90), new Vector2(630, 42), 21, Muted);
        TMP_InputField input = lobby.joinCodeInput;
        input.transform.SetParent(backdrop.transform, false);
        Place((RectTransform)input.transform, new Vector2(0, 12), new Vector2(360, 62));
        Image inputImage = input.GetComponent<Image>();
        inputImage.sprite = null;
        inputImage.color = new Color(1, 1, 1, 0.035f);
        input.transition = Selectable.Transition.None;
        input.characterLimit = 5;
        input.contentType = TMP_InputField.ContentType.Alphanumeric;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.onValidateInput = (text, index, added) =>
            added >= 'a' && added <= 'z' ? char.ToUpperInvariant(added) :
            (added >= 'A' && added <= 'Z') || (added >= '0' && added <= '9') ? added : '\0';
        input.textComponent.color = Ink;
        input.textComponent.fontStyle = FontStyles.Normal;
        input.textComponent.fontSize = 30;
        input.textComponent.alignment = TextAlignmentOptions.Center;
        input.textComponent.characterSpacing = 8;
        Stretch(input.textViewport);
        input.textViewport.offsetMin = new Vector2(15, 4);
        input.textViewport.offsetMax = new Vector2(-15, -4);
        input.caretColor = Ink;
        input.customCaretColor = true;
        input.onSubmit.AddListener(_ => { if (lobby.joinRoomBtn.interactable) lobby.OnClickJoinRoom(); });
        if (input.placeholder is TextMeshProUGUI placeholder)
        {
            placeholder.text = "방 코드";
            placeholder.fontSize = 25;
            placeholder.fontStyle = FontStyles.Normal;
            placeholder.color = Muted;
            placeholder.alignment = TextAlignmentOptions.Center;
        }
        MakeTitleRule(backdrop.transform, "InputRule", -24, 360);
        Button connect = MakeButton(backdrop.transform, "Connect", "입장", Vector2.zero, new Vector2(240, 60), () =>
        {
            if (lobby.joinRoomBtn.interactable)
                lobby.OnClickJoinRoom();
        }, false);
        StyleTitleButton(connect, "입장", new Vector2(-135, -115), 240);
        Button back = MakeButton(backdrop.transform, "Back", "돌아가기", Vector2.zero, new Vector2(240, 60), CloseJoinPrompt, false);
        StyleTitleButton(back, "돌아가기", new Vector2(135, -115), 240);
        input.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = connect, selectOnUp = back };
        connect.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = input, selectOnDown = back, selectOnRight = back };
        back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = connect, selectOnDown = input, selectOnLeft = connect };
        lobby.joinRoomBtn.onClick = new Button.ButtonClickedEvent();
        lobby.joinRoomBtn.onClick.AddListener(() =>
        {
            joinPrompt.SetActive(true);
            input.Select();
            input.ActivateInputField();
        });
        joinPrompt.SetActive(false);
    }

    private void CloseJoinPrompt()
    {
        if (joinPrompt != null)
            joinPrompt.SetActive(false);
        lobby.joinRoomBtn.Select();
    }

    private void StyleTitleButton(Button button, string text, Vector2 position, float width = 400)
    {
        Place((RectTransform)button.transform, position, new Vector2(width, 62));
        foreach (Image image in button.GetComponentsInChildren<Image>(true))
        {
            image.sprite = null;
            image.overrideSprite = null;
            image.color = Color.clear;
            image.raycastTarget = image.gameObject == button.gameObject;
        }
        foreach (Outline outline in button.GetComponents<Outline>())
            outline.enabled = false;
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
            label = MakeText(button.transform, "Label", text, Vector2.zero, new Vector2(width, 62), 32, Ink);
        Place(label.rectTransform, Vector2.zero, new Vector2(width - 80, 62));
        label.text = text;
        label.fontStyle = FontStyles.Normal;
        label.fontSize = 32;
        label.characterSpacing = 5;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        button.targetGraphic = label;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Ink;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = Muted;
        colors.disabledColor = new Color(0.40f, 0.44f, 0.50f, 0.65f);
        colors.colorMultiplier = 1;
        colors.fadeDuration = 0.18f;
        button.colors = colors;
        LobbyTitleButtonFocus focus = button.gameObject.AddComponent<LobbyTitleButtonFocus>();
        focus.Initialize(MakeText(button.transform, "LeftFocus", "-", new Vector2(-width / 2 + 28, 0), new Vector2(45, 50), 25, Ink),
            MakeText(button.transform, "RightFocus", "-", new Vector2(width / 2 - 28, 0), new Vector2(45, 50), 25, Ink));
    }

    private void MakeTitleRule(Transform parent, string name, float y, float width)
    {
        Image rule = MakeImage(parent, name, new Color(Ink.r, Ink.g, Ink.b, 0.32f), new Vector2(0, y), new Vector2(width, 1));
        rule.raycastTarget = false;
        Image diamond = MakeImage(parent, name + "Diamond", Ink, new Vector2(0, y), new Vector2(5, 5));
        diamond.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        diamond.raycastTarget = false;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
    private void BuildModal()
    {
        if (overlay != null)
            return;
        if (font == null)
            font = lobby.statusText.font;
        if (lobbyGroup == null)
        {
            Canvas lobbyCanvas = lobby.statusText.GetComponentInParent<Canvas>();
            lobbyGroup = lobbyCanvas.GetComponent<CanvasGroup>();
            if (lobbyGroup == null)
                lobbyGroup = lobbyCanvas.gameObject.AddComponent<CanvasGroup>();
        }
        overlay = new GameObject("LobbySettings", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        Image shade = MakeImage(overlay.transform, "Backdrop", new Color(0.01f, 0.005f, 0.025f, 0.83f), Vector2.zero, Vector2.zero);
        Stretch(shade.rectTransform);
        Image border = MakeImage(overlay.transform, "GoldBorder", Gold, Vector2.zero, new Vector2(924, 734));
        Image panel = MakeImage(border.transform, "Panel", new Color(0.065f, 0.038f, 0.10f), Vector2.zero, new Vector2(920, 730));
        MakeImage(panel.transform, "HeaderTint", new Color(0.16f, 0.085f, 0.22f), new Vector2(0, 290), new Vector2(916, 145));
        MakeText(panel.transform, "Eyebrow", "RAID  /  SETTINGS", new Vector2(0, 327), new Vector2(650, 30), 18, Gold);
        MakeText(panel.transform, "Title", "환경 설정", new Vector2(0, 276), new Vector2(650, 70), 44, Ink);
        MakeButton(panel.transform, "Close", "×", new Vector2(400, 310), new Vector2(60, 60), Cancel, false);
        MakeImage(panel.transform, "HeaderLine", Gold, new Vector2(0, 214), new Vector2(812, 1));

        RectTransform form = NewRect(panel.transform, "Options", Vector2.zero, new Vector2(810, 400));
        formGroup = form.gameObject.AddComponent<CanvasGroup>();
        MakeText(form, "DisplaySection", "화면", new Vector2(-340, 176), new Vector2(130, 38), 24, Gold);
        MakeText(form, "ResolutionLabel", "해상도", new Vector2(-275, 111), new Vector2(240, 46), 27, Ink, TextAlignmentOptions.Left);
        resolutionText = MakeSelector(form, "Resolution", 111, () => ChangeResolution(-1), () => ChangeResolution(1));
        MakeText(form, "ModeLabel", "화면 모드", new Vector2(-275, 40), new Vector2(240, 46), 27, Ink, TextAlignmentOptions.Left);
        modeText = MakeSelector(form, "Mode", 40, () => ChangeMode(-1), () => ChangeMode(1));
        MakeImage(form, "SectionLine", new Color(Gold.r, Gold.g, Gold.b, 0.3f), new Vector2(0, -14), new Vector2(810, 1));
        MakeText(form, "AudioSection", "소리", new Vector2(-340, -54), new Vector2(130, 38), 24, Gold);
        MakeText(form, "VolumeLabel", "전체 음량", new Vector2(-275, -117), new Vector2(240, 46), 27, Ink, TextAlignmentOptions.Left);
        volumeSlider = MakeSlider(form, new Vector2(115, -117));
        volumeText = MakeText(form, "VolumeValue", "100%", new Vector2(347, -117), new Vector2(116, 46), 26, Ink);
        MakeText(form, "MuteLabel", "음소거", new Vector2(-275, -185), new Vector2(240, 46), 27, Ink, TextAlignmentOptions.Left);
        Button mute = MakeButton(form, "Mute", "음소거 꺼짐", new Vector2(170, -185), new Vector2(450, 54), () =>
        {
            draft.muted = !draft.muted;
            GameSettings.ApplyAudio(draft);
            RefreshValues();
        }, false);
        muteText = mute.GetComponentInChildren<TextMeshProUGUI>();
        notice = MakeText(panel.transform, "Notice", "", new Vector2(0, -254), new Vector2(830, 58), 21, Muted);
        resetButton = MakeButton(panel.transform, "Defaults", "기본값", new Vector2(-295, -320), new Vector2(180, 58), ResetDefaults, false);
        Button cancel = MakeButton(panel.transform, "Cancel", "취소", new Vector2(85, -320), new Vector2(180, 58), Cancel, false);
        cancelText = cancel.GetComponentInChildren<TextMeshProUGUI>();
        applyButton = MakeButton(panel.transform, "Apply", "적용", new Vector2(295, -320), new Vector2(200, 58), Apply, true);
        applyText = applyButton.GetComponentInChildren<TextMeshProUGUI>();
        overlay.SetActive(false);
    }

    private TextMeshProUGUI MakeSelector(Transform parent, string name, float y, UnityAction previous, UnityAction next)
    {
        MakeImage(parent, name + "Background", new Color(0.025f, 0.018f, 0.044f), new Vector2(170, y), new Vector2(450, 56));
        MakeButton(parent, name + "Previous", "‹", new Vector2(-20, y), new Vector2(58, 56), previous, false);
        MakeButton(parent, name + "Next", "›", new Vector2(360, y), new Vector2(58, 56), next, false);
        return MakeText(parent, name + "Value", "", new Vector2(170, y), new Vector2(310, 54), 25, Ink);
    }

    private Slider MakeSlider(Transform parent, Vector2 position)
    {
        RectTransform root = NewRect(parent, "VolumeSlider", position, new Vector2(310, 46));
        // A full-height invisible graphic makes the track easy to click.
        Image hitArea = root.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        MakeImage(root, "Track", new Color(0.025f, 0.018f, 0.044f), Vector2.zero, new Vector2(310, 10));
        RectTransform fillArea = NewRect(root, "FillArea", Vector2.zero, new Vector2(290, 10));
        Image fill = MakeImage(fillArea, "Fill", Violet, Vector2.zero, Vector2.zero);
        Stretch(fill.rectTransform);
        RectTransform handleArea = NewRect(root, "HandleArea", Vector2.zero, new Vector2(290, 46));
        Image handle = MakeImage(handleArea, "Handle", Gold, Vector2.zero, new Vector2(18, 32));
        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.onValueChanged.AddListener(value =>
        {
            draft.volume = value;
            GameSettings.ApplyAudio(draft);
            RefreshValues();
        });
        return slider;
    }

    private Button MakeButton(Transform parent, string name, string text, Vector2 position, Vector2 size, UnityAction action, bool primary)
    {
        Image image = MakeImage(parent, name, primary ? Violet : new Color(0.14f, 0.085f, 0.19f), position, size);
        Outline outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = primary ? Gold : new Color(0.42f, 0.32f, 0.49f);
        outline.effectDistance = new Vector2(1, -1);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.3f, 1.2f, 1.4f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.7f, 0.6f, 0.8f);
        colors.fadeDuration = 0.1f;
        button.colors = colors;
        button.onClick.AddListener(action);
        MakeText(image.transform, "Label", text, Vector2.zero, size - new Vector2(12, 6), 25, Ink);
        return button;
    }

    private TextMeshProUGUI MakeText(Transform parent, string name, string text, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        RectTransform rect = NewRect(parent, name, position, size);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static Image MakeImage(Transform parent, string name, Color color, Vector2 position, Vector2 size)
    {
        Image image = NewRect(parent, name, position, size).gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static RectTransform NewRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
