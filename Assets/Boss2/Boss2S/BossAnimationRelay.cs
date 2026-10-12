using UnityEngine;

public class BossAnimationRelay : MonoBehaviour
{
    private Boss2Controller bossController;
    private void Awake()
    {
        // 게임이 시작될 때, 내 부모 오브젝트에 있는 Boss2Controller를 찾아서 기억해둡니다.
        bossController = GetComponentInParent<Boss2Controller>();
    }

    // 1. 페이크 막타 명령 토스!
    public void FireCrossRoomImpact()
    {
        if (bossController != null)
        {
            bossController.FireCrossRoomImpact();
        }
    }

    // 2. 가로베기 데미지 판정 토스!
    public void CheckHit()
    {
        if (bossController != null)
            bossController.CheckHit();
    }

    // 3. 내려찍기 데미지 판정 토스!
    public void CheckSlamHit()
    {
        if (bossController != null)
            bossController.CheckSlamHit();
    }

    // 4. 파동 소환 토스!
    public void SpawnShockwave()
    {
        if (bossController != null)
            bossController.SpawnShockwave();
    }

    // 5. ⭐ [추가됨] 칼날 비 발사 명령 토스!
    public void CastBladeRain()
    {
        if (bossController != null)
            bossController.CastBladeRain();
    }
}
