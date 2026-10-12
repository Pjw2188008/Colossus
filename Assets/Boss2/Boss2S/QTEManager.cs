using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;

public class QTEManager : MonoBehaviourPunCallbacks
{
    [Header("UI 연결 (Canvas 하위에 세팅하세요)")]
    public GameObject qtePanel;
    public Image[] keyBoxes;
    public Text[] keyTexts;
    public Text resultText;
    public Text timerText;
    private Boss2Controller currentBoss;
    private List<KeyCode> currentSequence = new List<KeyCode>();
    private int currentKeyIndex = 0;
    private int winCount = 0;
    private int loseCount = 0;
    private float roundTimer = 0f;
    [Header("QTE 설정")]
    public float timePerRound = 3.5f;
    public float actionAnimationDelay = 2.0f;
    [Header("QTE 성공 보상")]
    public Transform successSpawnPoint;
    private bool isRoundActive = false;
    private bool isGlobalSuccessTriggered = false;
    private void Awake()
    {
        if (qtePanel != null)
            qtePanel.SetActive(false);
    }

    public void StartQTE(Boss2Controller boss)
    {
        currentBoss = boss;
        winCount = 0;
        loseCount = 0;
        isGlobalSuccessTriggered = false;
        ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable
        {
            {
                "QTE_Success",
                false
            },
            {
                "QTE_Fail",
                false
            }
        };
        PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        if (qtePanel != null)
            qtePanel.SetActive(true);
        StartNextRound();
    }

