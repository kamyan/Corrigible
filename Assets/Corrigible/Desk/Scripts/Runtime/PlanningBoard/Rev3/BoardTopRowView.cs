using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11a (k4.md §4.2–§4.5; cevap Q11): K4 panosunun üst sırasının anlık görüntüye bağlı süsleri. <see cref="BoardView3D"/> her
    /// çizimde <see cref="Render"/>'ı çağırır; görünüm yalnız okur, komut yazmaz.
    /// <list type="bullet">
    /// <item>Bantların sayıları "dolu/kapasite" (Ek5-F2, Ek5-S48): BASKIN KADROSU n/3, ÜRETİM ve MUTFAK n/1 (her cepte bir kişi). Bantların adları
    /// sabittir (DeskLocText). BOŞTA'nın sayısını deste yazar (<see cref="BostaDeckView"/>).</item>
    /// <item>GÖZETİM'in üç kutusu (Ek5-F5, Ek5-V261): bulunulan bölgenin kanatları, soldan sağa; planı bilinen kanadın kutusu dolu
    /// (<see cref="BoardSnapshot.WatchWings"/>). Çerçeveleri "Gözetim bandı"nın mesh'i; nöbetçi olmasa da durur, cep kapalıyken görünmez.</item>
    /// <item>Kadro ceplerinin boş kit yuvaları (Ek5-F4; kayıt 28'den beri üç): yazısız kesik çerçeve, her satırda; dolu yuvayı kâğıdı örter. Yeri ve
    /// boyu kâğıtlarınkidir (<see cref="PlaceEmptySlots"/>).</item>
    /// </list>
    /// </summary>
    public sealed class BoardTopRowView : MonoBehaviour
    {
        /// <summary>Bir cebin kişi kapasitesi (Core: görev başına tek kişi; gelişim yuvaları ve deste sayılmaz).</summary>
        const int PocketCapacity = 1;

        [Tooltip("BASKIN KADROSU, ÜRETİM ve MUTFAK bantlarının sayıları (dinamik).")]
        [SerializeField] TMP_Text squadCount, craftCount, cookCount;
        [Tooltip("GÖZETİM kutularının dolguları, soldan sağa (bölgenin kanatları).")]
        [SerializeField] GameObject[] watchFills = new GameObject[0];
        [Tooltip("Boş kit yuvalarının kesik çerçeveleri: cep sırasıyla tek, emp, ana; her cepte üç satır (KitPaperLayout.MaxRows).")]
        [SerializeField] MeshFilter[] emptySlots = new MeshFilter[0];
        [Tooltip("Çerçevenin mesh'i: 26 px ve üç kâğıtlı dizide 22 px.")]
        [SerializeField] Mesh emptyMesh, emptyLowMesh;

        public TMP_Text SquadCount => squadCount;
        public TMP_Text CraftCount => craftCount;
        public TMP_Text CookCount => cookCount;
        public GameObject[] WatchFills => watchFills;
        public MeshFilter[] EmptySlots => emptySlots;

        public void Render(BoardSnapshot s)
        {
            if (s == null) return;
            int squad = 0, places = 0;
            foreach (var job in BoardLayout.Jobs)
            {
                if (!BoardLayout.IsFieldJob(job)) continue;
                places += PocketCapacity;
                squad += Occupants(s, job);
            }
            Put(squadCount, CountLine(squad, places));
            Put(craftCount, CountLine(Occupants(s, "craft"), PocketCapacity));
            Put(cookCount, CountLine(Occupants(s, "cook"), PocketCapacity));

            for (int i = 0; i < watchFills.Length; i++)
            {
                bool known = i < s.WatchWings.Count && s.WatchWings[i];
                if (watchFills[i] != null && watchFills[i].activeSelf != known) watchFills[i].SetActive(known);
            }
        }

        static readonly int Above = Shader.PropertyToID("_Above");
        static MaterialPropertyBlock slotBlock;

        /// <summary>Kadro cebinin boş yuva çerçeveleri kit kâğıtlarının satırlarına oturur (<see cref="KitPaperLayout.Stack"/>).
        /// <paramref name="filled"/>: n. biti dolu satır. Üstteki kâğıdın gölgesi çerçeveye düşer: ilk satıra fişin (<paramref name="person"/>), sonrakine
        /// üstündeki kit kâğıdının (doluysa).</summary>
        public void PlaceEmptySlots(string job, KitRow[] rows, bool person, int filled)
        {
            const int Slots = KitPaperLayout.MaxRows;
            int first = BoardLayout.SlotIndexOfJob(job) * Slots;
            for (int i = 0; i < Slots && first + i < emptySlots.Length; i++)
            {
                var slot = emptySlots[first + i];
                if (slot == null) continue;
                var mm = BoardLayout.CardCentre(job) + new Vector2(BoardLayout.ItemOffsetMm(0).x, rows[i].CentrePx / BoardLayout.PxPerMm);
                slot.transform.localPosition = BoardLayout.MmToLocal(mm, slot.transform.localPosition.z);
                var mesh = rows[i].HeightPx < KitPaperLayout.SizePx.y - 0.5f ? emptyLowMesh : emptyMesh;
                if (slot.sharedMesh != mesh) slot.sharedMesh = mesh;

                bool cast = i == 0 ? person : (filled & (1 << (i - 1))) != 0;
                string kind = i == 0 ? "board.k4v8.shadow.slip." : "board.k4v8.shadow.kit.";
                float edge = (i == 0 ? PersonCardLayout.SizePx.y / 2 : rows[i - 1].CentrePx + rows[i - 1].HeightPx / 2) + BoardViewUtil.Num(kind + "offset[1]", i == 0 ? 5 : 2);
                slotBlock ??= new MaterialPropertyBlock();
                slotBlock.SetVector(Above, new Vector4(edge - rows[i].CentrePx, BoardViewUtil.Num(kind + "blur", i == 0 ? 9 : 5) / 2, cast ? 1 : 0, 0));
                slot.GetComponent<Renderer>().SetPropertyBlock(slotBlock);
            }
        }

        /// <summary>Bandın sayısı: "dolu/kapasite".</summary>
        public static string CountLine(int count, int capacity) => Corrigible.Core.Loc.F("{0}/{1}", count, capacity);

        static int Occupants(BoardSnapshot s, string job) => s.PocketOccupant.TryGetValue(job, out var id) && !string.IsNullOrEmpty(id) ? 1 : 0;

        static void Put(TMP_Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }
    }
}
