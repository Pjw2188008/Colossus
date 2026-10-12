using UnityEngine;
using Photon.Pun;

public partial class PlayerController
{
    public void SetCheckpoint(Vector3 newPosition)
    {
        respawnPosition = new Vector3(newPosition.x, newPosition.y, 0f);
    }

    public void TeleportToSafePosition()
    {
        Checkpoint[] allCheckpoints = FindObjectsOfType<Checkpoint>();
        Vector3 targetPos = respawnPosition;
        float minDistance = Mathf.Infinity;
        foreach (Checkpoint cp in allCheckpoints)
        {
            float distance = Vector2.Distance(transform.position, cp.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                targetPos = cp.transform.position;
            }
        }

        respawnPosition = new Vector3(targetPos.x, targetPos.y, 0f);
        transform.position = respawnPosition;
        if (rb != null)
            rb.velocity = Vector2.zero;
        photonView.RPC(nameof(SyncTeleport), RpcTarget.All, respawnPosition);
    }

    [PunRPC]
    private void SyncTeleport(Vector3 targetPos)
    {
        // ⭐ 보스가 스크립트를 꺼버렸을 수 있으니 무조건 자기 자신을 켭니다!
        this.enabled = true;
        gameObject.SetActive(true);
        Time.timeScale = 1f;
        if (!isDead)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.enabled = true;
            if (anim == null)
                anim = GetComponent<Animator>();
            if (anim != null)
                anim.enabled = true;
        }

        Vector3 fixedPos = new Vector3(targetPos.x, targetPos.y, transform.position.z);
        transform.position = fixedPos;
        if (photonView.IsMine && vcam != null && !isDead)
        {
            vcam.Follow = transform;
            vcam.OnTargetObjectWarped(transform, fixedPos - transform.position);
        }

        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            if (photonView.IsMine && !isDead)
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.simulated = true;
                rb.WakeUp();
            }
            else if (!photonView.IsMine || isDead)
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
            }
        }

        if (isAnchored)
            ReleaseAnchor();
        if (photonView.IsMine)
        {
            ResetActionStates();
        }
    }
}
