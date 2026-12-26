using Corrigible.Core;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Evre bandı (SonSalter_BaskinYenileme PROMPT §5): evre değişince ekranın ortasından geçen “MAKİNELER” ya da “SIRA SENDE”; soldan kayarak girer,
    /// sağa sönerek çıkar. Oyunu ve girdiyi bekletmez, ışın tutmaz. İlk yayımda, baskın bitince ve geçişte çıkmaz; duraklatınca donar. Süreler ve
    /// ölçüler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.phase.band</c>). Yalnız <see cref="RaidViewModel.Phase"/>'i izler.
    /// </summary>
    public sealed class RaidPhaseBandView : MonoBehaviour
    {
        const string Key = "hud.ek5.phase.band.";

        [SerializeField] CanvasGroup group;
        [SerializeField] SoftBandGraphic ground;
        [SerializeField] RectTransform slider;
        [SerializeField] TMP_Text text;

        string phase;
        float clock = -1, length;
        bool paused;

        /// <summary>Bant ekranda mı.</summary>
        public bool Showing => clock >= 0;
        public string Text => text.text;

        public void Render(RaidViewModel vm, bool intro)
        {
            paused = vm.Paused;
            string was = phase; phase = vm.Phase;
            if (RaidTurnPanelView.Over(vm)) { Hide(); return; }
            var t = RaidTheme.Active;
            if (t == null || !(was is "player" or "enemy") || intro || was == phase || !(phase is "player" or "enemy")) return;
            bool machines = phase == "enemy";
            Color tone = t.Get("hud.ek5.phase." + (machines ? "machines" : "yours")), fill = t.Get(Key + "fill");
            text.text = machines ? Loc.T("MAKİNELER") : Loc.T("SIRA SENDE"); t.steelText.Paint(text, tone);
            float fade = t.Number(Key + "fadePx"), wide = ((RectTransform)transform).rect.width;
            ground.color = fill;
            int count = (int)t.Number(Key + "fade.count"); var stops = new Vector2[2 * count];
            for (int i = 0; i < count; i++)
            {
                float x = fade * i / (count - 1), a = t.Number(Key + "fade.alpha[" + i + "]");
                stops[i] = new Vector2(x, a); stops[2 * count - 1 - i] = new Vector2(wide - x, a);
            }
            ground.Set(true, stops);
            length = t.Number(Key + (vm.FastMachines ? "fastS" : "showS"));
            clock = 0; Draw(t);
        }

        void Update() { if (!paused) Step(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime)); }

        /// <summary>Bandı <paramref name="seconds"/> kadar ilerletir (testler de çağırır).</summary>
        public void Step(float seconds)
        {
            var t = RaidTheme.Active;
            if (clock < 0 || t == null) return;
            clock += seconds;
            if (clock >= length) Hide(); else Draw(t);
        }

        void Draw(RaidTheme t)
        {
            // Hızlı kipte giriş ve çıkış da aynı oranda kısalır
            float k = length / t.Number(Key + "showS"), enter = Mathf.Clamp01(clock / (k * t.Number(Key + "inS"))), leave = Mathf.Clamp01((clock - length) / (k * t.Number(Key + "outS")) + 1);
            group.alpha = enter * (1 - leave);
            float slide = t.Number(Key + "slidePx"), back = 1 - enter;
            slider.anchoredPosition = new Vector2(slide * (leave * leave - back * back), slider.anchoredPosition.y);
        }

        void Hide() { clock = -1; group.alpha = 0; }

        void Awake() => Hide();
        void OnDisable() { phase = null; Hide(); }
    }
}
