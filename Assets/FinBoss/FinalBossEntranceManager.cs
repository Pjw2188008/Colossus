using UnityEngine;
using System.Collections;
using Photon.Pun;
using UnityEngine.UI;

public class FinalBossEntranceManager : MonoBehaviourPun
{
    [Header("⭐ 1단계: 페이크 UI 세팅")]
    public GameObject fakeClearUI;
    public float fakeUiDuration = 4.0f;
    public AudioClip glitchSound;

    [Header("⭐ 2단계: 국왕 컷신 UI (KingBoss 1~6)")]
    public GameObject kingBossCutsceneUI;
    public float cutsceneDuration = 3.0f;

    [Header("⭐ 3단계: 실제 국왕 보스 에셋 (각 방 전용)")]
    [Tooltip("1번 방에 나타날 진짜 국왕 보스")]
    public GameObject realKingBossRoom1;
    [Tooltip("2번 방에 나타날 진짜 국왕 보스")]
    public GameObject realKingBossRoom2;

    [Header("⭐ 방 감지용 (내 위치 확인)")]
    public Transform room1MaxX; // 1번 방의 오른쪽 끝 경계

    private int deadBossCount = 0; // 죽은 보스 숫자를 세는 변수
    private AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
    }

    // ==========================================
    // ⭐ 보스2들이 죽을 때마다 호출하는 함수
    // ==========================================
    public void RegisterBossDeath()
    {
        // 방장에게만 "보스 한 마리 죽었다"고 보고합니다.
        photonView.RPC("RPC_ReportDeath", RpcTarget.MasterClient);
    }

    [PunRPC]
    void RPC_ReportDeath()
    {
        deadBossCount++;
        Debug.Log($"💀 보스2 사망 보고됨. 현재: {deadBossCount}/2");

        // ⭐ 두 보스가 모두 죽었을 때만 모든 유저에게 연출 시작 명령!
        if (deadBossCount >= 2)
        {
            photonView.RPC("RPC_StartFinalEntrance", RpcTarget.All);
        }
    }

    [PunRPC]
    void RPC_StartFinalEntrance()
    {
        StartCoroutine(EntranceRoutine());
    }

    IEnumerator EntranceRoutine()
    {
        SetPlayerInput(false); // 조작 잠금

        if (fakeClearUI != null) fakeClearUI.SetActive(true);
        yield return new WaitForSeconds(fakeUiDuration);

        // 지직거림 효과
        if (glitchSound != null) audioSource.PlayOneShot(glitchSound);
        // ... (반전 연출 코드 생략 - 이전과 동일) ...

        if (fakeClearUI != null) fakeClearUI.SetActive(false);
        if (kingBossCutsceneUI != null) kingBossCutsceneUI.SetActive(true);

        yield return new WaitForSeconds(cutsceneDuration);

        if (kingBossCutsceneUI != null) kingBossCutsceneUI.SetActive(false);

        // ⭐ [중요] 내가 있는 방에 맞춰서 보스를 등장시킵니다!
        GameObject myLocalPlayer = GetMyPlayer();
        if (myLocalPlayer != null)
        {
            // 내 캐릭터의 X좌표가 1번방 경계보다 작으면 1번방 보스 켜기
            if (myLocalPlayer.transform.position.x <= room1MaxX.position.x)
            {
                if (realKingBossRoom1 != null) realKingBossRoom1.SetActive(true);
            }
            else
            {
                if (realKingBossRoom2 != null) realKingBossRoom2.SetActive(true);
            }
        }

        SetPlayerInput(true); // 조작 해제
    }

    void SetPlayerInput(bool canMove)
    {
        GameObject p = GetMyPlayer();
        if (p != null)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null) pc.enabled = canMove;
            Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
            if (rb != null && !canMove) rb.velocity = Vector2.zero;
        }
    }

    GameObject GetMyPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PhotonView pv = p.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine) return p;
        }
        return null;
    }
}