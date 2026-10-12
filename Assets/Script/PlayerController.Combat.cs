using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public partial class PlayerController
{
    public void FinishAttack()
    {
        isAttacking = false;
        isLunging = false;
    }

    public void TriggerAttack()
    {
        if (!photonView.IsMine)
            return;
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Collider2D[] hitEnemies = Physics2D.OverlapBoxAll(boxCenter, attackBoxSize, 0f, enemyLayer);
        if (hitEnemies.Length > 0)
        {
            // ⭐ 타격 시 사운드 네트워크 재생 (나와 상대방 화면 모두에 들림)
            photonView.RPC(nameof(SyncPlayHitSound), RpcTarget.All);
            if (impulseSource != null)
            {
                float direction = isFacingRight ? 1f : -1f;
                impulseSource.GenerateImpulse(new Vector3(direction * hitShakeForce, 0f, 0f));
            }

            HashSet<GameObject> alreadyHitEnemies = new HashSet<GameObject>();
            foreach (Collider2D enemy in hitEnemies)
            {
                if (!alreadyHitEnemies.Contains(enemy.gameObject))
                {
                    ApplyAttackDamage(enemy, attackDamage, 10, 5);
                    alreadyHitEnemies.Add(enemy.gameObject);
                }
            }

            StartCoroutine(HitStopRoutine(0.08f));
        }
    }

    // 일반 공격의 수정/일반 몬스터 보정과 발도의 균일 피해량을 함께 처리합니다.
    // 여러 대상 컴포넌트가 붙은 경우에도 기존 순서대로 모두 타격합니다.
    private static void ApplyAttackDamage(Collider2D enemy, int damage, int crystalDamage, int monsterDamage)
    {
        PhaseCrystal crystal = enemy.GetComponent<PhaseCrystal>();
        if (crystal != null)
            crystal.TakeDamage(crystalDamage);
        DummyEnemy dummy = enemy.GetComponent<DummyEnemy>();
        if (dummy != null)
            dummy.TakeDamage(monsterDamage);
        SimpleMonster monster = enemy.GetComponent<SimpleMonster>();
        if (monster != null)
            monster.TakeDamage(monsterDamage);
        BossArmController arm = enemy.GetComponent<BossArmController>();
        if (arm != null)
            arm.TakeDamage(damage);
        BossBehavior boss = enemy.GetComponent<BossBehavior>();
        if (boss != null)
            boss.TakeDamage(damage);
        Boss2Controller boss2 = enemy.GetComponent<Boss2Controller>();
        if (boss2 != null)
            boss2.TakeDamage(damage);
        MinionController minion = enemy.GetComponent<MinionController>();
        if (minion != null)
            minion.TakeDamage(damage);
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
    }

    // ⭐ 타격음 재생 RPC 함수
    [PunRPC]
    private void SyncPlayHitSound()
    {
        if (audioSource != null && hitSoundClip != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f); // 약간씩 소리 높낮이를 다르게 해서 찰지게 만듦
            audioSource.PlayOneShot(hitSoundClip);
        }
    }

    private void HandleAttackInput()
    {
        isAttacking = true;
        nextAttackTime = Time.time + attackCooldown;
        rb.velocity = new Vector2(0f, rb.velocity.y);
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doAttack2");
        // ⭐ 허공에 휘두르는 소리 재생
        if (audioSource != null && attackSoundClip != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(attackSoundClip);
        }

        photonView.RPC(nameof(SyncAttackAnimation), RpcTarget.Others);
        if (impulseSource != null)
            impulseSource.GenerateImpulse(missShakeForce);
    }

    [PunRPC]
    private void SyncAttackAnimation()
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doAttack2");
        // ⭐ 허공에 휘두르는 소리 동기화 재생
        if (audioSource != null && attackSoundClip != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(attackSoundClip);
        }
    }

    private IEnumerator AttackLungeRoutine(float direction)
    {
        isLunging = true;
        float timer = 0f;
        while (timer < lungeDuration && isAttacking)
        {
            rb.velocity = new Vector2(direction * attackLungeForce, rb.velocity.y);
            timer += Time.deltaTime;
            yield return null;
        }

        isLunging = false;
    }

    private void CancelAttack()
    {
        isAttacking = false;
        isLunging = false;
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.ResetTrigger("doAttack2");
        photonView.RPC(nameof(SyncCancelAttackAnim), RpcTarget.Others);
    }

    [PunRPC]
    private void SyncCancelAttackAnim()
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.ResetTrigger("doAttack2");
    }
}
