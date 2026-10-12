using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Read-only local HUD. It never handles input or changes skill availability.</summary>
public sealed class PlayerHud : MonoBehaviour
{
    private sealed class SkillCard
    {
        public PlayerController.HudSkill skill;
        public TextMeshProUGUI state;
        public Image progress;
        public Image accent;
    }

    private static readonly Color TextColor = new Color(0.95f, 0.93f, 0.99f);
    private static readonly Color Subtle = new Color(0.66f, 0.62f, 0.73f);
    private static readonly Color Danger = new Color(0.94f, 0.29f, 0.33f);
    private static readonly Color Panel = new Color(0.055f, 0.035f, 0.085f, 0.9f);
    private PlayerController owner;
    private SkillCard[] cards;
    private TextMeshProUGUI healthText;
    private TextMeshProUGUI playerLabel;
    private Image healthFill, damageTrail;
    private CanvasGroup canvasGroup;
    private float previousHealthFraction = 1f;
    private float nextTextUpdate;
    private bool lightRole;

    public void Initialize(PlayerController player)
    {
        owner = player;
        lightRole = owner.canUseEnergyBurst;
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        Image healthPanel = Box(transform, "HealthPanel", Vector2.zero, new Vector2(340, 96), Panel);
        RectTransform healthRect = healthPanel.rectTransform;
        healthRect.anchorMin = healthRect.anchorMax = healthRect.pivot = new Vector2(0, 1);
        healthRect.anchoredPosition = new Vector2(28, -28);
        Box(healthRect, "RoleAccent", new Vector2(-168, 0), new Vector2(3, 94), owner.HudAccent);
        playerLabel = Label(healthRect, "Role", lightRole ? "PLAYER 1  ·  빛의 인도자" : "PLAYER 2  ·  어둠의 추적자",
            new Vector2(0, 26), new Vector2(302, 30), 20, owner.HudAccent);
        Image track = Box(healthRect, "HealthTrack", new Vector2(0, -8), new Vector2(300, 25), new Color(0.025f, 0.015f, 0.04f));
        damageTrail = Fill(track.transform, "RecentDamage", new Color(0.97f, 0.79f, 0.66f));
        healthFill = Fill(track.transform, "Health", owner.HudAccent);
        healthText = Label(healthRect, "HealthValue", "", new Vector2(0, -8), new Vector2(300, 30), 19, TextColor);
        healthText.fontStyle = FontStyles.Bold;
        Outline healthOutline = healthText.gameObject.AddComponent<Outline>();
        healthOutline.effectColor = new Color(0.02f, 0.01f, 0.03f, 0.9f);
        healthOutline.effectDistance = new Vector2(1, -1);
        Label(healthRect, "HealthCaption", "HP", new Vector2(0, -34), new Vector2(300, 20), 13, Subtle);

        RectTransform row = Rect(transform, "Skills", Vector2.zero, new Vector2(728, 144));
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0, 1);
        row.anchoredPosition = new Vector2(28, -124);
        cards = new SkillCard[5];
        cards[0] = MakeCard(row, 0, PlayerController.HudSkill.Dash, "대시", "SHIFT");
        if (lightRole)
        {
            cards[1] = MakeCard(row, 1, PlayerController.HudSkill.Burst, "빛의 폭발", "E 놓기");
            cards[2] = MakeCard(row, 2, PlayerController.HudSkill.Ultimate, "빛의 검", "E + 좌클릭");
            cards[3] = MakeCard(row, 3, PlayerController.HudSkill.Protection, "보호막", "E + 우클릭");
            cards[4] = MakeCard(row, 4, PlayerController.HudSkill.Hover, "체공", "G 유지");
        }
        else
        {
            cards[1] = MakeCard(row, 1, PlayerController.HudSkill.Bind, "그림자 구속", "Q 놓기");
            cards[2] = MakeCard(row, 2, PlayerController.HudSkill.Iaijutsu, "발도", "Q + 좌클릭");
            cards[3] = MakeCard(row, 3, PlayerController.HudSkill.Protection, "잠행", "Q + 우클릭");
            cards[4] = MakeCard(row, 4, PlayerController.HudSkill.Swap, "그림자 교환", "Q + R");
        }
        Label(row, "ControlsHint", "좌클릭  공격     SPACE  점프     F  상호작용", new Vector2(0, -59), new Vector2(730, 24), 17, Subtle);
        previousHealthFraction = Mathf.Clamp01((float)owner.currentHealth / Mathf.Max(1, owner.maxHealth));
    }

    private void LateUpdate()
    {
        if (owner == null)
        {
            Destroy(gameObject);
            return;
        }
        if (owner.photonView == null || !owner.photonView.IsMine)
        {
            Destroy(gameObject);
            return;
        }
        int maxHealth = Mathf.Max(1, owner.maxHealth);
        int health = Mathf.Clamp(owner.currentHealth, 0, maxHealth);
        float fraction = (float)health / maxHealth;
        previousHealthFraction = fraction >= previousHealthFraction ? fraction :
            Mathf.MoveTowards(previousHealthFraction, fraction, Time.unscaledDeltaTime * 0.45f);
        SetFill(healthFill, fraction);
        SetFill(damageTrail, previousHealthFraction);
        healthFill.color = fraction <= 0.25f ? Danger : owner.HudAccent;
        healthText.SetText("{0:0} / {1:0}", health, maxHealth);
        canvasGroup.alpha = owner.isDead ? 0.72f : 1f;
        if (Time.unscaledTime < nextTextUpdate)
            return;
        nextTextUpdate = Time.unscaledTime + 0.05f;
        playerLabel.text = owner.isDead ? "사망 · 동료 관전 중" :
            lightRole ? "PLAYER 1  ·  빛의 인도자" : "PLAYER 2  ·  어둠의 추적자";
        foreach (SkillCard card in cards)
        {
            PlayerController.SkillHudState state = owner.GetSkillHudState(card.skill);
            bool locked = owner.isDead || !owner.isActiveAndEnabled;
            float progress = state.resource ? state.remaining / Mathf.Max(0.001f, state.duration) :
                state.ready ? 1f : 1f - state.remaining / Mathf.Max(0.001f, state.duration);
            if (!state.resource && !state.ready && state.active && state.remaining <= 0f)
                progress = 0f;
            SetFill(card.progress, Mathf.Clamp01(progress));
            card.accent.color = locked ? Subtle : state.active ? TextColor : owner.HudAccent;
            card.state.color = locked ? Subtle : state.ready || state.active ? owner.HudAccent : TextColor;
            if (locked)
                card.state.text = owner.isDead ? "사망" : "조작 제한";
            else if (state.resource)
                card.state.text = state.remaining > 0 ? $"잔여 {state.remaining:0.0}초" : "착지 시 회복";
            else if (state.remaining > 0f)
                card.state.text = $"{Mathf.Ceil(state.remaining * 10f) / 10f:0.0}초";
            else if (state.active)
                card.state.text = card.skill == PlayerController.HudSkill.Ultimate ? "발사 대기" : "사용 중";
            else
                card.state.text = state.ready ? "준비 완료" : "대기 중";
        }
    }

    private SkillCard MakeCard(Transform parent, int index, PlayerController.HudSkill skill, string title, string key)
    {
        Image panel = Box(parent, skill.ToString(), new Vector2((index - 2) * 148, 10), new Vector2(136, 100), Panel);
        Image accent = Box(panel.transform, "Accent", new Vector2(0, 49), new Vector2(134, 2), owner.HudAccent);
        Label(panel.transform, "Key", key, new Vector2(0, 30), new Vector2(128, 24), 16, Subtle);
        Label(panel.transform, "Name", title, new Vector2(0, 5), new Vector2(130, 27), 21, TextColor);
        TextMeshProUGUI state = Label(panel.transform, "State", "준비 완료", new Vector2(0, -24), new Vector2(130, 29), 20, owner.HudAccent);
        Image track = Box(panel.transform, "Track", new Vector2(0, -44), new Vector2(118, 3), new Color(0.2f, 0.15f, 0.25f));
        return new SkillCard { skill = skill, state = state, accent = accent, progress = Fill(track.transform, "Recovery", owner.HudAccent) };
    }

    private static void SetFill(Image image, float amount)
    {
        image.rectTransform.anchorMax = new Vector2(amount, 1);
    }

    private static Image Fill(Transform parent, string name, Color color)
    {
        Image fill = Box(parent, name, Vector2.zero, Vector2.zero, color);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        return fill;
    }

    private static Image Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        Image image = Rect(parent, name, position, size).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Label(Transform parent, string name, string text, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        TextMeshProUGUI label = Rect(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
