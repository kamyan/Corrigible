using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sağ altta Geri al (Z) ve EMRİ İLET (Enter), makine evresinde EMRİ İLET'in yerinde “MAKİNELER OYNUYOR” paneli (Ek5-E7; PROMPT_rev6_ek5.md §3.7,
    /// tasarımın <c>ui7.js</c>'i). Yerleri ve fontları prefab'da, renkleri <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.undo</c>, <c>end</c>,
    /// <c>machines</c>, <c>go</c>, <c>ink</c>). Yazı Enter'in soluna sığmazsa (İngilizcede SEND ORDERS) Enter sağ üst köşeye, yazı alta geçer. Baskın
    /// bitince ve emrin onayı açıkken (<see cref="RaidConfirmPanelView"/> aynı yerdedir, kendi düğmeleri var; Ek5-E10) bütünü kapanır. Son turda düğme
    /// açık kalır: turu o bitirir.
    /// </summary>
    public sealed class RaidCommandView : MonoBehaviour
    {
        const string EndKey = "hud.ek5.end.", Ink = "hud.ek5.ink.";

        [Header("Geri al")]
        [SerializeField] Button undo;
        [SerializeField] Image undoIcon;
        [SerializeField] TMP_Text undoLabel;
        [Header("EMRİ İLET")]
        [Tooltip("Tıklamayı alan sabit kutu; kalkıp inen yalnız yüzüdür.")]
        [SerializeField] Button end;
        [SerializeField] UiHoverTarget endHover;
        [SerializeField] SteelPartGraphic endFace, endKey;
        [SerializeField] TMP_Text endLabel, endKeyText;
        [Tooltip("Kimsenin işi kalmayınca yanar (ilk saatler planı, aşama 2).")]
        [SerializeField] CueGlow endCue;
        [Header("Makine evresi")]
        [SerializeField] SteelPanelGraphic machines;
        [SerializeField] TMP_Text machinesTitle, machinesHint;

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

            undo.interactable = vm.CanUndo && !vm.Locked && !vm.Paused;
            var ink = t.Get(Ink + (undo.interactable ? "ink" : "off"));
            undoIcon.color = ink;
            undoLabel.text = Loc.T("Geri al"); t.steelText.Paint(undoLabel, ink);

            end.gameObject.SetActive(!moving); machines.gameObject.SetActive(moving);
            end.interactable = (retry || !vm.Locked) && !vm.Paused;
            endLabel.text = Loc.T("EMRİ İLET");
            t.steelText.Paint(endLabel, t.Get(Ink + "go")); RaidKeyCaps.Hide(endKey);

            machinesTitle.text = Loc.T("MAKİNELER OYNUYOR"); t.steelText.Paint(machinesTitle, t.Get(Ink + "mute"));
            RaidKeyCaps.Hide(machinesHint);
        }

        void Update() { var t = RaidTheme.Active; if (t != null) Lift(t, end, endHover, endFace); }

        /// <summary>Yeşil düğmenin (EMRİ İLET, sonuç kartında RAPORA GEÇ) yüzü üstüne gelince kalkar, basılıyken iner.</summary>
        public static void Lift(RaidTheme t, Button button, UiHoverTarget hover, SteelPartGraphic face)
        {
            bool live = button.interactable, pressed = live && hover.Pressed, over = live && hover.Over && !pressed;
            face.rectTransform.anchoredPosition = new Vector2(0, (pressed ? -1 : over ? 1 : 0) * t.Number(EndKey + "liftPx"));
        }
    }
}
