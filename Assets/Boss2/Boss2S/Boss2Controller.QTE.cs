using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class Boss2Controller
{
    public void SetPlayerMovement(bool canMove)
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                pc.enabled = canMove;
                if (!canMove)
                {
                    Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
                    if (rb != null)
                        rb.velocity = Vector2.zero;
                    Animator pAnim = p.GetComponent<Animator>();
                    // ⭐ 수정된 부분: 플레이어의 애니메이터에는 isMoving이 없으므로 isRunning을 끕니다!
                    if (pAnim != null)
                        pAnim.SetBool("isRunning", false);
                }
            }
        }
    }

    public void SetRealAssetsActive(bool active)
    {
        if (sr != null)
            sr.enabled = active;
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            SpriteRenderer[] srs = p.GetComponentsInChildren<SpriteRenderer>();
            foreach (var s in srs)
            {
                s.enabled = active;
            }
        }
    }

    // ==========================================
    // ⭐ QTE 컷신 애니메이션 재생 로직
    // ==========================================
    public void TriggerQTEActionAnimation(int actionIndex)
    {
        photonView.RPC(nameof(RPC_PlayQTECutscene), RpcTarget.All, actionIndex);
    }

    [PunRPC]
    private void RPC_PlayQTECutscene(int index)
    {
        if (!gameObject.activeInHierarchy)
            return;
        bool isMyRoomBoss = (gameObject.name.Contains("Room1") && PhotonNetwork.IsMasterClient) || (!gameObject.name.Contains("Room1") && !PhotonNetwork.IsMasterClient);
        if (!isMyRoomBoss)
            return;
        if (index >= 3)
        {
            Debug.Log($"🎬 [{gameObject.name}] QTE 3번째 성공. 연출을 생략하고 보스를 처형합니다.");
            return;
        }

        if (cutsceneManager != null)
            cutsceneManager.SetActive(true);
        if (cutsceneCamera != null)
            cutsceneCamera.SetActive(true);
        if (cutsceneAnim != null)
        {
            cutsceneAnim.gameObject.SetActive(true);
            StartCoroutine(PlayCutsceneRoutine("doCutscene" + index));
        }

        SetRealAssetsActive(false);
    }

    private IEnumerator PlayCutsceneRoutine(string triggerName)
    {
        yield return null;
        if (cutsceneAnim != null)
        {
            cutsceneAnim.SetTrigger(triggerName);
        }
    }

    public void DeactivateCutsceneManager()
    {
        if (cutsceneManager != null)
            cutsceneManager.SetActive(false);
        if (cutsceneCamera != null)
            cutsceneCamera.SetActive(false);
        SetRealAssetsActive(true);
    }

    // ==========================================
    // ⭐ QTE (0% 처형) 기믹 동기화 로직
    // ==========================================
    private void EnterWaitQTE()
    {
        isWaitingForQTE = true;
        Debug.Log($"⏳ [{gameObject.name}] 체력 0% 도달! 파트너 보스를 기다립니다.");
        ClearAllPatterns();
        isBinded = false;
        if (sr != null)
            sr.color = bossBaseColor;
        if (anim != null)
            anim.SetBool("isMoving", false);
        if (PhotonNetwork.IsMasterClient)
        {
            CheckBothBossesReadyForQTE();
        }
    }

    public void CheckBothBossesReadyForQTE()
    {
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        bool allReady = true;
        foreach (Boss2Controller boss in allBosses)
        {
            if (boss.gameObject.activeInHierarchy && !boss.isDead)
            {
                if (!boss.isWaitingForQTE)
                {
                    allReady = false;
                    break;
                }
            }
        }

        if (allReady)
        {
            Debug.Log("🔥 [방장] 두 보스 모두 체력 0% 달성! 최후의 처형 QTE 일제히 시작!");
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                {
                    boss.photonView.RPC("RPC_StartQTEPrep", RpcTarget.All);
                }
            }
        }
    }

    [PunRPC]
    private void RPC_StartQTEPrep()
    {
        if (!gameObject.activeInHierarchy)
            return;
        isWaitingForQTE = false;
        isQTERunning = true;
        ClearAllPatterns();
        SetPlayerMovement(false);
        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetTrigger("doQTEPrep");
        }

        StartCoroutine(QTEPrepRoutine());
    }

    private IEnumerator QTEPrepRoutine()
    {
        yield return new WaitForSeconds(qteAnimationDuration);
        bool isMyRoomBoss = (gameObject.name.Contains("Room1") && PhotonNetwork.IsMasterClient) || (!gameObject.name.Contains("Room1") && !PhotonNetwork.IsMasterClient);
        if (isMyRoomBoss)
        {
            QTEManager qteManager = FindObjectOfType<QTEManager>();
            if (qteManager != null)
            {
                qteManager.StartQTE(this);
            }
        }
    }

    [PunRPC]
    public void RPC_SubmitQTEResult(bool isSuccess)
    {
        if (!PhotonNetwork.IsMasterClient)
            return;
        if (!isSuccess)
        {
            globalQteSubmittedPlayers = 0;
            foreach (Boss2Controller boss in FindObjectsOfType<Boss2Controller>())
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                    boss.photonView.RPC("RPC_FailQTE", RpcTarget.All);
            }

            return;
        }

        globalQteSubmittedPlayers++;
        int requiredPlayers = PhotonNetwork.CurrentRoom.PlayerCount;
        if (globalQteSubmittedPlayers >= requiredPlayers)
        {
            globalQteSubmittedPlayers = 0;
            foreach (Boss2Controller boss in FindObjectsOfType<Boss2Controller>())
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                    boss.photonView.RPC("RPC_SuccessQTE", RpcTarget.All);
            }
        }
    }

    [PunRPC]
    private void RPC_FailQTE()
    {
        if (!gameObject.activeInHierarchy)
            return;
        Debug.Log($"💀 [{gameObject.name}] 처형 실패! 보스의 체력이 50%로 회복되며 2페이즈로 돌아갑니다.");
        isQTERunning = false;
        DeactivateCutsceneManager();
        SetPlayerMovement(true);
        ClearAllPatterns();
        currentHp = phase2ThresholdHp;
        if (gameObject.name.Contains("Room1"))
            RestoreAllPlayersHealth();
        QTEManager qteManager = FindObjectOfType<QTEManager>();
        if (qteManager != null && qteManager.qtePanel != null)
            qteManager.qtePanel.SetActive(false);
        StartCoroutine(Phase2ResetFromQTERoutine());
    }

    private IEnumerator Phase2ResetFromQTERoutine()
    {
        isGroggy = true;
        yield return new WaitForSeconds(0.5f);
        isGroggy = false;
        lastAttackTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;
        lastBladeTime = Time.time;
    }

    [PunRPC]
    private void RPC_SuccessQTE()
    {
        if (!gameObject.activeInHierarchy)
            return;
        Debug.Log($"🎯 [{gameObject.name}] 처형 완벽 성공! 보스가 사망합니다.");
        isQTERunning = false;
        DeactivateCutsceneManager();
        SetPlayerMovement(true);
        Die();
    }
}
