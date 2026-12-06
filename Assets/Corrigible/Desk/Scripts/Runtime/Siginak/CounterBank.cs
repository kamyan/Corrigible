using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Masanın arka kenarındaki mekanik sayaç rafı (Karar 1/A): VARDİYA · FON · ERZAK x/kapasite · MALZEME ·
    /// ÖZGÜR BÖLGE x/12 · GÜVEN x/tavan. Üst HUD'un yerini alır; değerleri bağlayıcı (SiginakDesk) yazar.
    /// </summary>
    public sealed class CounterBank : MonoBehaviour
    {
        public enum Slot { Shift, Funds, Supplies, Materials, FreeRegions, Trust }

        [SerializeField] CounterModule[] modules = new CounterModule[6];
        [Tooltip("Görünürlük denetimi için yüz (rehber ve görünürlük denetimi).")]
        [SerializeField] Renderer face;
        [Tooltip("Rev6 Aşama 3 · K1: sayaçların önündeki krem emaye ad plakaları (Slot sırasıyla).")]
        [SerializeField] CounterPlate[] plates = new CounterPlate[0];

        public event Action Ticked;
        public Renderer Face => face;
        /// <summary>Ad plakası (Slot sırasıyla; kurulmamışsa null).</summary>
        public CounterPlate Plate(Slot slot) => plates != null && (int)slot < plates.Length ? plates[(int)slot] : null;
        public int PlateCount => plates?.Length ?? 0;
        public CounterModule this[Slot slot] => modules[(int)slot];

        public void Configure(CounterModule[] slots, Renderer faceRenderer) { modules = slots; face = faceRenderer; }

        public void ConfigurePlates(CounterPlate[] namePlates) => plates = namePlates;

        void Awake() { foreach (var m in modules) if (m != null) m.Ticked += Tick; }
        void OnDestroy() { foreach (var m in modules) if (m != null) m.Ticked -= Tick; }
        void Tick() => Ticked?.Invoke();

        // Ek 4 · E2 4b: plakaların yayıcısı (komşular en az 6 px; Rev6 Aşama 3) kalktı. Genişlikler sabit, EN sarar ve aşağı uzar;
        // HAMMADDE ile ÖZGÜR BÖLGE arası tasarımda 2 px.

        /// <summary>
        /// Bütün değerler; <paramref name="stagger"/> modüller arası gecikme, <paramref name="shiftRoll"/> VARDİYA çarkının
        /// dönüş süresi (vardiya dizisinde VARDİYA 0,6 s → FON → ERZAK → MALZEME sırayla döner, fişleri dizi iğneler).
        /// <paramref name="roll"/> &gt; 0 ise bütün modüllerin çark süresi (Revizyon 3 · R19b2: devirden sonra 0,4 s); VARDİYA için
        /// <paramref name="shiftRoll"/> önceliklidir. İkisi de negatifse token (<c>motion.counterRollS</c>).
        /// </summary>
        public void Show(int shift, double funds, double supplies, double suppliesCapacity, double materials, int freeRegions, int regions,
            int trust, int trustMax, bool animate, float stagger = 0, float shiftRoll = -1, bool slips = true, float roll = -1)
        {
            modules[0].Show(shift, null, animate, 0, RollOf(Slot.Shift, roll, shiftRoll), slips);
            modules[1].Show(funds, null, animate, stagger, RollOf(Slot.Funds, roll, shiftRoll), slips);
            modules[2].Show(Math.Floor(supplies), "/" + Math.Round(suppliesCapacity), animate, stagger * 2, RollOf(Slot.Supplies, roll, shiftRoll), slips);
            modules[3].Show(Math.Floor(materials), null, animate, stagger * 3, RollOf(Slot.Materials, roll, shiftRoll), slips);
            modules[4].Show(freeRegions, "/" + regions, animate, stagger * 4, RollOf(Slot.FreeRegions, roll, shiftRoll), slips);
            modules[5].Show(trust, "/" + trustMax, animate, stagger * 5, RollOf(Slot.Trust, roll, shiftRoll), slips);
        }

        /// <summary>
        /// Modülün çark süresi: VARDİYA'da <paramref name="shiftRoll"/> &gt; 0 ise o, değilse <paramref name="roll"/> (negatif: modül
        /// token'ı kullanır). Çok haneli değişimde çark başına <c>motion.counterWheelDelayS</c> eklenir (CounterModule).
        /// </summary>
        public static float RollOf(Slot slot, float roll, float shiftRoll) => slot == Slot.Shift && shiftRoll > 0 ? shiftRoll : roll;

        /// <summary>Vardiya raporu fişleri: VARDİYA, FON, ERZAK, MALZEME sırasıyla; rapor dosyalanınca <see cref="Unpin"/>.</summary>
        public void Pin(string[] texts, Color[] inks)
        {
            // Boş metin: o sayaca fiş asılmaz (operasyon raporu yalnız FON, ERZAK, MALZEME)
            for (int i = 0; i < texts.Length && i < modules.Length; i++) if (!string.IsNullOrEmpty(texts[i])) modules[i].Pin(texts[i], inks[i]);
        }

        public void Unpin() { foreach (var m in modules) if (m != null) m.Unpin(); }

        /// <summary>Bir sayacın fark fişinde dinlenme metni (KOS aşama 4: ERZAK'ta açlık, yarım tayın, karartma); null kaldırır.</summary>
        public void SetRest(Slot slot, string text, Color ink)
        {
            int i = (int)slot;
            if (modules != null && i < modules.Length && modules[i] != null) modules[i].SetRest(text, ink);
        }
    }
}
