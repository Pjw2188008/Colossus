using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class PlayerController
{
    private void TryIaijutsu()
    {
        if (isAttacking)
            CancelAttack();
        StartCoroutine(IaijutsuCooldownRoutine());
        StartCoroutine(IaijutsuRoutine());
    }

    private IEnumerator IaijutsuCooldownRoutine()
    {
        canIaijutsu = false;
        TrackHudCooldown(HudSkill.Iaijutsu, iaijutsuCooldown);
        yield return new WaitForSeconds(iaijutsuCooldown);
        canIaijutsu = true;
    }

    private IEnumerator IaijutsuRoutine()
    {
        isIaijutsu = true;
        isInvincible = true;
        rb.velocity = Vector2.zero;
        photonView.RPC(nameof(SyncIaijutsuPrep), RpcTarget.All);
        yield return null;
        if (anim == null)
            anim = GetComponent<Animator>();
        float actualPrepTime = (anim != null) ? anim.GetCurrentAnimatorStateInfo(0).length : 0.3f;
        yield return new WaitForSeconds(actualPrepTime);
        photonView.RPC(nameof(SyncPlayerVisibility), RpcTarget.All, false);
        rb.gravityScale = 0f;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, true);
        SetIgnoreEnemyLayer(true);
        float direction = isFacingRight ? 1f : -1f;
        Vector3 startPos = transform.position;
        Vector3 expectedEndPos = startPos + new Vector3(direction * iaijutsuDashPower * iaijutsuDuration, 0f, 0f);
        Vector3 midPoint = (startPos + expectedEndPos) / 2f + new Vector3(0f, iaijutsuYOffset, 0f);
        float angle = isFacingRight ? 0f : 180f;
        photonView.RPC(nameof(SyncIaijutsuSlashVFX), RpcTarget.All, midPoint, angle, iaijutsuDuration);
        rb.velocity = new Vector2(direction * iaijutsuDashPower, 0f);
        yield return new WaitForSeconds(iaijutsuDuration);
        rb.velocity = Vector2.zero;
        rb.gravityScale = originalGravity;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        SetIgnoreEnemyLayer(false);
        photonView.RPC(nameof(SyncPlayerVisibility), RpcTarget.All, true);
        photonView.RPC(nameof(SyncIaijutsuEnd), RpcTarget.All);
        isIaijutsu = false;
        isInvincible = false;
        Vector3 endPos = transform.position;
        Vector2 boxCenter = (startPos + endPos) / 2f;
        Vector2 boxSize = new Vector2(Mathf.Abs(endPos.x - startPos.x) + iaijutsuExtraWidth, iaijutsuHitboxHeight);
        Collider2D[] hitEnemies = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f, enemyLayer);
        if (hitEnemies.Length > 0 && impulseSource != null)
        {
            impulseSource.GenerateImpulse(new Vector3(direction * finishHitShakeForce, 0f, 0f));
            photonView.RPC(nameof(SyncPlayHitSound), RpcTarget.All); // 타격음 재생
        }

        foreach (Collider2D enemy in hitEnemies)
        {
            ApplyAttackDamage(enemy, iaijutsuDamage, iaijutsuDamage, iaijutsuDamage);
        }
    }

    [PunRPC]
    private void SyncPlayerVisibility(bool isVisible)
    {
        if (!isDead)
        {
            SpriteRenderer mySr = GetComponent<SpriteRenderer>();
            if (mySr != null)
                mySr.enabled = isVisible;
            if (auraSprite != null)
                auraSprite.enabled = isVisible;
            if (playerNameText != null)
                playerNameText.enabled = isVisible;
            if (hpSlider != null)
                hpSlider.gameObject.SetActive(isVisible);
        }
    }

    [PunRPC]
    private void SyncIaijutsuSlashVFX(Vector3 midPoint, float zRotation, float duration)
    {
        if (iaijutsuEffectPrefab != null)
        {
            GameObject fx = Instantiate(iaijutsuEffectPrefab, midPoint, Quaternion.identity);
            fx.transform.rotation = Quaternion.Euler(0, 0, zRotation);
            Destroy(fx, duration);
        }
    }

    [PunRPC]
    private void SyncIaijutsuPrep()
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doIaijutsuPrep");
    }

    [PunRPC]
    private void SyncIaijutsuEnd()
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doIaijutsuEnd");
    }
}
