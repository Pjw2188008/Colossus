using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Settings modal and small visual improvements to the existing lobby.</summary>
public partial class LobbySettingsUI : MonoBehaviour
{
    public LobbyManager lobby;
    public Button settingsButton;
    public Button exitButton;
    public GameObject controlsPanel;

    private static readonly FullScreenMode[] Modes = { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen };
    private static readonly string[] ModeLabels = { "창 모드", "테두리 없는 전체 화면", "전체 화면" };
    private GameObject overlay;
    private CanvasGroup lobbyGroup;
    private bool previousInteractable;
    private bool previousBlocksRaycasts;
    private CanvasGroup formGroup;
    private TextMeshProUGUI resolutionText, modeText, volumeText, muteText, notice, applyText, cancelText;
    private Slider volumeSlider;
    private Button applyButton, resetButton;
    private List<Vector2Int> resolutions;
    private GameSettings.Values draft, previousDisplay;
    private GameObject previousSelection;
    private bool awaitingConfirmation;
    private float confirmDeadline;
    private int resolutionIndex, modeIndex;

    private void Start()
    {
        ImproveLobby();
        BuildModal();
    }

    public void Open()
    {
        if (overlay == null)
            BuildModal();
        if (overlay.activeSelf)
            return;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        previousDisplay = GameSettings.CaptureDisplay();
        draft = previousDisplay;
        draft.volume = GameSettings.Saved.volume;
        draft.muted = GameSettings.Saved.muted;
        resolutions = GameSettings.GetResolutions();
        SyncSelection();
        previousInteractable = lobbyGroup.interactable;
        previousBlocksRaycasts = lobbyGroup.blocksRaycasts;
        lobbyGroup.interactable = false;
        lobbyGroup.blocksRaycasts = false;
        overlay.SetActive(true);
        SetConfirmation(false);
        RefreshValues();
        applyButton.Select();
    }

    private void Update()
    {
        if (lobby != null && lobby.roomCodeText != null)
            lobby.roomCodeText.gameObject.SetActive(Photon.Pun.PhotonNetwork.InRoom);
        if (joinPrompt != null && joinPrompt.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseJoinPrompt();
            return;
        }
        if (overlay == null || !overlay.activeSelf)
            return;
        if (awaitingConfirmation)
        {
            int remaining = Mathf.CeilToInt(confirmDeadline - Time.realtimeSinceStartup);
            if (remaining <= 0)
                RevertDisplay();
            else
                notice.text = $"변경한 화면을 유지할까요?  {remaining}초 후 이전 화면으로 돌아갑니다.";
        }
        if (Input.GetKeyDown(KeyCode.Escape))
            Cancel();
    }

    private void SyncSelection()
    {
        resolutionIndex = resolutions.IndexOf(new Vector2Int(draft.width, draft.height));
        if (resolutionIndex < 0)
        {
            resolutions.Add(new Vector2Int(draft.width, draft.height));
            resolutionIndex = resolutions.Count - 1;
        }
        modeIndex = System.Array.IndexOf(Modes, draft.mode);
        if (modeIndex < 0)
            modeIndex = 0;
    }

    private void ChangeResolution(int direction)
    {
        resolutionIndex = (resolutionIndex + direction + resolutions.Count) % resolutions.Count;
        draft.width = resolutions[resolutionIndex].x;
        draft.height = resolutions[resolutionIndex].y;
        RefreshValues();
    }

    private void ChangeMode(int direction)
    {
        modeIndex = (modeIndex + direction + Modes.Length) % Modes.Length;
        draft.mode = Modes[modeIndex];
        RefreshValues();
    }

    private void RefreshValues()
    {
        resolutionText.text = $"{draft.width} × {draft.height}";
        modeText.text = ModeLabels[modeIndex];
        volumeSlider.SetValueWithoutNotify(draft.volume);
        volumeText.text = $"{Mathf.RoundToInt(draft.volume * 100f)}%";
        muteText.text = draft.muted ? "음소거 켜짐" : "음소거 꺼짐";
        volumeText.color = draft.muted ? Muted : Ink;
    }

    private void Apply()
    {
        if (awaitingConfirmation)
        {
            awaitingConfirmation = false;
            GameSettings.Save(draft);
            Close();
            return;
        }
        if (draft.width != previousDisplay.width || draft.height != previousDisplay.height || draft.mode != previousDisplay.mode)
        {
            GameSettings.ApplyDisplay(draft);
            confirmDeadline = Time.realtimeSinceStartup + 15f;
            SetConfirmation(true);
        }
        else
        {
            GameSettings.Save(draft);
            Close();
        }
    }

    private void SetConfirmation(bool pending)
    {
        awaitingConfirmation = pending;
        formGroup.interactable = !pending;
        resetButton.interactable = !pending;
        applyText.text = pending ? "이 설정 유지" : "적용";
        cancelText.text = pending ? "이전 화면" : "취소";
        notice.text = pending ? "변경한 화면을 확인해주세요. 15초 후 자동 복구됩니다." : "음량은 즉시 미리 듣기 · 적용을 누르면 설정이 저장됩니다.";
    }

    private void RevertDisplay()
    {
        GameSettings.ApplyDisplay(previousDisplay);
        draft.width = previousDisplay.width;
        draft.height = previousDisplay.height;
        draft.mode = previousDisplay.mode;
        SyncSelection();
        SetConfirmation(false);
        RefreshValues();
        notice.text = "이전 화면으로 복구했습니다. 다른 설정을 선택할 수 있습니다.";
    }

    private void Cancel()
    {
        if (awaitingConfirmation)
        {
            RevertDisplay();
            return;
        }
        Close();
    }

    private void Close()
    {
        RestorePendingChanges();
        overlay.SetActive(false);
        lobbyGroup.interactable = previousInteractable;
        lobbyGroup.blocksRaycasts = previousBlocksRaycasts;
        if (EventSystem.current != null && previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(previousSelection);
    }

    private void RestorePendingChanges()
    {
        if (awaitingConfirmation)
        {
            GameSettings.ApplyDisplay(previousDisplay);
            awaitingConfirmation = false;
        }
        GameSettings.ApplyAudio(GameSettings.Saved);
    }

    private void OnDisable()
    {
        if (overlay != null && overlay.activeSelf)
            Close();
    }

    private void OnDestroy()
    {
        RestorePendingChanges();
        if (overlay != null)
            Destroy(overlay);
    }

    private void ResetDefaults()
    {
        draft.width = Screen.currentResolution.width;
        draft.height = Screen.currentResolution.height;
        if (draft.width <= 0 || draft.height <= 0)
        {
            draft.width = previousDisplay.width;
            draft.height = previousDisplay.height;
        }
        draft.mode = FullScreenMode.FullScreenWindow;
        draft.volume = 1f;
        draft.muted = false;
        SyncSelection();
        GameSettings.ApplyAudio(draft);
        RefreshValues();
    }
}
