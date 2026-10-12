using UnityEngine;
using Photon.Pun;
using System.Collections;

public class GroupTeleportObject : MonoBehaviour
{
    [Header("이동 설정")]
    [Tooltip("프리팹 소환 시 끊김 방지용! 이동할 목적지 오브젝트의 '이름'을 정확히 적어주세요.")]
    public string targetSpawnPointName = "ReturnSpawnPoint"; // 예: 마을 귀환 포인트 이름
    [Header("상호작용 설정")]
    [Tooltip("상호작용 키 (기본: F키)")]
    public KeyCode interactKey = KeyCode.F;
    [Tooltip("자동 이동 여부 (체크하면 키를 누르지 않아도 닿기만 하면 즉시 발동됩니다)")]
    public bool autoTeleportOnTouch = false;
    private bool isPlayerInZone = false;
    private bool hasTriggered = false; // 중복 발동 방지용
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                isPlayerInZone = true;
                if (autoTeleportOnTouch && !hasTriggered)
                {
                    ExecuteTeleportAndHeal();
                }
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                isPlayerInZone = false;
            }
        }
    }

    private void Update()
    {
        if (isPlayerInZone && !autoTeleportOnTouch && !hasTriggered)
        {
            if (Input.GetKeyDown(interactKey))
            {
                ExecuteTeleportAndHeal();
            }
        }
    }

    private void ExecuteTeleportAndHeal()
    {
        hasTriggered = true;
        StartCoroutine(TeleportAndHealRoutine());
    }

    private IEnumerator TeleportAndHealRoutine()
    {
        // 1. 프리팹 끊김 방지: 씬에 있는 목적지 오브젝트를 '이름'으로 직접 찾습니다.
        GameObject targetPoint = GameObject.Find(targetSpawnPointName);
        if (targetPoint == null)
        {
            Debug.LogWarning($"🚨 [GroupTeleportObject] '{targetSpawnPointName}' (을)를 가진 오브젝트를 씬에서 찾을 수 없습니다! 이름을 확인하세요.");
            hasTriggered = false;
            yield break;
        }

        Vector3 destPos = targetPoint.transform.position;
        Debug.Log($"✨ 오브젝트 상호작용 성공: 전체 부활 후 {destPos} 위치로 이동합니다!");
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        // 2. 먼저 방 전체 유저 부활 및 체력 100% 회복을 보냅니다.
        // (이 때, 부활 로직 때문에 잠시 보스 입장 포탈로 가져도 신경 쓰지 않습니다)
        if (players.Length > 0)
        {
            PlayerController firstPc = players[0].GetComponent<PlayerController>();
            if (firstPc != null)
            {
                firstPc.photonView.RPC("RPC_GlobalRevive", RpcTarget.All);
            }
        }

        // 3. 💡 핵심: 부활(체크포인트 강제이동) 처리가 완전히 끝날 때까지 0.2초만 기다립니다.
        yield return new WaitForSeconds(0.2f);
        // 4. 0.2초 뒤, 모든 플레이어를 우리가 원하는 찐 목적지로 완벽하게 강제 텔레포트시킵니다!
        foreach (GameObject player in players)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.photonView.RPC("SyncTeleport", RpcTarget.All, destPos);
            }
        }

        // 3초 뒤 다시 상호작용 가능하도록 쿨타임
        yield return new WaitForSeconds(3.0f);
        hasTriggered = false;
    }
}
