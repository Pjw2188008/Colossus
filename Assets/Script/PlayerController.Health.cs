using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class PlayerController
{
    public void TakeDamage(int damage)
    {
        photonView.RPC(nameof(RPC_ApplyDamage), RpcTarget.All, damage);
    }

    [PunRPC]
    public void RPC_ApplyDamage(int damage)
    {
        if (isDead || isInvincible || isHitCooldown)
            return;
        currentHealth -= damage;
        UpdateHealthUI();
        Debug.Log($"🩸 [{playerNameText.text}] 피격! 받은 데미지: {damage} | 남은 체력: {currentHealth} / {maxHealth}");
        StartCoroutine(PlayerHitVisualRoutine());
        if (currentHealth <= 0)
        {
            if (photonView.IsMine)
            {
                Debug.Log("💀 [플레이어 사망] 관전 모드로 전환합니다.");
                Die();
            }
        }
        else
        {
            StartCoroutine(HitCooldownRoutine());
        }
    }

    [PunRPC]
    public void RPC_PlayerTakeDamage(int damage)
    {
        RPC_ApplyDamage(damage);
    }

    private IEnumerator HitCooldownRoutine()
    {
        isHitCooldown = true;
        yield return new WaitForSeconds(hitCooldownTime);
        isHitCooldown = false;
    }

    private IEnumerator PlayerHitVisualRoutine()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Color origColor = sr.color;
            sr.color = new Color(1f, 0.5f, 0.5f, 0.5f);
            yield return new WaitForSeconds(0.2f);
            sr.color = origColor;
        }
    }

    [PunRPC]
    private void SyncIsDead(bool deadState)
    {
        isDead = deadState;
    }

    private void Die()
    {
        isDead = true;
        photonView.RPC(nameof(SyncIsDead), RpcTarget.Others, true);
        photonView.RPC(nameof(RPC_SetSpectatorMode), RpcTarget.All, true);
        if (followCameraCoroutine != null)
            StopCoroutine(followCameraCoroutine);
        followCameraCoroutine = StartCoroutine(FollowSurvivorRoutine());
        BossPhaseManager bossManager = FindObjectOfType<BossPhaseManager>();
        if (bossManager != null)
        {
            bossManager.photonView.RPC("RPC_ReportPlayerDeath", RpcTarget.All, photonView.ViewID);
        }
    }

    [PunRPC]
    public void RPC_SetSpectatorMode(bool isSpectator)
    {
        if (playerCollider != null)
            playerCollider.enabled = !isSpectator;
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.enabled = !isSpectator;
        if (auraSprite != null)
            auraSprite.enabled = !isSpectator;
        if (auraLight != null)
            auraLight.enabled = !isSpectator;
        if (playerNameText != null)
            playerNameText.enabled = !isSpectator;
        if (hpSlider != null)
            hpSlider.gameObject.SetActive(!isSpectator);
        if (rb != null)
        {
            rb.simulated = !isSpectator;
            if (isSpectator)
                rb.velocity = Vector2.zero;
        }
    }

    private IEnumerator FollowSurvivorRoutine()
    {
        yield return new WaitForSeconds(1.0f);
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (var p in allPlayers)
        {
            if (!p.photonView.IsMine && !p.isDead)
            {
                if (vcam != null)
                {
                    vcam.Follow = p.transform;
                    Debug.Log($"🎥 {p.playerNameText.text}를 관전합니다!");
                }

                break;
            }
        }
    }

    public void ReviveAndTeleport()
    {
        if (followCameraCoroutine != null)
            StopCoroutine(followCameraCoroutine);
        photonView.RPC(nameof(RPC_GlobalRevive), RpcTarget.All);
        TeleportToSafePosition();
    }

    // ⭐ 이 함수를 통째로 추가해 주세요! (QTE 성공 시 굳음 완벽 해제용)
    public void ResetActionStates()
    {
        isDashing = false;
        isAttacking = false;
        isLunging = false;
        isIaijutsu = false;
        isBursting = false;
        isHovering = false;
        isDoubleJumpingAction = false;
        isAnchored = false;
        isHitCooldown = false;
        isESkillUsed = false;
        isQSkillUsed = false;
    }

    [PunRPC]
    public void RPC_GlobalRevive()
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController p in allPlayers)
        {
            p.enabled = true;
            p.isDead = false;
            p.currentHealth = p.maxHealth;
            p.RPC_SetSpectatorMode(false);
            p.UpdateHealthUI();
            if (p.followCameraCoroutine != null)
                p.StopCoroutine(p.followCameraCoroutine);
            if (p.photonView.IsMine)
            {
                if (p.vcam != null)
                    p.vcam.Follow = p.transform;
                if (p.rb != null)
                {
                    p.rb.bodyType = RigidbodyType2D.Dynamic;
                    p.rb.simulated = true;
                    p.rb.WakeUp();
                }

                // 모든 굳음 플래그를 깔끔하게 리셋
                p.ResetActionStates();
            }
        }
    }
}
