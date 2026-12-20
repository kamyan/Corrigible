using Corrigible.Game.Raid;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Baskın bitince tahta kararır, kapının üstü açık kalır (Ek5-E12a; PROMPT_rev6_ek5.md §3.3 "R09 karartması"). Açıklık her sonuçta (kazanma,
    /// kayıp, geri çekilme, savunma, Mars) geçidin kenarındadır (Ek5-V228); sonucun nedenini sonuç kartının satırları söyler. Kendi tuvalindedir:
    /// tahtanın üstünde, niyet oklarının, etiketlerin, HUD'un ve panellerin altında. Değerleri raid_tokens <c>hud.ek5.outcomeDim</c>. Yalnız çizer;
    /// tıklamayı yutmaz, tahtayı baskının evresi kilitler.
    /// </summary>
    public sealed class RaidOutcomeDim : MonoBehaviour
    {
        const string Key = "hud.ek5.outcomeDim.";

        [SerializeField] RaidDataSource raid;
        [SerializeField] Canvas canvas;
        [SerializeField] RaidOutcomeShade shade;

        float finishedAt = -1;

        void LateUpdate() => Refresh();

        /// <summary>Kararmayı ve açıklığı baskının bitişinden geçen süreye göre çizer; baskın sürerken tuval kapalıdır. Oyun dışında son hâli çizer.</summary>
        public void Refresh()
        {
            var t = RaidTheme.Active;
            bool over = t != null && raid.Board != null && raid.Current?.Finished == true;
            canvas.enabled = over;
            if (!over) { finishedAt = -1; return; }
            if (finishedAt < 0) finishedAt = Time.unscaledTime;
            float time = Application.isPlaying ? Time.unscaledTime - finishedAt : float.PositiveInfinity;
            float dim = Mathf.InverseLerp(0, t.Number(Key + "dimS"), time);
            float open = Mathf.InverseLerp(t.Number(Key + "openS[0]"), t.Number(Key + "openS[1]"), time);
            open = 1 - (1 - open) * (1 - open);

            var gate = raid.State != null ? RaidBoard3D.GateEdge(raid.State.Exits, t.Number(Key + "point.outside"), t.Number(Key + "point.height")) : null;
            var at = Vector2.zero;
            if (gate == null) open = 0;
            else RectTransformUtility.ScreenPointToLocalPointInRectangle(shade.rectTransform, raid.Board.Camera.WorldToScreenPoint(gate.Value), null, out at);
            shade.Show(at, dim, open);
        }
    }
}