    private void StartNextRound()
    {
        if (qtePanel != null)
            qtePanel.SetActive(true);
        foreach (var box in keyBoxes)
            if (box != null)
                box.gameObject.SetActive(true);
        foreach (var txt in keyTexts)
            if (txt != null)
                txt.gameObject.SetActive(true);
        currentSequence.Clear();
        currentKeyIndex = 0;
        isRoundActive = true;
        roundTimer = timePerRound;
        if (resultText != null)
            resultText.text = $"성공: {winCount} / 3  |  실패: {loseCount} / 1";
        KeyCode[] wasd =
        {
            KeyCode.W,
            KeyCode.A,
            KeyCode.S,
            KeyCode.D
        };
        for (int i = 0; i < 4; i++)
        {
            currentSequence.Add(wasd[Random.Range(0, 4)]);
        }

        bool isPlayer1 = PhotonNetwork.IsMasterClient;
        currentSequence.Add(isPlayer1 ? KeyCode.E : KeyCode.Q);
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (keyTexts.Length < 5 || keyBoxes.Length < 5)
            return;
        for (int i = 0; i < 5; i++)
        {
            if (keyTexts[i] == null || keyBoxes[i] == null)
                continue;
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

    private void Update()
    {
        if (!isRoundActive || qtePanel == null || !qtePanel.activeSelf)
            return;
        roundTimer -= Time.deltaTime;
        if (timerText != null)
            timerText.text = $"남은 시간: {roundTimer:F1}초";
        if (roundTimer <= 0)
        {
            RoundLose();
            return;
        }

        if (Input.anyKeyDown)
        {
            KeyCode[] allowedKeys =
            {
                KeyCode.W,
                KeyCode.A,
                KeyCode.S,
                KeyCode.D,
                KeyCode.E,
                KeyCode.Q
            };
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

    private void RoundWin()
    {
        isRoundActive = false;
        winCount++;
        if (currentBoss != null && winCount < 3)
        {
            if (qtePanel != null)
                qtePanel.SetActive(false);
            currentBoss.TriggerQTEActionAnimation(winCount);
        }

        CheckGameOver();
    }

    private void RoundLose()
    {
        isRoundActive = false;
        loseCount++;
        if (qtePanel != null)
            qtePanel.SetActive(false);
        CheckGameOver();
    }

    private void CheckGameOver()
    {
        if (resultText != null)
            resultText.text = $"성공: {winCount} / 3  |  실패: {loseCount} / 1";
        if (winCount >= 3)
        {
            isRoundActive = false;
            if (resultText != null)
                resultText.text = "동료를 기다리는 중...";
            if (timerText != null)
                timerText.text = "대기 중...";
            foreach (var box in keyBoxes)
                if (box != null)
                    box.gameObject.SetActive(false);
            foreach (var txt in keyTexts)
                if (txt != null)
                    txt.gameObject.SetActive(false);
            ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable
            {
                {
                    "QTE_Success",
                    true
                }
            };
            PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        }
        else if (loseCount >= 1)
        {
            isRoundActive = false;
            ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable
            {
                {
                    "QTE_Fail",
                    true
                }
            };
            PhotonNetwork.LocalPlayer.SetCustomProperties(props);
            FinishQTE(false);
        }
        else
        {
            Invoke(nameof(InvokeNextRound), actionAnimationDelay);
        }
    }

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
    {
        if (isGlobalSuccessTriggered)
            return;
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

    private void CheckAllPlayersSuccess()
    {
        if (isGlobalSuccessTriggered)
            return;
        int successCount = 0;
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (p.CustomProperties.TryGetValue("QTE_Success", out object isSuccess))
            {
                if ((bool)isSuccess)
                    successCount++;
            }
        }

        // 💖 드디어 두 명(현재 방 인원수) 모두 끝마쳤을 때!
        if (successCount >= PhotonNetwork.CurrentRoom.PlayerCount)
        {
            isGlobalSuccessTriggered = true;
            FinishQTE(true);
        }
    }

    private void InvokeNextRound()
    {
        if (currentBoss != null)
        {
            currentBoss.DeactivateCutsceneManager();
        }

        StartNextRound();
    }

    // =====================================================
    // ⭐ QTE 종료 처리 및 보스/플레이어 굳음 완벽 해제 로직
    // =====================================================
    private void FinishQTE(bool success)
    {
        if (qtePanel != null)
            qtePanel.SetActive(false);
        if (success)
        {
            // 성공 시, 안전하게 부활 -> 0.2초 대기 -> 텔레포트 -> '보스에게 컷신 해제 전달'을 순서대로 실행
            StartCoroutine(SuccessTeleportRoutine());
        }
        else
        {
            // 실패 시, 즉시 보스에게 컷신 해제 전달하여 게임을 계속 진행
            ReleaseCutsceneMode();
        }
    }

    private IEnumerator SuccessTeleportRoutine()
    {
        Debug.Log("✨ [QTE 성공] 물리엔진 꼬임 방지를 위한 딜레이 텔레포트 시작");
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        // 1. 방장(Master Client)만 전원에게 부활 명령 발송
        if (PhotonNetwork.IsMasterClient)
        {
            foreach (GameObject player in players)
            {
                PlayerController pc = player.GetComponent<PlayerController>();
                if (pc != null)
                    pc.photonView.RPC("RPC_GlobalRevive", RpcTarget.All);
            }
        }

        // 2. 부활 명령이 전파되고 물리 엔진이 갱신되도록 0.2초 대기
        yield return new WaitForSeconds(0.2f);
        // 3. 0.2초 뒤, 각 클라이언트가 '내 캐릭터'만 골라서 안전하게 텔레포트
        foreach (GameObject player in players)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                if (successSpawnPoint != null)
                {
                    pc.photonView.RPC("SyncTeleport", RpcTarget.All, successSpawnPoint.position);
                }

                // 플레이어 스크립트 활성화 및 물리 잠금 완전 해제
                pc.enabled = true;
                pc.ResetActionStates();
                Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.bodyType = RigidbodyType2D.Dynamic;
                    rb.simulated = true;
                }
            }
        }

        // 4. ⭐ [핵심 누락 수정] 텔레포트가 다 끝난 후, 보스에게 "QTE 완전히 끝났음! 플레이어 풀어줘!" 라고 신호 전송
        ReleaseCutsceneMode();
    }

    private void ReleaseCutsceneMode()
    {
        // 1. 보스가 컷신 상태(플레이어 이동 잠금)를 풀게 만듭니다.
        if (currentBoss != null)
        {
            currentBoss.DeactivateCutsceneManager();
            // 2. QTE 결과를 방장을 통해 보스에게 보고하여 다음 페이즈로 넘어가게 만듭니다.
            if (PhotonNetwork.IsMasterClient)
            {
                // QTE 성공 여부(winCount >= 3)를 전달
                currentBoss.photonView.RPC("RPC_SubmitQTEResult", RpcTarget.MasterClient, (winCount >= 3));
            }
        }
    }
}
