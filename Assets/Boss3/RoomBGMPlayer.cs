using UnityEngine;
using Photon.Pun;

// 스크립트를 붙이면 스피커(AudioSource)와 네모 박스(BoxCollider2D)가 자동으로 생깁니다!
[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(BoxCollider2D))]
public class RoomBGMPlayer : MonoBehaviour
{
    [Header("방 음악 설정")]
    [Tooltip("이 공간에 들어왔을 때 재생할 음악(음원 파일)을 넣으세요.")]
    public AudioClip roomBGM;
    [Tooltip("음악 소리 크기 (0.0 ~ 1.0)")]
    [Range(0f, 1f)]
    public float volume = 0.5f;
    private AudioSource audioSource;
    private void Start()
    {
        // 스피커 세팅
        audioSource = GetComponent<AudioSource>();
        audioSource.clip = roomBGM;
        audioSource.volume = volume;
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        // 혹시라도 유저님이 인스펙터에서 Is Trigger 켜는 걸 깜빡하셨을까봐, 게임 시작 시 강제로 켜줍니다!
        BoxCollider2D boxCol = GetComponent<BoxCollider2D>();
        if (boxCol != null)
        {
            boxCol.isTrigger = true;
        }
    }

    // 캐릭터가 네모 박스 안으로 들어왔을 때
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            // '내 캐릭터'일 때만 스피커를 켭니다
            if (pv != null && pv.IsMine)
            {
                if (roomBGM != null && !audioSource.isPlaying)
                {
                    audioSource.Play();
                }
            }
        }
    }

    // 캐릭터가 네모 박스 밖으로 나갔을 때
    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            // '내 캐릭터'일 때만 스피커를 끕니다
            if (pv != null && pv.IsMine)
            {
                if (audioSource.isPlaying)
                {
                    audioSource.Stop();
                }
            }
        }
    }
}
