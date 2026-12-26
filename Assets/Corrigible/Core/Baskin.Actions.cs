using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Tesis hamlelerinin değerleri (Docs/TESIS-BASKINLARI-TASARIMI.md §4, §11.1): dengeden okunur, salt okunurdur ve odanın
    /// tahtaları paylaşır (<see cref="Baskin.BState.Moves"/>, <see cref="RoomSetup.Moves"/>). Örnek tahtada yoktur (null).
    /// </summary>
    public sealed class MoveRules
    {
        /// <summary>Pusuda tetiklenen kitin fazla hasarı (Nişan kazanımı), koşu darbesinin en kısa koşusu ve itmesi, fırlatma menzili, düşeni taşıyanın yürüyüş kaybı.</summary>
        public readonly int AmbushDamage, RushRun, RushPush, ThrowRange, DragCost;
        /// <summary>"Son nefes" (<see cref="Baskin.Unit.Breath"/>): oyuncunun hamle sırası dışında düşen ve oyuncuya tur kalmadan
        /// biten odada ekiple giden uzman. Dengede <c>facilityLastBreathDies</c> ile kapanır.</summary>
        public readonly bool LastBreath;
        /// <summary>
        /// Tesis aşama 8 (Baskin.Gear.cs): tel ve kalas canı, kalasın hak bedeli, hurda canı; aygıtın çalışma turu ve canı; taret ve vinç
        /// hattı, vincin çekişi, yemin adımı; tutsağın oyuncu turu; köpeğin canı, yürüyüşü, havlamanın erimi.
        /// </summary>
        public readonly int WireHp, PlankHp, PlankCost, ScrapHp, DeviceTurns, DeviceHp, TurretRange, WinchRange, WinchPull, DecoyStep, ClampTurns,
            DogHp, DogMove, BarkRange;
        /// <summary>Sedye (aşama 8, K24; Ek5-S76 a): ekipten biri kapıdan ayakta çıkarsa odada yatan düşenler de çıkarılır
        /// (<see cref="RaidChain.Report"/>).</summary>
        public readonly bool Stretcher;
        /// <summary>
        /// Tesis aşama 10 (önlem defteri; Baskin.Counters.cs). Tally: tahta sınıf sayaçlarını artırır (emirde önlem kademeleri yazılı);
        /// TallyAmbush: pusu isabeti de "aygıt"a sayılır (ölçüm anahtarı). Emirdeki kademeler (0..2, <see cref="FacilityCounters.Classes"/>
        /// sırası): cıvatalı ayak, çift cidar, kesici kol, kısa bağ, koku yayıcı, parazit (2. kademe makine aklı). Varsayılan 0/false:
        /// önlem yok (örnek tahta ve önlemsiz emir).
        /// </summary>
        public readonly bool Tally, TallyAmbush;
        public readonly int Bolt, DoubleWall, Cutter, ShortClamp, Emitter, Jam;
        /// <summary>Önlemlerin sayıları (dengeden): odadaki çift cidar ve hak bedeli, kesici kolun ek hasarı, kısa bağın kısalttığı tur,
        /// yayıcının canı ve erimi, parazitin kısalttığı tur, makine aklının hat cezası.</summary>
        public readonly int DoubleWalls, DoubleWallCharges, CutterDamage, ShortClampTurns, EmitterHp, EmitterRange, JamTurns;
        public readonly double LinePenalty;
        /// <summary>Cevap tarifleri (ekip düzeyinde; emirdeki <see cref="RaidParams.Answers"/>): Söküm anahtarı (Levye sabotajı cıvatayı
        /// söker), Delici şarj (çift cidarın bedeli <see cref="PiercerCharges"/>), Çelik tel seti (tele can), Yedek röle (kelepçeye tur),
        /// Çift zemberek (aygıtlara tur). Cevap yoksa 0/false.</summary>
        public readonly bool Unbolt, Piercer;
        public readonly int SteelWireHp, RelayTurns, SpringTurns, PiercerCharges;
        /// <summary>Ek 5 (Ek5-A3a, Ek5-S58 a): Açık hat kazanımıyla kaçış başlayınca (kasa açıldı ya da hedef kırıldı) kopya dolaplarının
        /// makine uyandırmadığı tur (dengeden <c>facilityOpenLineTurns</c>; kazanım yoksa 0). Saldırı odasında <c>Baskin.BeginEscape</c> uygular.</summary>
        public readonly int OpenLineTurns;
        internal readonly int FlameRange, FlameDamage, RamRange, RamPush, AnchorRange, AnchorPull, FrostRange, FrostTurns, SealHp, BuildDamage, ThrustRange;
        /// <summary>Düz duvarı yıkan vuruş sayısı (dengeden <c>facilityWallHits</c>; 21 Aralık 2026): itilen makinenin saldırısı ve duvara
        /// çarpan robot vurur (23 Aralık 2026), ilki çatlatır (<c>Baskin.HitWall</c>).</summary>
        public readonly int WallHits;
        internal readonly bool Titles;
        internal readonly int TitleAmbushDamage, TitleRushBonus, TitleThrowBonus, TitleDeviceBonus, TitleDogCommands;

        /// <summary>Aşama 8'in değerleri isteğe bağlıdır; varsayılanları <see cref="Balance"/>'ınkiyle aynıdır.</summary>
        public MoveRules(int rushRun, int rushPush, int throwRange, int dragCost, bool lastBreath = true,
            int wireHp = 3, int plankHp = 3, int plankCost = 2, int scrapHp = 1, int deviceTurns = 3, int deviceHp = 2, int turretRange = 4,
            int winchRange = 4, int winchPull = 1, int decoyStep = 2, int clampTurns = 3, int dogHp = 2, int dogMove = 5, int barkRange = 3,
            bool stretcher = false, int openLineTurns = 0, int ambushDamage = 0)
        {
            AmbushDamage = Math.Max(0, ambushDamage);
            RushRun = Math.Max(1, rushRun);
            RushPush = Math.Max(0, rushPush);
            ThrowRange = Math.Max(0, throwRange);
            DragCost = Math.Max(0, dragCost);
            LastBreath = lastBreath;
            WireHp = Math.Max(1, wireHp);
            PlankHp = Math.Max(1, plankHp);
            PlankCost = Math.Max(1, plankCost);
            ScrapHp = Math.Max(1, scrapHp);
            DeviceTurns = Math.Max(1, deviceTurns);
            DeviceHp = Math.Max(1, deviceHp);
            TurretRange = Math.Max(1, turretRange);
            WinchRange = Math.Max(1, winchRange);
            WinchPull = Math.Max(1, winchPull);
            DecoyStep = Math.Max(0, decoyStep);
            ClampTurns = Math.Max(1, clampTurns);
            DogHp = Math.Max(1, dogHp);
            DogMove = Math.Max(1, dogMove);
            BarkRange = Math.Max(0, barkRange);
            Stretcher = stretcher;
            OpenLineTurns = Math.Max(0, openLineTurns);
            // Aşama 10: önlem yok; sayılar dengenin varsayılanları (From(null) ile aynı döküm)
            DoubleWalls = 2; DoubleWallCharges = 2; CutterDamage = 1; ShortClampTurns = 1; EmitterHp = 1; EmitterRange = 3; JamTurns = 1;
            LinePenalty = 6.0;
            WallHits = 2;
        }

        /// <summary>Aşama 10: <paramref name="m"/>'nin değerleri + emirdeki önlem kademeleri ve cevaplar (sayılar dengeden).</summary>
        MoveRules(MoveRules m, Balance b, IList<int> counters, IList<string> answers)
        {
            AmbushDamage = m.AmbushDamage; RushRun = m.RushRun; RushPush = m.RushPush; ThrowRange = m.ThrowRange; DragCost = m.DragCost;
            LastBreath = m.LastBreath;
            WireHp = m.WireHp; PlankHp = m.PlankHp; PlankCost = m.PlankCost; ScrapHp = m.ScrapHp; DeviceTurns = m.DeviceTurns; DeviceHp = m.DeviceHp;
            TurretRange = m.TurretRange; WinchRange = m.WinchRange; WinchPull = m.WinchPull; DecoyStep = m.DecoyStep; ClampTurns = m.ClampTurns;
            DogHp = m.DogHp; DogMove = m.DogMove; BarkRange = m.BarkRange; Stretcher = m.Stretcher;
            OpenLineTurns = m.OpenLineTurns;
            FlameRange = MachineRange(b.facilityFlameRange); FlameDamage = Math.Max(1, b.facilityFlameDamage);
            RamRange = MachineRange(b.facilityRamRange); RamPush = MachineRange(b.facilityRamPush);
            AnchorRange = MachineRange(b.facilityAnchorRange); AnchorPull = MachineRange(b.facilityAnchorPull);
            ThrustRange = MachineRange(b.facilityThrustRange);
            FrostRange = MachineRange(b.facilityFrostRange); FrostTurns = Math.Max(1, b.facilityFrostTurns);
            SealHp = Math.Max(1, b.facilitySealHp); BuildDamage = Math.Max(1, b.facilityBuildDamage);
            WallHits = Math.Max(1, b.facilityWallHits);
            Titles = b.facilityTitlesEnabled;
            TitleAmbushDamage = Math.Max(0, b.facilityTitleAmbushDamage);
            TitleRushBonus = Math.Max(0, b.facilityTitleRushBonus);
            TitleThrowBonus = Math.Max(0, b.facilityTitleThrowBonus);
            TitleDeviceBonus = Math.Max(0, b.facilityTitleDeviceBonus);
            TitleDogCommands = Math.Max(1, b.facilityTitleDogCommands);
            int Lv(int i) => counters != null && counters.Count == FacilityCounters.Classes.Length ? Math.Max(0, Math.Min(2, counters[i])) : 0;
            Tally = counters != null && counters.Count == FacilityCounters.Classes.Length;
            TallyAmbush = Tally && b.facilityTallyAmbush;
            Bolt = Lv(0); DoubleWall = Lv(1); Cutter = Lv(2); ShortClamp = Lv(3); Emitter = Lv(4); Jam = Lv(5);
            DoubleWalls = Math.Max(0, b.facilityDoubleWalls);
            DoubleWallCharges = Math.Max(1, b.facilityDoubleWallCharges);
            CutterDamage = Math.Max(0, b.facilityCutterDamage);
            ShortClampTurns = Math.Max(0, b.facilityShortClampTurns);
            EmitterHp = Math.Max(1, b.facilityEmitterHp);
            EmitterRange = Math.Max(0, b.facilityEmitterRange);
            JamTurns = Math.Max(0, b.facilityJamTurns);
            LinePenalty = b.facilityCounterLinePenalty;
            bool Has(string a) => answers != null && answers.Contains(a);
            Unbolt = Has(FacilityGear.AnsSokum);
            Piercer = Has(FacilityGear.AnsPiercer);
            PiercerCharges = Piercer ? Math.Max(1, b.facilityPiercerCharges) : 0;
            SteelWireHp = Has(FacilityGear.AnsSteelWire) ? Math.Max(0, b.facilitySteelWireHp) : 0;
            RelayTurns = Has(FacilityGear.AnsRelay) ? Math.Max(0, b.facilityRelayTurns) : 0;
            SpringTurns = Has(FacilityGear.AnsSpring) ? Math.Max(0, b.facilitySpringTurns) : 0;
        }

        /// <summary>Sınıfın (<see cref="FacilityCounters.Classes"/> dizini) emirdeki kademesi; bilinmeyen dizinde 0.</summary>
        public int Level(int index)
        {
            switch (index)
            {
                case 0: return Bolt;
                case 1: return DoubleWall;
                case 2: return Cutter;
                case 3: return ShortClamp;
                case 4: return Emitter;
                case 5: return Jam;
                default: return 0;
            }
        }

        static int MachineRange(int value) => Math.Max(1, Math.Min(Baskin.N - 1, value));

        public int Level(string cls) => Level(FacilityCounters.Index(cls));

        /// <summary>
        /// Dengenin tesis hamlesi değerleri; <paramref name="b"/> null ise <c>new Balance()</c> varsayılanları. <paramref name="p"/>
        /// verilirse emirdeki kazanımlar (<see cref="RaidParams.Perks"/>, aşama 8) uygulanır: Nişan pusunun hasarına, Makara vincin çekişine,
        /// Kürk köpeğin canına, Sedye (ya da ölçüm anahtarı <c>facilityStretcherAlways</c>) gövde kuralına, Açık hat kaçışın tur ekine
        /// (<see cref="OpenLineTurns"/>, Ek5-S58 a). Kazanım payı yalnız oda
        /// zincirinden gelir (<c>RaidChain.Setup</c>). Aşama 10: emirdeki önlem kademeleri (<see cref="RaidParams.Counters"/>) ve cevaplar
        /// (<see cref="RaidParams.Answers"/>) da buradan iner; ikisi de boşsa önlem yok.
        /// </summary>
        public static MoveRules From(Balance b, RaidParams p = null)
        {
            b = b ?? new Balance();
            var perks = p?.Perks ?? new List<string>();
            return new MoveRules(Base(b, perks), b, p?.Counters, p?.Answers);
        }

        static MoveRules Base(Balance b, List<string> perks)
        {
            return new MoveRules(b.facilityRushRun, b.facilityRushPush, b.facilityThrowRange, b.facilityDragMoveCost, !b.facilityLastBreathDies,
                b.facilityWireHp, b.facilityPlankHp, b.facilityPlankCost, b.facilityScrapHp, b.facilityDeviceTurns, b.facilityDeviceHp,
                b.facilityTurretRange, b.facilityWinchRange, perks.Contains(FacilityGear.Pulley) ? b.facilityPulleyPull : b.facilityWinchPull,
                b.facilityDecoyStep, b.facilityClampTurns, b.facilityDogHp + (perks.Contains(FacilityGear.Fur) ? Math.Max(0, b.facilityFurHp) : 0),
                b.facilityDogMove, b.facilityBarkRange, b.facilityStretcherAlways || perks.Contains(FacilityGear.Stretcher),
                perks.Contains(FacilityGear.OpenLine) ? Math.Max(0, b.facilityOpenLineTurns) : 0,
                perks.Contains(FacilityGear.Sight) ? Math.Max(0, b.facilitySightDamage) : 0);
        }
    }

    /// <summary>
    /// Tesis odasının yeni hamleleri (aşama 6; belge §4): pusu, koşu darbesi, düşeni taşıma ve yere bırakma, fırlatma, iki kişilik iş, menfez; ayrıca
    /// düşen kişi (gövde) ve yerdeki yük. Eski API (<see cref="Reachable"/>, <see cref="Targets"/>, <see cref="DoMove"/>,
    /// <see cref="DoAct"/>, <see cref="Preview"/>) uzmanın tek yeteneğinin sözleşmesidir ve değişmez; yeni hamleler yalnız buradan
    /// girer. Her kural tesis odasına bağlıdır (<see cref="BState.Room"/> ve <see cref="BState.Moves"/> dolu); örnek tahtada hiçbir
    /// eylem verilemez. Hamleler RNG çekmez; tur içi durumları BState/Unit/Cell içinde durur (geri alma kendiliğinden getirir).
    /// </summary>
    public static partial class Baskin
    {
        // ---------- Eylem kimlikleri ----------
        /// <summary>Eylem kimlikleri (simülasyon dizgileri; kayda girmez, bot ve sunum bunlarla konuşur).</summary>
        public const string ActAmbush = "pusu", ActRush = "kosu", ActCarry = "tasi", ActDrop = "birak", ActThrow = "firlat", ActJoint = "ortak", ActVent = "menfez";

        /// <summary>Sabit sıra: bot adayları ve sunum tuş sırası bunu izler.</summary>
        public static readonly string[] ActionKinds = { ActAmbush, ActRush, ActCarry, ActDrop, ActThrow, ActJoint, ActVent };

        /// <summary>Eylemin bedeli: yeteneğin yerine (Ability; yürüyüş de biter), yürüyüş ve yetenek (MoveAndAbility), yalnız yürüyüş (Move),
        /// yetenek ama yürüyüş kalır (AbilityOnly), bedelsiz (Free).</summary>
        public enum ActionCost { Ability, MoveAndAbility, Move, AbilityOnly, Free }

        /// <summary>firlat, ortak: Ability; kosu: MoveAndAbility; menfez: Move; tasi: AbilityOnly; birak ve pusu: Free (pusu ancak tetiklenince, sonraki
        /// turun kitinden ödenir: <see cref="FireAmbush"/>); aşama 8'in ekipman ve birim eylemleri:
        /// Ability. Bilinmeyen tür ArgumentException.</summary>
        public static ActionCost CostOf(string kind)
        {
            switch (kind)
            {
                case ActThrow: case ActJoint: return ActionCost.Ability;
                case ActRush: return ActionCost.MoveAndAbility;
                case ActCarry: return ActionCost.AbilityOnly;
                case ActDrop: case ActAmbush: return ActionCost.Free;
                case ActVent: return ActionCost.Move;
                // Aşama 8: ekipman ve birim eylemleri yeteneğin yerinedir (önce yürünebilir)
                case ActWire: case ActPlank: case ActCharge: case ActTurret: case ActDecoy: case ActWinch: case ActClamp:
                case ActBark: case ActFetch: case ActCommand: return ActionCost.Ability;
                default: throw new ArgumentException("Bilinmeyen eylem: " + kind, nameof(kind));
            }
        }

        /// <summary>
        /// Eylemin hedeften bağımsız önkoşulu: tesis odası, evre "player", tahtadaki ekip birimi; Ability bedelinde
        /// <see cref="CanAct"/>, öbürlerinde <see cref="CanMove"/>; pusu (Free) ikisini de istemez. Fırlatmada uzman taşıyıcıdır; menfezden her uzman geçer (kayıt 28); menfez ucuna
        /// yürüyerek basan, yeteneğini kullanmadıkça yürüyüşü bitmiş olsa da o uçtan geçer (<see cref="Unit.VentStep"/>, 22 Aralık 2026). Aşama 8: aygıt
        /// hiçbir eylem veremez; uzman <see cref="ActionKinds"/>'ı ve taşıdığı ekipmanın eylemini (hakkı yetiyorsa) verir; köpek ve
        /// tutsak yalnız kendi eylemlerini (<see cref="UnitActionKinds"/>).
        /// </summary>
        public static bool CanAction(BState B, Unit u, string kind)
        {
            if (B == null || u == null || B.Room == null || B.Moves == null || Array.IndexOf(AllActionKinds, kind) < 0) return false;
            if (B.Phase != "player" || u.Side != 'p' || !OnBoard(u) || IsGadget(u)) return false;
            // 25 Aralık 2026: düşen birini taşıyan yalnız yürür; tek hamlesi onu yere bırakmaktır (suda da, hakkı bitmişken de)
            if (u.Carry != 0 || kind == ActDrop) return u.Carry != 0 && kind == ActDrop;
            // 26 Aralık 2026: pusu hak istemez; vuran bir kit ister, turda bir kez kurulur, suda kurulmaz
            if (kind == ActAmbush) return IsSpecialist(u) && !u.Ambush && !InFlood(B, u.X, u.Y) && AmbushKits(u).Any();
            var cost = CostOf(kind);
            if (!(cost == ActionCost.Ability || cost == ActionCost.AbilityOnly ? CanAct(B, u) : CanMove(B, u) && !(cost == ActionCost.MoveAndAbility && u.Acted) || kind == ActVent && AtVentAfterWalk(B, u))) return false;
            // §B.9 su basmış bölme: yetenek harcayan hamle (koşu) suda yapılmaz; menfez yürüyüştür
            if (cost == ActionCost.MoveAndAbility && InFlood(B, u.X, u.Y)) return false;
            if (!IsSpecialist(u)) return UnitCanAction(B, u, kind);
            if (Array.IndexOf(UnitActionKinds, kind) >= 0) return false;
            if (Array.IndexOf(GearActionKinds, kind) >= 0) return u.Gear == GearOf(kind) && u.GearLeft >= (kind == ActPlank ? B.Moves.PlankCost : 1);
            if (kind == ActThrow && B.Carrier != u.Id) return false;
            return true;
        }

        /// <summary>
        /// Eylemin hedef kareleri (türün kendi deterministik sırası). <paramref name="other"/>: sırtlanacak düşenin birim kimliği
        /// (yalnız <see cref="ActCarry"/>; uygun gövde değilse boş). Örnek tahtada ve önkoşul tutmazsa boş.
        /// </summary>
        public static List<Pt> ActionTargets(BState B, Unit u, string kind, int other = 0)
        {
            if (!CanAction(B, u, kind)) return new List<Pt>();
            switch (kind)
            {
                case ActRush: return RushTargets(B, u);
                case ActCarry: return CarryTargets(B, u, other);
                case ActAmbush: case ActDrop: return new List<Pt> { new Pt(u.X, u.Y) };
                case ActThrow: return ThrowTargets(B, u);
                case ActJoint: return JointTargets(B, u);
                case ActVent: return VentTargets(B, u);
                default: return GearTargets(B, u, kind);
            }
        }

        /// <summary>Eylemi uygular: doğrula → geri alma görüntüsü → efektler temizlenir → kural → bedel → kaçış denetimi. Geçersizse
        /// false ve durum değişmez.</summary>
        public static bool DoAction(BState B, int uid, string kind, int x, int y, int other = 0)
        {
            var u = B == null ? null : ById(B, uid);
            if (u == null || !ActionTargets(B, u, kind, other).Any(t => t.X == x && t.Y == y)) return false;
            Snapshot(B);
            B.FxList.Clear();
            ApplyAction(B, u, kind, x, y, other);
            SyncCarried(B);
            CheckEscape(B);
            return true;
        }

        /// <summary>Eylemin önizlemesi: durumun kopyasında aynı kural (geri alma görüntüsü yok), kaçış denetimi; sonuç
        /// <see cref="Preview"/> biçiminde. Geçersiz eylemde null; asıl durum değişmez.</summary>
        public static PreviewResult PreviewAction(BState B, int uid, string kind, int x, int y, int other = 0)
        {
            var u0 = B == null ? null : ById(B, uid);
            if (u0 == null || !ActionTargets(B, u0, kind, other).Any(t => t.X == x && t.Y == y)) return null;
            var C = B.Clone();
            C.FxList.Clear();
            var u = ById(C, uid);
            ApplyAction(C, u, kind, x, y, other);
            SyncCarried(C);
            CheckEscape(C);
            var r = Diff(B, C);
            // Pusunun kareleri (kitlerin menzili, bugünkü duvar, nesne ve bulutla) ve iki kişilik işin açılması
            if (kind == ActAmbush) r.Line = AmbushTiles(C, u);
            if (kind == ActJoint) r.Opens = CellAt(C, x, y).T != CellAt(B, x, y).T;
            return r;
        }

        /// <summary>Kuralın kendisi (doğrulanmış eylem) ve bedeli.</summary>
        static void ApplyAction(BState B, Unit u, string kind, int x, int y, int other)
        {
            switch (kind)
            {
                case ActAmbush: ApplyAmbush(B, u); break;
                case ActRush: ApplyRush(B, u, x, y); break;
                case ActCarry: ApplyCarry(B, u, other); break;
                case ActDrop: ApplyDrop(B, u); break;
                case ActThrow: ApplyThrow(B, u, x, y); break;
                case ActJoint: ApplyJoint(B, u, x, y); break;
                case ActVent: ApplyVent(B, u, x, y); break;
                default: ApplyGear(B, u, kind, x, y); break;
            }
            var cost = CostOf(kind);
            if (cost == ActionCost.Move) u.Moved = true;
            else if (cost == ActionCost.AbilityOnly) { u.Acted = true; u.WalkKept = true; }
            else if (cost != ActionCost.Free)
            {
                u.Moved = true;
                int commands = IsDog(u) ? DogCommandsFor(B, u) : 1;
                u.Acted = commands == 1 || ++u.DogCommands >= commands;
            }
        }

        // ---------- Düşen kişi (gövde) ----------
        /// <summary>Tesis gövdesi: kadronun düşen üyesi (ekip, Dead, kadro sırası var). Tesisten
        /// çıkarılan (Out) da gövdedir. Aşama 12: Katar'da kenardan düşen (Overboard) gövde değildir.</summary>
        public static bool IsBody(Unit u) => u != null && IsSpecialist(u) && u.Dead && !u.Overboard && u.Slot >= 0;

        /// <summary>Tahtada yatan gövde: tesisten çıkarılmadı.</summary>
        public static bool LyingBody(Unit u) => IsBody(u) && !u.Out;

        /// <summary>Gövdeyi sırtında taşıyan ayaktaki uzman (<see cref="Unit.Carry"/>; asansör kabinindeki de); yoksa null.</summary>
        public static Unit CarrierOf(BState B, Unit body) =>
            B == null || body == null || !body.Dead ? null : B.Units.FirstOrDefault(v => v.Carry == body.Id && !v.Dead && v.Side == 'p');

        /// <summary>Sırtlanabilecek düşenler: uzmanın karesinde ya da dik komşusunda yatan, kimsenin taşımadığı gövdeler, birim sırasıyla.
        /// Örnek tahtada boş.</summary>
        public static List<int> CarryBodies(BState B, Unit u)
        {
            if (B?.Room == null || u == null || u.Carry != 0 || !IsSpecialist(u) || !OnBoard(u)) return new List<int>();
            return B.Units.Where(b => LyingBody(b) && Man(b.X, b.Y, u.X, u.Y) <= 1 && CarrierOf(B, b) == null).Select(b => b.Id).ToList();
        }

        /// <summary>Ekip uzmanının yürüyüşü (<see cref="Reachable"/>'ın menzili): kişinin kartındaki değer, yoksa türün.</summary>
        static int WalkRange(Unit u) => u.MoveRange > 0 ? u.MoveRange : UnitTypes[u.Type].Move;

        /// <summary>Birimin bu andaki yürüyüşü: düşen birini taşırken <see cref="CarryRange"/>, yoksa kendi yürüyüşü. Sunum da bunu okur.</summary>
        public static int WalkNow(BState B, Unit u) => u.Carry != 0 && B.Moves != null ? CarryRange(B, u) : WalkRange(u);

        /// <summary>Düşen birini taşıyanın yürüyüşü: yürüyüş − bedel, en az 1 (25 Aralık 2026: hep normalden yavaş; yalnız Taşıyıcı unvanı
        /// yavaşlamaz, <see cref="DragCostFor"/>).</summary>
        public static int CarryRange(BState B, Unit u) => Math.Max(1, WalkRange(u) - DragCostFor(B, u));

        /// <summary>
        /// <see cref="Reachable"/>'ın kuralıyla (aynı geçişler, <see cref="Dirs"/> sırası) <paramref name="move"/> adımda varılan
        /// kareler; <paramref name="parent"/> verilirse her karenin BFS ebeveyni (ilk bulan) yazılır. Ekip uzmanında
        /// <c>Walk(B, u, WalkRange(u))</c> == <c>Reachable(B, u)</c>.
        /// </summary>
        static List<Pt> Walk(BState B, Unit u, int move, Dictionary<int, int> parent = null)
        {
            if (Is(B, "yuruyenyol")) return BeltWalk(B, u, move, parent, null);
            var seen = new Dictionary<int, int> { [u.Y * N + u.X] = 0 };
            var q = new Queue<Pt>();
            q.Enqueue(new Pt(u.X, u.Y));
            var o = new List<Pt>();
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                int d = seen[p.Y * N + p.X];
                if (d >= move) continue;
                foreach (var dd in Dirs)
                {
                    int nx = p.X + dd[0], ny = p.Y + dd[1];
                    if (!Inb(nx, ny) || seen.ContainsKey(ny * N + nx)) continue;
                    var c = CellAt(B, nx, ny);
                    if (c.T == "wall" || c.O != null) continue;
                    if (B.Ev != null && !CanStep(B, p.X, p.Y, nx, ny)) continue;
                    var other = UnitAt(B, nx, ny);
                    if (other != null && other.Side != u.Side) continue;
                    seen[ny * N + nx] = d + 1;
                    if (parent != null) parent[ny * N + nx] = p.Y * N + p.X;
                    if (!Frosted(B, nx, ny)) q.Enqueue(new Pt(nx, ny));
                    if (other == null) o.Add(new Pt(nx, ny));
                }
            }
            return o;
        }

        /// <summary>
        /// Uzmanın <paramref name="move"/> adımlık yürüyüşüyle (<see cref="Reachable"/>'ın kuralı) karesinden (x, y)'ye en kısa yol:
        /// başlangıç ve varış dahil kare listesi (BFS, <see cref="Dirs"/> sırası, ilk bulan ebeveyn). Varılamıyorsa null.
        /// </summary>
        public static List<Pt> WalkPath(BState B, Unit u, int move, int x, int y)
        {
            var parent = new Dictionary<int, int>();
            if (!Walk(B, u, move, parent).Any(t => t.X == x && t.Y == y)) return null;
            var path = new List<Pt>();
            int start = u.Y * N + u.X;
            for (int k = y * N + x; ; k = parent[k])
            {
                path.Add(new Pt(k % N, k / N));
                if (k == start) break;
            }
            path.Reverse();
            return path;
        }

        /// <summary>
        /// Yürüyüşün yolu (geliştirici, 2026-11-24: hareket emrinde fareyle gezilen ulaşılabilir kareye yol çizilir): <see cref="DoMove"/>'un
        /// kuralıyla (<see cref="Reachable"/>, kişinin menzili) birimin karesinden (x, y)'ye <see cref="WalkPath"/>; yürüyemiyorsa ya da
        /// kareye varılamıyorsa null. Salt okuma: durum yazmaz, RNG çekmez. Sunum parçayı da bu yoldan yürütür.
        /// </summary>
        public static List<Pt> MovePath(BState B, Unit u, int x, int y) =>
            B == null || u == null || !CanMove(B, u) || (u.X == x && u.Y == y) ? null : WalkPath(B, u, WalkNow(B, u), x, y);

        /// <summary>Sırtlamanın hedefi: gövdenin karesi. <paramref name="body"/> uzmanın sırtlayabileceği gövde değilse boş.</summary>
        static List<Pt> CarryTargets(BState B, Unit u, int body)
        {
            if (!CarryBodies(B, u).Contains(body)) return new List<Pt>();
            var b = ById(B, body);
            return new List<Pt> { new Pt(b.X, b.Y) };
        }

        /// <summary>
        /// Taşıma (25 Aralık 2026; eski sürüklemenin yerine): uzman düşen kişiyi sırtlar, gövde onun karesine gelir ve o andan sonra onunla
        /// gider (<see cref="SyncCarried"/>). Yeteneği harcar, yürüyüşü bırakır. Taşırken uzman yalnız yürür (<see cref="CanAct"/> false),
        /// yürüyüşü <see cref="CarryRange"/>; turlar arası sürer. Fx "carry": Unit gövde, N taşıyan, X/Y gövdenin eski karesi, Dx/Dy
        /// taşıyanın karesine fark.
        /// </summary>
        static void ApplyCarry(BState B, Unit u, int bodyId)
        {
            var body = ById(B, bodyId);
            AddFx(B, new Fx { K = "carry", Unit = body.Id, N = u.Id, X = body.X, Y = body.Y, Dx = u.X - body.X, Dy = u.Y - body.Y });
            u.Carry = body.Id;
            body.X = u.X; body.Y = u.Y;
            Say(B, Loc.F("{0} sırtlandı; {1} taşıyor.", UnitName(body), UnitName(u)), "sys");
        }

        /// <summary>Yere bırakma: gövde taşıyanın karesinde yatar; bedelsizdir. Fx "carry-drop": Unit gövde, N taşıyan, X/Y kare.</summary>
        static void ApplyDrop(BState B, Unit u)
        {
            var body = ById(B, u.Carry);
            u.Carry = 0;
            if (body == null) return;
            body.X = u.X; body.Y = u.Y;
            AddFx(B, new Fx { K = "carry-drop", Unit = body.Id, N = u.Id, X = body.X, Y = body.Y });
            Say(B, Loc.F("{0} yere bırakıldı.", UnitName(body)), "sys");
        }

        /// <summary>
        /// Taşınan gövdeler taşıyanın karesine gelir (yürüyüş, itme, çekme, bant, asansör: taşıyanı oynatan her adımdan sonra çağrılır).
        /// Taşıyan düştüyse, vagondan düştüyse ya da taraf değiştirdiyse gövde onun son karesinde kalır (Fx "carry-drop"). Durum
        /// değişmediyse hiçbir şey yapmaz; örnek tahtada <see cref="Unit.Carry"/> hep 0'dır. RNG çekmez.
        /// </summary>
        static void SyncCarried(BState B)
        {
            foreach (var u in B.Units)
            {
                if (u.Carry == 0) continue;
                var body = ById(B, u.Carry);
                if (body == null || body.Out) { u.Carry = 0; continue; }
                body.X = u.X; body.Y = u.Y;
                if (!u.Dead && !u.Out && IsSpecialist(u)) continue;
                u.Carry = 0;
                AddFx(B, new Fx { K = "carry-drop", Unit = body.Id, N = u.Id, X = body.X, Y = body.Y });
                Say(B, Loc.F("{0} yeniden yerde: taşıyanı kaybetti.", UnitName(body)), "bad");
            }
        }

        /// <summary>Taşıyan bir gövdeyle yer değiştirdi: kurtarma onun emeğine yazılır (Taşıyıcı unvanı).</summary>
        static void CreditCarry(BState B, Unit u)
        {
            var body = u.Carry == 0 ? null : ById(B, u.Carry);
            if (body != null && B.Moves != null && B.Moves.Titles && u.Slot >= 0 && !string.IsNullOrEmpty(u.PersonId) && body.Slot >= 0 && body.Slot < 31)
                u.Dragged |= 1 << body.Slot;
        }

        // ---------- Yük ----------
        /// <summary>Yükün yerde olduğu karede kendi hareketiyle duran ekip uzmanı yükü alır (tesis odası; itilen, çekilen, kayan almaz:
        /// çağıranlar yalnız yürüyüş, koşu ve menfez varışıdır).</summary>
        static void PickCargo(BState B, Unit u)
        {
            // Aşama 8: yalnız uzman (köpek "getir" komutuyla alır)
            if (B.Room == null || B.CargoX < 0 || !IsSpecialist(u) || !OnBoard(u) || u.X != B.CargoX || u.Y != B.CargoY) return;
            B.Carrier = u.Id;
            B.CargoX = B.CargoY = -1;
            AddFx(B, new Fx { K = "cargo-pick", X = u.X, Y = u.Y, Unit = u.Id });
            Say(B, Loc.F("{0} yükü yerden aldı.", UnitName(u)), "good");
        }

        /// <summary>Fırlatmanın alıcıları: her yönde 1..<see cref="MoveRules.ThrowRange"/> kare; aradaki kareler geçilebilir ve ayakta
        /// birimsiz (gövde kesmez), ilk ayakta birim ekip uzmanıysa alıcıdır; duvar, nesne ya da makine hattı keser. Buluttan ve
        /// buluta atılmaz; çıkan uzman tahtada değildir.</summary>
        static List<Pt> ThrowTargets(BState B, Unit u)
        {
            var o = new List<Pt>();
            if (InCloud(B, u.X, u.Y)) return o;
            foreach (var d in Dirs)
                for (int k = 1; k <= ThrowRangeFor(B, u); k++)
                {
                    int x = u.X + d[0] * k, y = u.Y + d[1] * k;
                    if (!Inb(x, y) || InCloud(B, x, y)) break;
                    var t = UnitAt(B, x, y);
                    // Alıcı uzman ya da köpek (aşama 8); aygıt ve tutsak hattı keser
                    if (t != null) { if (IsSpecialist(t) || IsDog(t)) o.Add(new Pt(x, y)); break; }
                    var c = CellAt(B, x, y);
                    if (c.T == "wall" || c.O != null) break;
                }
            return o;
        }

        /// <summary>Fırlatma: yük alıcıya geçer (taşıyıcı değişir). Fx "throw": X/Y alıcının karesi, Unit atan, N alıcı.</summary>
        static void ApplyThrow(BState B, Unit u, int x, int y)
        {
            var to = UnitAt(B, x, y);
            B.Carrier = to.Id;
            RecordWork(B, u, FacilityTitle.Thrower);
            AddFx(B, new Fx { K = "throw", X = x, Y = y, Unit = u.Id, N = to.Id });
            Say(B, Loc.F("{0} yükü fırlattı; yükü artık {1} taşıyor.", UnitName(u), UnitName(to)), "good");
        }

        // ---------- Pusu ----------
        /// <summary>Pusuda tetiklenebilen kitler, kişinin eşya sırasıyla: makineye vuranlar (sis bombası vurmaz).</summary>
        public static IEnumerable<string> AmbushKits(Unit u) => AbilitiesOf(u).Where(a => a != "duman");

        /// <summary>Kişinin pususunda ilk tetiklenecek kit (kartın penceresi onu gösterir); vuran kiti yoksa null.</summary>
        public static string AmbushKit(Unit u) => u == null ? null : AmbushKits(u).FirstOrDefault();

        /// <summary>Pusudaki kitin fazla hasarı: Nişan kazanımı ve Nişancı unvanı, ayrı ayrı.</summary>
        public static int AmbushDamageFor(BState b, Unit u) => b.Moves.AmbushDamage + (TitleOn(b, u, FacilityTitle.Marksman) ? b.Moves.TitleAmbushDamage : 0);

        /// <summary>Pusu kurulur (yönü yok; kişi sonra yürüyebilir ve kitini kullanabilir): makine evresinde <see cref="FireAmbush"/> ateşler.
        /// Fx "ambush": X/Y kişinin karesi, Unit kişi.</summary>
        static void ApplyAmbush(BState B, Unit u)
        {
            u.Ambush = true;
            AddFx(B, new Fx { K = "ambush", X = u.X, Y = u.Y, Unit = u.Id });
            Say(B, Loc.F("{0} pusu kurdu.", UnitName(u)), "sys");
        }

        /// <summary>
        /// Kurulu pusunun kareleri: kişinin bugünkü yerinden kitlerinin normal menzili (<see cref="Targets"/>'ın kuralı), bir makinenin durabileceği
        /// kareler; tekrarsız, kit sırasıyla. Kancanın hattı duvarda, nesnede, bulutta ve ekip üyesinde biter; makineler sayılmaz (yürüyebilirler).
        /// Pusu yoksa, kişi tahtada değilse, suda, bulutta ya da birini taşıyorsa boş.
        /// </summary>
        public static List<Pt> AmbushTiles(BState B, Unit u)
        {
            var o = new List<Pt>();
            if (B?.Moves == null || u == null || !u.Ambush || !OnBoard(u) || u.Carry != 0 || InFlood(B, u.X, u.Y) || InCloud(B, u.X, u.Y)) return o;
            foreach (var kit in AmbushKits(u))
            {
                int from = kit == "emp" ? 2 : 1, to = kit == "emp" || kit == "kanca" ? 5 : 1;
                foreach (var d in Dirs)
                    for (int k = from; k <= to; k++)
                    {
                        int x = u.X + d[0] * k, y = u.Y + d[1] * k;
                        if (!Inb(x, y)) break;
                        bool stands = CellAt(B, x, y).T != "wall" && CellAt(B, x, y).O == null && !InCloud(B, x, y) && UnitAt(B, x, y)?.Side != 'p';
                        if (stands && !o.Any(p => p.X == x && p.Y == y)) o.Add(new Pt(x, y));
                        // EMP engellerin üstünden gider
                        if (!stands && kit == "kanca") break;
                    }
            }
            return o;
        }

        // ---------- Tur sonu ----------
        /// <summary>
        /// Pusular (makine evresi: plandan sonra, uyanmadan önce; makineler yeni yerlerinde). Birim sırasıyla, kişi tahtadaysa ve kimseyi
        /// taşımıyorsa kiti menzilindeki makineye kendi kuralıyla vurur (<see cref="ApplyAbility"/>): ilk hedefi olan kit, en yakın makine. Tetiklenen
        /// kit yeni turda kullanılmış sayılır (kişi yalnız yürür; <see cref="Unit.Fired"/>). Kimseye rastlamayan pusunun bedeli yok. Sonra bütün
        /// birimlerde pusu silinir. Örnek tahtada hiçbir şey yapmaz. RNG çekmez.
        /// </summary>
        static void FireAmbush(BState B)
        {
            if (B.Room == null) return;
            foreach (var u in B.Units.ToList())
            {
                if (!u.Ambush || !IsSpecialist(u) || u.Side != 'p' || !OnBoard(u) || u.Carry != 0 || B.Moves == null) continue;
                if (!AmbushShot(B, u, out string kit, out var t)) continue;
                AddFx(B, new Fx { K = "ambush-hit", X = t.X, Y = t.Y, Unit = t.Id, N = u.Id, Obj = kit });
                Say(B, Loc.F("Pusu: {0} vuruldu.", UnitName(t)), "good");
                // Aşama 10: pusu isabeti yalnız ölçüm anahtarıyla "aygıt"a sayılır (K6)
                if (B.Moves.TallyAmbush) CountTally(B, FacilityCounters.Gadget);
                RecordWork(B, u, FacilityTitle.Marksman);
                ApplyAbility(B, u, t.X, t.Y, kit, AmbushDamageFor(B, u));
                u.Acted = u.WalkKept = u.Fired = true;
                SyncCarried(B);
            }
            foreach (var u in B.Units) u.Ambush = false;
        }

        /// <summary>Pusunun vuracağı makine ve kiti: kit sırası, sonra en yakın, eşitse makinenin sırası. Ekibe ya da bir istasyona zarar verecek
        /// atış yapılmaz (<see cref="AmbushHarms"/>).</summary>
        static bool AmbushShot(BState B, Unit u, out string kit, out Unit target)
        {
            foreach (var k in AmbushKits(u))
                foreach (var t in Targets(B, u, k).Select(p => UnitAt(B, p.X, p.Y)).Where(v => v != null && v.Side == 'e')
                    .OrderBy(v => Man(v.X, v.Y, u.X, u.Y)).ThenBy(v => v.Order).ThenBy(v => v.Id))
                {
                    if (AmbushHarms(B, u, t, k)) continue;
                    kit = k; target = t;
                    return true;
                }
            kit = null; target = null;
            return false;
        }

        /// <summary>Atış kopyada denenir: oyuncunun seçmediği vuruş arkadaşını, ekibin köpeğini, aygıtını ya da istasyonu yaralamaz, yerinden oynatmaz.</summary>
        static bool AmbushHarms(BState B, Unit u, Unit t, string kit)
        {
            var c = B.Clone();
            ApplyAbility(c, ById(c, u.Id), t.X, t.Y, kit, AmbushDamageFor(B, u));
            foreach (var a in B.Units)
            {
                if (a.Side != 'p' || !OnBoard(a)) continue;
                var b = ById(c, a.Id);
                if (!OnBoard(b) || b.Hp < a.Hp || b.Armor < a.Armor || b.Ice < a.Ice || b.X != a.X || b.Y != a.Y) return true;
            }
            return Stations(B).Any(s => { var o = CellAt(c, s.X, s.Y).O; return o == null || o.Hp < CellAt(B, s.X, s.Y).O.Hp; });
        }

        // ---------- Koşu darbesi ----------
        /// <summary>
        /// Koşu darbesinin hedefi: her yönde düz koşu; kare tahta dışı, duvar, nesne, turnikenin kapalı yönü ya da ayakta ekip uzmanıysa
        /// o yönde hedef yok. İlk ayakta makine L + 1. karedeyse ve <see cref="MoveRules.RushRun"/> ≤ L ≤ max(RushRun, yürüyüş) ise
        /// makinenin karesi hedeftir. Gövde, kablo ve bulut koşuyu kesmez.
        /// </summary>
        /// <summary>Koşu darbesinin bir hedefi yalnız iniş karesi su olduğu için mi kapalı (§B.9; sunumun nedeni için).</summary>
        public static bool RushFloodBlocked(BState B, Unit u)
        {
            if (B?.Ev == null || B.Ev.Id != "bolme" || u == null || B.Moves == null) return false;
            int max = Math.Max(B.Moves.RushRun, WalkRange(u));
            foreach (var d in Dirs)
            {
                int px = u.X, py = u.Y;
                for (int k = 1; k <= max + 1; k++)
                {
                    int x = u.X + d[0] * k, y = u.Y + d[1] * k;
                    if (!Inb(x, y) || CellAt(B, x, y).T == "wall" || CellAt(B, x, y).O != null) break;
                    if (!CanStep(B, px, py, x, y)) break;
                    var t = UnitAt(B, x, y);
                    if (t != null)
                    {
                        if (t.Side == 'e' && k - 1 >= B.Moves.RushRun && !Bolted(B, t) && InFlood(B, px, py)) return true;
                        break;
                    }
                    px = x; py = y;
                }
            }
            return false;
        }

        static List<Pt> RushTargets(BState B, Unit u)
        {
            var o = new List<Pt>();
            int max = Math.Max(B.Moves.RushRun, WalkRange(u));
            foreach (var d in Dirs)
            {
                int px = u.X, py = u.Y;
                for (int k = 1; k <= max + 1; k++)
                {
                    int x = u.X + d[0] * k, y = u.Y + d[1] * k;
                    if (!Inb(x, y) || CellAt(B, x, y).T == "wall" || CellAt(B, x, y).O != null) break;
                    if (B.Ev != null && !CanStep(B, px, py, x, y)) break;
                    var t = UnitAt(B, x, y);
                    if (t != null)
                    {
                        // Aşama 10: cıvatalı makine koşu darbesinin hedefi değil (itilmez; boşa hamle olurdu)
                        // §B.9: darbenin indiği kare sudaysa eylem yok
                        if (t.Side == 'e' && k - 1 >= B.Moves.RushRun && !Bolted(B, t) && !InFlood(B, px, py)) o.Add(new Pt(x, y));
                        break;
                    }
                    px = x; py = y;
                }
            }
            return o;
        }

        /// <summary>
        /// Koşu darbesi (belge §4.2): uzman makinenin önündeki kareye koşar (kablo hasarı yok, kapı karesinde çıkmaz, menfezde
        /// ışınlanmaz; yerdeki yükü alır), makine aynı yönde <see cref="MoveRules.RushPush"/> kez itilir (bugünkü itme kuralı: çarpışma
        /// 1 hasar, kablo, yağ, turnike). İtme makineyi yerinden oynatmadıysa ya da makine düştüyse kalan itme yapılmaz. Fx "rush": X/Y
        /// başlangıç, Dx/Dy koşunun farkı, Unit uzman, N makine.
        /// </summary>
        static void ApplyRush(BState B, Unit u, int x, int y)
        {
            var e = UnitAt(B, x, y);
            int dx = Math.Sign(x - u.X), dy = Math.Sign(y - u.Y);
            int ex = x - dx, ey = y - dy;
            AddFx(B, new Fx { K = "rush", X = u.X, Y = u.Y, Dx = ex - u.X, Dy = ey - u.Y, Unit = u.Id, N = e.Id });
            Say(B, Loc.F("{0} koşu darbesi indirdi.", UnitName(u)), "good");
            CountTally(B, FacilityCounters.Push);
            RecordWork(B, u, FacilityTitle.Ram);
            u.X = ex; u.Y = ey;
            PickCargo(B, u);
            var d = Dirs.First(v => v[0] == dx && v[1] == dy);
            for (int i = 0; i < RushPushFor(B, u) && !e.Dead; i++)
            {
                int ox = e.X, oy = e.Y;
                Push(B, e, d);
                if (e.X == ox && e.Y == oy) break;
                // Mars: ilk itme çarpana dek süzdü; ikinci itme duvara yeniden vurmaz
                if (Weightless(B)) break;
            }
        }

        // ---------- İki kişilik iş ----------
        /// <summary>İki kişilik işin kareleri (y, x sırası): kapalı ağır kepenk; uzman karenin sekiz komşusundan birinde.</summary>
        static List<Pt> JointTargets(BState B, Unit u)
        {
            var o = new List<Pt>();
            for (int y = Math.Max(0, u.Y - 1); y <= Math.Min(N - 1, u.Y + 1); y++)
                for (int x = Math.Max(0, u.X - 1); x <= Math.Min(N - 1, u.X + 1); x++)
                    if ((x != u.X || y != u.Y) && IsJointWork(B, x, y)) o.Add(new Pt(x, y));
            return o;
        }

        /// <summary>Kare iki kişilik iş: kapalı kepenk.</summary>
        static bool IsJointWork(BState B, int x, int y)
        {
            var c = CellAt(B, x, y);
            return c.Shutter && c.T == "wall";
        }

        static bool Beside(Unit u, int x, int y) => Math.Max(Math.Abs(u.X - x), Math.Abs(u.Y - y)) == 1;

        /// <summary>
        /// İki kişilik iş (belge §4.5): başka bir uzman bu karede tutuyorsa (tahtada ve hâlâ karenin sekiz komşusunda) iş açılır
        /// (kepenk kalkar: T = "floor", bayrak kalır), tutuş biter. Değilse uzman tutar (öncekini ezer); ikinci uzman bu
        /// tur gelmezse tur sonunda boşa gider. Fx "open" / "hold": X/Y iş karesi, Unit uzman, N açılışta tutan.
        /// </summary>
        static void ApplyJoint(BState B, Unit u, int x, int y)
        {
            var holder = B.HoldId != 0 && B.HoldId != u.Id && B.HoldX == x && B.HoldY == y ? ById(B, B.HoldId) : null;
            if (holder != null && OnBoard(holder) && Beside(holder, x, y))
            {
                CellAt(B, x, y).T = "floor";
                B.HoldId = 0;
                B.HoldX = B.HoldY = -1;
                AddFx(B, new Fx { K = "open", X = x, Y = y, Unit = u.Id, N = holder.Id });
                Say(B, Loc.T("Kepenk kalktı."), "good");
                return;
            }
            B.HoldId = u.Id;
            B.HoldX = x; B.HoldY = y;
            AddFx(B, new Fx { K = "hold", X = x, Y = y, Unit = u.Id });
            Say(B, Loc.F("{0} kepengi tutuyor: ikinci uzman bu tur gelmeli.", UnitName(u)), "sys");
        }

        // ---------- Menfez ----------
        /// <summary>
        /// Menfezin hedefi (her uzman; kayıt 28'den önce yalnız Analist): uzman bir menfez ucundaysa (uzaklık 0) ya da ucu yürüyüşüyle d adımda varılabiliyorsa ve
        /// d &lt; yürüyüş, aynı numaralı öbür uç (üstünde ayakta birim yoksa) hedeftir. Gövde ve yük öbür ucu kapatmaz. Yürüyüşü bitmiş (menfez ucuna
        /// yürümüş, <see cref="Unit.VentStep"/>) uzman yalnız durduğu uçtan girer.
        /// </summary>
        static List<Pt> VentTargets(BState B, Unit u)
        {
            var o = new List<Pt>();
            int range = WalkRange(u);
            var dist = VentDist(B, u);
            foreach (var near in AllTiles())
            {
                int n = CellAt(B, near.X, near.Y).Vent;
                if (n == 0 || !dist.TryGetValue(near.Y * N + near.X, out int d) || d >= range) continue;
                foreach (var far in AllTiles())
                {
                    if ((far.X == near.X && far.Y == near.Y) || CellAt(B, far.X, far.Y).Vent != n) continue;
                    if (far.X == u.X && far.Y == u.Y || !Passable(B, far.X, far.Y) || UnitAt(B, far.X, far.Y) != null) continue;
                    if (!o.Any(t => t.X == far.X && t.Y == far.Y)) o.Add(far);
                }
            }
            return o;
        }

        /// <summary>Menfez ucuna yürüyüp yürüyüşü biten (<see cref="Unit.VentStep"/>), yeteneğini kullanmamış ve hâlâ bir menfez ucunda duran ekip birimi.</summary>
        static bool AtVentAfterWalk(BState B, Unit u) =>
            u.VentStep && !u.Acted && B.Phase == "player" && u.Side == 'p' && OnBoard(u) && !IsGadget(u) && CellAt(B, u.X, u.Y).Vent != 0;

        /// <summary>Menfeze girilebilecek karelerin uzaklığı: yürüyebilen için <see cref="WalkDist"/>, yürüyüşü bitmiş için yalnız durduğu kare (0).</summary>
        static Dictionary<int, int> VentDist(BState B, Unit u) =>
            CanMove(B, u) ? WalkDist(B, u, WalkRange(u)) : new Dictionary<int, int> { [u.Y * N + u.X] = 0 };

        /// <summary>Uzmanın karesi (0) ve <see cref="Walk"/>'ın vardığı karelerin BFS uzaklığı (y*8+x → adım).</summary>
        static Dictionary<int, int> WalkDist(BState B, Unit u, int move)
        {
            // §B.9: bant adımı bedava, uzaklık adım sayısı değil yürüyüş bedelidir
            if (Is(B, "yuruyenyol"))
            {
                var cost = new Dictionary<int, int>();
                BeltWalk(B, u, move, null, cost);
                return cost;
            }
            var parent = new Dictionary<int, int>();
            var o = new Dictionary<int, int> { [u.Y * N + u.X] = 0 };
            int start = u.Y * N + u.X;
            foreach (var t in Walk(B, u, move, parent))
            {
                int d = 0;
                for (int k = t.Y * N + t.X; k != start; k = parent[k]) d++;
                o[t.Y * N + t.X] = d;
            }
            return o;
        }

        /// <summary>
        /// Menfez (belge §4.6): uzman öbür uca geçer (yürüyüşü orada biter, yeteneği kullanılabilir kalır); öbür uçtaki yükü alır.
        /// Fx "vent": X/Y yakın uç, Dx/Dy öbür uca fark, Unit uzman.
        /// </summary>
        static void ApplyVent(BState B, Unit u, int x, int y)
        {
            int n = CellAt(B, x, y).Vent;
            var dist = VentDist(B, u);
            var near = AllTiles().Where(t => (t.X != x || t.Y != y) && CellAt(B, t.X, t.Y).Vent == n && dist.ContainsKey(t.Y * N + t.X))
                .OrderBy(t => dist[t.Y * N + t.X]).First();
            AddFx(B, new Fx { K = "vent", X = near.X, Y = near.Y, Dx = x - near.X, Dy = y - near.Y, Unit = u.Id });
            Say(B, Loc.F("{0} menfezden geçti.", UnitName(u)), "good");
            u.X = x; u.Y = y;
            u.VentStep = false;
            PickCargo(B, u);
        }

        /// <summary>İki kişilik işin tutuşu bırakılır (tur sonu: telsize "boşa gitti"). Örnek tahtada hiçbir şey yapmaz.</summary>
        static void ClearHold(BState B)
        {
            if (B.Room == null || B.HoldId == 0) return;
            B.HoldId = 0;
            B.HoldX = B.HoldY = -1;
            Say(B, Loc.T("Tutuş boşa gitti."), "sys");
        }
    }
}
