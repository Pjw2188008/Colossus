using UnityEngine;
using System.Collections;
using Photon.Pun;

public class BindableObject : MonoBehaviourPun
{
    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer sr;
    private Vector2 originalVelocity;
    private float originalAnimSpeed;
    private RigidbodyType2D originalBodyType;
    private Color originalColor;
    public bool isBound = false;
    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            originalColor = sr.color;
        if (rb != null)
            originalBodyType = rb.bodyType;
    }

    public void ApplyBind(float duration, Vector3 exactPos)
    {
        if (!isBound)
        {
            // 물체를 중앙으로 살짝 끌어당깁니다.
            transform.position = exactPos;
            StartCoroutine(BindRoutine(duration));
        }
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;
        // 1. 물리 이동 완전 정지 (중력 무시)
        if (rb != null)
        {
            originalVelocity = rb.velocity;
            rb.velocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Static;
        }

        // 2. 톱니바퀴 등 애니메이션 정지
        if (anim != null)
        {
            originalAnimSpeed = anim.speed;
            anim.speed = 0f;
        }

        // 3. 구속되었다는 뜻으로 보라색으로 물듦
        if (sr != null)
            sr.color = new Color(0.5f, 0f, 0.8f);
        yield return new WaitForSeconds(duration);
        // 4. 구속 해제 후 상태 원상 복구
        if (rb != null)
        {
            rb.bodyType = originalBodyType;
            rb.velocity = originalVelocity;
        }

        if (anim != null)
            anim.speed = originalAnimSpeed;
        if (sr != null)
            sr.color = originalColor;
        isBound = false;
    }
}
