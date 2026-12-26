using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Baskının tek işareti (ilk saatler planı, aşama 2; Docs/ILK-SAATLER-PLANI.md). Yeri <see cref="RaidJobFinder"/>'dan: sıradaki kişi, onun
    /// kartındaki satır ya da tahtadaki yer (kasa, düşen kişi, kapı, yürünecek kareler); satır kuruluysa işe yarar hedef kareler; kimsenin
    /// işi kalmadıysa EMRİ İLET. Zamanı <see cref="CueClock"/> tutar (40 sn'de kımıldar, 90 sn'de ekip tek cümle söyler; fare gezerken sayılmaz).
    /// <para>
    /// İki haber işaretin önüne geçer: bir istasyon yıkılınca kalanlar birlikte yanıp söner; ilk baskınlarda bir makine ilk kez istasyona
    /// nişan alınca o istasyon titrer (amber yanmaz: kırmızı ok ve kesik kare zaten orada). Yalnız sunumdur: komut vermez, kayda ve tahtaya yazmaz, hiçbir şeyi kilitlemez.
    /// </para>
    /// <para>
    /// 26 Aralık 2026: ilk baskının başında üç adımlık tanıtım (<see cref="Tour"/>): ekip, hedef, istasyonlar; her biri 3 sn yanar, yanında kısa
    /// bir pencere durur (<see cref="RaidGuidePopupView"/>), onay istemeden geçer. Sonra her tür işaret baskında toplam 3 sn (<c>showS</c>)
    /// yanar ve susar (tanıtımın gösterdiği kişi ve hedef hiç yanmaz); yeniden ancak uzun durunca. Bir baskın bitiren oyuncuda hep yalnız uzun durunca; yerdeki arkadaş hep hemen.
    /// </para>
    /// <para>
    /// Görünüşü (SonSalter_IlkSaatler PROMPT §2) yerin türünden: kare, nesne, kişi, düşen kişi (<see cref="RaidCueLook"/>), çıkış kapısının konturu,
    /// kartın satırı, düğmenin dışı. Satır kurulunca amber aynı karede hedeflere geçer (<see cref="CueClock.Frame.Carry"/>).
    /// </para>
    /// </summary>
    public sealed class RaidCue : MonoBehaviour
    {
        const string K = "hud.ek5.cue.", G = "hud.ek5.tour.";
        /// <summary>Bu kadar baskın bitiren oyuncu işareti biliyor: ancak uzun durunca yanar.</summary>
        const int KnownAfter = 1;
        /// <summary>Tanıtımın adımları: ekip, hedef (kasa ya da sunucular), istasyonlar.</summary>
        const int TourSteps = 3;

        [SerializeField] RaidDataSource source;
        [SerializeField] RaidBoard3D board;
        [SerializeField] RaidHudView hud;

        readonly CueClock clock = new CueClock();
        readonly List<RaidCueMark> marks = new List<RaidCueMark>();
        readonly List<RaidPiece> pieces = new List<RaidPiece>();
        RaidTask task = RaidTask.Nothing;
        Baskin.BState seen;
        bool dirty = true, warned, gate, carry;
        int stations;
        float callLeft, callAge, trembleLeft, waveAge;
        int trembleStep;
        readonly List<Baskin.Pt> trembling = new List<Baskin.Pt>();
        string row;
        bool end, armed;
        readonly Dictionary<string, float> shown = new Dictionary<string, float>();
        int tour = TourSteps;
        float tourAge;
        bool tourOpen;

        /// <summary>Sıradaki iş (son hesap; testler okur).</summary>
        public RaidTask Task => task;
        public CueClock Clock => clock;
        /// <summary>Yanan satırın hamlesi, yoksa null; EMRİ İLET yanıyor mu.</summary>
        public string Row => clock.Level > 0 ? row : null;
        public bool End => clock.Level > 0 && end;
        /// <summary>Kalan istasyonlar birlikte yanıp sönüyor; bir istasyon titriyor.</summary>
        public bool Calling => callLeft > 0;
        public bool Trembling => trembleLeft > 0;
        /// <summary>Tanıtımın yanan adımı (0 ekip, 1 hedef, 2 istasyonlar); bittiyse ya da yoksa −1.</summary>
        public int Tour => tour < TourSteps ? tour : -1;

        void OnEnable() { if (source != null) source.Changed += Publish; dirty = true; }

        void OnDisable()
        {
            if (source != null) source.Changed -= Publish;
            clock.Reset();
            CloseTour();
            Show(RaidTheme.Active, 0);
        }

        void Publish(RaidViewModel vm) => dirty = true;

        void Update() => Advance(Time.unscaledDeltaTime, Touched());

        /// <summary>Tık, tuş, tekerlek ve farenin gezmesi: baskında fare gezdiren oyuncu tahtayı okuyordur.</summary>
        static bool Touched()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            return kb != null && Down(kb.anyKey) || mouse != null &&
                (Down(mouse.leftButton) || Down(mouse.rightButton) || Down(mouse.middleButton) || mouse.scroll.ReadValue().y != 0 || mouse.delta.ReadValue().sqrMagnitude > 0.01f);
        }

        static bool Down(ButtonControl b) => b.isPressed || b.wasPressedThisFrame;

        /// <summary>İşareti <paramref name="dt"/> saniye ilerletir (<c>Update</c> gerçek zamanla; testler doğrudan). Uzun kare duruş sayılmaz.</summary>
        internal void Advance(float dt, bool touched)
        {
            var theme = RaidTheme.Active;
            var B = source != null ? source.State : null;
            if (theme == null || board == null || hud == null) return;
            dt = Mathf.Min(dt, 0.1f);
            bool ready = B?.Room != null && source.Ready;
            if (B != seen) { seen = B; dirty = true; warned = false; callLeft = trembleLeft = 0; clock.Reset(); stations = B != null ? Baskin.Stations(B).Count : 0; shown.Clear(); CloseTour(); tourAge = 0; tour = Tours(B) ? 0 : TourSteps; }
            if (ready && dirty) { dirty = false; Read(theme, B); }
            if (!ready) { row = null; end = gate = carry = false; marks.Clear(); pieces.Clear(); }

            Tremble(theme, dt);
            // Onay ya da duraklatma çağrıyı bekletir, öldürmez
            if (callLeft > 0 && ready) { callLeft -= dt; callAge += dt; }
            // Çağrı sürerken tanıtımın penceresi kapanır; adım kaldığı yerden devam eder
            if (callLeft > 0 && tourOpen) CloseTour();
            if (callLeft <= 0 && Guide(theme, B, ready, dt)) return;
            bool blocked = !ready || callLeft > 0 || trembleLeft > 0 || !Any;
            string key = blocked ? null : Key();
            bool known = key != null && shown.TryGetValue(key, out float lit) && lit >= theme.Number(K + "showS", 3);
            clock.Step(new CueClock.Frame
            {
                Spot = blocked ? 0 : Spot(), Topic = blocked ? null : task.Job.ToString(), Blocked = blocked, Active = touched, Dt = dt,
                Quiet = !Rescuing && source.RaidsDone >= KnownAfter, Seen = known && !Rescuing, Carry = carry,
            }, CueClock.Timing.From(theme));
            carry = false;
            if (key != null && !known && clock.Lit) { shown.TryGetValue(key, out float was); shown[key] = was + dt; }
            waveAge = clock.Lit ? waveAge + dt : 0;

            if (callLeft > 0 && ready) ShowStations(theme, B);
            else Show(theme, clock.Level);
            if (clock.Nudge) Nudge(theme, clock.FirstNudge);
            if (clock.Line) source.SayWaiting(Line(B));
        }

        bool Any => end || row != null || marks.Count > 0;

        /// <summary>İşaret yatan arkadaşın mı: başka bir kit ya da hamle kuruluyken yanan onun hedefleridir.</summary>
        bool Rescuing => task.Job == RaidJob.Rescue && (!armed || source.ActionKind == Baskin.ActCarry);

        /// <summary>Yanan işaretin türü: aynı tür baskında <c>showS</c> kadar yanar. Yerdeki arkadaş bunun dışında: iş sürdükçe yanar.</summary>
        string Key() => Rescuing ? "yatan " + task.Body : end ? "emir" : row != null ? "satir " + row : armed ? "hedef"
            : marks[0].Look == RaidCueLook.Person ? "kisi" : task.Job.ToString();

        // ---------- İlk baskının tanıtımı ----------
        /// <summary>Oyunun ilk baskını, saldırının ilk turu.</summary>
        bool Tours(Baskin.BState B) => B?.Room != null && !B.Defense && !B.Escape && B.Turn == 1 && source.Touring;

        /// <summary>Tanıtımın adımını gösterir ve ilerletir; tanıtım sürerken işaret susar (true). İlk hamleye hazır olunca başlar; makine evresinde,
        /// duraklatmada ve pencere açıkken bekler, oyuncunun kendi hamlesinde sürer.</summary>
        bool Guide(RaidTheme theme, Baskin.BState B, bool ready, float dt)
        {
            if (tour >= TourSteps || B == null) return false;
            var vm = hud.Current;
            bool on = (ready || tourOpen) && vm != null && vm.Phase == "player" && !vm.Paused && !vm.Finished && !vm.RulesOpen && !vm.EndConfirm && !vm.RetreatArmed && !hud.IntroPlaying;
            if (!on || B.Escape || B.Phase != "player")
            {
                CloseTour();
                if (B.Escape || B.Phase == "won" || B.Phase == "lost") { tour = TourSteps; dirty = true; }
                Show(theme, 0);
                return tour < TourSteps;
            }
            var at = TourMarks(B);
            if (at.Count > 0 && !tourOpen) { tourOpen = true; if (hud.GuidePopup != null) { var (head, lines) = TourText(B); hud.GuidePopup.Show(head, lines, at.Select(Box).ToList()); } }
            tourAge += dt;
            if (at.Count == 0 || tourAge >= theme.Number(G + "stepS", 3))
            {
                CloseTour();
                // Az önce gösterilen kişi ve hedef tanıtımın ardından bir daha yanmaz (uzun durunca yanar)
                if (tour < 2) shown[tour == 0 ? "kisi" : nameof(RaidJob.Approach)] = theme.Number(K + "showS", 3);
                tour++; tourAge = 0;
                if (tour < TourSteps) return true;
                dirty = true;
                return false;
            }
            float level = Mathf.Clamp01(tourAge / Mathf.Max(0.01f, theme.Number(K + "fadeS", 0.4f))) * Mathf.Lerp(theme.Number(G + "low", 0.6f), 1, 0.5f + 0.5f * Mathf.Cos(tourAge * 2 * Mathf.PI));
            waveAge += dt;
            board.ShowCue(at, false, Style(theme), level, Wave(theme));
            if (hud.PersonCard != null) hud.PersonCard.ShowCue(null, 0);
            if (hud.Command != null) hud.Command.ShowCue(0);
            return true;
        }

        void CloseTour()
        {
            tourOpen = false;
            if (hud != null && hud.GuidePopup != null) hud.GuidePopup.Hide();
        }

        List<RaidCueMark> TourMarks(Baskin.BState B) => (tour switch
        {
            0 => B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u)).Select(u => new RaidCueMark(u.X, u.Y, RaidCueLook.Person, board.UnitPiece(u.Id))),
            1 => Baskin.TargetsLeft(B).Select(t => new RaidCueMark(t.X, t.Y, RaidCueLook.Thing, board.ObjectPiece(t.X, t.Y))),
            _ => Baskin.Stations(B).Select(s => new RaidCueMark(s.X, s.Y, RaidCueLook.Thing, board.ObjectPiece(s.X, s.Y))),
        }).ToList();

        (string, string[]) TourText(Baskin.BState B) => tour switch
        {
            0 => (Loc.T("Ekibin"), new[] { Loc.T("Kişiyi seç, yürüyeceği kareye tıkla.") }),
            1 => Baskin.IsLoot(B) ? (Loc.T("Hedef: kasayı al ve çık"), new[] { Loc.T("Alınca ekibi girdiği kapıdan çıkar.") })
                : (Loc.T("Hedef: sunucuyu kır ve çık"), new[] { Loc.T("Kırınca ekibi girdiği kapıdan çıkar.") }),
            _ => (Loc.T("Telsiz istasyonları"), new[] { Loc.T("Hepsi yıkılırsa iletişim kesilir"), Loc.T("ve baskın kaybedilir.") }),
        };

        /// <summary>Karenin ve üstündekinin ekrandaki kutusu (px).</summary>
        Rect Box(RaidCueMark m)
        {
            var lo = new Vector2(float.MaxValue, float.MaxValue); var hi = -lo;
            for (int i = 0; i < 8; i++)
            {
                var p = RaidBoard3D.W(m.X, m.Y) + new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? 0 : 0.9f, (i & 2) == 0 ? -0.5f : 0.5f);
                Vector2 s = board.Camera.WorldToScreenPoint(p);
                lo = Vector2.Min(lo, s); hi = Vector2.Max(hi, s);
            }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        /// <summary>Durum değişti: istasyonların haberi, sıradaki iş ve işaretin yeri.</summary>
        void Read(RaidTheme theme, Baskin.BState B)
        {
            int left = Baskin.Stations(B).Count;
            if (left < stations && left > 0) { callLeft = theme.Number(K + "callS", 3); callAge = 0; }
            stations = left;
            if (!warned && tour >= TourSteps && B.Turn > 1 && source.RaidsDone < KnownAfter && RaidJobFinder.AimedStations(B) is List<Baskin.Pt> aimed && aimed.Count > 0)
            {
                warned = true;
                trembling.Clear(); trembling.AddRange(aimed);
                trembleLeft = theme.Number(K + "trembleS", 1.2f); trembleStep = -1;
                CueSound.Play(CueSound.Thing, theme, PanOf(aimed[0].X, aimed[0].Y));
            }
            var chosen = source.SelectedUnit;
            task = RaidJobFinder.Find(B, chosen);
            bool fromRow = row != null && clock.Lit;
            row = null; end = gate = false; marks.Clear(); pieces.Clear();
            armed = source.Armed || source.ActionArmed || source.GearArmed;
            if (armed) { Targets(B, chosen); carry = fromRow && marks.Count > 0; return; }
            if (task.Job == RaidJob.None) return;
            if (task.Job == RaidJob.Order) { end = true; return; }
            if (task.Body != 0) Body(B, task.Body, RaidCueLook.Fallen);
            var worker = B.Units.First(u => u.Id == task.Unit);
            if (worker != chosen) { Body(B, worker.Id, RaidCueLook.Person); return; }
            row = task.Kind;
            if (row != null) return;
            gate = task.Job == RaidJob.Gate;
            foreach (var p in task.Tiles)
                if (task.Job == RaidJob.Approach && board.ObjectPiece(p.X, p.Y) is RaidPiece thing) Mark(p.X, p.Y, RaidCueLook.Thing, thing);
                else Mark(p.X, p.Y, RaidCueLook.Tile);
        }

        void Body(Baskin.BState B, int id, RaidCueLook look)
        {
            var u = B.Units.First(v => v.Id == id);
            Mark(u.X, u.Y, look, board.UnitPiece(id));
        }

        void Mark(int x, int y, RaidCueLook look, RaidPiece piece = null)
        {
            foreach (var m in marks) if (m.X == x && m.Y == y) return;
            marks.Add(new RaidCueMark(x, y, look, piece));
            if (piece != null) pieces.Add(piece);
        }

        /// <summary>Satır kurulu: yalnız işe yarar hedefler (yetenekte makine ve hedef; hamle ve ekipmanda Core'un kareleri).</summary>
        void Targets(Baskin.BState B, Baskin.Unit u)
        {
            if (u == null || source.Current == null) return;
            foreach (var p in source.Current.AbilityTargets)
                if (!source.Armed || source.ArmedAbility == Baskin.CrateAbility || RaidJobFinder.Good(B, u, source.ArmedAbility, new Baskin.Pt(p.x, p.y)))
                {
                    // Makinenin karesi tabanının çevresinde görünür (hedef v001/04); nesne karesini örter, kendisi yanar
                    if (Baskin.UnitAt(B, p.x, p.y) == null && board.ObjectPiece(p.x, p.y) is RaidPiece thing) Mark(p.x, p.y, RaidCueLook.Thing, thing);
                    else Mark(p.x, p.y, RaidCueLook.Tile);
                }
        }

        /// <summary>İşaretin yerinin kimliği (0 olmaz): yer değişince saat baştan başlar.</summary>
        int Spot()
        {
            int h = 17 + (int)task.Job * 31 + task.Unit * 1009 + (end ? 7 : 0);
            if (row != null) foreach (char c in row) h = h * 31 + c;
            foreach (var m in marks) h = h * 67 + m.Y * 8 + m.X + 1;
            return h == 0 ? 1 : h;
        }

        void Show(RaidTheme theme, float level)
        {
            if (board != null && theme != null) board.ShowCue(Marks(), gate, Style(theme), level, Wave(theme));
            if (hud == null) return;
            if (hud.PersonCard != null) hud.PersonCard.ShowCue(row, level);
            if (hud.Command != null) hud.Command.ShowCue(end ? level : 0);
        }

        /// <summary>Tahta parçayı yeniden kurmuş olabilir (figür giyinir, nesne hâl değiştirir): yok edilenin yerine yenisi.</summary>
        List<RaidCueMark> Marks()
        {
            if (pieces.All(p => p != null)) return marks;
            var B = source.State;
            pieces.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i];
                if (m.Look == RaidCueLook.Tile) continue;
                var piece = m.Piece;
                if (piece == null && B != null)
                {
                    piece = m.Look == RaidCueLook.Thing ? board.ObjectPiece(m.X, m.Y) : board.UnitPiece(m.Look == RaidCueLook.Fallen ? task.Body : task.Unit);
                    marks[i] = new RaidCueMark(m.X, m.Y, m.Look, piece);
                }
                if (piece != null) pieces.Add(piece);
            }
            return marks;
        }

        static RaidCueStyle Style(RaidTheme t) => new RaidCueStyle
        {
            Color = t.Get(K + "color"), Edge = World(t), TileAlpha = t.Number(K + "tileAlpha", 1),
            PieceBlend = t.Number(K + "pieceBlend", 0.25f), OutlineUnits = t.Number(K + "outlineUnits", 0.026f),
            HaloUnits = t.Number(K + "haloUnits", 1.5f), HaloAlpha = t.Number(K + "haloAlpha", 0.55f), WaveFrom = t.Number(K + "waveFrom", 0.4f), WaveTo = t.Number(K + "waveTo", 0.56f),
        };

        /// <summary>Tahtanın amberi: arayüzdeki edgeColor'ın ton eşlemeden önceki karşılığı (1'in üstüne çıkar).</summary>
        static Color World(RaidTheme t)
        {
            var c = t.Get(K + "worldColor") * t.Number(K + "worldGain", 1);
            c.a = 1;
            return c;
        }

        /// <summary>Kişinin dalgası: <c>waveS</c>'de bir, işaret yanınca baştan.</summary>
        float Wave(RaidTheme t) => Mathf.Repeat(waveAge / Mathf.Max(0.1f, t.Number(K + "waveS", 1.5f)), 1);

        /// <summary>Kalan istasyonlar birlikte yanıp söner.</summary>
        void ShowStations(RaidTheme theme, Baskin.BState B)
        {
            var at = Baskin.Stations(B).Select(s => new RaidCueMark(s.X, s.Y, RaidCueLook.Thing, board.ObjectPiece(s.X, s.Y))).ToList();
            float level = Mathf.Lerp(theme.Number(K + "low", 0.25f), 1, 0.5f - 0.5f * Mathf.Cos(callAge * theme.Number(K + "callHz", 1.5f) * 2 * Mathf.PI));
            board.ShowCue(at, false, Style(theme), level, 0);
            if (hud.PersonCard != null) hud.PersonCard.ShowCue(null, 0);
            if (hud.Command != null) hud.Command.ShowCue(0);
        }

        /// <summary>Nişan alınan istasyon sağa sola kısa kısa sarsılır.</summary>
        void Tremble(RaidTheme theme, float dt)
        {
            if (trembleLeft <= 0) return;
            float swing = Mathf.Max(0.05f, theme.Number(K + "swingS", 0.15f));
            int step = Mathf.FloorToInt((theme.Number(K + "trembleS", 1.2f) - trembleLeft) / swing);
            if (step != trembleStep)
            {
                trembleStep = step;
                foreach (var p in trembling) if (board.ObjectPiece(p.X, p.Y) is RaidPiece piece) Shake(theme, piece, step % 2 == 0 ? 1 : -1, swing);
            }
            trembleLeft -= dt;
        }

        static void Shake(RaidTheme theme, RaidPiece piece, int side, float seconds) =>
            piece.Knock(Vector3.right * side, theme.Number(K + "swingM", 0.03f), theme.Number(K + "swingDeg", 4), seconds);

        /// <summary>Uzun duruşta yanan şey bir kez kımıldar; duruşun ilk kımıldayışında kendi sesi de çıkar (<see cref="CueSound"/>).</summary>
        void Nudge(RaidTheme theme, bool sound)
        {
            float swing = theme.Number(K + "nudgeSwingS", 0.35f);
            Marks();
            foreach (var p in pieces) Shake(theme, p, 1, swing);
            // Yalnız kare yanıyorsa ya da yerde yatan varsa kımıldayacak parça yok: işi olan kişinin kendisi kımıldar
            if (row == null && !end && pieces.All(p => p.Down) && board.UnitPiece(task.Unit) is RaidPiece worker) Shake(theme, worker, 1, swing);
            if (row != null && hud.PersonCard != null) hud.PersonCard.NudgeCue();
            if (end && hud.Command != null && hud.Command.EndCue != null) hud.Command.EndCue.Nudge();
            if (!sound) return;
            // Kartın satırı ve düğme ekranda durur: sesleri ortadan
            if (row != null || end || marks.Count > 0) CueSound.Play(Sound, theme, row != null || end ? 0 : PanOf(marks[0].X, marks[0].Y));
        }

        /// <summary>Yanan şeyin sesi: düğme, satır, eşya (kasa, sunucu); öbürleri (kişi, yatan arkadaş, makine, boş kare) taş sesi.</summary>
        public (Cue cue, string key) Sound => end ? CueSound.End : row != null ? CueSound.Row
            : marks.Count > 0 && marks[0].Look == RaidCueLook.Thing ? CueSound.Thing : CueSound.Figure;

        float PanOf(int x, int y) => Sfx.PanOf(board.Camera, RaidBoard3D.W(x, y));

        /// <summary>Uzun duruşun tek cümlesi: işi olan kişi söyler (yoksa ayaktaki ilk kişi).</summary>
        RadioLine Line(Baskin.BState B)
        {
            var who = B.Units.FirstOrDefault(u => u.Id == task.Unit && Baskin.IsSpecialist(u)) ?? B.Units.FirstOrDefault(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u));
            if (who == null) return null;
            var other = B.Units.FirstOrDefault(u => u.Id == (task.Body != 0 ? task.Body : B.HoldId));
            return RaidRadioText.Waiting(RaidRadioText.Speaker(who), task.Job, RaidRadioNews.Called(other), Baskin.IsLoot(B), B.Carrier == who.Id, Baskin.BarricadeTurn(B));
        }
    }
}
