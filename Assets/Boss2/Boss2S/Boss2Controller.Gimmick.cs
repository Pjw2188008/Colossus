using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public partial class Boss2Controller
{
    private void EnterWaitPhase2()
    {
        isWaitingForPhase2 = true;
        StopAllCoroutines();
        isLaserBarraging = false;
        isBinded = false;
        if (sr != null)
            sr.color = bossBaseColor;
        if (anim != null)
            anim.SetBool("isMoving", false);
        if (PhotonNetwork.IsMasterClient)
            CheckBothBossesReadyForPhase2();
    }

    public void CheckBothBossesReadyForPhase2()
    {
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        bool allReady = true;
        foreach (Boss2Controller boss in allBosses)
        {
            if (boss.gameObject.activeInHierarchy && !boss.isDead)
            {
                if (!boss.isWaitingForPhase2 && !boss.isPhase2Started)
                {
                    allReady = false;
                    break;
                }
            }
        }

        if (allReady)
        {
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                    boss.photonView.RPC("RPC_StartGimmickPrep", RpcTarget.All);
            }
        }
    }

    [PunRPC]
    private void RPC_StartGimmickPrep()
    {
        if (!gameObject.activeInHierarchy)
            return;
        isWaitingForPhase2 = false;
        isGimmickRunning = true;
        isPhase2SwordTracking = false;
        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetTrigger("doGimmickPrep");
        }

        if (PhotonNetwork.IsMasterClient)
            StartCoroutine(GimmickRoutine());
    }

    private IEnumerator GimmickRoutine()
    {
        yield return new WaitForSeconds(gimmickPrepTime);
        Vector3 explosionPos = transform.position;
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            float centerX = (roomMinX.position.x + roomMaxX.position.x) / 2f;
            float centerY = (roomMinY.position.y + roomMaxY.position.y) / 2f;
            explosionPos = new Vector3(centerX, centerY, 0f);
        }

        explosionPos += gimmickAttackOffset;
        photonView.RPC(nameof(RPC_SpawnGimmickEffect), RpcTarget.All, explosionPos);
        yield return new WaitForSeconds(0.1f);
        if (PhotonNetwork.IsMasterClient)
        {
            Boss2Controller[] allAliveBosses = FindObjectsOfType<Boss2Controller>();
            List<Boss2Controller> validBosses = new List<Boss2Controller>();
            foreach (var b in allAliveBosses)
                if (b.gameObject.activeInHierarchy && !b.isDead)
                    validBosses.Add(b);
            if (validBosses.Count > 0 && validBosses[0] == this)
            {
                bool allRoomsSuccess = true;
                foreach (Boss2Controller boss in validBosses)
                {
                    if (!boss.IsCrossRoomGimmickSuccess())
                    {
                        allRoomsSuccess = false;
                        break;
                    }
                }

                if (allRoomsSuccess)
                {
                    foreach (Boss2Controller boss in validBosses)
                        boss.photonView.RPC("RPC_StartPhase2", RpcTarget.All);
                }
                else
                {
                    foreach (Boss2Controller boss in validBosses)
                        boss.photonView.RPC("RPC_ResetToPhase1", RpcTarget.All);
                }
            }
        }
    }

    [PunRPC]
    private void RPC_SpawnGimmickEffect(Vector3 pos)
    {
        if (gimmickAttackEffectPrefab != null)
        {
            GameObject effect = Instantiate(gimmickAttackEffectPrefab, pos, Quaternion.identity);
            Destroy(effect, 3f);
        }
    }

    public bool IsCrossRoomGimmickSuccess()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        bool isGuestInRoom = false;
        bool isMyRoom1P = gameObject.name.Contains("Room1");
        foreach (GameObject p in players)
        {
            Vector3 pPos = p.transform.position;
            bool isInside = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;
            if (isInside)
            {
                PlayerController pc = p.GetComponent<PlayerController>();
                if (pc != null)
                {
                    bool isPlayer1 = pc.photonView.Owner.IsMasterClient;
                    if (isMyRoom1P && !isPlayer1)
                        isGuestInRoom = true;
                    else if (!isMyRoom1P && isPlayer1)
                        isGuestInRoom = true;
                }
            }
        }

        return isGuestInRoom;
    }

    [PunRPC]
    private void RPC_BroadcastGimmickResult(bool success)
    {
    }

    [PunRPC]
    private void RPC_StartPhase2()
    {
        if (!gameObject.activeInHierarchy)
            return;
        activeLasers.Clear();
        StartCoroutine(Phase2DelayRoutine());
    }

    private IEnumerator Phase2DelayRoutine()
    {
        isGimmickRunning = false;
        isPhase2Started = true;
        isGroggy = true;
        if (anim != null)
            anim.SetBool("isMoving", false);
        if (gameObject.name.Contains("Room1"))
            TeleportPlayerToMyRoom(true);
        else
            TeleportPlayerToMyRoom(false);
        yield return new WaitForSeconds(postGimmickDelay);
        isGroggy = false;
        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;
    }

    private void TeleportPlayerToMyRoom(bool isMasterClientPlayer)
    {
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null)
            return;
        float centerX = (roomMinX.position.x + roomMaxX.position.x) / 2f;
        float centerY = (roomMinY.position.y + roomMaxY.position.y) / 2f;
        Vector3 centerPos = new Vector3(centerX, centerY, 0f);
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PhotonView pv = p.GetComponent<PhotonView>();
            if (pv != null && pv.Owner.IsMasterClient == isMasterClientPlayer)
            {
                if (pv.IsMine)
                    p.transform.position = centerPos;
            }
        }
    }
}
