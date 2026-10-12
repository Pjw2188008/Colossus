using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class PlayerController
{
    private IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;
        rb.gravityScale = 0f;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, true);
        SetIgnoreEnemyLayer(true);
        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * dashPower, 0f);
        photonView.RPC(nameof(SyncDashVisual), RpcTarget.All);
        yield return new WaitForSeconds(dashTime);
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        SetIgnoreEnemyLayer(false);
        rb.gravityScale = originalGravity;
        isDashing = false;
        StartCoroutine(DashCooldownRoutine());
    }

    [PunRPC]
    private void SyncDashVisual()
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
        {
            anim.SetTrigger("doDash");
        }

        StartCoroutine(DashAfterImageRoutine());
    }

    private IEnumerator DashAfterImageRoutine()
    {
        float dashTimer = dashTime;
        SpriteRenderer mySr = GetComponent<SpriteRenderer>();
        while (dashTimer > 0)
        {
            if (afterImagePrefab != null && mySr != null)
            {
                GameObject ghost = Instantiate(afterImagePrefab);
                DashAfterImage ghostScript = ghost.GetComponent<DashAfterImage>();
                if (ghostScript != null)
                {
                    ghostScript.SetAfterImage(mySr.sprite, transform.position, transform.localScale);
                }
            }

            dashTimer -= afterImageInterval;
            yield return new WaitForSeconds(afterImageInterval);
        }
    }

    private void CancelDash()
    {
        if (dashCoroutine != null)
            StopCoroutine(dashCoroutine);
        isDashing = false;
        rb.gravityScale = originalGravity;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        SetIgnoreEnemyLayer(false);
        StartCoroutine(DashCooldownRoutine());
    }

    private IEnumerator DashCooldownRoutine()
    {
        TrackHudCooldown(HudSkill.Dash, dashCooldown);
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }
}
