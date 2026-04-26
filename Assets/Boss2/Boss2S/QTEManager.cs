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

    [Tooltip("⭐ 라운드 성공 시 액션 컷신을 감상할 시간(초)")]
    public float actionAnimationDelay = 2.0f;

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
        // 컷신이 나오느라 꺼져있던 QTE UI를 다음 라운드 시작 시 다시 켜줍니다.
        if (qtePanel != null) qtePanel.SetActive(true);

        currentSequence.Clear();
        currentKeyIndex = 0;
        isRoundActive = true;
        roundTimer = timePerRound;

        // ⭐ 3번 성공 / 1번 실패(즉시 아웃) UI 표시
        if (resultText != null) resultText.text = $"성공: {winCount} / 3  |  실패: {loseCount} / 1";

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
                        // 틀린 키를 누르면 즉시 아웃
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

        // 컷신을 감상하기 위해 방해되는 QTE 패널 끄기
        if (qtePanel != null) qtePanel.SetActive(false);

        // ⭐ [수정됨] 3번째 성공 시에는 연출 애니메이션 명령을 보내지 않습니다! (1, 2번째에만 보냄)
        if (currentBoss != null && winCount < 3)
        {
            currentBoss.TriggerQTEActionAnimation(winCount);
        }

        CheckGameOver();
    }

    void RoundLose()
    {
        isRoundActive = false;
        loseCount++;

        // 실패 시에도 깔끔한 처리를 위해 UI 숨기기
        if (qtePanel != null) qtePanel.SetActive(false);

        CheckGameOver();
    }

    void CheckGameOver()
    {
        if (resultText != null) resultText.text = $"성공: {winCount} / 3  |  실패: {loseCount} / 1";

        // ⭐ [수정됨] 3번 모두 성공하면 연출 시간(actionAnimationDelay)을 기다리지 않고 즉각 통보!
        if (winCount >= 3)
        {
            TriggerSuccess();
        }
        // 단 1번이라도 실패하면 즉시 전체가 2페이즈로 리셋 (가차없음!)
        else if (loseCount >= 1)
        {
            FinishQTE(false);
        }
        // 아직 승부가 안 났으면(1승, 2승 등) 연출 감상 후 다음 라운드 진행
        else
        {
            Invoke("InvokeNextRound", actionAnimationDelay);
        }
    }

    void TriggerSuccess()
    {
        FinishQTE(true);
    }

    void InvokeNextRound()
    {
        // 다음 라운드 시작 직전에 컷신 프리팹을 끄고 필드 에셋 복구
        if (currentBoss != null)
        {
            currentBoss.DeactivateCutsceneManager();
        }
        StartNextRound();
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