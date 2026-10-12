using UnityEngine;
using UnityEngine.UI;

public partial class PlayerController
{
    public enum HudSkill { Dash, Burst, Ultimate, Protection, Bind, Iaijutsu, Swap, Hover }

    public struct SkillHudState
    {
        public float remaining;
        public float duration;
        public bool ready;
        public bool active;
        public bool resource;
    }

    private readonly float[] hudCooldownEnds = new float[8];
    private readonly float[] hudCooldownDurations = new float[8];
    private Image healthBarFill;
    private PlayerHud localHud;

    private void TrackHudCooldown(HudSkill skill, float duration)
    {
        int index = (int)skill;
        hudCooldownDurations[index] = Mathf.Max(0f, duration);
        hudCooldownEnds[index] = Time.time + hudCooldownDurations[index];
    }

    // The gameplay flags remain authoritative. A timer expiring alone never means a skill is ready.
    public SkillHudState GetSkillHudState(HudSkill skill)
    {
        SkillHudState state = new SkillHudState
        {
            duration = hudCooldownDurations[(int)skill],
            remaining = Mathf.Max(0f, hudCooldownEnds[(int)skill] - Time.time)
        };
        switch (skill)
        {
            case HudSkill.Dash: state.ready = canDash; state.active = isDashing; break;
            case HudSkill.Burst: state.ready = canBurst; state.active = isBursting; break;
            case HudSkill.Ultimate: state.ready = canUltimate; state.active = isUltimateSummoned; break;
            case HudSkill.Protection: state.ready = canInvincible; state.active = isInvincible && !isIaijutsu; break;
            case HudSkill.Bind: state.ready = canBind; break;
            case HudSkill.Iaijutsu: state.ready = canIaijutsu; state.active = isIaijutsu; break;
            case HudSkill.Swap: state.ready = canSwap; break;
            case HudSkill.Hover:
                state.resource = true;
                state.duration = Mathf.Max(0f, hoverMaxTime);
                state.remaining = Mathf.Clamp(currentHoverTime, 0f, state.duration);
                state.ready = state.remaining > 0f;
                state.active = isHovering;
                return state;
        }
        if (state.ready)
            state.remaining = 0f;
        return state;
    }

    private void InitializePlayerHud()
    {
        if (hpSlider != null)
        {
            hpSlider.interactable = false;
            hpSlider.navigation = new Navigation { mode = Navigation.Mode.None };
            if (hpSlider.fillRect != null)
                healthBarFill = hpSlider.fillRect.GetComponent<Image>();
            foreach (Graphic graphic in hpSlider.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }
        UpdateHealthUI();
        if (photonView.IsMine && localHud == null)
        {
            GameObject hud = new GameObject("LocalPlayerHUD", typeof(RectTransform));
            localHud = hud.AddComponent<PlayerHud>();
            localHud.Initialize(this);
        }
    }

    public Color HudAccent => (photonView.Owner != null ? photonView.Owner.IsMasterClient : canUseEnergyBurst)
        ? new Color(0.89f, 0.74f, 0.43f) : new Color(0.73f, 0.53f, 0.91f);
}
