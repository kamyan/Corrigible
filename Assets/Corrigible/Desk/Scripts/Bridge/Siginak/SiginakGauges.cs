using System;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// YZ ALARMI ve İFŞA yeni harekâtta kumaşla örtülüdür (SonSalter_IlkSaatler PROMPT §8). İlk değerini alan göstergenin örtüsü oda pozunda bir kez iner: altındaki kırmızı ışık
    /// iki kez yanar, kumaş düşer, değer değişir, çevresinde amber kenar nefes alırken bilgi kâğıdı açılır (12 s ya da ilk tık). İkisi birden geldiyse önce alarm.
    /// <para>
    /// Yalnız sunumdur: komut göndermez, girdiyi kilitlemez. Değer örtü inene dek eski hâlinde bekler (<see cref="Held"/>; <see cref="SiginakDesk"/> 0 yazar). Hangisinin
    /// açıldığı yan dosyada durur (<see cref="SiginakDeskStore"/>), kayıt sürümü değişmez; kayıttan devamda canlandırma oynamaz.
    /// </para>
    /// </summary>
    public sealed class SiginakGauges : MonoBehaviour
    {
        [Serializable] public struct Part
        {
            public GaugeCover cover;
            [Tooltip("Açılınca panonun çevresinde yanan amber kenar.")] public CueBox frame;
            [Tooltip("Bilgi kâğıdının üstüne ortalandığı nokta (göstergenin tepesi).")] public Transform top;
            [Tooltip("Panonun üzerine gelme hedefi: örtülüyken ve kâğıt açıkken etiket açmaz.")] public DeskTarget target;
        }

        sealed class Note : IHoverSource
        {
            public Gauge Of;
            public Simulation Sim;
            public string HoverTitle => GaugeNote.Title(Of);
            public string Line => GaugeNote.Text(Sim, Of);
        }

        [SerializeField] GameController game;
        [SerializeField] SiginakDesk desk;
        [SerializeField] LiberationDeskView surface;
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] SiginakShiftClose shiftClose;
        [SerializeField] HoverTag tag;
        [SerializeField] Part alarm, exposure;
        [Tooltip("Kâğıt açıkken göstergeye vuran amber ışık (gölgesiz, kenarla birlikte nefes alır).")]
        [SerializeField] Light glow;

        /// <summary>Örtü inmiş (ya da inmeye başlamış), değer örtünün altında bekliyor, kâğıt yeterince görünmedi, oda pozundan çıkıldı.</summary>
        readonly bool[] open = { true, true }, held = new bool[2], owed = new bool[2], away = new bool[2];
        readonly Note note = new Note();
        Simulation of;
        int running = -1;
        bool again, fell;
        float t, seen;

        Simulation Sim => game != null ? game.Sim : null;
        Part At(int g) => g == (int)Gauge.Alarm ? alarm : exposure;
        static float Num(string key, float fallback) => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("deskCue." + key, fallback) : fallback;
        static float ValueAt => GaugeCover.LightSeconds + GaugeCover.FallSeconds + Num("gaugeCover.valueDelayS", 0.13f);
        /// <summary>Sayacın dönüş süresi.</summary>
        public static float RollSeconds => Num("gaugeCover.rollS", 0.4f);
        static float NoteAt => ValueAt + RollSeconds;

        /// <summary>Değer örtünün altında bekliyor: gösterge, telsiz ekranı ve rapor eski hâlini yazar.</summary>
        public bool Held(Gauge g) => held[(int)g];
        public bool IsOpen(Gauge g) => open[(int)g];
        /// <summary>Bir gösterge açılıyor ya da kâğıdı duruyor: başka işaret yanmaz.</summary>
        public bool Opening => running >= 0;
        public bool NoteOpen => Opening && t >= NoteAt;
        /// <summary>Açılışın saniyesi (testler ve kareler).</summary>
        public float Clock => Opening ? t : -1;
        public Part PartOf(Gauge g) => At((int)g);
        /// <summary>Örtünün altındaki değer ortaya çıktı ya da oyun değişti.</summary>
        public event Action Changed;

        void Awake()
        {
            for (int i = 0; i < 2; i++)
            {
                int g = i;
                if (At(g).target != null) At(g).target.BlockedOverride = () => held[g] || running == g || surface == null || surface.InputBlocked;
            }
        }

        void OnDisable()
        {
            if (running >= 0) End(true);
        }

        // ---------- kayıt ----------

        /// <summary>Yeni oyun ya da kayıttan devam (masa sayaçlarını yazmadan önce çağırır).</summary>
        public void Load(Simulation sim)
        {
            Quiet();
            running = -1;
            of = sim;
            var stored = sim?.Record == null || Fresh(sim) ? (0, 0) : SiginakDeskStore.LoadGauges(sim.Record);
            for (int i = 0; i < 2; i++)
            {
                open[i] = sim == null || GaugeCovers.StartsOpen(sim, (Gauge)i, i == 0 ? stored.Item1 : stored.Item2);
                held[i] = !open[i];
                owed[i] = away[i] = false;
            }
            Dress();
            Changed?.Invoke();
        }

        static bool Fresh(Simulation sim) => sim.S.Day == 0 && sim.Record.commands.Count == 0;

        /// <summary>Yan dosyaya yazılacak hâl; bu kayıt henüz yüklenmediyse (poz değişimi notları erken yazdırınca) dosyadaki.</summary>
        public (int alarm, int exposure) StoredFor(GameRecord record) =>
            of?.Record != null && ReferenceEquals(record, of.Record) ? (open[0] ? 1 : 0, open[1] ? 1 : 0) : SiginakDeskStore.LoadGauges(record);

        /// <summary>İki göstergeyi canlandırmasız açar (tasarım kareleri ve testler).</summary>
        public void OpenNow()
        {
            if (running >= 0) End(false);
            for (int i = 0; i < 2; i++) { open[i] = true; owed[i] = false; Reveal(i, false); }
            Dress();
        }

        // ---------- açılış ----------

        void Update()
        {
            var mouse = Mouse.current;
            Advance(Mathf.Min(Time.unscaledDeltaTime, 0.1f), mouse != null &&
                (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame));
        }

        bool AtDesk => rig != null && rig.Current == SiginakPose.Desk && surface != null && !surface.InputBlocked && !surface.RaidReportPending && !RaidLauncher.IsRaidLoaded;

        bool Ready => AtDesk && !rig.InTransition && of.S.Ending == null && !surface.MapRevealPending && (shiftClose == null || !shiftClose.HoldCounters);

        /// <summary>Açılışı ilerletir (<c>Update</c> gerçek zamanla; testler doğrudan).</summary>
        internal void Advance(float dt, bool clicked)
        {
            if (of == null || of != Sim) return;
            Dress();
            if (running < 0)
            {
                if (rig != null && rig.Current != SiginakPose.Desk) for (int i = 0; i < 2; i++) away[i] = true;
                if (!Ready) return;
                for (int i = 0; i < 2 && running < 0; i++)
                {
                    if (!open[i] && GaugeCovers.Due(of, (Gauge)i) && Shown(i)) Begin(i, false);
                    else if (owed[i] && away[i]) Begin(i, true);
                }
                return;
            }
            bool had = t >= NoteAt;
            t += dt;
            bool left = !AtDesk;
            var part = At(running);
            if (!again)
            {
                if (left && !had) { End(true); return; }
                if (part.cover != null) part.cover.Step(t);
                if (!fell && t >= GaugeCover.LightSeconds)
                {
                    fell = true;
                    float pan = desk != null && part.top != null ? desk.PanOf(part.top.position) : 0;
                    Sfx.Play(Cue.PinDrop, 1, pan);
                    Sfx.Play(Cue.PaperSlide, 0.4f, pan);
                }
                if (held[running] && t >= ValueAt) Reveal(running, true);
            }
            if (t < NoteAt) return;
            // Kâğıt: üzerinde durulan başka nesne etiketi alırsa bırakınca geri gelir
            if (!left && tag != null && (!had || tag.Owner == null)) tag.ShowAbove(note, Top(part), Num("gaugeCover.paperGapPx", 14));
            else if (tag != null && tag.Owner == note) tag.SetAnchor(note, Top(part));
            if (had && tag != null && tag.Owner == note) seen += dt;
            float on = t - NoteAt, all = Num("gaugeForS", 12);
            if (left || had && clicked || on >= all) { End(seen < Num("gaugeCover.paperMinS", 3)); return; }
            if (part.frame == null) return;
            if (!had) part.frame.ShapePx(Num("gaugeFramePx", 5), Num("boardHaloPx", 13));
            float breath = Mathf.Lerp(1, Num("low", 0.25f), 0.5f - 0.5f * Mathf.Cos(on * Num("pulseHz", 0.5f) * 2 * Mathf.PI));
            float level = breath * Mathf.Clamp01(Mathf.Min(on / 0.2f, (all - on) / Mathf.Max(0.01f, Num("fadeS", 0.5f))));
            part.frame.SetLevel(level);
            Shine(part, level);
        }

        /// <param name="noteOnly">Kâğıt bir kez daha (3 saniyeden az göründüyse).</param>
        void Begin(int g, bool noteOnly)
        {
            running = g;
            again = noteOnly;
            fell = false;
            seen = 0;
            t = noteOnly ? NoteAt - 1e-4f : 0;
            owed[g] = away[g] = false;
            note.Of = (Gauge)g;
            note.Sim = of;
            open[g] = true;
            if (!noteOnly && desk != null) desk.SaveNotes(); // yarıda kapanan oyun açılışı yinelemez
        }

        /// <summary>Kâğıt ve kenar söner; yarıda kesilen açılış sessizce tamamlanır.</summary>
        /// <param name="unread">Kâğıt yeterince görünmedi: oda pozuna dönünce bir kez daha.</param>
        void End(bool unread)
        {
            int g = running;
            running = -1;
            Quiet();
            if (unread && !again) { owed[g] = true; away[g] = rig != null && rig.Current != SiginakPose.Desk; }
            if (held[g]) Reveal(g, false);
            Dress();
        }

        void Quiet()
        {
            if (tag != null) tag.Hide(note);
            for (int i = 0; i < 2; i++) if (At(i).frame != null) At(i).frame.SetLevel(0);
            if (glow != null) glow.enabled = false;
        }

        void Shine(Part part, float level)
        {
            if (glow == null) return;
            glow.transform.position = part.frame.transform.position + new Vector3(0, 0.1f, -0.4f);
            glow.color = SiginakTheme.Active.ColorOf("deskCue.frameColor");
            glow.range = Num("lightRange", 0.8f);
            glow.intensity = level * Num("gaugeCover.glowIntensity", 0.35f);
            glow.enabled = level > 0;
        }

        void Reveal(int g, bool animate)
        {
            if (!held[g]) return;
            held[g] = false;
            if (desk != null) desk.ShowGauge((Gauge)g, animate);
            Changed?.Invoke();
        }

        bool Shown(int g) => g == (int)Gauge.Alarm || ShelterEventSnapshotBuilder.ExposureVisible(of);

        /// <summary>Örtüler durumla aynı: örtülüyse yerinde, açıksa yok (oynayan açılış kendi pozunu yazar).</summary>
        void Dress()
        {
            for (int i = 0; i < 2; i++)
            {
                var cover = At(i).cover;
                if (cover == null || i == running) continue;
                if (!open[i] && of != null && Shown(i)) cover.Rest(); else cover.Off();
            }
        }

        Vector2 Top(Part part) => rig != null && rig.View != null && part.top != null ? (Vector2)rig.View.WorldToScreenPoint(part.top.position) : default;
    }
}
