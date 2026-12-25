using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın geçişi (K5b notu): tam ekran Overlay — tüp camı (köşe 74/64), HAT AÇILIYOR (CP 700 76, 7 px hayalet),
    /// SİNYAL 10 kutu + yüzde, hedef ve saha masası satırı, arkada baskın kamerasıyla birebir 8 × 8 izometrik ızgara (α .2),
    /// statik (α .55, her kare rastgele ofset), 1,2 s'de yuvarlanan bant, tarama çizgisi, köşe kararması.
    /// Zaman çizelgesi (emirden itibaren): 0,30 kamera yola çıkar — geri çekilir, CRT'ye döner, ekrana yaklaşır
    /// (SiginakCameraRig.BeginDive, 2,4 s, tek kesintisiz hareket; son 0,25 s'de bu katman devralır) · tüp 4 px çizgiden 0,15 s'de açılır · statik +
    /// başlık, kutular 0,1 s arayla · ızgara parlar, statik %20 · sahne açılır, katman 0,2 s'de söner. Dönüş tersi (0,6 s;
    /// kamera aynı yoldan geri çıkar). Boşluk ya da tık dalışı ve diziyi atlar (ekranda yazmaz). Shader yok: hepsi UI katmanı.
    /// </summary>
    public sealed class CrtTransition : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform tube;
        [SerializeField] CanvasGroup content;
        [SerializeField] TMP_Text channel, code, title, ghost, sync, percent, target, cameraLine, footer;
        [SerializeField] Image[] boxes = Array.Empty<Image>();
        [SerializeField] Graphic[] gridLines = Array.Empty<Graphic>();
        [SerializeField] RawImage noise;
        [SerializeField] RectTransform rollBar;

        float fadeInAt = -1, fadeOutAt = -1, gridAlpha = 0.2f, gridFadeFrom, noiseAlpha = 0.55f;
        bool skip;

        /// <summary>
        /// Sinyalin oturması (baskına geçişte donma düzeltmesi, 23 Aralık 2026): HAT bitince statik ve yuvarlanan bant bu sürede söner, ekranda
        /// kımıldayan bir şey kalmaz. Sahne bundan sonra etkinleşir; etkinleşmenin ve ilk çizimlerin uzun kareleri durgun ekrana düşer, görünmez
        /// (<c>SiginakCrt.Reveal</c> ısınmayı bunun arkasında bekler). Atlanınca kısa.
        /// </summary>
        public const float SettleS = 0.25f, SettleSkipS = 0.1f;

        /// <summary>
        /// Açılış beklemesi (donma düzeltmesi): yükleme başladığında tüp kapalı (4 px'lik çizgi, kımıldayan yok) kalır, HAT'ın saati son
        /// <see cref="OpenHoldFrames"/> kare kısa sürünce ya da en çok <see cref="OpenHoldMaxS"/> sonra başlar. Editörde soğuk yüklemenin
        /// ilk karesi Game view'i yükleme kilidinde bekletir (~80 ms); o kare böylece durgun ekrana düşer. Build'de iki kare sürer.
        /// </summary>
        public const float OpenHoldMaxS = 0.25f;
        public const int OpenHoldFrames = 2;

        float settleAt = -1, settleS = SettleS, noiseFrom, rollClock, rollAlpha = 1;
        Graphic rollGraphic;

        public bool Playing { get; private set; }

        /// <summary>Katman ekranı tümüyle örtüyor mu (açık, tam opak, sönmüyor): altında çizilen görünmez.</summary>
        public bool Covers => isActiveAndEnabled && group != null && group.alpha >= 1 && fadeOutAt < 0;

        /// <summary>Sinyal oturdu: statik ve yuvarlanan bant söndü, katmanda kımıldayan bir şey yok.</summary>
        public bool Settled => settleAt >= 0 && Time.unscaledTime - settleAt >= settleS;

        /// <summary>Künyeler (giriş geçişinin katmanı aynı yere yazar, SonSalter_BaskinGecisi §4).</summary>
        public TMP_Text ChannelText => channel;
        public TMP_Text CodeText => code;
        public TMP_Text FooterText => footer;

        public void Configure(CanvasGroup root, RectTransform tubeRoot, CanvasGroup contentGroup, TMP_Text channelText, TMP_Text codeText, TMP_Text titleText,
            TMP_Text ghostText, TMP_Text syncText, TMP_Text percentText, TMP_Text targetText, TMP_Text cameraText, TMP_Text footerText, Image[] syncBoxes, Graphic[] grid, RawImage staticLayer, RectTransform roll)
        {
            group = root; tube = tubeRoot; content = contentGroup; channel = channelText; code = codeText; title = titleText; ghost = ghostText;
            sync = syncText; percent = percentText; target = targetText; cameraLine = cameraText;
            footer = footerText; boxes = syncBoxes; gridLines = grid; noise = staticLayer; rollBar = roll;
        }

        static SiginakTheme T => SiginakTheme.Active;

        void Show(CrtTransitionData d, string titleText)
        {
            gameObject.SetActive(true);
            channel.text = d.Channel;
            code.text = d.Code;
            title.text = ghost.text = titleText;
            sync.text = d.Sync;
            target.text = d.Target;
            cameraLine.text = d.Camera;
            footer.text = d.Footer;
        }

        void SetBoxes(int filled)
        {
            var on = T.ColorOf("crt.phosphor");
            for (int i = 0; i < boxes.Length; i++)
            {
                bool f = i < filled;
                // Dolu kutu fosfor dolgu; boş kutu sönük 2 px kenar (alt öğe)
                boxes[i].color = f ? on : Color.clear;
                var edge = boxes[i].transform.childCount > 0 ? boxes[i].transform.GetChild(0).GetComponent<Image>() : null;
                if (edge != null) edge.enabled = !f;
            }
            percent.text = DeskFormat.Percent(boxes.Length > 0 ? 100.0 * filled / boxes.Length : 0);
        }

        void SetGrid(float alpha)
        {
            gridAlpha = alpha;
            var c = T.ColorOf("crt.phosphor");
            c.a = alpha;
            foreach (var g in gridLines) if (g != null) g.color = c;
        }

        Graphic RollGraphic
        {
            get
            {
                if (rollGraphic == null && rollBar != null)
                {
                    rollGraphic = rollBar.GetComponent<Graphic>();
                    if (rollGraphic != null) rollAlpha = rollGraphic.color.a;
                }
                return rollGraphic;
            }
        }

        /// <summary>Oturmanın <paramref name="p"/> anı (0 → 1): statik ve bant söner; 1'de statik kapanır.</summary>
        void SetSettle(float p)
        {
            if (noise != null && noise.gameObject.activeSelf)
            {
                if (p >= 1) noise.gameObject.SetActive(false);
                else
                {
                    var c = noise.color;
                    c.a = noiseFrom * (1 - p);
                    noise.color = c;
                }
            }
            var roll = RollGraphic;
            if (roll != null)
            {
                var c = roll.color;
                c.a = rollAlpha * (1 - p);
                roll.color = c;
            }
        }

        void Unsettle()
        {
            settleAt = -1;
            var roll = RollGraphic;
            if (roll != null)
            {
                var c = roll.color;
                c.a = rollAlpha;
                roll.color = c;
            }
        }

        IEnumerator Settle(float seconds)
        {
            settleAt = Time.unscaledTime;
            settleS = Mathf.Max(0.01f, seconds);
            noiseFrom = noiseAlpha;
            while (!Settled)
            {
                // Otururken basılan atlama da tutulur (baskın geçişi onu okur); oturma kısalır
                if (PollSkip()) settleS = Mathf.Min(settleS, SettleSkipS);
                yield return null;
            }
            // Son hâl bu karede yazılır: sahne hemen ardından etkinleşir, uzun kareden önceki kare zaten durgun
            SetSettle(1);
        }

        void SetTube(float open) => tube.localScale = new Vector3(1, Mathf.Lerp(4f / Mathf.Max(1, tube.rect.height), 1, open), 1);

        /// <summary>Boşluk ya da sol tık bu karede basıldı mı (girişte dalış ve dizi, dönüşte kamera yolu atlanır)?</summary>
        public static bool SkipPressed() =>
            Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        /// <summary>Giriş atlandı mı: basıldıysa işaretlenir; işaretliyken kamera dalışı ve dizi sona atlar (BeginApproach sıfırlar).</summary>
        public bool PollSkip()
        {
            if (SkipPressed()) skip = true;
            return skip;
        }

        /// <summary>Kamera yaklaşması başlıyor: katman yaklaşmanın son 0,25 s'inde belirir (cam geçilir).</summary>
        public void BeginApproach(float approachSeconds)
        {
            gameObject.SetActive(true);
            Playing = true;
            skip = false;
            Unsettle();
            group.alpha = 0;
            content.alpha = 0;
            SetTube(0);
            SetBoxes(0);
            SetGrid(0);
            noise.gameObject.SetActive(false);
            fadeOutAt = -1;
            fadeInAt = Time.unscaledTime + Mathf.Max(0, approachSeconds - 0.25f);
        }

        /// <summary>
        /// Yüklemenin doldurduğu kutu: <c>progress / 0,9 × kutu</c> (etkinleşmeyi bekleyen yükleme 0,9'da durur, o an hepsi dolu).
        /// Yükleme yoksa hepsi.
        /// </summary>
        public static int LoadedBoxes(float progress, int count) =>
            progress >= 0.9f - 1e-4f ? count : Mathf.Clamp(Mathf.FloorToInt(progress / 0.9f * count), 0, count);

        /// <summary>Geçiş dizisi (0,80 → 2,30). Boşluk atlar. Baskın sahnesi bu sırada yüklenir (SonSalter_BaskinGecisi §2): kutular bugünkü
        /// hızla dolar ama yüklemeyi geçmez; dizi son kutu dolunca biter (atlanınca da yüklemeyi bekler).</summary>
        public IEnumerator Run(CrtTransitionData d, AsyncOperation load = null)
        {
            Show(d, d.Title);
            Playing = true;
            fadeInAt = -1;
            group.alpha = 1;
            float open = T.NumberOf("motion.crtOpenLineS", 0.15f), box = T.NumberOf("motion.crtSyncBoxS", 0.1f);
            float total = Mathf.Max(open + box * boxes.Length, T.NumberOf("motion.crtTotalS", 2.3f) - 0.8f);
            SetTube(0);
            content.alpha = 0;
            float held = 0;
            for (int smooth = 0; load != null && smooth < OpenHoldFrames && held < OpenHoldMaxS;)
            {
                if (PollSkip()) break;
                yield return null;
                float dt = Time.unscaledDeltaTime;
                held += dt;
                smooth = dt <= 1f / 30 ? smooth + 1 : 0;
            }
            // HAT'ın saati uzun karede en çok 0,05 sn ilerler (baskın geçişinin saati gibi): yüklemenin uzun karesinde kutular sıçramaz
            float clock = 0;
            while (true)
            {
                PollSkip();
                float e = skip ? total : clock;
                // 0,80: tüp açılır · 0,95: statik + başlık · kutular · 2,00: ızgara parlar, statik %20
                SetTube(Mathf.Clamp01(e / open));
                bool lit = e >= open;
                content.alpha = lit ? 1 : 0;
                if (noise.gameObject.activeSelf != lit) noise.gameObject.SetActive(lit);
                int loaded = load == null ? boxes.Length : LoadedBoxes(load.progress, boxes.Length);
                SetBoxes(Mathf.Min(Mathf.Clamp(Mathf.FloorToInt((e - open) / box) + 1, 0, boxes.Length), loaded));
                bool bright = e >= total - 0.3f;
                SetGrid(bright ? 0.34f : lit ? 0.2f : 0);
                noiseAlpha = bright ? 0.55f * 0.2f : 0.55f;
                if (e >= total && loaded >= boxes.Length) break;
                yield return null;
                clock += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            }
            // Sinyal oturur: statik ve yuvarlanan bant söner; sahne durgun ekranın arkasında etkinleşir
            yield return Settle(skip ? SettleSkipS : SettleS);
        }

        /// <summary>Baskın sahnesi açıldı: ızgara ve katman 0,2 s'de söner.</summary>
        public void SceneLoaded()
        {
            fadeOutAt = Time.unscaledTime;
            gridFadeFrom = gridAlpha;
        }

        /// <summary>Dönüş (0,6 s): kesildi yazısı, tüp çizgiye kapanır, katman söner.</summary>
        public IEnumerator Return(CrtTransitionData d)
        {
            Show(d, d.CutTitle);
            cameraLine.text = d.CutSub;
            Playing = true;
            Unsettle();
            fadeInAt = fadeOutAt = -1;
            group.alpha = 1;
            content.alpha = 1;
            SetBoxes(0);
            SetGrid(0);
            noise.gameObject.SetActive(true);
            noiseAlpha = 0.55f;
            float seconds = T.NumberOf("motion.crtReturnS", 0.6f), start = Time.unscaledTime;
            while (Time.unscaledTime - start < seconds)
            {
                float p = (Time.unscaledTime - start) / seconds;
                SetTube(1 - p);
                group.alpha = 1 - p * p;
                yield return null;
            }
            Hide();
        }

        public void Hide()
        {
            Playing = false;
            fadeInAt = fadeOutAt = -1;
            Unsettle();
            gameObject.SetActive(false);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (fadeInAt >= 0 && now >= fadeInAt) group.alpha = Mathf.Clamp01((now - fadeInAt) / 0.25f);
            if (fadeOutAt >= 0)
            {
                float p = Mathf.Clamp01((now - fadeOutAt) / 0.2f);
                group.alpha = 1 - p;
                SetGrid(gridFadeFrom * (1 - p));
                if (p >= 1) { Hide(); return; }
            }
            // Oturan sinyal: statik ve bant söner; sonra katmanda hiçbir şey kımıldamaz (uzun kare görünmez)
            if (settleAt >= 0)
            {
                // Oturduktan sonra (sahne etkinleşirken) basılan atlama da tutulur
                if (Playing) PollSkip();
                SetSettle(Mathf.Clamp01((now - settleAt) / settleS));
                if (Settled) return;
            }
            if (noise != null && noise.gameObject.activeSelf)
            {
                var r = noise.uvRect;
                noise.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, r.width, r.height);
                if (settleAt < 0)
                {
                    var c = noise.color;
                    c.a = noiseAlpha;
                    noise.color = c;
                }
            }
            if (rollBar != null)
            {
                // Yuvarlanan parlak bant 1,2 s'de yukarıdan aşağı; saati uzun karede en çok 1/30 sn ilerler (bant sıçramaz)
                rollClock += Mathf.Min(Time.unscaledDeltaTime, 1f / 30);
                var parent = (RectTransform)rollBar.parent;
                float h = parent.rect.height + rollBar.rect.height;
                rollBar.anchoredPosition = new Vector2(0, rollBar.rect.height * 0.5f - Mathf.Repeat(rollClock / 1.2f, 1) * h);
            }
        }
    }
}
