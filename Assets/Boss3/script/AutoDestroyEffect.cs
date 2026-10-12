using UnityEngine;
using Photon.Pun;

public class AutoDestroyEffect : MonoBehaviourPun
{
    [Tooltip("몇 초 뒤에 이펙트가 사라지게 할지 정합니다.")]
    public float destroyTime = 1.5f; // ⭐ 1초에서 1.5초로 변경
    private void Start()
    {
        // 이펙트를 생성한 방장 화면에서만 타이머를 잽니다.
        if (photonView.IsMine)
        {
            Invoke(nameof(DestroySelf), destroyTime);
        }
    }

    private void DestroySelf()
    {
        // 네트워크 상에서 이펙트를 깔끔하게 지웁니다.
        PhotonNetwork.Destroy(gameObject);
    }
}
