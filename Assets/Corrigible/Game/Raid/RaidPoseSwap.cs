using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Köpeğin iki duruşu (SonSalter_InsanFigurleri): hazırken ayakta, oynayınca oturur. <see cref="RaidPiece"/> tur değişince çağırır
    /// (ApplyPose); malzemeler iki ağda aynı sırada olduğundan durum boyası sürer.
    /// </summary>
    public sealed class RaidPoseSwap : MonoBehaviour
    {
        [SerializeField] MeshFilter filter;
        [Tooltip("kopek.glb: kopek_hazir ve kopek_sakin.")]
        [SerializeField] Mesh ready, spent;

        public void SetTurn(bool spentNow)
        {
            var mesh = spentNow ? spent : ready;
            if (mesh != null && filter.sharedMesh != mesh) filter.sharedMesh = mesh;
        }
    }
}
