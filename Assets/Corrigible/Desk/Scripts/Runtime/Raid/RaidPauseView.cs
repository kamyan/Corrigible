using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Duraklatma (Ek5-E12c; Ek5-S114 (a), Ek5-V234): bütün ekranı örten, tıklamayı yutan düz perde ve sağ üstte vidalı çelik panel; tek düğmesi Devam et (Esc).
    /// Baskın bitince ikisi de yoktur. Yalnız gösterir.
    /// <para>Değerler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.pause</c>); sabit yerler ve fontlar RaidPanels.prefab'da, aynı değerlerde.</para>
    /// </summary>
    public sealed class RaidPauseView : MonoBehaviour
    {
        const string Key = "hud.ek5.pause.", Ink = "hud.ek5.ink.";

        [Tooltip("Perde: düz, tam ekran. Sonucun karartması RaidOutcomeDim'de.")]
        [SerializeField] Image curtain;
        [SerializeField] TMP_Text title;
        [SerializeField] Button resume;
        [SerializeField] TMP_Text resumeLabel, resumeKey;

        public void Bind(IRaidCommands commands) => resume.onClick.AddListener(commands.CancelPending);

        public void Unbind() => resume.onClick.RemoveAllListeners();

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            gameObject.SetActive(vm.Paused && !vm.Finished && t != null); curtain.gameObject.SetActive(gameObject.activeSelf);
            if (!gameObject.activeSelf) return;
            curtain.color = t.Get(Key + "curtain");
            title.text = Loc.T("DURAKLATILDI"); t.steelText.Paint(title, t.Get(Ink + "ink"));
            resumeLabel.text = Loc.T("Devam et"); t.steelText.Paint(resumeLabel, t.Get(Ink + "ink"));
            t.steelText.Paint(resumeKey, t.Get(Ink + "mute"));
        }
    }
}
