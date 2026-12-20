using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>Tahtadaki karonun koordinatı (fareyle seçimde ışın çarpan collider'dan okunur).</summary>
    public sealed class RaidCell : MonoBehaviour
    {
        public int X, Y;
        [Tooltip("Karo değil, karesinde duran kural nesnesi (konteyner, asansör, meme; Ek5-G2a): arkasındaki vurgulu kareyi bırakır.")]
        public bool Model;
    }
}
