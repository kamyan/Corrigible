using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Bir geçişin telsiz raporunun zamanı (geliştirici, 23 Aralık 2026 akşamı): satırlar sırayla yazılır, her satır yazılıp bittikten sonra
    /// <see cref="CrtRevealTimeline.LinePause"/> beklenir, son satırın beklemesinden sonra kesme gelir.
    /// <para>
    /// Sayfalar (geliştirici, 24 Aralık 2026): sayfası 0 olan satır (açılış) kesmeye dek kalır; öteki satırlar sayfalarıyla gelir. Yeni sayfanın
    /// ilk satırı gelirken önceki sayfa beklemesinin sonunda silinir, yeni satır <see cref="CrtRevealTimeline.PageGap"/> sonra başlar. Ekranda
    /// sayfa 0'ın satırları üstte, sayfanın satırları altında (<see cref="Slot"/>); yerleşim en kalabalık sayfaya göre (<see cref="Slots"/>).
    /// </para>
    /// Rapor fragmandakinden uzun sürer;
    /// aradaki fark (<see cref="Stretch"/>) kadar çizelge <see cref="CrtRevealTimeline.Hold"/>'da bekler, kesmeye hazırlık ve sonrası
    /// fragmandaki sürelerle oynar. Anlar geçişin gerçek saniyesidir; <see cref="Canon"/> çizelge saatine çevirir. Durum tutmaz.
    /// </summary>
    public sealed class CrtRevealSchedule
    {
        readonly float[] start, end, clear;
        readonly int[] page, slot;
        readonly List<float> clears = new List<float>();

        /// <param name="lengths">Satırların harf sayısı, gösterilecek sırayla.</param>
        /// <param name="pages">Satırların sayfası (0 kesmeye dek kalır); yoksa bütün satırlar kalır.</param>
        public CrtRevealSchedule(IReadOnlyList<int> lengths, IReadOnlyList<int> pages = null)
        {
            int n = lengths?.Count ?? 0;
            start = new float[n];
            end = new float[n];
            clear = new float[n];
            page = new int[n];
            slot = new int[n];
            for (int i = 0; i < n; i++) page[i] = pages != null && i < pages.Count ? Mathf.Max(0, pages[i]) : 0;
            int fixedRows = 0;
            for (int i = 0; i < n; i++) if (page[i] == 0) slot[i] = fixedRows++;
            float at = CrtRevealTimeline.FirstLine;
            int shown = 0, inPage = 0, most = 0;
            for (int i = 0; i < n; i++)
            {
                clear[i] = float.PositiveInfinity;
                if (page[i] > 0)
                {
                    if (shown > 0 && page[i] != shown)
                    {
                        // Önceki sayfa beklemesinin sonunda silinir, yeni sayfa kısa bir boşluktan sonra
                        for (int k = 0; k < i; k++) if (page[k] == shown && float.IsPositiveInfinity(clear[k])) clear[k] = at;
                        clears.Add(at);
                        at += CrtRevealTimeline.PageGap;
                        inPage = 0;
                    }
                    shown = page[i];
                    slot[i] = fixedRows + inPage++;
                    most = Mathf.Max(most, inPage);
                }
                start[i] = at;
                end[i] = at + CrtRevealTimeline.Typing(lengths[i]);
                at = end[i] + CrtRevealTimeline.LinePause;
            }
            Slots = fixedRows + most;
            // Son satırın beklemesi bitince kesme; fragmanın kesmesinden erken gelmez
            float cut = n > 0 ? end[n - 1] + CrtRevealTimeline.LinePause : CrtRevealTimeline.ReportEnd;
            Stretch = Mathf.Max(0, cut - CrtRevealTimeline.ReportEnd);
        }

        /// <summary>Satırların yazısından (düz metin: harf sayısı dizginin uzunluğu).</summary>
        public static CrtRevealSchedule For(IReadOnlyList<string> lines, IReadOnlyList<int> pages = null)
        {
            var lengths = new int[lines?.Count ?? 0];
            for (int i = 0; i < lengths.Length; i++) lengths[i] = lines[i]?.Length ?? 0;
            return new CrtRevealSchedule(lengths, pages);
        }

        public int Count => start.Length;

        /// <summary>Ekranda aynı anda en çok kaç satırın yeri gerekir (sayfa 0'ın satırları ve en kalabalık sayfa).</summary>
        public int Slots { get; }

        /// <summary>Satırın sayfası (0: açılış, kesmeye dek kalır).</summary>
        public int Page(int line) => page[line];

        /// <summary>Satırın ekrandaki sırası (0 en üst; <see cref="CrtRadioPanel.LineYOf"/>).</summary>
        public int Slot(int line) => slot[line];

        /// <summary>Satırın silindiği an (sayfası değişince); kalan satırda sonsuz (kesmeyle kapanır).</summary>
        public float ClearAt(int line) => clear[line];

        /// <summary>Sayfaların silindiği anlar, sırayla.</summary>
        public IReadOnlyList<float> Clears => clears;

        /// <summary>Satır <paramref name="t"/> anında ekranda mı (ilk harfi yazılmış, silinmemiş).</summary>
        public bool Shown(int line, float t) => t >= start[line] && t < clear[line];

        /// <summary>Silinmeden önceki sönüş: 1, silinmeden <see cref="CrtRevealTimeline.ClearFade"/> önce 0'a iner.</summary>
        public float Fade(int line, float t) =>
            float.IsPositiveInfinity(clear[line]) ? 1 : 1 - CrtRevealTimeline.Smooth(clear[line] - CrtRevealTimeline.ClearFade, clear[line], t);

        /// <summary>
        /// Yazma imlecinin satırı: son başlamış satır (sonunda). O satır sönerken -1 (imleç yok). Sayfa arasında yeni sayfanın ilk satırı,
        /// <paramref name="atStart"/> doğru: imleç satırın başında bekler, açılışa geri çıkmaz. İlk satırdan önce ve son silinen satırdan
        /// sonra satır yoksa -1.
        /// </summary>
        public int CursorLine(float t, out bool atStart)
        {
            atStart = false;
            int last = -1;
            for (int i = 0; i < start.Length; i++) if (t >= start[i]) last = i;
            if (last < 0) return -1;
            if (t < clear[last]) return Fade(last, t) < 1 ? -1 : last;
            if (last + 1 >= start.Length) return -1;
            atStart = true;
            return last + 1;
        }

        /// <summary>Raporun fragmandakinden uzun sürdüğü kadar (sn); çizelge bu kadar <see cref="CrtRevealTimeline.Hold"/>'da bekler.</summary>
        public float Stretch { get; }

        /// <summary>Satırın ilk harfinin yazıldığı an.</summary>
        public float LineStart(int line) => start[line];

        /// <summary>Satırın yazılıp bittiği an (son harfin göründüğü an); beklemesi buradan başlar, makineleri buradan sonra belirir.</summary>
        public float LineEnd(int line) => end[line];

        /// <summary>Kesme (son satırın beklemesinin sonu), büyümenin başı, tahtanın yerine oturduğu an, HUD'un tam açıldığı an.</summary>
        public float ReportEnd => Real(CrtRevealTimeline.ReportEnd);
        public float GrowStart => Real(CrtRevealTimeline.GrowStart);
        public float End => Real(CrtRevealTimeline.End);
        public float HudEnd => Real(CrtRevealTimeline.HudEnd);

        /// <summary>Gerçek an → çizelge anı: <see cref="CrtRevealTimeline.Hold"/>'a dek aynı, sonra <see cref="Stretch"/> kadar bekler, sonra kayık akar.</summary>
        public float Canon(float t) => t <= CrtRevealTimeline.Hold ? t : t < CrtRevealTimeline.Hold + Stretch ? CrtRevealTimeline.Hold : t - Stretch;

        /// <summary>Çizelge anı → gerçek an (<see cref="Canon"/>'un tersi; bekleme anı <see cref="CrtRevealTimeline.Hold"/>'un kendisi).</summary>
        public float Real(float canonical) => canonical <= CrtRevealTimeline.Hold ? canonical : canonical + Stretch;

        /// <summary>Satırın <paramref name="t"/> anında görünen harf sayısı.</summary>
        public int Typed(int line, int length, float t) => CrtRevealTimeline.Typed(start[line], length, t);

        /// <summary>Satır okunurken sesin düzeyi 0–1.</summary>
        public float Voice(int line, int length, float t) => CrtRevealTimeline.Voice(start[line], length, t);
    }
}
