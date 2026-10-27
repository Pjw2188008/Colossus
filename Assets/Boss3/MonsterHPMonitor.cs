using UnityEngine;
using System.Reflection;
using Photon.Pun;

public class MonsterHPMonitor : MonoBehaviour
{
    public string monsterName = "보스 몬스터";
    public string hpFieldName = "currentHp";
    public string maxHpFieldName = "maxHp";
    private MonoBehaviour targetScript;
    private FieldInfo hpField;
    private FieldInfo maxHpField;
    private int lastHp = -1;
    private float lastHitByMeTime = -999f;
    private float lastAttackInputTime = -999f;
    private void Start()
    {
        MonoBehaviour[] scripts = GetComponents<MonoBehaviour>();
        foreach (var script in scripts)
        {
            if (script == this)
                continue;
            var type = script.GetType();
            var field = type.GetField(hpFieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                targetScript = script;
                hpField = field;
                maxHpField = type.GetField(maxHpFieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                break;
            }
        }
    }

    private void Update()
    {
        if (targetScript == null || hpField == null)
            return;
        // 💡 플레이어가 공격 키를 누르는 타이밍을 계속 기억해둡니다.
        if (IsPressingAttackKey())
        {
            lastAttackInputTime = Time.time;
        }

        int currentHp = (int)hpField.GetValue(targetScript);
        int maxHp = maxHpField != null ? (int)maxHpField.GetValue(targetScript) : 100;
        if (lastHp == -1)
            lastHp = currentHp;
        if (TargetHealthUI.Instance == null)
            TargetHealthUI.Instance = FindObjectOfType<TargetHealthUI>(true);
        if (TargetHealthUI.Instance != null)
        {
            bool isMyUIOpen = TargetHealthUI.Instance.IsShowing(this.gameObject);
            bool isHpDropped = currentHp < lastHp;
            // 1. 방금 내 무기/몸체가 몬스터와 물리적으로 닿았는가?
            bool recentlyCollided = (Time.time - lastHitByMeTime) < 1.0f;
            // 2. 내가 방금 공격키를 눌렀고 + 몬스터 근처에 있는가?
            bool recentlyAttackedNear = (Time.time - lastAttackInputTime) < 1.0f && IsLocalPlayerNear(15f);
            // 💡 해결 1: 무기가 닿았다면 즉시 강제 오픈! (딜레이 0초)
            if (recentlyCollided)
            {
                TargetHealthUI.Instance.SetTarget(this.gameObject, monsterName, currentHp, maxHp);
                lastHitByMeTime = -999f; // 중복 실행 방지
            }
            // 💡 해결 2: 무기가 안 닿았어도, 내가 공격키를 눌렀는데 체력이 깎였다면? 무조건 내 공격으로 인정하고 오픈!
            else if (isHpDropped && recentlyAttackedNear)
            {
                TargetHealthUI.Instance.SetTarget(this.gameObject, monsterName, currentHp, maxHp);
            }
            // 💡 해결 3: 이미 켜져있는 상태라면 실시간으로 체력 동기화!
            else if (isMyUIOpen && currentHp != lastHp)
            {
                TargetHealthUI.Instance.UpdateHP(currentHp, maxHp);
            }
        }

        lastHp = currentHp;
    }

    // =========================================================
    // ⚔️ 충돌 감지 및 공격 키 판별
    // =========================================================
    private void OnTriggerEnter2D(Collider2D col)
    {
        CheckAttacker(col.gameObject);
    }

    private void OnCollisionEnter2D(Collision2D col)
    {
        CheckAttacker(col.gameObject);
    }

    private void OnTriggerEnter(Collider col)
    {
        CheckAttacker(col.gameObject);
    }

    private void OnCollisionEnter(Collision col)
    {
        CheckAttacker(col.gameObject);
    }

    private void CheckAttacker(GameObject hitObj)
    {
        PhotonView pv = hitObj.GetComponentInParent<PhotonView>();
        if (pv != null && pv.IsMine && pv.gameObject != this.gameObject)
        {
            lastHitByMeTime = Time.time;
        }
    }

    // 유저님이 쓰실만한 모든 공격 키를 다 넣었습니다. (여기 없는 키를 쓴다면 추가해주세요)
    private bool IsPressingAttackKey()
    {
        return Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.X) || Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.F);
    }

    private bool IsLocalPlayerNear(float checkDistance)
    {
        PlayerController[] players = FindObjectsOfType<PlayerController>();
        foreach (var player in players)
        {
            if (player.photonView.IsMine && !player.isDead)
            {
                if (Vector2.Distance(transform.position, player.transform.position) <= checkDistance)
                    return true;
            }
        }

        return false;
    }
}
