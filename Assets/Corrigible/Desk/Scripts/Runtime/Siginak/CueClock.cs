using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Odadaki tek işaretin saati (ilk saatler planı, aşama 1; Docs/ILK-SAATLER-PLANI.md): ışığın nabzı, 20 saniyede nesnenin kımıldaması,
    /// 45 saniyede tek teleks satırı. Saf sınıftır; sahneyi, simülasyonu ve girdiyi <c>SiginakCue</c> okur, her karede <see cref="Step"/>'e
    /// verir. Fareyi gezdirmek girdi sayılmaz (ne yapacağını arayan oyuncu fareyi gezdirir); tık, tuş ve tekerlek sayılır.
    /// </summary>
    public sealed class CueClock
    {
        /// <summary>Süreler (tema: <c>deskCue.*</c>).</summary>
        public struct Timing
        {
            /// <summary>İşaret belli olduktan sonra ışığın yanması (s), kararması (s).</summary>
            public float StartS, FadeS;
            /// <summary>Nabzın hızı ve en sönük hâli (0–1).</summary>
            public float PulseHz, Low;
            /// <summary>Hareketsizlik: nesne kımıldar, sonra bu aralıkla yineler; teleks satırı.</summary>
            public float NudgeS, RepeatS, LineS;

            public static Timing From(SiginakTheme t)
            {
                float N(string key, float fallback) => t != null ? t.NumberOf(key, fallback) : fallback;
                return new Timing
                {
                    StartS = N("deskCue.startS", 0.6f), FadeS = N("deskCue.fadeS", 0.5f), PulseHz = N("deskCue.pulseHz", 0.5f), Low = N("deskCue.low", 0.25f),
                    NudgeS = N("deskCue.nudgeS", 20), RepeatS = N("deskCue.repeatS", 20), LineS = N("deskCue.lineS", 45),
                };
            }

            /// <summary>Baskının süreleri (aşama 2; <c>hud.ek5.cue.*</c>): düşünen oyuncu dürtülmesin diye odanınkinin iki katı.</summary>
            public static Timing From(RaidTheme t)
            {
                float N(string key, float fallback) => t != null ? t.Number("hud.ek5.cue." + key, fallback) : fallback;
                return new Timing
                {
                    StartS = N("startS", 0.4f), FadeS = N("fadeS", 0.4f), PulseHz = N("pulseHz", 0.5f), Low = N("low", 0.25f),
                    NudgeS = N("nudgeS", 40), RepeatS = N("repeatS", 40), LineS = N("lineS", 90),
                };
            }
        }

        /// <summary>Bir karenin durumu.</summary>
        public struct Frame
        {
            /// <summary>İşaretin nesnesi (0: bu bakıştan görünen nesne yok, yalnız satır).</summary>
            public int Spot;
            /// <summary>İşin adı; satır iş başına bir kez basılır. Boşsa işaret yok.</summary>
            public string Topic;
            /// <summary>Oyuncu bu işi biliyor: ışık hemen değil, ancak uzun durunca yanar; nesnesi görünürken satır basılmaz.</summary>
            public bool Quiet;
            /// <summary>Oyuncu bu işareti bir kez gördü (baskın, 26 Aralık 2026): ışık yine ancak uzun durunca yanar; satır basılabilir.</summary>
            public bool Seen;
            /// <summary>Bu karede tık, tuş ya da tekerlek var.</summary>
            public bool Active;
            /// <summary>Oda kilitli (kâğıt, dizi, baskın) ya da başka bir lamba çağırıyor: işaret yok, saat baştan.</summary>
            public bool Blocked;
            /// <summary>İşaret aynı işin öteki yerine geçti (satırdan hedef kareye): ışık sönüp baştan yanmaz, nabız kaldığı yerden sürer.</summary>
            public bool Carry;
            public float Dt;
        }

        readonly HashSet<string> said = new HashSet<string>();
        int spot;
        string topic;
        float shown, phase, fade;
        int nudges;

        /// <summary>Saatin izlediği nesne (0: yok).</summary>
        public int Spot => spot;
        /// <summary>Son girdiden beri geçen süre (s).</summary>
        public float Idle { get; private set; }
        /// <summary>Işığın o anki düzeyi (0 sönük, 1 en parlak).</summary>
        public float Level { get; private set; }
        /// <summary>Işık yanıyor (nabzın sönük anında da).</summary>
        public bool Lit { get; private set; }
        /// <summary>Bu karede nesne kımıldar; <see cref="FirstNudge"/>: duruşun ilk kımıldayışı (sesi de çalar).</summary>
        public bool Nudge { get; private set; }
        public bool FirstNudge { get; private set; }
        /// <summary>Bu karede teleks satırı basılır.</summary>
        public bool Line { get; private set; }

        /// <summary>Yeni oyun ve kayıttan devam: söylenmiş satırlar da unutulur.</summary>
        public void Reset()
        {
            said.Clear();
            Restart(0, null);
        }

        void Restart(int newSpot, string newTopic)
        {
            spot = newSpot;
            topic = newTopic;
            shown = phase = fade = Idle = Level = 0;
            nudges = 0;
            Lit = false;
        }

        public void Step(in Frame f, in Timing t)
        {
            Nudge = FirstNudge = Line = false;
            if (f.Blocked || f.Topic == null) { Restart(0, null); return; }
            if (f.Spot != spot && f.Carry && Lit && !f.Quiet && !f.Seen && f.Topic == topic) { spot = f.Spot; Idle = 0; nudges = 0; }
            else if (f.Spot != spot || f.Topic != topic) Restart(f.Spot, f.Topic);
            float dt = Mathf.Max(0, f.Dt);
            shown += dt;
            if (f.Active) { Idle = 0; nudges = 0; }
            else Idle += dt;

            Lit = spot != 0 && (f.Quiet || f.Seen ? Idle >= t.NudgeS : shown >= t.StartS);
            if (fade <= 0) phase = 0;
            fade = Mathf.MoveTowards(fade, Lit ? 1 : 0, dt / Mathf.Max(0.01f, t.FadeS));
            phase += dt;
            Level = fade * Mathf.Lerp(t.Low, 1, 0.5f - 0.5f * Mathf.Cos(phase * t.PulseHz * 2 * Mathf.PI));

            if (Lit && Idle >= t.NudgeS + nudges * Mathf.Max(1, t.RepeatS))
            {
                Nudge = true;
                FirstNudge = nudges == 0;
                nudges++;
            }
            // Görünen nesne yoksa satır kımıldamanın yerine geçer (yoksa oyuncu o bakışta yardımsız kalırdı)
            if ((spot == 0 ? Idle >= t.NudgeS : !f.Quiet && Idle >= t.LineS) && said.Add(topic)) Line = true;
        }
    }
}
