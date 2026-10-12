using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

// Inspector 설정과 패턴 진입점은 이 파일에 유지합니다.
// 패턴 실행과 전투 리셋은 BossPatternManager.*.cs에 나눕니다.
public partial class BossPatternManager : MonoBehaviourPun
{
    [Header("맵 환경 설정")]
    public GameObject fogObject;
    [Header("보스 방 구역 설정")]
    public Transform spawnMinX;
    public Transform spawnMaxX;
    public float spawnHeightY = 15f;
    public float spawnMinY = 0f;
    // ⭐ 신규 추가: 보스 죽었을 때 없앨 포탈을 지정하는 칸
    [Header("입장 포탈 설정")]
    [Tooltip("보스가 죽었을 때 비활성화 할 포탈 오브젝트를 여기에 넣으세요.")]
    public GameObject entrancePortal;
    private bool isWipeoutPreparing = false;
    // ==========================================
    // 🪨 기존 1페이즈 패턴들
    // ==========================================
    [Header("낙석 및 경고 설정")]
    public GameObject rockPrefab;
    public GameObject warningPrefab;
    public float warningDelay = 1.0f;
    public float rockSpawnInterval = 1.5f;
    public LayerMask groundLayer;
    private Coroutine rockPatternCoroutine;
    [Header("전방위 일자 레이저 패턴 설정")]
    public GameObject laserPrefab;
    public int laserCountPerWave = 3;
    public float laserTelegraphTime = 1.0f;
    public float laserDuration = 0.5f;
    public float laserPatternInterval = 3.5f;
    private Coroutine laserPatternCoroutine;
    private List<CrystalLaser> laserPool = new List<CrystalLaser>();
    [Header("💪 보스 팔 내려찍기 (거대 바위 낙석용)")]
    public GameObject armPrefab;
    public float slamWarningDelay = 1.5f;
    public float slamSpeed = 60f;
    public float returnSpeed = 15f;
    public float slamPatternInterval = 5.0f;
    public float armSlamYOffset = 0f;
    private Coroutine slamPatternCoroutine;
    private GameObject activeArm;
    private Vector3 armPrefabScale;
    private Sprite armSprite;
    [Header("🌪️ 보스 바닥/상단 쓸기 패턴 설정")]
    public GameObject sweepPrefab;
    public float sweepWarningDelay = 1.5f;
    public float sweepSpeed = 25f;
    public float sweepPatternInterval = 8.0f;
    public float sweepYOffset = 0.5f;
    public float topSweepYOffset = 4.0f;
    private Coroutine sweepPatternCoroutine;
    private GameObject activeSweep;
    private Vector3 sweepPrefabScale;
    private bool hasBossStarted = false;
    // ==========================================
    // ⭐ 2페이즈 신규 패턴
    // ==========================================
    [Header("👊 2페이즈: 구역별 양팔 내려찍기 패턴")]
    public GameObject p2LeftArm;
    public GameObject p2RightArm;
    public Animator bossBodyAnimator;
    [Header("👀 보스 얼굴 상태 설정")]
    public SpriteRenderer bossFaceRenderer;
    public Sprite facePhase1;
    public Sprite faceInstantKill;
    public Sprite facePhase2;
    [Tooltip("보스 처치 시 고정될 얼굴 (BossDie4)")]
    public Sprite faceDefeated;
    public float p2SlamWarningDelay = 1.5f;
    public float p2SlamSpeed = 60f;
    public float p2ReturnSpeed = 15f;
    public float p2SlamPatternInterval = 5.0f;
    public float p2ArmSlamYOffset = 0f;
    public float p2GroundWaitTime = 2.0f;
    private Coroutine p2DualSlamCoroutine;
    private Vector3 p2ArmPrefabScale;
    private Sprite p2ArmSprite;
    private double leftArmBindEndTime = 0;
    private double rightArmBindEndTime = 0;
    private bool isLeftArmGrounded = false;
    private bool isRightArmGrounded = false;
    private bool hasPhase2Started = false;
    private float mapCenterX;
    private Coroutine leftBindCoroutine;
    private Coroutine rightBindCoroutine;
    // ==========================================
    // 🦑 [신규] 2.5페이즈 발악: 촉수 찌르기 패턴
    // ==========================================
    [Header("🦑 2.5페이즈: 촉수 찌르기 패턴 (주먹 파괴 후)")]
    public GameObject tentaclePrefab;
    public Transform bossCenterOrigin;
    public float tentacleWarningDelay = 1.0f;
    public float tentacleSpeed = 50f;
    public float tentaclePatternInterval = 3.0f;
    public float tentacleGroundWaitTime = 2.0f;
    public float tentacleEmbedDepth = 1.5f;
    public float tentacleWarningWidth = 1.5f;
    public int tentacleMaxHP = 1000;
    public int tentacleDamage = 30;
    [Header("🏆 클리어 조건 및 보상 소환 ⭐")]
    public int requiredTentacleKills = 2;
    private int tentaclesKilled = 0;
    // ⭐ 새로 추가된 소환 설정 변수들
    [Tooltip("보스 처치 시 소환될 프리팹 이름 (반드시 Resources 폴더 안에 있어야 합니다!)")]
    public string rewardPrefabName = "ClearPortal";
    [Tooltip("보상/포탈을 소환할 맵의 특정 위치")]
    public Transform rewardSpawnPoint;
    [Tooltip("사망 애니메이션(BossDie4) 재생 후 몇 초 뒤에 소환할지 대기 시간")]
    public float rewardSpawnDelay = 2.0f;
    private bool isTentaclePhase = false;
    private Coroutine tentaclePatternCoroutine;
    private List<GameObject> activeTentacles = new List<GameObject>();
    private void Awake()
    {
        if (fogObject != null)
            fogObject.SetActive(false);
        InitPhase1();
        if (p2LeftArm != null && p2RightArm != null)
        {
            BossArmController leftScript = p2LeftArm.GetComponent<BossArmController>();
            BossArmController rightScript = p2RightArm.GetComponent<BossArmController>();
            if (leftScript != null)
                leftScript.currentHealth = leftScript.maxHealth;
            if (rightScript != null)
                rightScript.currentHealth = rightScript.maxHealth;
            p2ArmPrefabScale = p2LeftArm.transform.localScale;
            SpriteRenderer sr = p2LeftArm.GetComponent<SpriteRenderer>();
            if (sr != null)
                p2ArmSprite = sr.sprite;
            p2LeftArm.SetActive(false);
            p2RightArm.SetActive(false);
            if (spawnMinX != null && spawnMaxX != null)
                mapCenterX = (spawnMinX.position.x + spawnMaxX.position.x) / 2f;
        }
    }

