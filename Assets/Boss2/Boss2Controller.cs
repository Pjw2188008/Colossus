using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    [Header("보스 이동 설정")]
    public float moveSpeed = 3f;
    public float attackRange = 2f;

    [Header("근접 공격 설정 (베기/찍기)")]
    public float attackCooldown = 3.0f;
    private float lastAttackTime = 0f;

    [Header("1. 가로베기(Slash) 설정")]
    public int slashDamage = 20;
    public Vector2 slashHitSize = new Vector2(3f, 1f);
    public Vector2 slashHitOffset = new Vector2(1.5f, 0.5f);

    [Header("2. 내려찍기(Slam) 설정")]
    public int slamDamage = 35;
    public Vector2 slamHitSize = new Vector2(1.5f, 3f);
    public Vector2 slamHitOffset = new Vector2(1.0f, 0f);

    [Header("3. 파동 내려찍기(Wave Slam) 설정 (독립 쿨타임)")]
    public float waveCooldown = 8.0f;
    public int waveDamage = 25;
    public float shockwaveSpeed = 7f;
    public GameObject shockwavePrefab;
    public float waveSpawnYOffset = -1.0f;
    private float lastWaveTime = 0f;

    [Header("4. 레이저 폭격(Barrage) 설정 (독립 쿨타임)")]
    public int laserDamage = 30;
    public float laserBarrageCooldown = 12.0f;
    public float laserBarrageDuration = 5.0f;
    public float laserSpawnInterval = 0.5f;
    public int lasersPerSpawn = 1;
    public float laserWarningTime = 1.0f;

    [Header("레이저 시각 효과 (VFX)")]
    public GameObject laserWarningPrefab;
    public GameObject laserFirePrefab;

    [Header("피격 판정 레이어")]
    public LayerMask playerLayer;

    [Header("방 범위 설정")]
    public Transform roomMinX;
    public Transform roomMaxX;
    public Transform roomMinY;
    public Transform roomMaxY;

    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;

    private float lastLaserBarrageTime = 0f;
    private bool isLaserBarraging = false;

    private float autoLaserBaseLength = 1f;
    private float autoLaserThickness = 1f;

    // ⭐ [핵심 추가] 현재 진행 중인 패턴의 '진짜 타겟' 번호를 기억합니다.
    private int currentTargetId = -1;

    public class LaserGizmoData
    {
        public Vector3 pos;
        public float angle;
        public float length;
        public bool isFiring;
    }
    private List<LaserGizmoData> activeLasers = new List<LaserGizmoData>();

    void Awake()
    {
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        if (laserFirePrefab != null)
        {
            SpriteRenderer prefabSr = laserFirePrefab.GetComponent<SpriteRenderer>();
            if (prefabSr != null)
            {
                autoLaserBaseLength = prefabSr.bounds.size.x;
                autoLaserThickness = prefabSr.bounds.size.y;
                if (autoLaserBaseLength <= 0f) autoLaserBaseLength = 1f;
            }
        }
    }

    void Update()
    {
        if (!PhotonNetwork.IsMasterClient) return;

        FindTargetInMyRoom();

        if (Time.time >= lastLaserBarrageTime + laserBarrageCooldown && !isLaserBarraging)
        {
            StartCoroutine(LaserBarrageMasterRoutine());
        }

        if (Time.time >= lastWaveTime + waveCooldown)
        {
            lastWaveTime = Time.time;
            lastAttackTime = Time.time;

            if (anim != null) anim.SetBool("isMoving", false);

            int realTargetId = GetRandomTargetActorNumber();
            photonView.RPC("RPC_TriggerWaveSlam", RpcTarget.All, realTargetId);
            return;
        }

        if (targetPlayer != null)
        {
            float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);

            if (horizontalDistance <= attackRange && Time.time >= lastAttackTime + attackCooldown)
            {
                ExecuteRandomAttack();
            }
            else if (horizontalDistance > attackRange)
            {
                Vector2 groundTargetPos = new Vector2(targetPlayer.position.x, transform.position.y);
                Vector2 nextPos = Vector2.MoveTowards(transform.position, groundTargetPos, moveSpeed * Time.deltaTime);

                if (roomMinX != null && roomMaxX != null) nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
                if (roomMinY != null && roomMaxY != null) nextPos.y = Mathf.Clamp(nextPos.y, roomMinY.position.y, roomMaxY.position.y);

                if (nextPos.x < transform.position.x) isFacingLeft = false;
                else if (nextPos.x > transform.position.x) isFacingLeft = true;

                sr.flipX = isFacingLeft;
                transform.position = nextPos;

                if (anim != null) anim.SetBool("isMoving", true);
            }
            else
            {
                if (targetPlayer.position.x < transform.position.x) isFacingLeft = false;
                else if (targetPlayer.position.x > transform.position.x) isFacingLeft = true;

                sr.flipX = isFacingLeft;
                if (anim != null) anim.SetBool("isMoving", false);
            }
        }
        else
        {
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    int GetRandomTargetActorNumber()
    {
        int targetId = PhotonNetwork.LocalPlayer.ActorNumber;
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        List<int> playersInRoom = new List<int>();

        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            foreach (GameObject p in players)
            {
                Vector3 pPos = p.transform.position;
                if (pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x &&
                    pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y)
                {
                    PhotonView pView = p.GetComponent<PhotonView>();
                    if (pView != null) playersInRoom.Add(pView.Owner.ActorNumber);
                }
            }
        }

        if (playersInRoom.Count > 0)
        {
            targetId = playersInRoom[Random.Range(0, playersInRoom.Count)];
        }
        return targetId;
    }

    void ExecuteRandomAttack()
    {
        lastAttackTime = Time.time;
        if (anim != null) anim.SetBool("isMoving", false);

        int randomPattern = Random.Range(0, 2);
        int realTargetId = GetRandomTargetActorNumber();

        if (randomPattern == 0) photonView.RPC("RPC_TriggerSlash", RpcTarget.All, realTargetId);
        else photonView.RPC("RPC_TriggerSlam", RpcTarget.All, realTargetId);
    }

    [PunRPC]
    void RPC_TriggerSlash(int realTargetId)
    {
        if (anim == null) return;
        currentTargetId = realTargetId; // ⭐ 받은 타겟 번호 저장
        if (PhotonNetwork.LocalPlayer.ActorNumber == realTargetId) anim.SetTrigger("doSlash");
        else anim.SetTrigger("doFakeSlash");
    }

    [PunRPC]
    void RPC_TriggerSlam(int realTargetId)
    {
        if (anim == null) return;
        currentTargetId = realTargetId; // ⭐ 받은 타겟 번호 저장
        if (PhotonNetwork.LocalPlayer.ActorNumber == realTargetId) anim.SetTrigger("doSlam");
        else anim.SetTrigger("doFakeSlam");
    }

    [PunRPC]
    void RPC_TriggerWaveSlam(int realTargetId)
    {
        if (anim == null) return;
        currentTargetId = realTargetId; // ⭐ 받은 타겟 번호 저장
        if (PhotonNetwork.LocalPlayer.ActorNumber == realTargetId) anim.SetTrigger("doWaveSlam");
        else anim.SetTrigger("doFakeWaveSlam");
    }

    public void SpawnShockwave()
    {
        if (shockwavePrefab == null) return;
        Vector3 spawnPos = transform.position + new Vector3(0f, waveSpawnYOffset, 0f);

        // ⭐ 파동을 소환할 때, 내 클라이언트가 '진짜 타겟'인지 아닌지 판별해서 스크립트에 넘겨줍니다!
        bool isRealTarget = (PhotonNetwork.LocalPlayer.ActorNumber == currentTargetId);

        GameObject waveRight = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        BossShockwave scriptRight = waveRight.GetComponent<BossShockwave>();
        if (scriptRight != null) scriptRight.Setup(1f, waveDamage, shockwaveSpeed, playerLayer, isRealTarget);

        GameObject waveLeft = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        BossShockwave scriptLeft = waveLeft.GetComponent<BossShockwave>();
        if (scriptLeft != null) scriptLeft.Setup(-1f, waveDamage, shockwaveSpeed, playerLayer, isRealTarget);
    }

    // ==========================================
    // ⭐ [수정됨] 데미지 판정 권한 교체 (방장 -> 진짜 타겟 당사자)
    // ==========================================
    public void CheckHit()
    {
        // 방장 여부가 아니라, '내가 현재 타겟인가?'로 판정합니다.
        if (PhotonNetwork.LocalPlayer.ActorNumber != currentTargetId) return;

        float direction = isFacingLeft ? 1f : -1f;
        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slashHitOffset.y);
        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(finalHitPos, slashHitSize, 0f, playerLayer);
        foreach (Collider2D player in hitPlayers)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.TakeDamage(slashDamage);
        }
    }

    public void CheckSlamHit()
    {
        // 방장 여부가 아니라, '내가 현재 타겟인가?'로 판정합니다.
        if (PhotonNetwork.LocalPlayer.ActorNumber != currentTargetId) return;

        float direction = isFacingLeft ? 1f : -1f;
        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(slamHitOffset.x * direction, slamHitOffset.y);
        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(finalHitPos, slamHitSize, 0f, playerLayer);
        foreach (Collider2D player in hitPlayers)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.TakeDamage(slamDamage);
        }
    }
    // ==========================================

    IEnumerator LaserBarrageMasterRoutine()
    {
        isLaserBarraging = true;
        lastLaserBarrageTime = Time.time;
        float timer = 0f;

        while (timer < laserBarrageDuration)
        {
            for (int i = 0; i < lasersPerSpawn; i++)
            {
                float angle = Random.Range(0f, 360f);
                float rx = transform.position.x;
                float ry = transform.position.y;

                if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                {
                    float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);

                    float minSafeX = roomMinX.position.x;
                    float maxSafeX = roomMaxX.position.x;
                    if (dirX > 0) maxSafeX -= dirX * autoLaserBaseLength;
                    else minSafeX -= dirX * autoLaserBaseLength;

                    float minSafeY = roomMinY.position.y;
                    float maxSafeY = roomMaxY.position.y;
                    if (dirY > 0) maxSafeY -= dirY * autoLaserBaseLength;
                    else minSafeY -= dirY * autoLaserBaseLength;

                    if (minSafeX > maxSafeX) { float mid = (minSafeX + maxSafeX) / 2f; minSafeX = mid; maxSafeX = mid; }
                    if (minSafeY > maxSafeY) { float mid = (minSafeY + maxSafeY) / 2f; minSafeY = mid; maxSafeY = mid; }

                    rx = Random.Range(minSafeX, maxSafeX);
                    ry = Random.Range(minSafeY, maxSafeY);
                }

                Vector3 spawnPos = new Vector3(rx, ry, 0f);
                float finalLength = 20f;

                if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                {
                    float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);

                    float tX = float.MaxValue;
                    if (Mathf.Abs(dirX) > 0.0001f) tX = dirX > 0 ? (roomMaxX.position.x - rx) / dirX : (roomMinX.position.x - rx) / dirX;

                    float tY = float.MaxValue;
                    if (Mathf.Abs(dirY) > 0.0001f) tY = dirY > 0 ? (roomMaxY.position.y - ry) / dirY : (roomMinY.position.y - ry) / dirY;

                    finalLength = Mathf.Min(tX, tY);
                }

                photonView.RPC("RPC_SpawnSingleLaser", RpcTarget.All, spawnPos, angle, finalLength);
            }

            yield return new WaitForSeconds(laserSpawnInterval);
            timer += laserSpawnInterval;
        }

        isLaserBarraging = false;
    }

    [PunRPC]
    void RPC_SpawnSingleLaser(Vector3 pos, float angle, float length)
    {
        StartCoroutine(SingleLaserRoutine(pos, angle, length));
    }

    IEnumerator SingleLaserRoutine(Vector3 pos, float angle, float length)
    {
        LaserGizmoData gizmo = new LaserGizmoData { pos = pos, angle = angle, length = length, isFiring = false };
        activeLasers.Add(gizmo);

        GameObject warningObj = null;
        if (laserWarningPrefab != null)
        {
            warningObj = Instantiate(laserWarningPrefab, pos, Quaternion.Euler(0, 0, angle));
            float scaleRatio = length / autoLaserBaseLength;
            warningObj.transform.localScale = new Vector3(warningObj.transform.localScale.x * scaleRatio, warningObj.transform.localScale.y, 1f);
        }

        yield return new WaitForSeconds(laserWarningTime);

        if (warningObj != null) Destroy(warningObj);
        gizmo.isFiring = true;

        GameObject fireObj = null;
        if (laserFirePrefab != null)
        {
            fireObj = Instantiate(laserFirePrefab, pos, Quaternion.Euler(0, 0, angle));
            float scaleRatio = length / autoLaserBaseLength;
            fireObj.transform.localScale = new Vector3(fireObj.transform.localScale.x * scaleRatio, fireObj.transform.localScale.y, 1f);
            Destroy(fireObj, 0.3f);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
            float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);
            Vector2 boxCenter = (Vector2)pos + new Vector2(dirX, dirY) * (length / 2f);
            Vector2 actualBoxSize = new Vector2(length, autoLaserThickness);

            Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(boxCenter, actualBoxSize, angle, playerLayer);
            foreach (Collider2D player in hitPlayers)
            {
                PlayerController pc = player.GetComponent<PlayerController>();
                if (pc != null) pc.TakeDamage(laserDamage);
            }
        }

        yield return new WaitForSeconds(0.3f);
        activeLasers.Remove(gizmo);
    }

    void FindTargetInMyRoom() { GameObject[] players = GameObject.FindGameObjectsWithTag("Player"); float minDistance = Mathf.Infinity; targetPlayer = null; if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null) return; foreach (GameObject p in players) { Vector3 pPos = p.transform.position; bool isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y; if (isInsideRoom) { float dist = Vector2.Distance(transform.position, pPos); if (dist < minDistance) { minDistance = dist; targetPlayer = p.transform; } } } }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info) { if (stream.IsWriting) { bool isMoving = (anim != null) ? anim.GetBool("isMoving") : false; stream.SendNext(isMoving); stream.SendNext(isFacingLeft); } else { bool receivedIsMoving = (bool)stream.ReceiveNext(); if (anim != null) { anim.SetBool("isMoving", receivedIsMoving); } isFacingLeft = (bool)stream.ReceiveNext(); if (sr != null) { sr.flipX = isFacingLeft; } } }

    private void OnDrawGizmos()
    {
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null) { Gizmos.color = Color.green; float width = roomMaxX.position.x - roomMinX.position.x; float height = roomMaxY.position.y - roomMinY.position.y; Vector3 center = new Vector3(roomMinX.position.x + width / 2f, roomMinY.position.y + height / 2f, 0f); Gizmos.DrawWireCube(center, new Vector3(width, height, 0f)); }

        float direction = (sr != null && sr.flipX) ? 1f : -1f;
        if (Application.isPlaying) direction = isFacingLeft ? 1f : -1f;

        Vector2 finalSlashPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slashHitOffset.y); Gizmos.color = new Color(1f, 0f, 0f, 0.5f); Gizmos.DrawWireCube(finalSlashPos, new Vector3(slashHitSize.x, slashHitSize.y, 0f));
        Vector2 finalSlamPos = (Vector2)transform.position + new Vector2(slamHitOffset.x * direction, slamHitOffset.y); Gizmos.color = new Color(0f, 0.5f, 1f, 0.5f); Gizmos.DrawWireCube(finalSlamPos, new Vector3(slamHitSize.x, slamHitSize.y, 0f));

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (Application.isPlaying && activeLasers.Count > 0)
        {
            for (int i = activeLasers.Count - 1; i >= 0; i--)
            {
                if (i >= activeLasers.Count) continue;
                var lz = activeLasers[i];

                Matrix4x4 oldMatrix = Gizmos.matrix;
                Gizmos.matrix = Matrix4x4.TRS(lz.pos, Quaternion.Euler(0, 0, lz.angle), Vector3.one);

                if (lz.isFiring) Gizmos.color = new Color(1f, 0f, 0f, 0.8f);
                else Gizmos.color = new Color(1f, 0.9f, 0f, 0.4f);

                Gizmos.DrawWireCube(new Vector3(lz.length / 2f, 0f, 0f), new Vector3(lz.length, autoLaserThickness, 0f));
                Gizmos.color = Color.red;
                Gizmos.DrawSphere(Vector3.zero, 0.3f);

                Gizmos.matrix = oldMatrix;
            }
        }
    }
}