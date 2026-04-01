using UnityEngine;

public class BossSweep : MonoBehaviour
{
    public int damage = 30;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            // 내 캐릭터일 때만 피격 판정 (멀티플레이 동기화)
            if (pc != null && pc.photonView.IsMine)
            {
                pc.TakeDamage(damage);
            }
        }
    }
}