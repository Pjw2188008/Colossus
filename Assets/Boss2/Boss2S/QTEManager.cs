using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using System.Collections.Generic;

public class QTEManager : MonoBehaviour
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

    private bool isRoundActive = false;

    void Awake()
    {
        if (qtePanel != null) qtePanel.SetActive(false);
    }

    public void StartQTE(Boss2Controller boss)
    {
        currentBoss = boss;
        winCount = 0;
        loseCount = 0; // ⭐ 실패 카운트 초기화

        if (qtePanel != null) qtePanel.SetActive(true);
        StartNextRound();
    }

    void StartNextRound()
    {
        currentSequence.Clear();
        currentKeyIndex = 0;
        isRoundActive = true;
        roundTimer = timePerRound;

        // ⭐ 2번 성공 / 2번 실패(3판 2선승제) UI 표시
        if (resultText != null) resultText.text = $"성공: {winCount} / 2  |  실패: {loseCount} / 2";

        // 1. 방향키 4개 무작위 생성 (W, A, S, D)
        KeyCode[] wasd = { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D };
        for (int i = 0; i < 4; i++)
        {
            currentSequence.Add(wasd[Random.Range(0, 4)]);
        }

        // 2. 마지막 5번째 키 고정 (플1은 E, 플2는 Q)
        bool isPlayer1 = PhotonNetwork.IsMasterClient;
        currentSequence.Add(isPlayer1 ? KeyCode.E : KeyCode.Q);

        UpdateUI();
    }

    void UpdateUI()
    {
        if (keyTexts.Length < 5 || keyBoxes.Length < 5)
        {
            Debug.LogError("🚨 [QTEManager 에러] 인스펙터 창에서 Key Texts와 Key Boxes의 Size를 5로 맞추고 모두 채워주세요!");
            return;
        }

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
                        // ⭐ 잘못 누르면 해당 라운드만 패배 (바로 터지지 않음)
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
        CheckGameOver();
    }

    void RoundLose()
    {
        isRoundActive = false;
        loseCount++; // ⭐ 실패 카운트 증가
        CheckGameOver();
    }

    void CheckGameOver()
    {
        if (resultText != null) resultText.text = $"성공: {winCount} / 2  |  실패: {loseCount} / 2";

        // ⭐ 2번 성공하면 3페이즈로 이동
        if (winCount >= 2)
        {
            FinishQTE(true);
        }
        // ⭐ 2번 실패하면 그 순간 전체가 2페이즈로 초기화!
        else if (loseCount >= 2)
        {
            FinishQTE(false);
        }
        // ⭐ 아직 승부가 안 났으면(1승 1패 등) 0.5초 뒤 다음 라운드 시작
        else
        {
            Invoke("StartNextRound", 0.5f);
        }
    }

    void FinishQTE(bool success)
    {
        if (qtePanel != null) qtePanel.SetActive(false);

        if (currentBoss != null)
        {
            currentBoss.photonView.RPC("RPC_SubmitQTEResult", RpcTarget.MasterClient, success);
        }
    }
}