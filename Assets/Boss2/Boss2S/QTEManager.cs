using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime; // 네트워크 플레이어 상태 확인
using System.Collections.Generic;

public class QTEManager : MonoBehaviourPunCallbacks
{
    [Header("UI 연결 (Canvas 하위에 세팅하세요)")]
    [Tooltip("QTE 전체를 담고 있는 패널")]
    public GameObject qtePanel;

    [Tooltip("5개의 배경 네모 칸 (Image) - Size를 반드시 5로 맞추세요!")]
    public Image[] keyBoxes;

    [Tooltip("5개의 글자 (Text) - Size를 반드시 5로 맞추세요!")]
    public Text[] keyTexts;

    [Tooltip("현재 라운드 결과 표시")]
    public Text resultText;

    [Tooltip("남은 시간 표시")]
    public Text timerText;

    private Boss2Controller currentBoss;
    private List<KeyCode> currentSequence = new List<KeyCode>();
    private int currentKeyIndex = 0;

    private int winCount = 0;
    private int loseCount = 0;
    private float roundTimer = 0f;

    [Header("QTE 설정")]
    [Tooltip("한 라운드당 주어지는 제한 시간 (초)")]
    public float timePerRound = 3.5f;

    [Tooltip("⭐ 라운드 성공 시 액션 컷신을 감상할 시간(초)")]
    public float actionAnimationDelay = 2.0f;

    [Header("QTE 성공 보상")]
    [Tooltip("QTE 최종 성공 시 플레이어들이 이동할 지정된 위치")]
    public Transform successSpawnPoint;

    private bool isRoundActive = false;
    private bool isGlobalSuccessTriggered = false; // 중복 실행 방지용

    void Awake()
    {
        if (qtePanel != null) qtePanel.SetActive(false);
    }

    public void StartQTE(Boss2Controller boss)
    {
        currentBoss = boss;
        winCount = 0;
        loseCount = 0;
        isGlobalSuccessTriggered = false;

        // QTE 시작 시, 내 캐릭터의 상태를 초기화해서 네트워크에 올림
        ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable
        {
            { "QTE_Success", false },
            { "QTE_Fail", false }
        };
        PhotonNetwork.LocalPlayer.SetCustomProperties(props);

        if (qtePanel != null) qtePanel.SetActive(true);
        StartNextRound();
    }

    void StartNextRound()
    {
        if (qtePanel != null) qtePanel.SetActive(true);

        // 이전 턴에 '동료 대기' 상태로 넘어가면서 껐던 키 박스들을 다시 켜줌
        foreach (var box in keyBoxes) if (box != null) box.gameObject.SetActive(true);
        foreach (var txt in keyTexts) if (txt != null) txt.gameObject.SetActive(true);

        currentSequence.Clear();
        currentKeyIndex = 0;
        isRoundActive = true;
        roundTimer = timePerRound;

        if (resultText != null) resultText.text = $"성공: {winCount} / 3  |  실패: {loseCount} / 1";

        KeyCode[] wasd = { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D };
        for (int i = 0; i < 4; i++)
        {
            currentSequence.Add(wasd[Random.Range(0, 4)]);
        }

        bool isPlayer1 = PhotonNetwork.IsMasterClient;
        currentSequence.Add(isPlayer1 ? KeyCode.E : KeyCode.Q);

        UpdateUI();
    }

    void UpdateUI()
    {
        if (keyTexts.Length < 5 || keyBoxes.Length < 5) return;

        for (int i = 0; i < 5; i++)
        {
            if (keyTexts[i] == null || keyBoxes[i] == null) continue;

            keyTexts[i].text = currentSequence[i].ToString();

            if (i < currentKeyIndex)
            {
                keyBoxes[i].color = new Color(0.2f, 0.8f, 0.2f, 0.8f);
                keyTexts[i].color = Color.white;
            }
            else if (i == currentKeyIndex)
            {
                keyBoxes[i].color = new Color(1f, 0.9f, 0.2f, 0.9f);
                keyTexts[i].color = Color.black;
            }
            else
            {
                keyBoxes[i].color = new Color(0.1f, 0.1f, 0.1f, 0.7f);
                keyTexts[i].color = Color.white;
            }
        }
    }

    void Update()
    {
        if (!isRoundActive || qtePanel == null || !qtePanel.activeSelf) return;

        roundTimer -= Time.deltaTime;
        if (timerText != null) timerText.text = $"남은 시간: {roundTimer:F1}초";

        if (roundTimer <= 0)
        {
            RoundLose();
            return;
        }

        if (Input.anyKeyDown)
        {
            KeyCode[] allowedKeys = { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.E, KeyCode.Q };

            foreach (KeyCode key in allowedKeys)
            {
                if (Input.GetKeyDown(key))
                {
                    if (key == currentSequence[currentKeyIndex])
                    {
                        currentKeyIndex++;
                        UpdateUI();

                        if (currentKeyIndex >= 5)
                        {
                            RoundWin();
                        }
                    }
                    else
                    {
                        RoundLose();
                    }
                    break;
                }
            }
        }
    }