    private void InitPhase1()
    {
        if (bossFaceRenderer != null && facePhase1 != null)
        {
            bossFaceRenderer.sprite = facePhase1;
        }

        if (laserPrefab != null)
        {
            for (int i = 0; i < laserCountPerWave; i++)
            {
                GameObject obj = Instantiate(laserPrefab, Vector3.zero, Quaternion.identity, transform);
                CrystalLaser cl = obj.GetComponent<CrystalLaser>();
                if (cl != null)
                    laserPool.Add(cl);
            }
        }

        if (armPrefab != null)
        {
            armPrefabScale = armPrefab.transform.localScale;
            SpriteRenderer sr = armPrefab.GetComponent<SpriteRenderer>();
            if (sr != null)
                armSprite = sr.sprite;
            activeArm = Instantiate(armPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform);
            activeArm.SetActive(false);
        }

        if (sweepPrefab != null)
        {
            sweepPrefabScale = sweepPrefab.transform.localScale;
            activeSweep = Instantiate(sweepPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform);
            activeSweep.SetActive(false);
        }
    }

    public void TriggerBossFight()
    {
        if (hasBossStarted)
            return;
        photonView.RPC(nameof(RPC_StartBossFight), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_StartBossFight()
    {
        if (hasBossStarted)
            return;
        hasBossStarted = true;
        Debug.Log("🚪 [보스전] 플레이어가 방에 입장했습니다!");
        if (fogObject != null)
            fogObject.SetActive(true);
    }

    public void StartPhase2()
    {
        if (hasPhase2Started || !PhotonNetwork.IsMasterClient)
            return;
        hasPhase2Started = true;
        photonView.RPC(nameof(RPC_StartPhase2), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_StartPhase2()
    {
        isWipeoutPreparing = false;
        if (PhotonNetwork.IsMasterClient)
        {
            if (p2DualSlamCoroutine == null)
                p2DualSlamCoroutine = StartCoroutine(P2DualArmSlamRoutine());
            StopRockPattern();
            StartRockPattern();
            StopLaserPattern();
            StartLaserPattern();
            StopSweepPattern();
            StartSweepPattern();
        }

        if (bossFaceRenderer != null && facePhase2 != null)
        {
            bossFaceRenderer.sprite = facePhase2;
        }
    }

    public void SetInstantKillFace(bool isGlow)
    {
        photonView.RPC(nameof(RPC_SetInstantKillFace), RpcTarget.All, isGlow);
    }

    [PunRPC]
    private void RPC_SetInstantKillFace(bool isGlow)
    {
        if (bossFaceRenderer == null)
            return;
        if (isGlow && faceInstantKill != null)
        {
            bossFaceRenderer.sprite = faceInstantKill;
        }
        else if (!isGlow && facePhase1 != null)
        {
            bossFaceRenderer.sprite = facePhase1;
        }
    }

    public void SyncDisableObject(int viewID)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC(nameof(RPC_SyncDisableObject), RpcTarget.AllBuffered, viewID);
        }
    }

    [PunRPC]
    public void RPC_SyncDisableObject(int viewID)
    {
        PhotonView targetView = PhotonView.Find(viewID);
        if (targetView != null && targetView.gameObject != null)
        {
            targetView.gameObject.SetActive(false);
        }
    }

    public void BindBossArm(bool isLeft, float duration)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null || !currentArm.activeSelf)
            return;
        if (isLeft && !isLeftArmGrounded)
            return;
        if (!isLeft && !isRightArmGrounded)
            return;
        double endTime = PhotonNetwork.Time + duration;
        photonView.RPC(nameof(RPC_BindBossArm), RpcTarget.All, isLeft, endTime);
    }

