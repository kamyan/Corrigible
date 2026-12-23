using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>İçe aktarılmış modelin ağ ve malzeme bağı; çalışma anında geometri üretmez.</summary>
    [Serializable]
    public sealed class RaidModelMesh
    {
        public Mesh mesh;
        public Material[] materials = Array.Empty<Material>();
        [Tooltip("Duvar hasarı (SonSalter_DuvarHasari §2): alt ağ başına kare başına renk yuvası, parça × 4 + bölüm (konteyner: 0 uç, 1 çatı, " +
                 "2 yan; bavul: 0 gövde); −1 kendi malzemesi. Yalnız düz duvarın hasarlısı ve yıkığı (RaidRoomKit.DressedMaterials); boşsa yok.")]
        public int[] paletteSlots = Array.Empty<int>();

        public bool Apply(MeshFilter filter, Renderer renderer)
        {
            if (mesh == null || filter == null || renderer == null) return false;
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            return true;
        }
    }
}
