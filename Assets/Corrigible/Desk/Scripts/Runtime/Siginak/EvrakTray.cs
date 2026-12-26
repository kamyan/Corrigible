using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Masadaki EVRAK tepsisi (K6 notu › çıkış, K7): son 5 vardiya raporu ve en altta emir belgesi (açılışta BAŞLA ya da
    /// KAYITTAN DEVAM ile dosyalanır). En üstte son raporun A5 teleks kâğıdı (rapor yoksa emir belgesi) durur; okuma
    /// görünümü açıkken kâğıt tepside değildir, dosyalanınca geri gelir. Raporlar kayda girmez: bağlayıcı yan dosyaya yazar.
    /// <para>
    /// Revizyon 3 · R19 (PLAN §1.5, §1.7, Karar D7-A): sürüklenen devir fişi tepsinin üstündeyken amber hedef ışığı yanar
    /// (<c>shiftClose.evrakHighlight</c>: tür, renk, şiddet × <c>targetIntensityScale</c>, menzil, gölgesiz; kaydedilmiş hâlde ve
    /// <c>Awake</c>'te kapalı, poz ışığı tarifinde yok). Fiş üstteki kâğıdın (<c>sheet</c>; <c>CampaignWear</c> yığınla birlikte
    /// kaldırır) yüksekliğine iner (<see cref="SlipDropPose"/>); dosyalanan son fiş tepside üst kâğıt olarak durur
    /// (<see cref="ShowFiled"/>), elde okunurken kopya gizlenir (<see cref="SetFiledHidden"/>).
    /// </para>
    /// <para>
    /// Rev6 K6: tepsinin önündeki amber cam (<see cref="LampRenderer"/>; SlipMouth lambasının sahnedeki kopyası) yalnız malzeme değiştirir:
    /// canlı fiş elde ya da sürüklenirken sabit yanar (<see cref="SetReceiptHeld"/>, makine yazar), tepside karar bekleyen belge varken
    /// (<see cref="SetAttention"/>) <c>shiftClose.evrakLamp.pulseHz</c> ile yanıp söner, öteki durumda sönük (<see cref="Lamp"/>). Işık
    /// bütçesine girmez; hedef ışığı davranışı değişmez.
    /// </para>
    /// </summary>
    public sealed class EvrakTray : MonoBehaviour
    {
        [SerializeField, Min(1)] int keep = 5;
        [Tooltip("Son raporun masadaki A5 kâğıdı.")]
        [SerializeField] GameObject sheet;
        [SerializeField] TMP_Text sheetTitle;
        [SerializeField] Collider receiptDropArea;
        [Header("Revizyon 3 · R19 devir fişi")]
        [Tooltip("EVRAK hedef ışığı (Point; yalnız sürüklenen fiş tepsinin üstündeyken yanar).")]
        [SerializeField] Light targetLight;
        [Tooltip("Token şiddetinin URP çarpanı (bölge parlaklığıyla kalibre).")]
        [SerializeField] float targetIntensityScale = 1f;
        [Tooltip("Sürüklenen fişin EVRAK üstündeki pozu (Slip over).")]
        [SerializeField] Transform slipOver;
        [Tooltip("Dosyalanan son fişin tepsideki kopyası (çarpıştırıcısız).")]
        [SerializeField] HandoverSlipFace filedSlip;
        [Tooltip("Fişin bırakma pozu: tepsi yereli ofset (m; y üst kâğıdın üstünden) ve dönüş (three.js dress_room_switch.js:60).")]
        [SerializeField] Vector3 slipDropOffset = new Vector3(0.006f, 0.0015f, -0.004f), slipDropEuler = new Vector3(90, -0.3f, 0);
        [Header("Rev6 · K6 EVRAK lambası")]
        [Tooltip("Tepsinin önündeki amber cam (SlipMouth lambasının kopyası).")]
        [SerializeField] Renderer lamp;
        [SerializeField] Material lampOff, lampOn;
        [Tooltip("Fiş eldeyken lambanın çevresindeki hale (SonSalter_IlkSaatler PROMPT §3).")]
        [SerializeField] Renderer lampHalo;

        readonly List<ShiftReportInput> reports = new List<ShiftReportInput>();
        bool sheetOut, briefing, briefingOut, filedHidden, attention, receiptHeld;
        float restIntensity = -1f, litIntensity;

        public IReadOnlyList<ShiftReportInput> Reports => reports;
        /// <summary>Emir belgesi tepside (açılış bitti).</summary>
        public bool HasBriefing => briefing;
        /// <summary>Okuma görünümü dosyalanırken kâğıdın kaydığı nokta.</summary>
        public Vector3 DropPoint => sheet != null ? sheet.transform.position : transform.position;
        public event Action Changed;

        /// <summary>R19: hedef ışığı yanık (fiş EVRAK'ın üstünde).</summary>
        public bool ReceiptTargetLit { get; private set; }
        /// <summary>R19: sürüklenen fişin EVRAK üstündeki pozu.</summary>
        public Pose SlipOverPose => slipOver != null ? new Pose(slipOver.position, slipOver.rotation) : new Pose(transform.position, transform.rotation);
        /// <summary>
        /// R19: fişin tepsiye indiği poz. Yükseklik üstteki kâğıdı izler (<c>sheet</c>'in tepsi yereli y'si + 1,5 mm; erken yığın
        /// 0,0285, geç yığın 0,0582; Ek 4 · E3 7'nin alçak tepsisinde ikisi de + <c>layout3d.paperTray.model.block.topDelta</c>: 0,0339 /
        /// 0,0636, <c>CampaignWear</c> yazar), dönüş tepsininki · (90, −0,3, 0): yüz yukarı, üst kenar oyuncudan uzakta.
        /// </summary>
        public Pose SlipDropPose
        {
            get
            {
                float sheetY = sheet != null ? transform.InverseTransformPoint(sheet.transform.position).y : 0;
                var local = slipDropOffset + Vector3.up * sheetY;
                return new Pose(transform.TransformPoint(local), transform.rotation * Quaternion.Euler(slipDropEuler));
            }
        }
        /// <summary>R19: tepside duran son dosyalanmış fişin verisi (yoksa null).</summary>
        public HandoverSlipFacts LastFiled { get; private set; }
        /// <summary>R19: tepsideki kopya, arşiv fişi elde okunduğu için gizli.</summary>
        public bool FiledHidden => filedHidden;
        public Light TargetLight => targetLight;

        /// <summary>Rev6 K6: EVRAK lambasının kipi.</summary>
        public enum LampMode { Off, Held, Attention }
        /// <summary>Lambanın kipi: fiş elde (sabit) &gt; tepside bekleyen belge (nabız) &gt; sönük.</summary>
        public LampMode Lamp => receiptHeld ? LampMode.Held : attention ? LampMode.Attention : LampMode.Off;
        /// <summary>Lamba şu an yanık mı (nabızda yarım periyot).</summary>
        public bool LampLit { get; private set; }
        /// <summary>Canlı fiş elde ya da sürükleniyor (makine yazar).</summary>
        public bool ReceiptHeld => receiptHeld;
        /// <summary>Fişin bırakma kutusu (Rev6 K6 kesik çerçeve bunun ekran AABB'sini çizer).</summary>
        public Collider ReceiptDropArea => receiptDropArea;
        public Renderer LampRenderer => lamp;
        static float PulseHz
        {
            get
            {
                var theme = SiginakTheme.Active;
                return theme != null ? theme.NumberOf("shiftClose.evrakLamp.pulseHz", 1f) : 1f;
            }
        }

        /// <summary>Rev6 K6: canlı fiş elde (makine her durum değişiminde yazar).</summary>
        public void SetReceiptHeld(bool on)
        {
            if (receiptHeld == on) return;
            receiptHeld = on;
            ApplyLamp(Time.unscaledTime);
        }

        /// <summary>Rev6 K6 bağları (tek seferlik sahne script'i ve testler).</summary>
        public void ConfigureLamp(Renderer renderer, Material off, Material on)
        {
            lamp = renderer; lampOff = off; lampOn = on;
            ApplyLamp(0);
        }

        /// <summary>Lamba yanık mı (saf): elde sabit, bekleyişte <paramref name="hz"/> ile yarım periyot yanık, yoksa sönük.</summary>
        public static bool LampOn(LampMode mode, float time, float hz) =>
            mode == LampMode.Held || (mode == LampMode.Attention && Mathf.Repeat(time * Mathf.Max(0.01f, hz), 1f) < 0.5f);

        void ApplyLamp(float time)
        {
            LampLit = LampOn(Lamp, time, PulseHz);
            if (lampHalo != null) lampHalo.enabled = Lamp == LampMode.Held;
            if (lamp == null) return;
            var m = LampLit ? lampOn : lampOff;
            if (m != null && lamp.sharedMaterial != m) lamp.sharedMaterial = m;
        }

        /// <summary>
        /// R19: hedef ışığını yakar / söndürür. Yanarken tür, renk, şiddet (× <c>targetIntensityScale</c>), menzil ve gölge
        /// <c>shiftClose.evrakHighlight.*</c> token'larından yazılır; token yoksa ışığın kendi değeri kalır.
        /// </summary>
        public void SetReceiptTarget(bool on)
        {
            ReceiptTargetLit = on;
            ApplyLight();
        }

        /// <summary>KOS aşama 4: tepside karar bekleyen olay tutanağı var (hedef ışığı soluk nabızla yanar).</summary>
        public bool AttentionLit => attention;

        /// <summary>
        /// KOS aşama 4: tepside karar bekleyen olay tutanağı varken hedef ışığı soluk ve yavaş nabızla yanar (şiddet
        /// <c>shelterEvent.trayAttention.intensity</c> × hedef şiddeti, nabız <c>shelterEvent.trayAttention.pulseHz</c>); fiş hedefi
        /// yanınca (<see cref="SetReceiptTarget"/>) tam şiddet onundur. Yeni kalıcı gösterge değil: var olan hedef ışığı.
        /// </summary>
        public void SetAttention(bool on)
        {
            if (attention == on) return;
            attention = on;
            ApplyLight();
            ApplyLamp(Time.unscaledTime);
        }

        /// <summary>Işık fiş hedefi ya da tutanak bekleyişi için yanar; yanarken tür, renk, şiddet ve menzil tokenlardan.</summary>
        void ApplyLight()
        {
            if (targetLight == null) return;
            if (restIntensity < 0f) restIntensity = targetLight.intensity;
            bool lit = ReceiptTargetLit || attention;
            if (lit)
            {
                targetLight.intensity = restIntensity;
                ApplyHighlightTokens(targetLight, targetIntensityScale);
                litIntensity = targetLight.intensity;
                if (!ReceiptTargetLit) targetLight.intensity = litIntensity * AttentionLevel(Time.unscaledTime);
            }
            if (targetLight.enabled != lit) targetLight.enabled = lit;
        }

        /// <summary>Bekleyiş nabzının şiddet çarpanı: token oranının yarısıyla tamamı arasında sinüs (saf; testler çağırır).</summary>
        public static float AttentionLevel(float time)
        {
            var theme = SiginakTheme.Active;
            float level = theme != null ? theme.NumberOf("shelterEvent.trayAttention.intensity", 0.5f) : 0.5f;
            float hz = theme != null ? theme.NumberOf("shelterEvent.trayAttention.pulseHz", 0.5f) : 0.5f;
            float wave = 0.5f + 0.5f * Mathf.Sin(time * hz * 2f * Mathf.PI);
            return level * (0.5f + 0.5f * wave);
        }

        /// <summary>Hedef ışığının token değerleri (saf yardımcı; testler doğrudan çağırır).</summary>
        public static void ApplyHighlightTokens(Light light, float intensityScale)
        {
            if (light == null) return;
            var theme = SiginakTheme.Active;
            if (theme == null) return;
            if (Enum.TryParse(theme.Text("shiftClose.evrakHighlight.type") ?? "", out LightType type) && light.type != type) light.type = type;
            if (theme.TryGet("shiftClose.evrakHighlight.color", out var color)) light.color = color;
            if (theme.TryNumber("shiftClose.evrakHighlight.intensity", out var intensity)) light.intensity = intensity * intensityScale;
            if (theme.TryNumber("shiftClose.evrakHighlight.range", out var range)) light.range = range;
            if (theme.TryNumber("shiftClose.evrakHighlight.shadows", out var shadows))
                light.shadows = shadows > 0.5f ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>
        /// R19: dosyalanan son fiş tepside üst kâğıt olarak görünür (kopya bırakma pozuna, yüzü bu veriyle); null kopyayı gizler.
        /// </summary>
        public void ShowFiled(HandoverSlipFacts facts)
        {
            LastFiled = facts;
            if (filedSlip != null && facts != null)
            {
                PlaceFiled();
                filedSlip.Bind(facts);
            }
            ApplyFiled();
        }

        /// <summary>Kopya bırakma pozuna (üst kâğıdın o anki yüksekliği).</summary>
        void PlaceFiled()
        {
            var pose = SlipDropPose;
            var t = filedSlip.transform;
            if (t.position != pose.position || t.rotation != pose.rotation) t.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // Üst kâğıdın yüksekliğini CampaignWear yazar (kayıttan devamda GameLoaded'dan sonraki Changed'de, devirde yığın büyüyünce):
        // görünen kopya o yüksekliği izler, yığına gömülmez ya da havada kalmaz.
        void LateUpdate()
        {
            if (filedSlip != null && filedSlip.gameObject.activeSelf) PlaceFiled();
            if (attention && !ReceiptTargetLit && targetLight != null && targetLight.enabled)
                targetLight.intensity = litIntensity * AttentionLevel(Time.unscaledTime);
            if (attention && !receiptHeld) ApplyLamp(Time.unscaledTime);
        }

        /// <summary>R19: arşivdeki fiş elde okunurken tepsideki kopya gizlenir.</summary>
        public void SetFiledHidden(bool hidden)
        {
            filedHidden = hidden;
            ApplyFiled();
        }

        void ApplyFiled()
        {
            if (filedSlip == null) return;
            bool show = LastFiled != null && !filedHidden;
            if (filedSlip.gameObject.activeSelf != show) filedSlip.gameObject.SetActive(show);
        }

        public void Configure(GameObject topSheet, TMP_Text title) { sheet = topSheet; sheetTitle = title; }
        public void ConfigureReceiptDrop(Collider area) => receiptDropArea = area;
        /// <summary>R19 bağları (tek seferlik sahne script'i ve testler).</summary>
        public void ConfigureSlip(Light highlight, Transform over, HandoverSlipFace filed)
        { targetLight = highlight; slipOver = over; filedSlip = filed; }
        public bool ContainsReceiptDrop(Vector2 screen, Camera camera)
            => receiptDropArea != null && camera != null && receiptDropArea.Raycast(camera.ScreenPointToRay(screen), out _, camera.farClipPlane);

        void Awake()
        {
            Apply();
            SetReceiptTarget(false);
            receiptHeld = false;
            ApplyLamp(0);
        }

        void OnDisable()
        {
            attention = false;
            SetReceiptTarget(false);
            receiptHeld = false;
            ApplyLamp(0);
        }

        /// <summary>Yeni rapor (en sona); en eskisi düşer.</summary>
        public void Add(ShiftReportInput report)
        {
            if (report == null) return;
            reports.Add(report);
            if (reports.Count > keep) reports.RemoveRange(0, reports.Count - keep);
            Apply();
            Changed?.Invoke();
        }

        /// <summary>Kayıttan devam: raporları animasyonsuz geri koyar.</summary>
        public void Restore(IEnumerable<ShiftReportInput> saved)
        {
            reports.Clear();
            if (saved != null) reports.AddRange(saved);
            if (reports.Count > keep) reports.RemoveRange(0, reports.Count - keep);
            sheetOut = false;
            Apply();
        }

        public void Clear() => Restore(null);

        /// <summary>Son rapor okuma görünümünde (tepside değil).</summary>
        public void SetSheetOut(bool taken)
        {
            sheetOut = taken;
            Apply();
        }

        /// <summary>Emir belgesi tepsiye dosyalandı (yeni oyunda açılışa kadar yok).</summary>
        public void SetBriefing(bool filed)
        {
            briefing = filed;
            briefingOut = false;
            Apply();
        }

        /// <summary>Emir belgesi okuma görünümünde (H); rapor yoksa üstteki kâğıt odur.</summary>
        public void SetBriefingOut(bool taken)
        {
            briefingOut = taken;
            Apply();
        }

        /// <summary>Dil değişince kâğıttaki başlık.</summary>
        public void Relabel() => Apply();

        void Apply()
        {
            bool report = reports.Count > 0;
            bool show = report ? !sheetOut : briefing && !briefingOut;
            if (sheet != null && sheet.activeSelf != show) sheet.SetActive(show);
            if (show && sheetTitle != null)
                sheetTitle.text = report ? Corrigible.Core.Loc.F("VARDİYA RAPORU · {0:000}", reports[reports.Count - 1].before.shift)
                    : Corrigible.Core.Loc.T("HAREKÂT EMRİ");
        }
    }
}
