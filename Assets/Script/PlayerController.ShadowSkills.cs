using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class PlayerController
{
    private void TryInvincibility()
    {
        string skillName = canUseEnergyBurst ? "빛의 보호막" : "그림자 잠행";
        Debug.Log($"🛡️ [무적기 발동] {skillName} 활성화! ({invincibleDuration}초)");
        StartCoroutine(InvincibleCooldownRoutine());
        StartCoroutine(InvincibleRoutine(invincibleDuration));
        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncInvincibleVisual), RpcTarget.Others, invincibleDuration);
    }

    private IEnumerator InvincibleCooldownRoutine()
    {
        canInvincible = false;
        TrackHudCooldown(HudSkill.Protection, invincibleCooldown);
        yield return new WaitForSeconds(invincibleCooldown);
        canInvincible = true;
    }

    [PunRPC]
    private void SyncInvincibleVisual(float duration)
    {
        StartCoroutine(InvincibleRoutine(duration));
    }

    private IEnumerator InvincibleRoutine(float duration)
    {
        isInvincible = true;
        if (currentInvincibleVFX != null)
            currentInvincibleVFX.SetActive(true);
        float origIntensity = auraLight != null ? auraLight.intensity : 0.6f;
        if (auraLight != null)
            auraLight.intensity = 2.0f;
        yield return new WaitForSeconds(duration);
        isInvincible = false;
        if (currentInvincibleVFX != null)
            currentInvincibleVFX.SetActive(false);
        if (auraLight != null)
            auraLight.intensity = origIntensity;
    }

    private void TryShadowSwap()
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        PlayerController lightPlayer = null;
        foreach (var p in allPlayers)
        {
            if (p.photonView.Owner != null && p.photonView.Owner.IsMasterClient)
            {
                lightPlayer = p;
                break;
            }
        }

        if (CanShadowSwapWith(lightPlayer))
        {
            StartCoroutine(SwapCooldownRoutine());
            photonView.RPC(nameof(SyncShadowSwapVisual), RpcTarget.All, photonView.ViewID, lightPlayer.photonView.ViewID);
            StartCoroutine(ExecuteSwapAfterDelay(0.4f, lightPlayer));
        }
    }

    private bool CanShadowSwapWith(PlayerController other)
    {
        return other != null && other != this &&
            isActiveAndEnabled && other.isActiveAndEnabled && !isDead && !other.isDead;
    }

    private IEnumerator SwapCooldownRoutine()
    {
        canSwap = false;
        TrackHudCooldown(HudSkill.Swap, swapCooldown);
        yield return new WaitForSeconds(swapCooldown);
        canSwap = true;
    }

    [PunRPC]
    private void SyncShadowSwapVisual(int darkPlayerID, int lightPlayerID)
    {
        PhotonView darkPV = PhotonView.Find(darkPlayerID);
        PhotonView lightPV = PhotonView.Find(lightPlayerID);
        if (darkPV != null)
        {
            PlayerController darkPc = darkPV.GetComponent<PlayerController>();
            if (darkPc != null)
                darkPc.PlayShadowSwapAnimation();
        }

        if (lightPV != null)
        {
            PlayerController lightPc = lightPV.GetComponent<PlayerController>();
            if (lightPc != null)
                lightPc.PlayShadowSwapAnimation();
        }
    }

    private void PlayShadowSwapAnimation()
    {
        // Teleport replaces the attack animation, so its FinishAttack event may never run.
        FinishAttack();
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
        {
            anim.ResetTrigger("doAttack2");
            anim.SetTrigger("doTeleport");
        }
    }

    private IEnumerator ExecuteSwapAfterDelay(float delay, PlayerController lightPlayer)
    {
        yield return new WaitForSeconds(delay);
        if (!CanShadowSwapWith(lightPlayer))
            yield break;
        photonView.RPC(nameof(SyncShadowSwap), RpcTarget.All, photonView.ViewID, lightPlayer.photonView.ViewID);
    }

    [PunRPC]
    private void SyncShadowSwap(int darkPlayerID, int lightPlayerID)
    {
        PhotonView darkPV = PhotonView.Find(darkPlayerID);
        PhotonView lightPV = PhotonView.Find(lightPlayerID);
        if (darkPV != null && lightPV != null)
        {
            PlayerController darkPc = darkPV.GetComponent<PlayerController>();
            PlayerController lightPc = lightPV.GetComponent<PlayerController>();
            if (darkPc == null || !darkPc.CanShadowSwapWith(lightPc))
                return;
            // Clear attacks started during the delay as well, before moving either player.
            darkPc.FinishAttack();
            lightPc.FinishAttack();
            // This RPC runs on every client; release locally before the next anchor update.
            if (darkPc.isAnchored)
                darkPc.SyncReleaseAnchor();
            if (lightPc.isAnchored)
                lightPc.SyncReleaseAnchor();
            Vector3 darkPos = darkPV.transform.position;
            Vector3 lightPos = lightPV.transform.position;
            darkPV.transform.position = lightPos;
            lightPV.transform.position = darkPos;
            if (darkPV.IsMine && darkPc.vcam != null)
                darkPc.vcam.OnTargetObjectWarped(darkPV.transform, lightPos - darkPos);
            if (lightPV.IsMine && lightPc.vcam != null)
                lightPc.vcam.OnTargetObjectWarped(lightPV.transform, darkPos - lightPos);
        }
    }

    private void TryShadowBind()
    {
        StartCoroutine(BindCooldownRoutine());
        photonView.RPC(nameof(SyncShadowBindVisual), RpcTarget.All, bindDuration);
        StartCoroutine(ExecuteBindAfterCast(bindCastDelay));
    }

    private IEnumerator ExecuteBindAfterCast(float delay)
    {
        yield return new WaitForSeconds(delay);
        float direction = isFacingRight ? 1f : -1f;
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(bindOffset.x * direction, bindOffset.y);
        Collider2D[] hitObjects = Physics2D.OverlapBoxAll(boxCenter, bindBoxSize, 0f, bindableLayer);
        foreach (Collider2D hit in hitObjects)
        {
            PhotonView objPV = hit.GetComponent<PhotonView>();
            if (objPV != null)
            {
                photonView.RPC(nameof(SyncShadowBind), RpcTarget.All, objPV.ViewID, bindDuration, hit.transform.position);
            }
        }
    }

    private IEnumerator BindCooldownRoutine()
    {
        canBind = false;
        TrackHudCooldown(HudSkill.Bind, bindCooldown);
        yield return new WaitForSeconds(bindCooldown);
        canBind = true;
    }

    [PunRPC]
    private void SyncShadowBindVisual(float duration)
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doBindCast");
        StartCoroutine(ShadowBindVisualRoutine(duration));
    }

    private IEnumerator ShadowBindVisualRoutine(float duration)
    {
        float origLightRadius = auraLight != null ? auraLight.pointLightOuterRadius : 3.5f;
        float origLightInt = auraLight != null ? auraLight.intensity : 0.6f;
        Vector3 origSpriteScale = auraSprite != null ? auraSprite.transform.localScale : new Vector3(2.5f, 2.5f, 1f);
        float burstRadius = flashRadius * 1.5f;
        if (auraLight != null)
        {
            auraLight.pointLightOuterRadius = burstRadius;
            auraLight.intensity = flashIntensity * 1.5f;
        }

        if (auraSprite != null)
        {
            auraSprite.transform.localScale = new Vector3(burstRadius, burstRadius, 1f);
            auraSprite.color = new Color(0.1f, 0f, 0.2f, 0.95f);
        }

        yield return new WaitForSeconds(duration);
        if (auraLight != null)
        {
            auraLight.pointLightOuterRadius = origLightRadius;
            auraLight.intensity = origLightInt;
        }

        if (auraSprite != null)
        {
            auraSprite.transform.localScale = origSpriteScale;
            auraSprite.color = new Color(0.6f, 0.1f, 1f, 0.6f);
        }
    }

    [PunRPC]
    private void SyncShadowBind(int targetViewID, float duration, Vector3 exactPos)
    {
        PhotonView targetPV = PhotonView.Find(targetViewID);
        if (targetPV != null)
        {
            PhaseCrystal crystal = targetPV.GetComponent<PhaseCrystal>();
            if (crystal != null)
                crystal.ApplyBind(duration, exactPos);
            DummyEnemy dummy = targetPV.GetComponent<DummyEnemy>();
            if (dummy != null)
                dummy.ApplyBind(duration, exactPos);
            SimpleMonster simpleMonster = targetPV.GetComponent<SimpleMonster>();
            if (simpleMonster != null)
                simpleMonster.ApplyBind(duration, exactPos);
            BindableObject bindable = targetPV.GetComponent<BindableObject>();
            if (bindable != null)
                bindable.ApplyBind(duration, exactPos);
            BossArmController arm = targetPV.GetComponent<BossArmController>();
            if (arm != null)
            {
                BossPatternManager bm = FindObjectOfType<BossPatternManager>();
                if (bm != null)
                {
                    bool isLeft = targetPV.gameObject.name.Contains("Left");
                    bm.BindBossArm(isLeft, duration);
                }
            }

            BossBehavior boss = targetPV.GetComponent<BossBehavior>();
            if (boss != null)
                boss.ApplyBind(duration, exactPos);
            Boss2Controller boss2 = targetPV.GetComponent<Boss2Controller>();
            if (boss2 != null)
                boss2.ApplyBind(duration, exactPos);
        }
    }

    private void TryEnergyBurst()
    {
        if (isAttacking)
            CancelAttack();
        StartCoroutine(EnergyBurstRoutine());
    }

    private IEnumerator EnergyBurstRoutine()
    {
        canBurst = false;
        isBursting = true;
        rb.velocity = Vector2.zero;
        photonView.RPC(nameof(SyncBurstVisual), RpcTarget.All, burstDuration);
        yield return new WaitForSeconds(burstChargeTime);
        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
        Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, anchorLayer);
        foreach (Collider2D hit in hitAnchors)
        {
            MovingAnchor anchor = hit.GetComponent<MovingAnchor>();
            if (anchor != null && anchor.photonView != null)
                anchor.photonView.RPC("ActivateAnchor", RpcTarget.All);
        }

        Collider2D[] hitGhosts = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, ghostLayer);
        foreach (Collider2D hit in hitGhosts)
        {
            GhostPlatform ghost = hit.GetComponent<GhostPlatform>();
            if (ghost != null && ghost.photonView != null)
                ghost.photonView.RPC("ActivatePlatform", RpcTarget.All);
        }

        Collider2D[] hitFogs = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, fogLayer);
        foreach (Collider2D hit in hitFogs)
        {
            BlackFog fog = hit.GetComponent<BlackFog>();
            if (fog != null && fog.photonView != null)
                fog.photonView.RPC("ClearFog", RpcTarget.All);
        }

        Boss2Controller myBoss = null;
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller boss in allBosses)
        {
            if (photonView.Owner.IsMasterClient && boss.gameObject.name.Contains("Room1"))
                myBoss = boss;
            else if (!photonView.Owner.IsMasterClient && boss.gameObject.name.Contains("Room2"))
                myBoss = boss;
        }

        if (myBoss != null)
        {
            myBoss.ClearDotAreaBySkill(boxCenter, flashRadius);
        }

        yield return new WaitForSeconds(burstRecoveryTime);
        isBursting = false;
        TrackHudCooldown(HudSkill.Burst, burstCooldown);
        yield return new WaitForSeconds(burstCooldown);
        canBurst = true;
    }

    [PunRPC]
    private void SyncBurstVisual(float duration)
    {
        StartCoroutine(BurstVisualCoroutine(duration));
    }

    private IEnumerator BurstVisualCoroutine(float duration)
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doEnergyBurst");
        yield return new WaitForSeconds(burstChargeTime);
        if (burstLight != null)
        {
            burstLight.intensity = flashIntensity;
            burstLight.pointLightOuterRadius = flashRadius;
        }

        yield return new WaitForSeconds(duration);
        if (burstLight != null)
            burstLight.intensity = 0f;
    }
}
