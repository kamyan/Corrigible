using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ayarlar dolabının SES anahtarı (Rev6 Aşama 2, S7: döner düğme): sağı AÇIK, solu KAPALI; tıklama düğmeyi 0,08 s'de
    /// çevirir, düğme etrafında sürüklenerek de çevrilir (<see cref="rotary"/>; kapalıysa eski yarasa kolu gibi dikey
    /// sürükleme). Yanındaki yeşil lamba açıkken yanar. KAPALI/AÇIK yazıları "switch" bağlamıyla çevrilir. Etiketin satırını
    /// dolap yazar (<see cref="SettingsCabinet"/>). Yalnız dolap açıkken çalışır. Kapağın iç yüzündeki ÇÖZÜNÜRLÜK anahtarı da
    /// budur (Ek5-Y8): solu 1×, sağı 2×, lambası ve çevrilen yazısı yok, üzerine gelince kalkmaz (<see cref="hoverLifts"/>).
    /// </summary>
    public sealed class CabinetToggle : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        [SerializeField] DeskTarget target;
        [Tooltip("Kolun pivotu (yerel x ekseninde döner).")]
        [SerializeField] Transform handle;
        [SerializeField] PartDriver handlePart, lampPart;
        [SerializeField] float onDeg = -28, offDeg = 28;
        [SerializeField] Renderer lamp;
        [SerializeField] Material lampOn, lampOff;
        [Tooltip("Döner düğme (sürükleme açısal); kapalıysa kol gibi dikey sürüklenir.")]
        [SerializeField] bool rotary;
        [Tooltip("Düğmenin iki yanındaki yazılar (KAPALI solda, AÇIK sağda; switch bağlamıyla çevrilir). Boşsa yazılara dokunmaz.")]
        [SerializeField] TMP_Text offLabel, onLabel;
        [Tooltip("Üzerine gelince düğme öne kalkar (motion.hoverLiftMm). Eğik bakılan yüzde kapalı: kalkan kol ekranda yana kayıp yazısını örter.")]
        [SerializeField] bool hoverLifts = true;

        bool on = true, dragged, turned;
        float angle, hoverLift;

        public bool On => on;
        public DeskTarget Target => target;
        /// <summary>Üzerine gelince düğmenin öne kalkışı, metre; kalkmayan düğmede 0.</summary>
        public float HoverLift => hoverLifts ? SiginakTheme.Active.NumberOf("motion.hoverLiftMm", 4f) * .001f : 0;
        /// <summary>Oyuncu çevirdi.</summary>
        public event Action<bool> Changed;

        public void Set(bool value, bool instant = false)
        {
            on = value;
            if (instant) angle = Goal;
            Apply();
        }

        /// <summary>Klavye: yukarı açar, aşağı kapatır.</summary>
        public void Nudge(int direction)
        {
            if (direction > 0 && !on || direction < 0 && on) Flip();
        }

        float Goal => on ? onDeg : offDeg;

        void Awake()
        {
            angle = Goal;
            if (target != null) target.Clicked += Clicked;
            DeskLoc.Instance.Changed += Relabel;
            Relabel();
            Apply();
        }

        void OnDestroy()
        {
            if (target != null) target.Clicked -= Clicked;
            DeskLoc.Instance.Changed -= Relabel;
        }

        void Relabel()
        {
            if (offLabel != null) DeskUi.SetText(offLabel, DeskLoc.Instance.Ctx("switch", "KAPALI"));
            if (onLabel != null) DeskUi.SetText(onLabel, DeskLoc.Instance.Ctx("switch", "AÇIK"));
        }

        bool Usable => target == null || target.Interactable && (target.BlockedOverride == null || !target.BlockedOverride());

        void Clicked()
        {
            // Sürükleyerek çevrildiyse bırakıştaki tık ikinci kez çevirmesin
            if (dragged) { dragged = false; return; }
            Flip();
        }

        public void Flip()
        {
            if (!Usable) return;
            on = !on;
            Apply();
            Changed?.Invoke(on);
        }

        public void OnBeginDrag(PointerEventData e) => dragged = turned = false;

        // Bırakış düğmenin dışındaysa tık gelmez: bayrak burada temizlenir, sonraki tık yutulmaz (tık, bırakışta OnEndDrag'den önce gelir)
        public void OnEndDrag(PointerEventData e) => dragged = false;

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (rotary)
            {
                var cam = e.pressEventCamera;
                var knob = handlePart != null ? handlePart.transform : handle;
                if (cam == null || knob == null) return;
                var d = e.position - (Vector2)cam.WorldToScreenPoint(knob.position);
                if (d.sqrMagnitude < 100) return;
                // Ekrandaki açı (yukarı 0, saat yönünün tersi artı): sağa (eksi) AÇIK, sola (artı) KAPALI
                float deg = Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg;
                bool want = Mathf.Abs(Mathf.DeltaAngle(deg, onDeg)) < Mathf.Abs(Mathf.DeltaAngle(deg, offDeg));
                dragged = true;
                // Sürükleme düğmenin bulunduğu yandan başlayabilir (2× yazısından 1×'e): öbür yana geçince döner, bir sürükleme bir kez çevirir
                if (want != on && !turned) { turned = true; Flip(); }
                return;
            }
            if (dragged) return;
            float dy = e.position.y - e.pressPosition.y;
            if (Mathf.Abs(dy) < 12) return;
            dragged = true;
            if (dy > 0 != on) Flip();
        }

        void Update()
        {
            angle = Mathf.MoveTowards(angle, Goal, Mathf.Abs(onDeg - offDeg) / 0.08f * Time.unscaledDeltaTime);
            hoverLift=Mathf.MoveTowards(hoverLift,target!=null&&target.IsHovered?HoverLift:0,Time.unscaledDeltaTime*.05f);
            Apply();
        }

        void Apply()
        {
            if(handlePart!=null){handlePart.Set(angle);handlePart.transform.localPosition+=Vector3.back*hoverLift;}
            else if (handle != null) handle.localRotation = Quaternion.Euler(angle, 0, 0);
            if(lampPart!=null)lampPart.SetSwap(on?1:0);
            else if (lamp != null && lampOn != null && lampOff != null) lamp.sharedMaterial = on ? lampOn : lampOff;
        }
    }
}
