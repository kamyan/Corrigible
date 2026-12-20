using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Editör fikstürlerinin baskın sürücüsü (tek kip: harekâtın her baskını tesis baskınıdır, <c>ResolveRaid</c> elle verilen sonucu yok
    /// sayar ve oda raporlanmadan reddeder). Süren baskını yürütür ve kapatır: <c>OpenRaidRoom</c> → tahtada kurulum ve hamle (makineler
    /// susturulur, hedef kırılır, ekip kapıdan çıkar, geri çekilme ya da tur sonu) → <c>AdvanceRaidRoom</c> → <c>ResolveRaid</c>.
    /// Simülasyona yalnız public komutlarla yazar (komutlar kayda <c>raid_room</c> ve <c>raidres</c> olarak girer, kayıttan aynen yeniden
    /// oynanır); tahta komutlar arasında yerel bir kopyadır. Baskın sahnesi yüklenmez. Hata olursa <see cref="InvalidOperationException"/>.
    /// Core testleri bu derlemeyi görmez (karşılığı <c>FacilityKit</c>); Desk testlerinin kendi kopyası <c>FacilityDeskKit.ResolveRaid</c>.
    /// <para>Ek 5 (Ek5-A7b, Ek5-V39): kanadın tek odası saldırı odasıdır (<see cref="Baskin.IsAttackRoom"/>). Bitiş Ek5-S7 (c) giriş
    /// kuralıyla: kaçışta kapıya basan uzman o an tesisten çıkar, herkes çıkınca ya da süre dolunca oda biter; süre dolarken tahtada kalan
    /// çıkamamış sayılır (rapor "l"). GEÇ saldırıda da savunmada da yoktur (Ek5-S8 a). Döngü yine
    /// <c>RaidRoomsClosed</c>'a kadar sürer (tek odada bir tur).</para>
    /// </summary>
    public static class RaidChainFixture
    {
        /// <summary>Baskının sonu.</summary>
        public enum End
        {
            /// <summary>Kazanır: saldırı odasında makineler kalkar, hedef kırılır ya da kasa açılır (kaçış başlar), ekip kapıdan çıkar.</summary>
            Win,
            /// <summary>Saldırı odasında kaçıştan önce geri çekilir (<c>Baskin.Retreat</c>; başarısız).</summary>
            Retreat,
            /// <summary>Saldırı odasında kaçıştan önce süre dolar: baskın kaybedilir (başarısız).</summary>
            Timeout,
        }

        /// <summary>Kadro üyesinin kaderi (kadro sırasıyla; verilmeyen <see cref="Returns"/>): ayakta döner, kaçışta kapıdan çıkar.</summary>
        public const int Returns = 0;
        /// <summary>Düşer ve tesiste kalır, ölür. Başarıda saldırı odasında kaçıştan önce, başarısızlıkta geri çekilmeden ya da süre dolmadan
        /// önce düşer. Ekipte Sedye varsa başarılı baskında ölmez, çıkarılır (Ek5-S76 a, kayıt 26); fikstürlerin kadrosunda Sedye yok.</summary>
        public const int Dies = 1;
        /// <summary>Geride kalır: kaçışta tahtada bekler, süre dolar, çıkamaz (rapor "l"; ölür). Yalnız başarılı baskında.</summary>
        public const int LeftBehind = 2;
        /// <summary>Düşer ve tesisten çıkarılır, yaşar (yatar). Yalnız başarılı baskında. Ek 5 (Ek5-V39, Ek5-S7 c): saldırı odasında
        /// kaçıştan önce düşer; kaçışta <see cref="Returns"/> kaderli bir uzman (önce taşıyıcı olmayan) onu kapıya sürükler, ikisi birlikte
        /// çıkar (rapor <c>Body</c> 2). Sedye'yle sürüklemeden de çıkardı (Ek5-S76 a, kayıt 26); bu yol Sedye'siz kadronundur. Her kurtarılan için bir
        /// dönen sürükleyen gerekir. Sürüm 15'te giriş odasında düşer, ekip dönüşte temiz odadan toplardı.</summary>
        public const int Rescued = 3;

        /// <summary>Süren baskını kazanır; kadro ayakta döner.</summary>
        public static void Win(Simulation sim) => Resolve(sim, End.Win);

        /// <summary><paramref name="success"/>: kazanır; değilse saldırı odasında geri çekilir. Kader <paramref name="fates"/>'te.</summary>
        public static void Resolve(Simulation sim, bool success, params int[] fates) => Resolve(sim, success ? End.Win : End.Retreat, fates);

        /// <summary>Süren ikmal baskınını kazanır; kadro ayakta döner. Kaçıştan önce iki uzman odanın büyük sandığını açar
        /// (<see cref="OpenBigCrate"/>; oda raporunun <c>Crate</c>'i, ödüle ek metal ve devre). Odada sandık yoksa hata.</summary>
        public static void WinWithCrate(Simulation sim) => Run(sim, End.Win, true, null);

        /// <summary>
        /// Süren baskını <paramref name="end"/> ile bitirir; kadronun kaderi <paramref name="fates"/>'te (kadro sırasıyla, verilmeyen
        /// <see cref="Returns"/>). Başarıda en az bir uzman dönmeli ve her <see cref="Rescued"/> için bir <see cref="Returns"/> gerekir;
        /// başarısızlıkta yalnız <see cref="Returns"/> ve <see cref="Dies"/>. İkmal görevinde yükü dönen ilk uzman taşır (önce Teknisyen).
        /// </summary>
        public static void Resolve(Simulation sim, End end, params int[] fates) => Run(sim, end, false, fates);

        static void Run(Simulation sim, End end, bool bigCrate, int[] fates)
        {
            if (sim?.S.Raid == null) throw new InvalidOperationException("Süren baskın yok.");
            if (!RaidChain.IsFacility(sim.S.Raid.Params)) throw new InvalidOperationException("Baskının odaları yok.");
            bool success = end == End.Win;
            int count = RaidChain.SquadCount(sim.S.Raid.Params);
            int Fate(int slot) => fates != null && slot < fates.Length ? fates[slot] : Returns;
            var slots = Enumerable.Range(0, count).ToList();
            if (!success && slots.Any(i => Fate(i) != Returns && Fate(i) != Dies))
                throw new InvalidOperationException("Başarısız baskında kader yalnız Returns ya da Dies olur.");
            if (success && slots.All(i => Fate(i) != Returns))
                throw new InvalidOperationException("Başarılı baskında en az bir uzman ayakta dönmeli.");
            if (success && slots.Count(i => Fate(i) == Rescued) > slots.Count(i => Fate(i) == Returns))
                throw new InvalidOperationException("Tek oda (Ek5-V39): her kurtarılan için bir dönen sürükleyen gerekir.");
            for (int guard = 0; guard < 8 && !sim.RaidRoomsClosed; guard++)
            {
                var B = sim.OpenRaidRoom();
                if (!Baskin.IsAttackRoom(B)) throw new InvalidOperationException("Saldırı odası değil: " + B.Room?.Id);
                Calm(B);
                Unspawn(B);
                if (!success)
                {
                    foreach (int i in slots.Where(i => Fate(i) == Dies)) Down(B, i);
                    if (end == End.Retreat) { if (B.Phase == "player" && !Baskin.Retreat(B)) throw new InvalidOperationException("Geri çekilme reddedildi: " + B.Room.Id); }
                    else RunOut(B, false);
                }
                else
                {
                    if (bigCrate) OpenBigCrate(B);
                    if (!B.Escape)
                    {
                        // Kaçıştan önce: ölecek ve kurtarılacak düşer, hedef kırılır (ikmalde kasa açılır), kaçış başlar
                        foreach (int i in slots.Where(i => Fate(i) == Dies || Fate(i) == Rescued)) Down(B, i);
                        foreach (var t in Baskin.TargetsLeft(B)) Baskin.CellAt(B, t.X, t.Y).O = null;
                        if (Baskin.IsLoot(B))
                        {
                            var carriers = Standing(B).Where(u => Fate(u.Slot) == Returns).ToList();
                            if (carriers.Count == 0) throw new InvalidOperationException("Yükü taşıyacak uzman yok.");
                            B.Carrier = (carriers.FirstOrDefault(u => u.Type == "tek") ?? carriers[0]).Id;
                        }
                        B.Escape = true;
                    }
                    // Kurtarılan: dönen bir uzman (önce taşıyıcı olmayan) gövdeyi kapıya sürükler; ikisi de çıkar
                    foreach (int i in slots.Where(i => Fate(i) == Rescued))
                    {
                        var body = B.Units.FirstOrDefault(u => Baskin.IsSpecialist(u) && u.Slot == i);
                        if (body == null || !Baskin.LyingBody(body)) continue;
                        var draggers = Standing(B).Where(u => Fate(u.Slot) == Returns).ToList();
                        if (draggers.Count == 0) throw new InvalidOperationException("Kurtarılanı sürükleyecek uzman yok: kadro " + i);
                        DragOut(B, draggers.FirstOrDefault(u => u.Id != B.Carrier) ?? draggers[0], body);
                    }
                    // Geride kalan tahtada bekler (kapı karesindeyse önce kapı dışına çekilir); dönenler kapıya basar ve çıkar
                    foreach (var u in Standing(B).Where(u => Fate(u.Slot) == LeftBehind && Baskin.IsGateTile(B, u.X, u.Y)))
                    {
                        var spot = Tiles().First(t => Free(B, t, null) && !Baskin.IsGateTile(B, t.X, t.Y));
                        u.X = spot.X;
                        u.Y = spot.Y;
                    }
                    foreach (var u in Standing(B).Where(u => Fate(u.Slot) != LeftBehind))
                        if (B.Phase == "player") ToGate(B, u);
                    // Geride kalan: süre dolar, tahtada kalan çıkamaz ("l")
                    if (B.Phase == "player" && Standing(B).Count > 0) RunOut(B, true);
                    if (B.Phase == "player") throw new InvalidOperationException("Oda bitmedi: " + B.Room.Id);
                }
                var filed = sim.AdvanceRaidRoom(sim.RaidRoomReport(B));
                if (!filed.Ok) throw new InvalidOperationException("Oda raporu: " + filed.Msg);
            }
            if (!sim.RaidRoomsClosed) throw new InvalidOperationException("Oda zinciri bitmedi.");
            var resolved = sim.ResolveRaid(new RaidResult { Reason = "" });
            if (!resolved.Ok) throw new InvalidOperationException("Sonuç: " + resolved.Msg);
            if (sim.S.RaidLog[sim.S.RaidLog.Count - 1].Success != success)
                throw new InvalidOperationException(success ? "Baskın kazanılmadı." : "Baskın kaybedilmedi.");
        }

        /// <summary>Bekleyen sunucu ödülünü komutla seçer (kartlı oyunda bekleyen ödül sonraki emri kilitler); yoksa false.</summary>
        public static bool ChooseReward(Simulation sim, string choice = FacilityGear.ChoiceRecipe)
        {
            string region = sim?.Facility?.PendingReward;
            if (string.IsNullOrEmpty(region)) return false;
            var r = sim.ChooseServerReward(region, choice);
            if (!r.Ok) throw new InvalidOperationException("Sunucu ödülü: " + r.Msg);
            return true;
        }

        // ---------------------------------------------------------------- tahta (yerel kopya; komutlar arası)

        /// <summary>Makineleri devre dışı bırakır, uyanmayı kapatır: kurulan kareler bozulmasın.</summary>
        static void Calm(Baskin.BState B)
        {
            foreach (var e in B.Units.Where(u => u.Side == 'e' && !u.Dead)) { e.Dead = true; e.Intent = null; }
            B.Spawns.Clear();
            B.SpawnPerTurn = 0;
        }

        /// <summary>Kopya dolaplarını kaldırır: makine uyanmaz.</summary>
        static void Unspawn(Baskin.BState B)
        {
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).O?.K == "spawner") Baskin.CellAt(B, x, y).O = null;
        }

        /// <summary>Tahtadaki ayaktaki uzmanlar, kadro sırasıyla (köpek, aygıt ve tutsak değil).</summary>
        static List<Baskin.Unit> Standing(Baskin.BState B) =>
            B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u)).OrderBy(u => u.Slot).ToList();

        /// <summary>Tahtanın bütün kareleri (satır satır).</summary>
        static IEnumerable<Baskin.Pt> Tiles() => Enumerable.Range(0, Baskin.N * Baskin.N).Select(k => new Baskin.Pt(k % Baskin.N, k / Baskin.N));

        /// <summary>Kare tahtada, duvar ve nesne değil, üstünde (<paramref name="self"/> dışında) çıkmamış birim yok.</summary>
        static bool Free(Baskin.BState B, Baskin.Pt t, Baskin.Unit self)
        {
            if (t.X < 0 || t.Y < 0 || t.X >= Baskin.N || t.Y >= Baskin.N) return false;
            var c = Baskin.CellAt(B, t.X, t.Y);
            var o = Baskin.UnitAt(B, t.X, t.Y);
            return c.T != "wall" && c.O == null && (o == null || o == self);
        }

        /// <summary>Kadro sırasıyla uzmanı düşürür (tahtada ayaktaysa): plaka ve buz karşılamaz, can 0.</summary>
        static void Down(Baskin.BState B, int slot)
        {
            var u = B.Units.FirstOrDefault(v => Baskin.IsSpecialist(v) && v.Slot == slot && Baskin.OnBoard(v));
            if (u == null) return;
            u.Armor = 0; u.Ice = 0; u.Hp = 0; u.Dead = true;
        }

        /// <summary>
        /// Büyük sandığı açar (iki kişilik iş, belge §4.5): ayaktaki ilk iki uzman sandığın birimsiz komşu karelerine konur (kurulum), sonra
        /// gerçek eylemle (<c>Baskin.ActJoint</c>) biri tutar, öbürü açar.
        /// </summary>
        static void OpenBigCrate(Baskin.BState B)
        {
            foreach (var t in Tiles().Where(t => Baskin.CellAt(B, t.X, t.Y).Crate))
            {
                var pair = Standing(B).Take(2).ToList();
                var spots = Tiles().Where(n => Math.Max(Math.Abs(n.X - t.X), Math.Abs(n.Y - t.Y)) == 1 && Free(B, n, null)
                                               && Baskin.CellAt(B, n.X, n.Y).Door == 0 && Baskin.CellAt(B, n.X, n.Y).Vent == 0).Take(2).ToList();
                if (pair.Count < 2 || spots.Count < 2) continue;
                for (int i = 0; i < 2; i++) { pair[i].X = spots[i].X; pair[i].Y = spots[i].Y; }
                foreach (var u in pair)
                    if (!Baskin.DoAction(B, u.Id, Baskin.ActJoint, t.X, t.Y)) throw new InvalidOperationException("Büyük sandık eylemi reddedildi: " + B.Room?.Id);
                if (B.CrateOpen) return;
            }
            throw new InvalidOperationException("Büyük sandık açılmadı: " + B.Room?.Id);
        }

        /// <summary>Uzmanı birimsiz bir kapı karesine koyar ve kapıya girdirir (saldırı odasının kaçışında: tesisten çıkar).</summary>
        static void ToGate(Baskin.BState B, Baskin.Unit u)
        {
            var free = Baskin.GateTiles(B).Where(g => { var o = Baskin.UnitAt(B, g.X, g.Y); return o == null || o == u; }).ToList();
            if (free.Count == 0) throw new InvalidOperationException("Boş kapı karesi yok: " + B.Room?.Id);
            u.X = free[0].X;
            u.Y = free[0].Y;
            if (!Baskin.EnterGate(B, u.Id)) throw new InvalidOperationException("Kapıya girilemedi: " + B.Room?.Id);
        }

        /// <summary>
        /// Yatan gövdeyi saldırı odasının kaçışında kapıdan sürükleyerek çıkarır (Ek5-V39, S7 c): kapı karelerindeki öbür birimler kapıdan
        /// uzak boş bir kareye çekilir; sürükleyen boş bir kapı karesinin kapı olmayan komşusuna, gövde onun kapı olmayan öbür komşusuna
        /// konur (kurulum), sonra gerçek sürükleme (<c>Baskin.ActDrag</c>) o kapı karesine: ikisi de çıkar (gövde Out; rapor <c>Body</c> 2).
        /// <c>FacilityDeskKit.DragOut</c>'un istisnalı karşılığı.
        /// </summary>
        static void DragOut(Baskin.BState B, Baskin.Unit dragger, Baskin.Unit body)
        {
            if (!Baskin.IsFinalExit(B)) throw new InvalidOperationException("Sürükleyerek çıkarma saldırı odasının kaçışında: " + B.Room?.Id);
            foreach (var g in Baskin.GateTiles(B))
            {
                var o = Baskin.UnitAt(B, g.X, g.Y);
                if (o == null || o == dragger || o == body) continue;
                var spot = Tiles().First(t => Free(B, t, null) && !Baskin.IsGateTile(B, t.X, t.Y) && Math.Abs(t.X - g.X) + Math.Abs(t.Y - g.Y) > 2);
                o.X = spot.X; o.Y = spot.Y;
            }
            foreach (var g in Baskin.GateTiles(B))
            {
                var og = Baskin.UnitAt(B, g.X, g.Y);
                if (og != null && og != dragger && og != body) continue;
                foreach (var d in Baskin.Dirs)
                {
                    var n = new Baskin.Pt(g.X + d[0], g.Y + d[1]);
                    if (Baskin.IsGateTile(B, n.X, n.Y) || !Free(B, n, dragger)) continue;
                    foreach (var e in Baskin.Dirs)
                    {
                        var m = new Baskin.Pt(n.X + e[0], n.Y + e[1]);
                        if (m.X == g.X && m.Y == g.Y || Baskin.IsGateTile(B, m.X, m.Y) || !Free(B, m, dragger)) continue;
                        dragger.X = n.X; dragger.Y = n.Y;
                        body.X = m.X; body.Y = m.Y;
                        if (!Baskin.ActionTargets(B, dragger, Baskin.ActDrag, body.Id).Any(t => t.X == g.X && t.Y == g.Y)) continue;
                        if (!Baskin.DoAction(B, dragger.Id, Baskin.ActDrag, g.X, g.Y, body.Id)) throw new InvalidOperationException("Sürükleme reddedildi: " + B.Room?.Id);
                        if (!dragger.Out || !body.Out) throw new InvalidOperationException("Sürükleyen ve gövde çıkmadı: " + B.Room?.Id);
                        return;
                    }
                }
            }
            throw new InvalidOperationException("Kapıya sürükleme yeri yok: " + B.Room?.Id);
        }

        /// <summary>Tur sonu verir (makineler susturulur) ta ki süre dolup evre biter (<paramref name="untilEmpty"/>: ya da tahtada
        /// ayakta uzman kalmaz). Evre bitmezse hata.</summary>
        static void RunOut(Baskin.BState B, bool untilEmpty)
        {
            for (int t = 0; t < 40 && B.Phase == "player" && (!untilEmpty || Standing(B).Count > 0); t++)
            {
                if (!Baskin.EndTurn(B)) throw new InvalidOperationException("Tur sonu reddedildi: tur " + B.Turn);
                Calm(B);
            }
            if (B.Phase == "player" && (!untilEmpty || Standing(B).Count > 0)) throw new InvalidOperationException("Süre dolmadı: " + B.Room?.Id);
        }
    }
}
