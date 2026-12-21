using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// İLK KEZ notlarının durumu (21 Aralık 2026, Docs/OGRETICI-TASARIMI.md §5, Ö-K6, Ö-K10): açık not, görülenler (kayda bağlı,
    /// <see cref="GuideStore"/>), baskında tur sınırı. Notu <c>SiginakTutorial</c> çizer (rehberle aynı not ve işaretçi); burası yalnız seçer
    /// ve hatırlar. Sıra <see cref="FirstTimeCatalog"/>'un sırasıdır. Simülasyonu yalnız okur.
    /// <para>Kurallar: baskında not yalnız oyuncunun evresinde açılır; bir oyuncu evresinde en çok bir not görülür (rehberin eski dört notu
    /// hariç, <see cref="FirstTimeEntry.Legacy"/>). Masada bir not, baskın açık değilken. Baskın biter ya da kapanırsa açık not görülmedi
    /// sayılır, sonra yine çıkar.</para>
    /// </summary>
    public sealed class FirstTimeNotes
    {
        /// <summary>Editörde notları test kayıt klasöründe de açar (SessionState; PlayMode testlerinin İLK KEZ örnekleri ve kareler).</summary>
        public const string OnKey = "Corrigible.FirstTimeOn";

        /// <summary>Öğretici baskının kendi notlarıyla anlattıkları (Ö6): orada görülünce sessizce görüldü sayılır.</summary>
        public static readonly string[] TaughtInTutorial = { "firstStation", "firstLoot", "firstEscape" };

        readonly HashSet<string> seen = new HashSet<string>();
        object limitRaid;
        int limitTurn = -1, openedTurn = -1;

        public readonly FirstTimeContext Context = new FirstTimeContext();
        /// <summary>Açık not (yoksa null).</summary>
        public FirstTimeEntry Current { get; private set; }
        /// <summary>Görülenler (kayda yazılmamış olanlar da).</summary>
        public IReadOnlyCollection<string> Seen => seen;
        /// <summary>Kayda yazılmamış görülen var.</summary>
        public bool Dirty { get; private set; }

        /// <summary>
        /// Editörde test kayıt klasörü (SessionState "Corrigible.TestStorage") açıkken yeni notlar kapalıdır: PlayMode testleri ve kare
        /// zincirleri notsuz koşar (<see cref="OnKey"/> açar). Rehberin eski dört notu rehber sürerken bundan etkilenmez. Oyunda hep açık.
        /// </summary>
        public static bool Muted
        {
            get
            {
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool(OnKey, false)) return false;
                return !string.IsNullOrEmpty(UnityEditor.SessionState.GetString("Corrigible.TestStorage", ""));
#else
                return false;
#endif
            }
        }

        /// <summary>Yeni harekât ya da yüklenen kayıt: görülenler dosyadan (yoksa boş).</summary>
        public void Reset(IEnumerable<string> ids = null)
        {
            seen.Clear(); Current = null; limitRaid = null; limitTurn = -1; openedTurn = -1; Dirty = false;
            if (ids != null) foreach (var id in ids) if (!string.IsNullOrEmpty(id)) seen.Add(id);
        }

        public bool HasSeen(string id) => seen.Contains(id);

        /// <summary>
        /// Açık not yoksa sıradakini seçer (<see cref="Context"/> doldurulmuş olmalı). <paramref name="legacy"/>: rehberin eski dört notu;
        /// <paramref name="fresh"/>: öbür baskın notları; <paramref name="desk"/>: masa notları (baskın açık değilken).
        /// </summary>
        public FirstTimeEntry Pick(bool legacy, bool fresh, bool desk)
        {
            var c = Context;
            if (Current != null)
            {
                if (!Current.Live || c.Sim != null && Current.Holds(c)) return Current;
                Current = null;
            }
            if (c.Sim == null) return null;
            if (c.Raid != null)
            {
                if (c.Raid.Phase != "player") return null;
                bool spent = limitRaid != null && ReferenceEquals(limitRaid, c.Sim.S.Raid) && limitTurn == c.Raid.Turn;
                foreach (var e in FirstTimeCatalog.Raid)
                {
                    if (seen.Contains(e.Id) || (e.Legacy ? !legacy : !fresh || spent)) continue;
                    if (e.Holds(c)) { openedTurn = c.Raid.Turn; return Current = e; }
                }
                return null;
            }
            if (!desk) return null;
            foreach (var e in FirstTimeCatalog.Desk)
                if (!seen.Contains(e.Id) && e.Holds(c)) return Current = e;
            return null;
        }

        /// <summary>ANLADIM: açık not görüldü; baskındaysa bu oyuncu evresinde yeni not açılmaz.</summary>
        public void Acknowledge()
        {
            if (Current == null) return;
            seen.Add(Current.Id); Dirty = true;
            // Sınır notun açıldığı evreye yazılır: makineler oynarken (tahta sonraki tura geçmişken) kapatılan not sıradaki evreyi boş bırakmasın
            if (Context.Raid != null && Context.Sim != null) { limitRaid = Context.Sim.S.Raid; limitTurn = openedTurn; }
            Current = null;
        }

        /// <summary>Açık not görülmeden kapanır (baskın bitti ya da kapandı, masadan baskına geçildi): sonra yine çıkar.</summary>
        public void Drop() => Current = null;

        /// <summary>Koşulu tutan notları göstermeden görüldü sayar (öğretici baskının anlattıkları).</summary>
        public void MarkTaught(IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                if (seen.Contains(id)) continue;
                var e = Find(id);
                if (e != null && e.Holds(Context)) { seen.Add(id); Dirty = true; }
            }
        }

        /// <summary>Görülenler kayda yazıldı.</summary>
        public void Saved() => Dirty = false;

        public static FirstTimeEntry Find(string id) => FirstTimeCatalog.All.FirstOrDefault(e => e.Id == id);
    }
}
