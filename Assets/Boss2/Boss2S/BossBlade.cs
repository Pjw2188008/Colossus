using UnityEngine;
using System.Collections;
using System.Collections.Generic; // ⭐ List를 사용하기 위해 추가

public class BossBlade : MonoBehaviour
{
    private int damage;
    private float speed;
    private LayerMask targetLayer;
    private LayerMask groundLayer;
    private bool isMaster;
    private bool hasHit = false;
    private float flyAngle;
    private SpriteRenderer sr;
    // ⭐ [신규 추가] 생성된 잔상들을 추억하고 관리할 리스트
    private List<GameObject> activeGhosts = new List<GameObject>();
    public void Setup(int dmg, float fallSpeed, LayerMask tLayer, LayerMask gLayer, bool master, float angle)
    {
        damage = dmg;
        speed = fallSpeed;
        targetLayer = tLayer;
        groundLayer = gLayer;
        isMaster = master;
        flyAngle = angle;
        sr = GetComponent<SpriteRenderer>();
        transform.rotation = Quaternion.Euler(0, 0, flyAngle - 90f);
        Destroy(gameObject, 5f);
        StartCoroutine(TrailRoutine());
    }

    private void Update()
    {
        if (hasHit)
            return;
        float dirX = Mathf.Cos(flyAngle * Mathf.Deg2Rad);
        float dirY = Mathf.Sin(flyAngle * Mathf.Deg2Rad);
        Vector3 moveDir = new Vector3(dirX, dirY, 0f).normalized;
        transform.Translate(moveDir * speed * Time.deltaTime, Space.World);
        if (isMaster)
        {
            Collider2D hitCollider = Physics2D.OverlapBox(transform.position, new Vector2(0.5f, 2.0f), flyAngle, targetLayer | groundLayer);
            if (hitCollider != null)
            {
                if (((1 << hitCollider.gameObject.layer) & targetLayer) != 0)
                {
                    PlayerController pc = hitCollider.GetComponent<PlayerController>();
                    if (pc != null)
                        pc.TakeDamage(damage);
                }

                hasHit = true;
                Destroy(gameObject);
            }
        }
    }

    private IEnumerator TrailRoutine()
    {
        while (!hasHit)
        {
            if (sr != null && sr.sprite != null)
            {
                GameObject ghost = new GameObject("BladeGhost");
                ghost.transform.position = transform.position;
                ghost.transform.rotation = transform.rotation;
                ghost.transform.localScale = transform.localScale;
                SpriteRenderer ghostSr = ghost.AddComponent<SpriteRenderer>();
                ghostSr.sprite = sr.sprite;
                ghostSr.color = new Color(0.5f, 0.8f, 1f, 0.6f);
                ghostSr.sortingLayerID = sr.sortingLayerID;
                ghostSr.sortingOrder = sr.sortingOrder - 1;
                // ⭐ 잔상이 생성될 때마다 명부에 이름을 적어둡니다.
                activeGhosts.Add(ghost);
                StartCoroutine(FadeGhost(ghostSr, ghost));
            }

            yield return new WaitForSeconds(0.04f);
        }
    }

    private IEnumerator FadeGhost(SpriteRenderer ghostSr, GameObject ghostObj)
    {
        float alpha = 0.6f;
        while (alpha > 0)
        {
            alpha -= Time.deltaTime * 2.0f;
            if (ghostSr != null)
                ghostSr.color = new Color(0.5f, 0.8f, 1f, alpha);
            yield return null;
        }

        // 자연스럽게 페이드아웃이 끝난 잔상은 명부에서 지우고 파괴합니다.
        if (ghostObj != null)
        {
            activeGhosts.Remove(ghostObj);
            Destroy(ghostObj);
        }
    }

    // ==========================================
    // ⭐ [핵심 추가] 본체 파괴 시 잔상 동시 철거 로직
    // ==========================================
    private void OnDestroy()
    {
        // 진짜 검이 바닥에 꽂혀 Destroy() 되는 순간 이 함수가 자동으로 실행됩니다.
        // 명부에 적혀있던(아직 허공에 떠 있는) 모든 잔상을 즉시 삭제합니다!
        foreach (GameObject ghost in activeGhosts)
        {
            if (ghost != null)
                Destroy(ghost);
        }

        activeGhosts.Clear();
    }

    // ==========================================
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 1f, 0.5f);
        Matrix4x4 oldMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawCube(Vector3.zero, new Vector3(0.5f, 2.0f, 0f));
        Gizmos.matrix = oldMatrix;
    }
}
