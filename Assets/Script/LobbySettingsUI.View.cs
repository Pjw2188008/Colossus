using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public partial class LobbySettingsUI
{
    private static readonly Color Ink = new Color(0.94f, 0.91f, 0.98f);
    private static readonly Color Muted = new Color(0.64f, 0.59f, 0.71f);
    private static readonly Color Gold = new Color(0.79f, 0.67f, 0.44f);
    private static readonly Color Violet = new Color(0.40f, 0.24f, 0.55f);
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
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // Preserve the existing illustrated buttons, logo and two-column composition.
        foreach (Button button in new[] { lobby.createRoomBtn, lobby.joinRoomBtn, settingsButton, exitButton })
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.86f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.70f, 0.53f, 0.85f);
            colors.disabledColor = new Color(0.50f, 0.46f, 0.57f, 0.65f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.fontStyle = FontStyles.Normal;
                label.color = Ink;
                label.raycastTarget = false;
            }
        }

        TextMeshProUGUI settingsLabel = settingsButton.GetComponentInChildren<TextMeshProUGUI>();
        settingsLabel.text = "설정";
        settingsLabel.fontSize = 23;
        ((RectTransform)settingsButton.transform).anchoredPosition = new Vector2(0, -70);
        ((RectTransform)exitButton.transform).anchoredPosition = new Vector2(0, -260);
        Button help = MakeButton(settingsButton.transform.parent, "ControlsButton", "조작법", new Vector2(0, -165), new Vector2(240, 64), () =>
        {
            if (controlsPanel != null)
                controlsPanel.SetActive(true);
        }, false);
        help.image.color = new Color(0, 0, 0, 0.12f);

        RectTransform statusRect = lobby.statusText.rectTransform;
        statusRect.localScale = Vector3.one;
        statusRect.anchoredPosition = new Vector2(0, -444);
        statusRect.sizeDelta = new Vector2(1160, 84);
        lobby.statusText.fontSize = 26;
        lobby.statusText.fontStyle = FontStyles.Normal;
        lobby.statusText.color = Ink;
        lobby.statusText.alignment = TextAlignmentOptions.Center;
        lobby.statusText.raycastTarget = false;
        lobby.statusText.enableAutoSizing = true;
        lobby.statusText.fontSizeMin = 22;
        lobby.statusText.fontSizeMax = 26;
        Image statusBackground = MakeImage(canvas.transform, "ConnectionStatusBackground", new Color(0.035f, 0.02f, 0.06f, 0.76f), new Vector2(0, -444), new Vector2(1220, 90));
        statusBackground.raycastTarget = false;
        statusBackground.transform.SetAsFirstSibling();
        statusRect.SetAsLastSibling();

        TextMeshProUGUI code = lobby.roomCodeText;
        code.rectTransform.localScale = Vector3.one;
        code.rectTransform.sizeDelta = new Vector2(490, 70);
        code.fontSize = 38;
        code.fontStyle = FontStyles.Normal;
        code.color = Gold;
        code.enableWordWrapping = false;
        code.raycastTarget = false;

        TMP_InputField input = lobby.joinCodeInput;
        input.characterLimit = 5;
        input.contentType = TMP_InputField.ContentType.Alphanumeric;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.onValidateInput = (text, index, added) =>
            added >= 'a' && added <= 'z' ? char.ToUpperInvariant(added) :
            (added >= 'A' && added <= 'Z') || (added >= '0' && added <= '9') ? added : '\0';
        input.textComponent.color = Ink;
        input.textComponent.fontStyle = FontStyles.Normal;
        input.textComponent.fontSize = 20;
        input.textViewport.sizeDelta = new Vector2(185, 32);
        input.caretColor = Gold;
        input.customCaretColor = true;
        input.onSubmit.AddListener(_ => { if (lobby.joinRoomBtn.interactable) lobby.OnClickJoinRoom(); });
        if (input.placeholder is TextMeshProUGUI placeholder)
        {
            placeholder.text = "5자리 코드";
            placeholder.fontSize = 18;
            placeholder.fontStyle = FontStyles.Normal;
            placeholder.color = Muted;
        }
        Transform columns = lobby.createRoomBtn.transform.parent;
        MakeText(columns, "LightRole", "빛의 인도자 · PLAYER 1", new Vector2(-520, 80), new Vector2(530, 50), 27, Gold);
        MakeText(columns, "DarkRole", "어둠의 추적자 · PLAYER 2", new Vector2(550, 80), new Vector2(530, 50), 27, new Color(0.76f, 0.65f, 0.89f));
        MakeText(columns, "CreateHint", "방을 만들고 코드를 동료에게 알려주세요", new Vector2(-520, -354), new Vector2(600, 48), 22, Muted);
        MakeText(columns, "JoinHint", "동료에게 받은 코드를 입력하세요", new Vector2(550, -354), new Vector2(600, 48), 22, Muted);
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
            lobbyGroup = lobbyCanvas.GetComponent<CanvasGroup>() ?? lobbyCanvas.gameObject.AddComponent<CanvasGroup>();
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
