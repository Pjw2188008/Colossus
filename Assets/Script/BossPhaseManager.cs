using UnityEngine;
using Photon.Pun;

public class BossPhaseManager : MonoBehaviourPun
{
    [Header("페이즈 1 기믹: 수정들")]
    public GameObject crystal1;
    public GameObject crystal2;
    public GameObject crystal3;

    void Start()
    {
        // 게임이 시작되면 일단 다 꺼둡니다. (나중에 보스전이 켜질 때 1번만 켬)
        if (crystal1 != null) crystal1.SetActive(false);
        if (crystal2 != null) crystal2.SetActive(false);
        if (crystal3 != null) crystal3.SetActive(false);
    }

    // 1페이즈 시작 시 외부(BossCrystalTrigger 등)에서 호출
    public void StartPhase1()
    {
        photonView.RPC("RPC_ActivateCrystal", RpcTarget.All, 1);
    }

    // 수정이 파괴될 때마다 PhaseCrystal 스크립트가 이걸 부릅니다.
    public void OnCrystalDestroyed(int destroyedType)
    {
        if (destroyedType == 1)
        {
            photonView.RPC("RPC_ActivateCrystal", RpcTarget.All, 2);
        }
        else if (destroyedType == 2)
        {
            photonView.RPC("RPC_ActivateCrystal", RpcTarget.All, 3);
        }
        else if (destroyedType == 3)
        {
            photonView.RPC("RPC_Phase1Clear", RpcTarget.All);
        }
    }

    [PunRPC]
    void RPC_ActivateCrystal(int type)
    {
        if (type == 1 && crystal1 != null) crystal1.SetActive(true);
        if (type == 2 && crystal2 != null) crystal2.SetActive(true);
        if (type == 3 && crystal3 != null) crystal3.SetActive(true);

        Debug.Log($"🔔 [페이즈 1] 수정 {type}번이 나타났습니다!");
    }

    [PunRPC]
    void RPC_Phase1Clear()
    {
        Debug.Log("🎉 [페이즈 1 클리어!] 모든 수정을 파괴했습니다!");
        // TODO: 보스 2페이즈 시작 연출이나 로직을 여기에 연결하면 됩니다!
    }
}