    void RoundWin()
    {
        isRoundActive = false;
        winCount++;

        if (currentBoss != null && winCount < 3)
        {
            if (qtePanel != null) qtePanel.SetActive(false);
            currentBoss.TriggerQTEActionAnimation(winCount);
        }

        CheckGameOver();
    }

    void RoundLose()
    {
        isRoundActive = false;
        loseCount++;

        if (qtePanel != null) qtePanel.SetActive(false);
        CheckGameOver();
    }

    void CheckGameOver()
    {
        if (resultText != null) resultText.text = $"성공: {winCount} / 3  |  실패: {loseCount} / 1";

        if (winCount >= 3)
        {
            isRoundActive = false;

            if (resultText != null) resultText.text = "동료를 기다리는 중...";
            if (timerText != null) timerText.text = "대기 중...";

            foreach (var box in keyBoxes) if (box != null) box.gameObject.SetActive(false);
            foreach (var txt in keyTexts) if (txt != null) txt.gameObject.SetActive(false);

            ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable { { "QTE_Success", true } };
            PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        }
        else if (loseCount >= 1)
        {
            isRoundActive = false;
            ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable { { "QTE_Fail", true } };
            PhotonNetwork.LocalPlayer.SetCustomProperties(props);

            FinishQTE(false);
        }
        else
        {
            Invoke("InvokeNextRound", actionAnimationDelay);
        }
    }

    // ==========================================================
    // ⭐ 네트워크 동기화 파트 (두 명 모두 성공했는지 감지하는 곳)
    // ==========================================================
    public override void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
    {
        if (isGlobalSuccessTriggered) return;

        if (changedProps.ContainsKey("QTE_Fail") && (bool)changedProps["QTE_Fail"] == true)
        {
            isGlobalSuccessTriggered = true;
            FinishQTE(false);
            return;
        }

        if (changedProps.ContainsKey("QTE_Success") && (bool)changedProps["QTE_Success"] == true)
        {
            CheckAllPlayersSuccess();
        }
    }

    void CheckAllPlayersSuccess()
    {
        if (isGlobalSuccessTriggered) return;

        int successCount = 0;
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (p.CustomProperties.TryGetValue("QTE_Success", out object isSuccess))
            {
                if ((bool)isSuccess) successCount++;
            }
        }

        // 💖 드디어 두 명(현재 방 인원수) 모두 끝마쳤을 때!
        if (successCount >= PhotonNetwork.CurrentRoom.PlayerCount)
        {
            isGlobalSuccessTriggered = true;

            // 방장이 대표로 텔레포트 및 부활 명령 쏘기
            if (PhotonNetwork.IsMasterClient)
            {
                TriggerSuccess();
            }

            // 모든 유저 공통: 컷신 매니저 완전 해제 및 QTE 종료
            FinishQTE(true);
        }
    }

    void TriggerSuccess()
    {
        Debug.Log("스폰 성공");

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        // ⭐ 1번 원인(물리엔진 정지) 완벽 해결: 무조건 부활 명령부터 먼저 발송!
        foreach (GameObject player in players)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                // 부활 명령 발송 (이 명령이 도착해야 캐릭터가 살아있다고 판단함)
                pc.photonView.RPC("RPC_GlobalRevive", RpcTarget.All);

                // 동일한 통신 채널로 그 직후에 텔레포트를 보내어 완벽한 순서 보장!
                if (successSpawnPoint != null)
                {
                    pc.photonView.RPC("SyncTeleport", RpcTarget.All, successSpawnPoint.position);
                }
            }
        }
    }

    void InvokeNextRound()
    {
        if (currentBoss != null)
        {
            currentBoss.DeactivateCutsceneManager();
        }
        StartNextRound();
    }

    void FinishQTE(bool success)
    {
        if (qtePanel != null) qtePanel.SetActive(false);

        // ⭐ 2번 원인(조작 굳음) 완벽 해결: 최종 성공/실패 시 무조건 컷신 강제 해제
        if (currentBoss != null)
        {
            currentBoss.DeactivateCutsceneManager();
        }

        if (PhotonNetwork.IsMasterClient && currentBoss != null)
        {
            currentBoss.photonView.RPC("RPC_SubmitQTEResult", RpcTarget.MasterClient, success);
        }
    }
}