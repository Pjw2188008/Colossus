using UnityEngine;
using Photon.Pun;

public partial class PlayerController
{
    private void GrabAnchor(Transform anchorTransform)
    {
        PhotonView anchorPV = anchorTransform.GetComponent<PhotonView>();
        if (anchorPV != null)
            photonView.RPC(nameof(SyncGrabAnchor), RpcTarget.All, anchorPV.ViewID);
        else
            SyncGrabAnchorLocal(anchorTransform);
    }

    [PunRPC]
    private void SyncGrabAnchor(int anchorViewID)
    {
        PhotonView anchorPV = PhotonView.Find(anchorViewID);
        if (anchorPV != null)
            SyncGrabAnchorLocal(anchorPV.transform);
    }

    private void SyncGrabAnchorLocal(Transform anchor)
    {
        isAnchored = true;
        currentAnchor = anchor;
        if (isDashing)
            CancelDash();
        rb.velocity = Vector2.zero;
        rb.gravityScale = 0f;
        canDoubleJump = true;
    }

    public void ReleaseAnchor()
    {
        photonView.RPC(nameof(SyncReleaseAnchor), RpcTarget.All);
    }

    [PunRPC]
    private void SyncReleaseAnchor()
    {
        isAnchored = false;
        currentAnchor = null;
        rb.gravityScale = originalGravity;
    }
}
