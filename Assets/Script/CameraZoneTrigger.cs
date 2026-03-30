using UnityEngine;
using Cinemachine; // 시네머신 기능을 쓰기 위해 필수!

public class CameraZoneTrigger : MonoBehaviour
{
    [Header("이 문을 통과하면 적용될 새로운 카메라 구역")]
    public Collider2D newCameraBounds;

    // 플레이어(콜라이더)가 이 '문'에 들어왔을 때 실행됨
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 1. 들어온 오브젝트가 '플레이어' 레이어인지 확인 (레이어 세팅 필요)
        // 만약 레이어 세팅이 귀찮다면 other.CompareTag("Player")를 써도 됩니다.
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            // 2. 들어온 플레이어가 '나(Local Player)'인지 확인 (멀티플레이 핵심!)
            Photon.Pun.PhotonView pv = other.GetComponent<Photon.Pun.PhotonView>();
            if (pv != null && pv.IsMine)
            {
                // 3. 내 화면에 있는 시네머신 가상 카메라를 찾습니다.
                CinemachineVirtualCamera vcam = FindObjectOfType<CinemachineVirtualCamera>();

                if (vcam != null)
                {
                    // 4. 카메라에서 Confiner2D 익스텐션을 가져옵니다.
                    CinemachineConfiner2D confiner = vcam.GetComponent<CinemachineConfiner2D>();

                    if (confiner != null && newCameraBounds != null)
                    {
                        // 5. ⭐ 핵심: 카메라 구역을 새로운 콜라이더로 갈아 끼웁니다! ⭐
                        confiner.m_BoundingShape2D = newCameraBounds;

                        // 구역이 바뀌었으니 카메라 캐시를 초기화해줘야 즉시 적용됩니다.
                        confiner.InvalidateCache();

                        Debug.Log($"📹 카메라 구역이 {newCameraBounds.gameObject.name}으로 전환되었습니다!");
                    }
                }
            }
        }
    }
}