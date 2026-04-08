using UnityEngine;

public class BossHeadController : MonoBehaviour
{
    // [단계 1]에서 에디터에서 할당할 스프라이트들
    [Header("보스 얼굴 스프라이트 설정")]
    [Tooltip("1페이즈 평상시 (눈 뜸)")]
    public Sprite normalSprite;            // image_10.png
    [Tooltip("1페이즈 즉사기 패턴 (눈 발광)")]
    public Sprite instantKillGlowSprite;   // image_11.png
    [Tooltip("2페이즈 시작 / 과부하 (눈 감음)")]
    public Sprite phase2DormantSprite;     // image_12.png

    private SpriteRenderer spriteRenderer;

    void Awake()
    {
        // SpriteRenderer 컴포넌트 참조 가져오기
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        // 1. 전투 시작 시 평상시 상태로 초기화
        SetStatePhase1Normal();
    }

    // --- 전투 상태 변경 함수들 ---

    // [요청 1] 1페이즈 평상시 상태로 변경 (보스 조우 시)
    public void SetStatePhase1Normal()
    {
        if (normalSprite != null)
        {
            spriteRenderer.sprite = normalSprite;
            Debug.Log("보스 얼굴 상태: 1페이즈 평상시");
        }
    }

    // [요청 2] 1페이즈 즉사기 패턴 상태로 변경 (즉사기 시전 시 호출)
    public void SetStatePhase1InstantKill()
    {
        if (instantKillGlowSprite != null)
        {
            spriteRenderer.sprite = instantKillGlowSprite;
            Debug.Log("보스 얼굴 상태: 1페이즈 즉사기 발동! (눈 발광)");
        }
        // *팁: 즉사기 시전 애니메이션이 끝난 후 다시 평상시(SetStatePhase1Normal)로 돌아가는 로직이 필요할 수 있습니다.
    }

    // [요청 3] 2페이즈 시작 상태로 변경 (페이즈 전환 시 호출)
    public void SetStatePhase2Start()
    {
        if (phase2DormantSprite != null)
        {
            spriteRenderer.sprite = phase2DormantSprite;
            Debug.Log("보스 얼굴 상태: 2페이즈 시작 (과부하로 눈 감음)");
        }
    }
}