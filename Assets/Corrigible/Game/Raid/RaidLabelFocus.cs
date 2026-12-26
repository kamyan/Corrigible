using System;
using Corrigible.Core;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 5 · Ek5-D1a: tahta etiketlerinin odağı (PROMPT_rev6_ek5.md §3.6 "Görünürlük kuralı"). Düz veri ve saf kural: hangi etiket hangi
    /// durumda görünür. Odağı baskının veri kaynağı kurar (seçim, üstüne gelinen kare, Alt / SIRA, makine evresinin sırası ve vuruşları) ve
    /// tahtaya verir (<see cref="RaidBoard3D.SetLabelFocus"/>); tahta her etiketini kendi kuralıyla açar (Ek5-D1b). Yalnız sunum:
    /// simülasyona dokunmaz, komut ve kayıt üretmez.
    /// <para>Tablonun satırları: piyon etiketi <see cref="PawnLabel"/> · makine etiketi ve sıra kutusu <see cref="MachineLabel"/>,
    /// <see cref="MachineOrder"/> · bütün makinelerin sıra kutuları (Alt) <see cref="MachineOrder"/> = <see cref="OrderBox.Bare"/> ·
    /// bina / nesne etiketi <see cref="PlaceLabel"/> (§7.2: kural etiketi de) · niyet okları <see cref="IntentArrows"/>, hedef ve kapı
    /// kareleri <see cref="GroundTiles"/> · yürüyüş kareleri, yol, seçim halkası <see cref="WalkMarks"/>. Tabloda olmayan rehber sekmesi
    /// (R01) <see cref="GuideTab"/>.</para>
    /// </summary>
    public struct RaidLabelFocus : IEquatable<RaidLabelFocus>
    {
        /// <summary>Oyuncunun evresi, makine evresi, sonuç kartı.</summary>
        public enum Stage { Player, Machines, Over }

        /// <summary>Makinenin sıra kutusu: yok; etiketin soluna bitişik (tasarım <c>sr7.js</c>: −22 px); etiketsiz tek başına (Alt: −24 px).</summary>
        public enum OrderBox { None, Attached, Bare }

        /// <summary>Seçili birimin kimliği (uzman, köpek ya da tutsak); 0 yok.</summary>
        public int SelectedUnit;
        /// <summary>Üstüne gelinen kare; yoksa null.</summary>
        public (int x, int y)? HoverTile;
        /// <summary>Alt ya da SIRA basılı (basılı tutma; tıklama kalıcı açmaz, Ek5-S25).</summary>
        public bool ShowAllOrders;
        /// <summary>Makine evresinde sırası gelen makinenin kimliği; 0 yok.</summary>
        public int ActiveMachine;
        /// <summary>Bu hamlede vurulan birimler (kimlik; null ya da boş yok). Süre saniye değil hamledir (Ek5-V24): sıradaki makinenin
        /// hamlesi başlayınca ya da canlandırma bitince boşalır. Dizi değiştirilmez, yenisi yazılır (<see cref="After"/>).</summary>
        public int[] RecentHits;
        public Stage Phase;

        // ---------------------------------------------------------------- kurallar (PROMPT §3.6, satır satır)

        /// <summary>Piyon etiketi: üstüne gelinince ya da vurulduğu hamle boyunca (R04). Seçili kişinin canı kartındadır, etiketi açılmaz
        /// (SonSalter_BaskinYenileme hedef/ekran_1, 2 ve 4).</summary>
        public bool PawnLabel(int unit, int x, int y) => Phase != Stage.Over && unit > 0 && (Hovers(x, y) || WasHit(unit));

        /// <summary>Makine etiketi (sıra kutusu bitişik): üstüne gelinince; makine evresinde sırası geldiğinde.</summary>
        public bool MachineLabel(int unit, int x, int y) =>
            Phase != Stage.Over && unit > 0 && (Hovers(x, y) || Phase == Stage.Machines && unit == ActiveMachine);

        /// <summary>Makinenin sıra kutusu: etiketi açıksa bitişik; Alt basılıysa öteki makinelerde etiketsiz; yoksa kapalı. Niyeti olmayan
        /// makinenin sırası yoktur (çağıran sorar).</summary>
        public OrderBox MachineOrder(int unit, int x, int y) =>
            MachineLabel(unit, x, y) ? OrderBox.Attached : ShowAllOrders && Phase != Stage.Over && unit > 0 ? OrderBox.Bare : OrderBox.None;

        /// <summary>Bina, nesne, kapı ve kural etiketi: yalnız üstüne gelinince (seçim ve Alt açmaz).</summary>
        public bool PlaceLabel(int x, int y) => Phase != Stage.Over && Hovers(x, y);

        /// <summary>Rehber sekmesi: rehber bir kareyi gösterdikçe (seçim, imleç ve Alt değiştirmez); sonuç kartında kapalı.</summary>
        public bool GuideTab => Phase != Stage.Over;

        /// <summary>Niyet okları: her zaman; yalnız sonuç kartında etiketlerle birlikte gizlenir (<see cref="RaidBoard3D.LabelsHidden"/>).</summary>
        public bool IntentArrows => Phase != Stage.Over;

        /// <summary>Hedef kareleri ve kapı kareleri: her zaman.</summary>
        public bool GroundTiles => true;

        /// <summary>Yürüyüş kareleri, yol ve seçim halkası: kişi seçiliyken.</summary>
        public bool WalkMarks => Phase == Stage.Player && SelectedUnit > 0;

        public bool Hovers(int x, int y) => HoverTile is (int hx, int hy) && hx == x && hy == y;
        public bool WasHit(int unit) => RecentHits != null && Array.IndexOf(RecentHits, unit) >= 0;

        // ---------------------------------------------------------------- canlandırmanın ilerletmesi

        /// <summary>
        /// Canlandırılan efektten sonraki odak: makinenin sırası (<c>attack</c>; suda sönen niyet <c>flooded</c>) önceki hamlenin vuruşlarını
        /// kapatır ve makine evresinde o makineyi etkin yapar; birime gelen darbe (<c>dmg</c>, zırh plakası <c>plate</c>, buz kabuğu <c>ice</c>)
        /// vurulanlara ekler; tahtadan kalkan birim odaktan çıkar (etiketi düşüşle birlikte kalkar). Nesneye gelen darbe (Unit 0) sayılmaz.
        /// </summary>
        public RaidLabelFocus After(Baskin.Fx fx)
        {
            var next = this;
            if (fx == null || fx.Unit <= 0) return next;
            switch (fx.K)
            {
                case "attack":
                case "flooded":
                    next.RecentHits = null;
                    if (Phase == Stage.Machines) next.ActiveMachine = fx.Unit;
                    break;
                case "dmg":
                case "plate":
                case "ice":
                    if (!WasHit(fx.Unit))
                    {
                        int n = RecentHits?.Length ?? 0;
                        var hits = new int[n + 1];
                        if (n > 0) Array.Copy(RecentHits, hits, n);
                        hits[n] = fx.Unit;
                        next.RecentHits = hits;
                    }
                    break;
                default:
                    if (!LeavesBoard(fx)) break;
                    if (ActiveMachine == fx.Unit) next.ActiveMachine = 0;
                    if (WasHit(fx.Unit)) next.RecentHits = RecentHits.Length == 1 ? null : Array.FindAll(RecentHits, id => id != fx.Unit);
                    break;
            }
            return next;
        }

        /// <summary>Efekt birimi tahtadan kaldırıyor mu (ölüm, kenardan düşüş, köpeğin ve aygıtın düşmesi, sökülme, tahliye).
        /// Etiketi düşüşle birlikte kalkar: odaktan burada çıkar, tahta da kaldırır (<see cref="RaidBoard3D.Animate"/>).</summary>
        public static bool LeavesBoard(Baskin.Fx fx) =>
            fx != null && fx.Unit > 0 && fx.K is "die" or "fall" or "scrap" or "dog-down" or "device-break" or "evac";

        /// <summary>Hamle bitti (makinelerin sırası ya da canlandırma tamam): etkin makine ve vurulanlar kalmaz.</summary>
        public RaidLabelFocus MoveOver()
        {
            var next = this;
            next.ActiveMachine = 0;
            next.RecentHits = null;
            return next;
        }

        public bool Equals(RaidLabelFocus o)
        {
            if (SelectedUnit != o.SelectedUnit || ShowAllOrders != o.ShowAllOrders || ActiveMachine != o.ActiveMachine || Phase != o.Phase ||
                !Nullable.Equals(HoverTile, o.HoverTile)) return false;
            int n = RecentHits?.Length ?? 0;
            if (n != (o.RecentHits?.Length ?? 0)) return false;
            for (int i = 0; i < n; i++) if (RecentHits[i] != o.RecentHits[i]) return false;
            return true;
        }

        public override bool Equals(object obj) => obj is RaidLabelFocus o && Equals(o);
        public override int GetHashCode() => (SelectedUnit, HoverTile, ShowAllOrders, ActiveMachine, RecentHits?.Length ?? 0, Phase).GetHashCode();
    }
}
