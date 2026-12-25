using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Kim konuşuyor. Rengi ve biçimi bu belirler: Order turuncu (oyuncunun emri), Team yeşil (sahadaki ekip), Machine kırmızı
    /// (makinelerin hareketi).</summary>
    public enum RadioVoice { Order, Team, Machine }

    /// <summary>Telsiz kutusunun bir satırı (SonSalter_TelsizKonusmalari). Metin oluşurken gösterilen dilde yazılır; kayda girmez.</summary>
    [System.Serializable]
    public sealed class RadioLine
    {
        public RadioVoice Voice;
        /// <summary>Başlık: “KOMUTA   /   GİDEN”, “IRIS   /   GELEN”, “1 · DRON   /   HAREKET”.</summary>
        public string Head;
        public string Text;
        /// <summary>Makinenin vuruşu (“−2”). Vuruş tahtada oynayınca yazılır, satır ekrandayken gelir.</summary>
        public string Hit;
        /// <summary>Karşıdan ses yok: dalga düz durur (“Cevap yok.”).</summary>
        public bool Silent;
    }

    /// <summary>
    /// Telsiz kutusunun zamanı. Tek kutu vardır, satırlar birikmez:
    /// <list type="bullet">
    /// <item>Emir ve makine satırı hemen yazılır, ekrandakinin yerine geçer.</item>
    /// <item>Ekibin satırı, ekrandaki emir ya da makine satırı en kısa süresini doldurunca yazılır. Bekleyen tek satırdır; yenisi eskisinin
    /// yerine geçer, yeni emir onu düşürür.</item>
    /// <item><see cref="Hold"/> (makine evresi) açıkken makine satırı kapanmaz, yerine sıradaki gelir.</item>
    /// </list>
    /// Saf mantık: sahne, font, oyun kuralı bilmez. Girdiyi ve canlandırmayı bekletmez.
    /// </summary>
    public sealed class RadioQueue
    {
        [System.Serializable]
        public struct Times
        {
            public float FadeIn, FadeOut, Flash;
            /// <summary>Satırın ekranda kaldığı süre: LifeBase + harf × LifePerLetter, LifeMin ile LifeMax arasında.</summary>
            public float LifeBase, LifePerLetter, LifeMin, LifeMax;
            /// <summary>Ekibin satırı gelmeden önce emrin ve makine satırının en az durduğu süre.</summary>
            public float OrderLeast, MachineLeast;
            /// <summary>Dalganın konuştuğu süre: harf × TalkPerLetter, TalkMin ile TalkMax arasında; makinede Pulse.</summary>
            public float TalkPerLetter, TalkMin, TalkMax, Pulse, TalkFade;

            /// <summary>Fragmandaki değerler (raid_tokens › hud.ek5.radio.time ile aynı).</summary>
            public static Times Default => new Times
            {
                FadeIn = .126f, FadeOut = .18f, Flash = .16f,
                LifeBase = 1f, LifePerLetter = .045f, LifeMin = 1.8f, LifeMax = 3.4f,
                OrderLeast = .9f, MachineLeast = .7f,
                TalkPerLetter = .05f, TalkMin = .6f, TalkMax = 1.7f, Pulse = .45f, TalkFade = .2f,
            };
        }

        readonly Times t;
        RadioLine waiting;
        string hit;
        float age, struckAt = -1, leftAt = -1;

        public RadioQueue(Times times) { t = times; }

        /// <summary>Ekrandaki satır; kutu kapalıyken null.</summary>
        public RadioLine Shown { get; private set; }
        /// <summary>Sırasını bekleyen ekip satırı (yoksa null).</summary>
        public RadioLine Waiting => waiting;
        /// <summary>Makine evresi sürüyor: makine satırı kapanmaz.</summary>
        public bool Hold { get; set; }
        /// <summary>Kutunun görünürlüğü, 0–1.</summary>
        public float Alpha { get; private set; }
        /// <summary>Satır yeni yazıldı ya da vuruş geldi: soldaki çubuk parlar, 1’den 0’a.</summary>
        public float Flash => Shown == null ? 0 : Mathf.Max(Fall(age), struckAt < 0 ? 0 : Fall(age - struckAt));
        /// <summary>Dalganın boyu, 0–1: konuşurken 1, susunca 0.</summary>
        public float Talk
        {
            get
            {
                if (Shown == null || Shown.Silent) return 0;
                float since = struckAt >= 0 ? age - struckAt : age;
                float length = Shown.Voice == RadioVoice.Machine ? t.Pulse : Mathf.Clamp(Letters * t.TalkPerLetter, t.TalkMin, t.TalkMax);
                return Mathf.Clamp01((length + t.TalkFade - since) / t.TalkFade);
            }
        }
        /// <summary>Satırın yaşı (sn).</summary>
        public float Age => age;

        int Letters => string.IsNullOrEmpty(Shown.Text) ? 0 : Shown.Text.Length;
        float Life => Mathf.Clamp(t.LifeBase + Letters * t.LifePerLetter, t.LifeMin, t.LifeMax);
        float Least => Shown.Voice == RadioVoice.Order ? t.OrderLeast : t.MachineLeast;
        float Fall(float since) => since < 0 ? 0 : Mathf.Clamp01(1 - since / t.Flash);

        public void Say(RadioLine line)
        {
            if (line == null) return;
            // Kapanmakta olan kutu dolu sayılmaz
            bool busy = Shown != null && leftAt < 0 && Shown.Voice != RadioVoice.Team && (age < Least || Hold);
            if (line.Voice == RadioVoice.Team && busy) { waiting = line; return; }
            Write(line);
        }

        public void Clear() { Shown = waiting = null; Hold = false; Alpha = 0; leftAt = -1; }

        public void Step(float seconds)
        {
            if (Shown == null) return;
            age += seconds;
            if (Shown.Hit != hit) { hit = Shown.Hit; if (!string.IsNullOrEmpty(hit)) struckAt = age; }
            bool held = Hold && Shown.Voice == RadioVoice.Machine;
            if (waiting != null && !held && age >= Least) { Write(waiting); return; }
            if (leftAt < 0 && !held && age >= (Shown.Voice == RadioVoice.Machine ? t.MachineLeast : Life)) leftAt = age;
            if (leftAt < 0) { Alpha = Mathf.Min(1, Alpha + seconds / t.FadeIn); return; }
            Alpha = Mathf.Clamp01(1 - (age - leftAt) / t.FadeOut);
            if (Alpha <= 0) Shown = null;
        }

        // Açık kutu kapanıp açılmaz, yalnız yazısı değişir
        void Write(RadioLine line) { Shown = line; waiting = null; hit = line.Hit; age = 0; struckAt = leftAt = -1; }
    }
}
