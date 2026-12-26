using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sağ altta Geri al (Z) ve EMRİ İLET (Enter; SonSalter_BaskinYenileme PROMPT §5): yazının altında daha kaç kişinin oynayabildiği, sağda Enter
    /// simgesi. Makine evresinde ikisinin yerinde “Makineler oynuyor” paneli: her makineye bir dilim (<see cref="RaidViewModel.MachineMove"/>,
    /// <see cref="RaidViewModel.MachineMoves"/>). Yerleri ve fontları prefab'da, renkleri <see cref="RaidTheme"/>'den (raid_tokens
    /// <c>hud.ek5.undo</c>, <c>end</c>, <c>machines</c>, <c>go</c>). Baskın bitince ve emrin onayı açıkken (<see cref="RaidConfirmPanelView"/>
    /// aynı yerdedir) bütünü kapanır.
    /// </summary>
    public sealed class RaidCommandView : MonoBehaviour
    {
        const string EndKey = "hud.ek5.end.", UndoKey = "hud.ek5.undo.", Moves = "hud.ek5.machines.", Ink = "hud.ek5.ink.";

        [Header("Geri al")]
        [SerializeField] Button undo;
        [SerializeField] Image undoIcon;
        [SerializeField] TMP_Text undoLabel;
        [Header("EMRİ İLET")]
        [Tooltip("Tıklamayı alan sabit kutu; basılıyken küçülen yalnız yüzüdür.")]
        [SerializeField] Button end;
        [SerializeField] UiHoverTarget endHover;
        [SerializeField] SteelPartGraphic endFace;
        [SerializeField] TMP_Text endLabel, endSub;
        [SerializeField] Image enterIcon;
        [Tooltip("Kimsenin işi kalmayınca yanar (ilk saatler planı, aşama 2).")]
        [SerializeField] CueGlow endCue;
        [Header("Makine evresi")]
        [SerializeField] SteelPlateGraphic machines, machinesLine;
        [SerializeField] TMP_Text machinesTitle, machinesCount;
        [Tooltip("Makine dilimleri, soldan sağa; fazlası gizlenir.")]
        [SerializeField] SteelPlateGraphic[] slices = System.Array.Empty<SteelPlateGraphic>();

        public void Bind(IRaidCommands commands) { undo.onClick.AddListener(commands.Undo); end.onClick.AddListener(commands.EndTurn); }

        /// <summary>EMRİ İLET'in işareti; düğme basılamıyorken yanmaz.</summary>
        public CueGlow EndCue => endCue;
        public void ShowCue(float level) { if (endCue != null) endCue.SetLevel(end.isActiveAndEnabled && end.interactable ? level : 0); }

        public void Unbind() { undo.onClick.RemoveAllListeners(); end.onClick.RemoveAllListeners(); }

        public void Render(RaidViewModel vm)
        {
            // Reddedilen oda raporu (olmamalı; RaidDataSource.FailRoom): oda bitmiş olsa da EMRİ İLET görünür ve yeniden dener (olay şeridi bunu söyler)
            bool retry = vm.EventHeld != null;
            bool shown = (retry || !RaidTurnPanelView.Over(vm)) && !vm.EndConfirm, moving = vm.Phase == "enemy";
            gameObject.SetActive(shown);
            var t = RaidTheme.Active;
            if (!shown || t == null) return;

            undo.gameObject.SetActive(!moving);
            undo.interactable = vm.CanUndo && !vm.Locked && !vm.Paused;
            var ink = SteelGraphic.OnPanel(t, t.Get(Ink + "ink2"), undo.interactable ? 1 : t.Number(UndoKey + "offAlpha"));
            ((SteelPanelGraphic)undo.targetGraphic).Opacity = undo.interactable ? 1 : t.Number(UndoKey + "offGround");
            undoIcon.color = ink;
            undoLabel.text = Loc.T("Geri al"); t.steelText.Paint(undoLabel, ink);

            end.gameObject.SetActive(!moving); machines.gameObject.SetActive(moving);
            end.interactable = (retry || !vm.Locked) && !vm.Paused;
            var dark = t.Get(Ink + "go");
            Write(t, endLabel, Loc.T("EMRİ İLET"), dark, EndKey + "label.");
            Write(t, endSub, vm.CanStillPlay > 0 ? Loc.F("{0} kişi daha oynayabilir", vm.CanStillPlay) : Loc.T("Herkes oynadı"), dark, EndKey + "sub.");
            enterIcon.color = dark;
            if (moving) Machines(t, vm);
        }

        static void Write(RaidTheme t, TMP_Text text, string s, Color ink, string key)
        {
            text.text = s; t.steelText.Paint(text, ink); RaidPersonCardView.Fit(text, t.Number(key + "font[2]"), t.Number(key + "maxPx"));
        }

        void Machines(RaidTheme t, RaidViewModel vm)
        {
            machines.Fill = t.Get(Moves + "fill"); machinesLine.Fill = t.Get("hud.ek5.panel.strip.ai");
            machinesTitle.text = Loc.T("Makineler oynuyor"); t.steelText.Paint(machinesTitle, t.Get(Moves + "title.ink"));
            int count = Mathf.Min(vm.MachineMoves, slices.Length), now = vm.MachineMove;
            machinesCount.gameObject.SetActive(vm.MachineMoves > 0);
            machinesCount.text = Loc.F("{0}/{1}", now, vm.MachineMoves); t.steelText.Paint(machinesCount, t.Get(Ink + "ink"));
            float left = t.Number(Moves + "slice.xPx"), gap = t.Number(Moves + "slice.gapPx");
            float wide = count > 0 ? (machines.rectTransform.sizeDelta.x - left - t.Number(Moves + "slice.rightPx") + gap) / count - gap : 0;
            for (int i = 0; i < slices.Length; i++)
            {
                slices[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                slices[i].rectTransform.anchoredPosition = new Vector2(left + i * (wide + gap), slices[i].rectTransform.anchoredPosition.y);
                slices[i].rectTransform.sizeDelta = new Vector2(wide, t.Number(Moves + "slice.heightPx"));
                slices[i].Fill = Mixed(t.Get(Moves + "fill"), t.Get(Moves + (i + 1 < now ? "slice.done" : i + 1 == now ? "slice.now" : "slice.next")));
            }
        }

        static Color Mixed(Color ground, Color ink) { var c = Color.Lerp(ground, ink, ink.a); c.a = 1; return c; }

        void Update() { var t = RaidTheme.Active; if (t != null) Press(t, end, endHover, endFace); }

        /// <summary>Yeşil düğmenin (EMRİ İLET, sonuç kartında RAPORA GEÇ) yüzü basılıyken parlar ve küçülür.</summary>
        public static void Press(RaidTheme t, Button button, UiHoverTarget hover, SteelPartGraphic face)
        {
            bool pressed = button.interactable && hover.Pressed;
            face.Light = pressed ? t.Number(EndKey + "pressed.light") : 1;
            float scale = pressed ? t.Number(EndKey + "pressed.scale") : 1;
            if (face.rectTransform.localScale.x != scale) face.rectTransform.localScale = new Vector3(scale, scale, 1);
        }
    }
}
