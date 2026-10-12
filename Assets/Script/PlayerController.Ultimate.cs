using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class PlayerController
{
    private void TrySummonUltimate()
    {
        isUltimateSummoned = true;
        photonView.RPC(nameof(SyncSummonUltimate), RpcTarget.All);
    }

    [PunRPC]
    private void SyncSummonUltimate()
    {
        StartCoroutine(SummonSwordsRoutine());
    }

    private IEnumerator SummonSwordsRoutine()
    {
        summonedSwords.Clear();
        if (ultimateSwordPrefab != null)
        {
            GameObject sword = Instantiate(ultimateSwordPrefab, transform.position, Quaternion.identity);
            LightSword ls = sword.GetComponent<LightSword>();
            if (ls != null)
            {
                Transform spawnPoint = transform;
                if (swordSpawnPoints != null && swordSpawnPoints.Length > 0 && swordSpawnPoints[0] != null)
                {
                    spawnPoint = swordSpawnPoints[0];
                }

                ls.Setup(this, spawnPoint, photonView.IsMine);
            }

            summonedSwords.Add(sword);
        }

        yield return null;
    }

    private void TryShootUltimate()
    {
        isUltimateSummoned = false;
        StartCoroutine(UltimateCooldownRoutine());
        Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0f;
        photonView.RPC(nameof(SyncShootUltimate), RpcTarget.All, mousePos);
    }

    [PunRPC]
    private void SyncShootUltimate(Vector3 targetPos)
    {
        Vector3 spawnPos = transform.position;
        Transform baseSpawnPoint = transform;
        if (summonedSwords.Count > 0 && summonedSwords[0] != null)
        {
            spawnPos = summonedSwords[0].transform.position;
            if (swordSpawnPoints != null && swordSpawnPoints.Length > 0 && swordSpawnPoints[0] != null)
            {
                baseSpawnPoint = swordSpawnPoints[0];
            }

            LightSword firstSword = summonedSwords[0].GetComponent<LightSword>();
            if (firstSword != null)
            {
                firstSword.StartCoroutine(firstSword.ShootRoutine(targetPos, 0f));
            }
        }

        for (int i = 1; i < ultimateSwordCount; i++)
        {
            if (ultimateSwordPrefab != null)
            {
                GameObject extraSword = Instantiate(ultimateSwordPrefab, spawnPos, Quaternion.identity);
                LightSword ls = extraSword.GetComponent<LightSword>();
                if (ls != null)
                {
                    ls.Setup(this, baseSpawnPoint, photonView.IsMine);
                    ls.StartCoroutine(ls.ShootRoutine(targetPos, i * 0.08f));
                }
            }
        }

        summonedSwords.Clear();
    }

    private IEnumerator UltimateCooldownRoutine()
    {
        canUltimate = false;
        TrackHudCooldown(HudSkill.Ultimate, ultimateCooldown);
        yield return new WaitForSeconds(ultimateCooldown);
        canUltimate = true;
    }
}
