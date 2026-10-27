using UnityEngine;
using UnityEngine.UI;

public class TargetHealthUI : MonoBehaviour
{
    public static TargetHealthUI Instance;
    [Header("UI 컴포넌트 연결")]
    public GameObject uiContainer;
    public Text targetNameText;
    public Slider targetHpSlider;
    [Header("설정")]
    public float displayDuration = 10f;
    private float hideTimer = 0f;
    // 💡 문자열 이름 대신 몬스터 오브젝트 자체를 기억해서 동기화를 완벽하게 합니다.
    private GameObject currentTargetObj;
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (uiContainer != null)
            uiContainer.SetActive(false);
    }

    // 1. 타겟을 설정하고 UI를 화면에 띄우는 함수
    public void SetTarget(GameObject targetObj, string enemyName, int currentHp, int maxHp)
    {
        if (!CanDisplayTarget(targetObj))
            return;
        currentTargetObj = targetObj;
        hideTimer = displayDuration;
        if (uiContainer != null)
            uiContainer.SetActive(true);
        if (targetNameText != null)
            targetNameText.text = enemyName;
        UpdateHP(currentHp, maxHp); // 체력 갱신
    }

    // 2. 💡 켜져 있는 동안 체력만 실시간으로 맞추는 함수 (동기화 핵심)
    public void UpdateHP(int currentHp, int maxHp)
    {
        if (targetHpSlider != null)
        {
            targetHpSlider.maxValue = maxHp;
            targetHpSlider.value = currentHp;
        }
    }

    // 이 몬스터의 UI가 내 화면에 켜져 있는지 확인
    public bool IsShowing(GameObject targetObj)
    {
        return uiContainer != null && uiContainer.activeSelf && currentTargetObj == targetObj;
    }

    private void Update()
    {
        // Room swaps must also dismiss an already visible boss bar.
        if (currentTargetObj != null && !CanDisplayTarget(currentTargetObj))
        {
            if (uiContainer != null)
                uiContainer.SetActive(false);
            currentTargetObj = null;
            hideTimer = 0f;
            return;
        }
        if (hideTimer > 0)
        {
            hideTimer -= Time.deltaTime;
            if (hideTimer <= 0 && uiContainer != null)
            {
                uiContainer.SetActive(false);
                currentTargetObj = null; // 타겟 초기화
            }
        }
    }

    private static bool CanDisplayTarget(GameObject targetObj)
    {
        if (targetObj == null || !targetObj.activeInHierarchy)
            return false;
        Boss2Controller boss = targetObj.GetComponentInParent<Boss2Controller>();
        return boss == null || (!boss.isDead && boss.IsLocalPlayerInRoom());
    }
}
