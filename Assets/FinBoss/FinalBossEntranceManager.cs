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
    [Header("⭐ 3단계: 실제 국왕 보스 에셋 (새로운 맵에 배치)")]
    public GameObject realKingBossRoom1;
    public GameObject realKingBossRoom2;
    [Header("⭐ 4단계: 새로운 맵 텔레포트 위치")]
    [Tooltip("1P(방장)가 이동할 새로운 맵의 스폰 위치")]
    public Transform teleportPointRoom1;
    [Tooltip("2P(게스트)가 이동할 새로운 맵의 스폰 위치")]
    public Transform teleportPointRoom2;
    // ❌ 복잡했던 Room1 Max X 삭제 완료!
    private int deadBossCount = 0;
    private AudioSource audioSource;
    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
    }

    public void RegisterBossDeath()
    {
        photonView.RPC(nameof(RPC_ReportDeath), RpcTarget.MasterClient);
    }

    [PunRPC]
    private void RPC_ReportDeath()
    {
        deadBossCount++;
        Debug.Log($"💀 보스2 사망 보고됨. 현재: {deadBossCount}/2");
        if (deadBossCount >= 2)
        {
            photonView.RPC(nameof(RPC_StartFinalEntrance), RpcTarget.All);
        }
    }

    [PunRPC]
    private void RPC_StartFinalEntrance()
    {
        StartCoroutine(EntranceRoutine());
    }

    private IEnumerator EntranceRoutine()
    {
        SetPlayerInput(false);
        if (fakeClearUI != null)
            fakeClearUI.SetActive(true);
        yield return new WaitForSeconds(fakeUiDuration);
        // 반전 연출
        if (glitchSound != null)
            audioSource.PlayOneShot(glitchSound);
        Image uiImg = fakeClearUI.GetComponentInChildren<Image>();
        if (uiImg != null)
        {
            uiImg.color = Color.red;
            yield return new WaitForSeconds(0.1f);
            uiImg.color = Color.white;
            yield return new WaitForSeconds(0.1f);
            uiImg.color = Color.red;
        }

        yield return new WaitForSeconds(0.3f);
        // 페이크 화면 끄고 컷신 켜기
        if (fakeClearUI != null)
            fakeClearUI.SetActive(false);
        if (kingBossCutsceneUI != null)
            kingBossCutsceneUI.SetActive(true);
        // 컷신 애니메이션 재생 대기
        yield return new WaitForSeconds(cutsceneDuration);
        // ⭐ [수정됨] 좌표 계산 없이, 방장 여부만 확인해서 정확하게 텔레포트!
        GameObject myLocalPlayer = GetMyPlayer();
        if (myLocalPlayer != null)
        {
            if (PhotonNetwork.IsMasterClient) // 내가 1P(방장)라면?
            {
                if (teleportPointRoom1 != null)
                    myLocalPlayer.transform.position = teleportPointRoom1.position;
                if (realKingBossRoom1 != null)
                    realKingBossRoom1.SetActive(true);
            }
            else // 내가 2P(게스트)라면?
            {
                if (teleportPointRoom2 != null)
                    myLocalPlayer.transform.position = teleportPointRoom2.position;
                if (realKingBossRoom2 != null)
                    realKingBossRoom2.SetActive(true);
            }
        }

        // 컷신을 딱! 끄면 새로운 맵이 나타남
        if (kingBossCutsceneUI != null)
            kingBossCutsceneUI.SetActive(false);
        SetPlayerInput(true);
        Debug.Log("👑 텔레포트 완료! 새로운 맵에서 최종 전투 시작!");
    }

    private void SetPlayerInput(bool canMove)
    {
        GameObject p = GetMyPlayer();
        if (p != null)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null)
                pc.enabled = canMove;
            Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
            if (rb != null && !canMove)
                rb.velocity = Vector2.zero;
        }
    }

    private GameObject GetMyPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PhotonView pv = p.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
                return p;
        }

        return null;
    }
}
