using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.EditorTools.Rev6
{
    /// <summary>
    /// Rev6 K6: elde gösterilen ekran kâğıdının (<see cref="HeldSlipOverlay"/>, yüzü <c>HeldSlipFace.prefab</c>) okunurluk ölçümü. Ekran
    /// kâğıdı Screen Space HUD'da 1080p referansında çizildiği için ölçü kameradan bağımsızdır: yazının çizilen puntosu (görünür
    /// karakterlerin en küçük <c>pointSize</c>'ı) × yüz ölçeği (4,8 px/mm). Adlar (<see cref="HandoverSlipFace.NameTexts"/>) ≥
    /// <see cref="SiginakTextScan.SlipNameMinimum"/> (18), öteki görünür yazılar ≥ <see cref="SiginakTextScan.Minimum"/> (14); taşma,
    /// <c>handMaxPx</c>'i aşan uzama ve otomatik punto eşikten bağımsız ihlaldir. <see cref="SiginakTextScan.ScanShiftClose"/> el pozundaki
    /// dünya kâğıdının yerine bunu çağırır (ana oturumun hunk'ı); <see cref="ScanLive"/> Play'deki gerçek katmanı ölçer.
    /// Kaydedilmiş sahneye ve prefab'a dokunmaz (önizleme sahnesinde kopya).
    /// </summary>
    public static class HeldSlipScan
    {
        /// <summary>
        /// Ekran kâğıdının yüzü, <see cref="HandoverSlipFixtures.All"/> (V001, V031, en kötü) ile, o anki dilde (<paramref name="tag"/>
        /// raporun dil etiketi; dili çağıran kurar). Yüz prefab'ı yoksa sahnedeki katmanın yüzü; o da yoksa boş liste.
        /// </summary>
        public static List<SiginakTextScan.Entry> Scan(Scene scene, string tag)
        {
            var list = new List<SiginakTextScan.Entry>();
            var source = Source(scene);
            if (source == null) return list;
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var canvasGo = new GameObject("Held slip scan canvas", typeof(RectTransform), typeof(Canvas));
                canvasGo.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var canvasRect = (RectTransform)canvasGo.transform;
                canvasRect.sizeDelta = new Vector2(1920, 1080);
                canvasRect.localScale = Vector3.one;

                var go = Object.Instantiate(source.gameObject);
                foreach (var tr in go.GetComponentsInChildren<Transform>(true)) tr.gameObject.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(go, preview);
                go.transform.SetParent(canvasRect, false);
                if (!go.activeSelf) go.SetActive(true);
                var face = go.GetComponentInChildren<HandoverSlipFace>(true);
                if (face == null) return list;

                float maxPx = HeldSlipOverlay.HandMaxPx;
                foreach (var (name, facts) in HandoverSlipFixtures.All())
                {
                    face.Bind(facts);
                    Canvas.ForceUpdateCanvases();
                    string problem = null;
                    if (face.Overflowing)
                        problem = $"taşma: içerik {face.ContentBottomMm:0.0} mm > alt blok {face.FooterTopMm:0.0} mm";
                    else if (face.HeightMm * HandoverSlipMetrics.PxPerMm > maxPx + 0.5f)
                        problem = $"yükseklik: {face.HeightMm * HandoverSlipMetrics.PxPerMm:0} px > {maxPx:0} px";
                    var names = new HashSet<TMP_Text>(face.NameTexts);
                    foreach (var t in Texts(face))
                    {
                        float px = MinPointSize(t) * RelativeScale(t, canvasRect);
                        string own = t.enableAutoSizing ? "otomatik punto (fiş yazısı küçülmez)" : null;
                        if (own == null && problem != null) { own = problem; problem = null; }   // taşma ve yükseklik fikstürün ilk satırına
                        list.Add(Roled(t, new SiginakTextScan.Entry
                        {
                            Path = "HeldSlip/" + name + "/" + RelativePath(go.transform, t.transform),
                            Text = Short(t.text),
                            Pixels = px,
                            Pose = "K6 · el · " + tag,
                            Minimum = names.Contains(t) ? SiginakTextScan.SlipNameMinimum : SiginakTextScan.Minimum,
                            Problem = own,
                        }));
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            return list;
        }

        /// <summary>
        /// Play: gösterilen (sürüklenmeyen) ekran kâğıdının yazıları, 1080p'ye çevrilmiş (lossyScale / tuvalin scaleFactor). Katman
        /// gösterilmiyorsa null (çağıran eski yola düşer). Sonuç <see cref="SiginakTextScan.LiveSlipReportPath"/>'e; özet döner.
        /// </summary>
        public static string ScanLive()
        {
            if (!Application.isPlaying) return null;
            var overlay = Object.FindObjectsByType<HeldSlipOverlay>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(o => o.Shown && !o.Dragging && o.Face != null);
            if (overlay == null) return null;
            var face = overlay.Face;
            var canvas = overlay.GetComponentInParent<Canvas>();
            float factor = canvas != null && canvas.rootCanvas != null && canvas.rootCanvas.scaleFactor > 0 ? canvas.rootCanvas.scaleFactor : 1f;
            var names = new HashSet<TMP_Text>(face.NameTexts);
            var rows = new List<(float px, string line)>();
            var minima = new Dictionary<string, float>();
            int bad = 0, texts = 0;
            foreach (var t in Texts(face))
            {
                texts++;
                float px = MinPointSize(t) * t.rectTransform.lossyScale.x / factor;
                bool isName = names.Contains(t);
                string cls = isName ? "ad" : "öteki";
                float min = isName ? SiginakTextScan.SlipNameMinimum : SiginakTextScan.Minimum;
                if (!minima.TryGetValue(cls, out var m) || px < m) minima[cls] = px;
                bool violation = px < min - 0.05f || t.enableAutoSizing;
                if (violation) bad++;
                rows.Add((px, $"{px,5:0.0}/{min:0} px · {cls} · {RelativePath(face.transform, t.transform)} · {Short(t.text)}{(violation ? " · İHLAL" : "")}"));
            }
            float heightPx = face.HeightMm * HandoverSlipMetrics.PxPerMm;
            bool tall = heightPx > HeldSlipOverlay.HandMaxPx + 0.5f;
            var sb = new StringBuilder();
            sb.AppendLine($"Devir fişi elde (Rev6 K6 ekran kâğıdı), canlı · {System.DateTime.Now:yyyy-MM-dd HH:mm} · {Screen.width}×{Screen.height} → 1080p · dil {Corrigible.Core.Loc.Lang} · ad ≥ {SiginakTextScan.SlipNameMinimum}, öteki ≥ {SiginakTextScan.Minimum}");
            foreach (var kv in minima.OrderBy(k => k.Key)) sb.AppendLine($"en küçük {kv.Key}: {kv.Value:0.0} px");
            sb.AppendLine($"{rows.Count} yazı ölçüldü · kâğıt {heightPx:0} px (en çok {HeldSlipOverlay.HandMaxPx:0}) · {bad} ihlal{(face.Overflowing ? " · TAŞMA" : "")}{(tall ? " · YÜKSEKLİK" : "")}");
            sb.AppendLine();
            foreach (var (_, line) in rows.OrderBy(r => r.px)) sb.AppendLine(line);
            Directory.CreateDirectory(Path.GetDirectoryName(SiginakTextScan.LiveSlipReportPath));
            File.WriteAllText(SiginakTextScan.LiveSlipReportPath, sb.ToString());
            return "ekran kâğıdı · " + string.Join(" · ", minima.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value:0.0} px"))
                + $" · {texts} TMP · {heightPx:0} px · {bad} ihlal{(face.Overflowing ? " · TAŞMA" : "")} · {SiginakTextScan.LiveSlipReportPath}";
        }

        // ---------------------------------------------------------------- yardımcılar

        /// <summary>Ölçülecek yüz: ekran kâğıdı prefab'ı; yoksa sahnedeki katmanın yüzü.</summary>
        static HandoverSlipFace Source(Scene scene)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandoverSlipFixtures.ScreenPrefabPath);
            var face = prefab != null ? prefab.GetComponent<HandoverSlipFace>() : null;
            if (face != null) return face;
            if (!scene.IsValid()) return null;
            var overlay = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HeldSlipOverlay>(true)).FirstOrDefault();
            return overlay != null ? overlay.Face : null;
        }

        /// <summary>Yüzün görünür, dolu yazıları (adlar önce).</summary>
        static IEnumerable<TMP_Text> Texts(HandoverSlipFace face)
        {
            var seen = new HashSet<TMP_Text>();
            foreach (var t in face.NameTexts.Concat(face.ValueTexts))
            {
                if (t == null || !seen.Add(t) || !t.gameObject.activeInHierarchy || !t.enabled || string.IsNullOrEmpty(t.text)) continue;
                yield return t;
            }
        }

        /// <summary>Görünür karakterlerin en küçük çizilen puntosu (yazı birimi; &lt;size&gt; ve otomatik punto dahil).</summary>
        static float MinPointSize(TMP_Text t)
        {
            t.ForceMeshUpdate(true, true);
            var info = t.textInfo;
            float min = float.MaxValue;
            if (info != null)
                for (int i = 0; i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i];
                    if (c.isVisible && c.pointSize > 0) min = Mathf.Min(min, c.pointSize);
                }
            return min < float.MaxValue ? min : t.fontSize;
        }

        /// <summary>Yazının tuvale göre ölçeği (yüz 4,8 × satır ölçekleri): 1 tuval birimi = 1080p'de 1 px.</summary>
        static float RelativeScale(TMP_Text t, RectTransform canvas)
        {
            float c = canvas != null ? canvas.lossyScale.x : 1f;
            return c > 0 ? t.rectTransform.lossyScale.x / c : t.rectTransform.lossyScale.x;
        }

        /// <summary>Rev6 okunurluk aracının rol alanları (<c>SiginakTextScan.Roled</c> ile aynı kural).</summary>
        static SiginakTextScan.Entry Roled(TMP_Text t, SiginakTextScan.Entry e)
        {
            if (t == null) return e;
            e.Font = t.font != null ? t.font.name : null;
            e.Wrapping = t.textWrappingMode != TextWrappingModes.NoWrap;
            e.Lines = t.textInfo != null ? t.textInfo.lineCount : 0;
            float lineHeight = t.fontSize * 1.2f;
            e.BoxLines = lineHeight > 0 ? t.rectTransform.rect.height / lineHeight : 0;
            e.HasRole = true;
            return e;
        }

        static string RelativePath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace('\n', ' ');
            return s.Length > 48 ? s.Substring(0, 47) + "…" : s;
        }
    }
}