    [PunRPC]
    private void RPC_BindBossArm(bool isLeft, double endTime)
    {
        if (isLeft)
        {
            leftArmBindEndTime = endTime;
            if (leftBindCoroutine != null)
                StopCoroutine(leftBindCoroutine);
            leftBindCoroutine = StartCoroutine(BindBossArmRoutine(true, endTime));
        }
        else
        {
            rightArmBindEndTime = endTime;
            if (rightBindCoroutine != null)
                StopCoroutine(rightBindCoroutine);
            rightBindCoroutine = StartCoroutine(BindBossArmRoutine(false, endTime));
        }
    }

    private IEnumerator BindBossArmRoutine(bool isLeft, double endTime)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null)
            yield break;
        SpriteRenderer sr = currentArm.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.color = new Color(0.7f, 0f, 1f, 1f);
        while (PhotonNetwork.Time < endTime)
        {
            yield return null;
        }

        if (sr != null)
            sr.color = Color.white;
    }

    private void OnDrawGizmos()
    {
        if (spawnMinX != null && spawnMaxX != null)
        {
            Gizmos.color = Color.red;
            float minX = spawnMinX.position.x;
            float maxX = spawnMaxX.position.x;
            Vector3 center = new Vector3((minX + maxX) / 2f, (spawnMinY + spawnHeightY) / 2f, 0f);
            Vector3 size = new Vector3(Mathf.Abs(maxX - minX), Mathf.Abs(spawnHeightY - spawnMinY), 0f);
            Gizmos.DrawWireCube(center, size);
            float curCenter = (minX + maxX) / 2f;
            Gizmos.color = Color.white;
            Gizmos.DrawLine(new Vector3(curCenter, spawnMinY, 0), new Vector3(curCenter, spawnHeightY, 0));
            Gizmos.color = new Color(0, 1, 1, 0.1f);
            Vector3 leftArea = new Vector3((minX + curCenter) / 2f, (spawnMinY + spawnHeightY) / 2f, 0);
            Gizmos.DrawCube(leftArea, new Vector3(Mathf.Abs(curCenter - minX), spawnHeightY - spawnMinY, 0));
            Gizmos.color = new Color(0, 0, 1, 0.1f);
            Vector3 rightArea = new Vector3((curCenter + maxX) / 2f, (spawnMinY + spawnHeightY) / 2f, 0);
            Gizmos.DrawCube(rightArea, new Vector3(Mathf.Abs(maxX - curCenter), spawnHeightY - spawnMinY, 0));
            Vector3 bossCenter = bossCenterOrigin != null ? bossCenterOrigin.position : new Vector3(curCenter, spawnHeightY, 0f);
            Vector3 floorCenter = new Vector3(curCenter, spawnMinY, 0f);
            Vector3 previewDir = (floorCenter - bossCenter).normalized;
            Vector3 previewHit = floorCenter;
            RaycastHit2D[] hits = Physics2D.RaycastAll(bossCenter, previewDir, 100f, groundLayer);
            if (hits.Length > 0)
            {
                float lowestY = float.MaxValue;
                foreach (var h in hits)
                {
                    if (h.point.y < lowestY)
                    {
                        lowestY = h.point.y;
                        previewHit = h.point;
                    }
                }
            }
            else if (previewDir.y < 0)
            {
                float t = (spawnMinY - bossCenter.y) / previewDir.y;
                previewHit = bossCenter + previewDir * t;
            }

            Vector3 previewEmbedPos = previewHit + previewDir * tentacleEmbedDepth;
            Vector3 perp = new Vector3(-previewDir.y, previewDir.x, 0f).normalized;
            float halfW = tentacleWarningWidth / 2f;
            Vector3 startLeft = bossCenter + perp * halfW;
            Vector3 startRight = bossCenter - perp * halfW;
            Vector3 endLeft = previewEmbedPos + perp * halfW;
            Vector3 endRight = previewEmbedPos - perp * halfW;
            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            Gizmos.DrawLine(startLeft, endLeft);
            Gizmos.DrawLine(startRight, endRight);
            Gizmos.DrawLine(startLeft, startRight);
            Gizmos.DrawLine(endLeft, endRight);
            Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
            Gizmos.DrawLine(bossCenter, previewHit);
            Gizmos.DrawWireSphere(previewHit, 0.5f);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(previewHit, previewEmbedPos);
            Gizmos.DrawSphere(previewEmbedPos, 0.5f);
        }
    }
}
