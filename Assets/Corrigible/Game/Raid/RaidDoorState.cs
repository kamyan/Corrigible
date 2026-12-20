using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Kit kapısının kaçıştaki hâli (Ek5-G2b; tasarımın b8/astates8.js EXIT'i, sk.js lamps ve signPlate): iki lamba yeşil yanar, levha
    /// ÇIKIŞ'ın yeşil zeminine, yazı ÇIKIŞ'a döner. Model ve malzeme değişmez (lamba ve levha malzemeleri on bir kit kapısında ortak):
    /// renk ve doku <see cref="MaterialPropertyBlock"/>'a yazılır, girişte blok kalkar. Yazı iki ayrı TMP 3B'dir (GİRİŞ ve ÇIKIŞ, prefabın
    /// içinde, DeskLocText ile çevrilir); bileşen hangisinin açık olduğunu seçer. Renkler <see cref="RaidPieceState.Style"/>'dan (raid_tokens ›
    /// pieceState.door); yazan <see cref="RaidBoard3D"/>'dır (durumu yalnız okur). VERITY'nin kepengi bunu taşımaz: kitin
    /// <see cref="RaidRoomKit.exitDoor"/>'u var, tahta prefabı değiştirir.
    /// </summary>
    public sealed class RaidDoorState : MonoBehaviour
    {
        [Tooltip("Kapının iki lambası (yarım küre; malzemesi girişin amberi).")]
        [SerializeField] Renderer[] lamps = new Renderer[0];
        [Tooltip("Levha (yazısız dokulu düzlem).")]
        [SerializeField] Renderer plate;
        [Tooltip("ÇIKIŞ levhasının yazısız dokusu (zemini pieceState.door.exitPlate).")]
        [SerializeField] Texture exitPlate;
        [Tooltip("GİRİŞ yazısı (TMP 3B); kaçışta kapanır.")]
        [SerializeField] GameObject entrySign;
        [Tooltip("ÇIKIŞ yazısı (TMP 3B); kaçışta açılır.")]
        [SerializeField] GameObject exitSign;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        MaterialPropertyBlock block;

        /// <summary>Son <see cref="Show"/>'un hâli.</summary>
        public bool Exit { get; private set; }
        public Renderer[] Lamps => lamps;
        public Renderer Plate => plate;
        public Texture ExitPlate => exitPlate;
        public GameObject EntrySign => entrySign;
        public GameObject ExitSign => exitSign;

        /// <summary>Kapıyı GİRİŞ ya da ÇIKIŞ hâline getirir. Stil yazılmamışsa lambalar malzemenin rengiyle kalır.</summary>
        public void Show(bool exit, RaidPieceState.Style style)
        {
            Exit = exit;
            block ??= new MaterialPropertyBlock();
            bool lit = exit && style != null && style.doorLampGlow > 0;
            foreach (var lamp in lamps)
            {
                if (lamp == null) continue;
                if (!lit) { lamp.SetPropertyBlock(null); continue; }
                block.Clear();
                block.SetColor(BaseColor, style.doorExitLamp);
                block.SetVector(EmissionColor, RaidPieceState.Glow(style.doorExitLamp, style.doorLampGlow));
                lamp.SetPropertyBlock(block);
            }
            if (plate != null)
            {
                if (exit && exitPlate != null)
                {
                    block.Clear();
                    block.SetTexture(BaseMap, exitPlate);
                    plate.SetPropertyBlock(block);
                }
                else plate.SetPropertyBlock(null);
            }
            if (entrySign != null) entrySign.SetActive(!exit);
            if (exitSign != null) exitSign.SetActive(exit);
        }
    }
}
