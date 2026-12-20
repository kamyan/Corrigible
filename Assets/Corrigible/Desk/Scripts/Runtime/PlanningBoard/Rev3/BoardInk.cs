using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// K4 kâğıdındaki yazının mürekkebi (Ek 5 · Ek5-F2): yazının rengi (<see cref="TMP_Text.color"/>) tasarımın rengidir; köşe renkleri pano lambasının
    /// o noktadaki ışığına göre hesaplanır (<see cref="BoardPaperLight.Ink(Color, Vector2, Texture2D, float)"/>), ekranda tasarım rengi görünsün.
    /// Köşe köşe hesaplanır: TEKNİSYEN bandında ışık yazının solundan ortasına 1,7 kat değişiyor. Yazı, dil, renk ya da yer değişince yeniden boyar;
    /// yer değişince yalnız köşe renkleri yazılır (kart her karede sürüklenirken ağ yeniden kurulmaz, bellek ayrılmaz).
    /// Kanalı 1'i aşan açık yazı (karanlık uç) iki yoldan geçer: yeri sabit yazı yükseltilmiş <c>_FaceColor</c>'lı malzeme alır (token
    /// <c>board.k4v8.textMaterials.*.faceMul</c>; katsayı malzemeden okunur), cepten cebe giden yazı (<see cref="follow"/>) katsayıyı her yerde
    /// kendi hesaplar. Köşe rengi 8 bitte kaba kalan koyu yazı da (lambanın altı) katsayıyı kendi hesaplar.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class BoardInk : MonoBehaviour
    {
        static readonly int FaceColor = Shader.PropertyToID("_FaceColor"), Emission = Shader.PropertyToID("_Emission"), Weight = Shader.PropertyToID("_IsoPerimeter");
        /// <summary>En açık köşe bundan az 8 bit basamağında kalıyorsa yüz rengi çarpanı da kullanılır (basamak ışımada en çok % 3).</summary>
        const float CoarseSteps = 32;
        /// <summary>Eksi ışıma: yüz renginin çarpanı (<c>_Emission</c>). Büyüklüğü sonucu değiştirmez, köşe rengi ona göre hesaplanır.</summary>
        const float Absorb = -10;

        [Tooltip("Işık haritası: koyu yazıda board.k4v8.light.mapDark, beyaz yazıda light.map (ton eğrisi açık uçta başka).")]
        [SerializeField] Texture2D map;
        [Tooltip("Pano modelinin kökü (yereli BoardLayout'un metre uzayı). Boşsa üstteki PlanningBoardView.")]
        [SerializeField] Transform board;
        [Tooltip("Başlık gibi ışığı kâğıda işlenmiş yazıda rengin sağ uçtaki değeri; mürekkep yazının rengi ile bunun arasında x boyunca değişir.")]
        [SerializeField] bool ramp;
        [SerializeField] Color right = Color.black;
        [Tooltip("Yer değiştiren yazı: yüz rengi çarpanı yazının en açık köşesine göre (özellik bloğu). Karanlık uçta kırpılmaz, koyu yazı 8 bitlik " +
                 "köşe renginde basamaklanmaz.")]
        [SerializeField] bool follow;

        TMP_Text text;
        Renderer ink;
        MaterialPropertyBlock block;
        Transform found;
        Matrix4x4 written;
        Color baseOf, baseLinear;

        public Texture2D Map => map;

        public void Configure(Texture2D darkMap, Transform boardRoot = null)
        {
            map = darkMap;
            board = boardRoot;
            Repaint();
        }

        /// <summary>Yazı panoda yer değiştirir: yüz rengi çarpanı yerine göre hesaplanır.</summary>
        public void Follow()
        {
            follow = true;
            Repaint();
        }

        /// <summary>Mürekkep yazının sol ucunda <see cref="TMP_Text.color"/>, sağ ucunda <paramref name="rightEnd"/> (tasarım renkleri).</summary>
        public void Ramp(Color rightEnd)
        {
            ramp = true;
            right = rightEnd;
            Repaint();
        }

        void OnEnable()
        {
            text = GetComponent<TMP_Text>();
            found = board;
            if (found == null)
            {
                var view = GetComponentInParent<PlanningBoardView>(true);
                found = view != null ? view.transform : null;
            }
            text.OnPreRenderText += Paint;
            Repaint();
        }

        void OnDisable()
        {
            if (text == null) return;
            text.OnPreRenderText -= Paint;
            Repaint();
        }

        void Repaint()
        {
            baseOf = Color.clear;
            if (text == null) return;
            text.havePropertiesChanged = true;
            text.SetVerticesDirty();
        }

        void LateUpdate()
        {
            if (map == null || found == null || Near(found.worldToLocalMatrix * transform.localToWorldMatrix, written)) return;
            if (text.havePropertiesChanged || text.textInfo.characterCount == 0) { Repaint(); return; }
            Paint(text.textInfo);
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }

        void Paint(TMP_TextInfo info)
        {
            if (map == null || found == null || info == null) return;
            written = found.worldToLocalMatrix * transform.localToWorldMatrix;
            var design = text.color;
            if (baseOf != design) { baseOf = design; baseLinear = BoardPaperLight.BaseLinear(design); }
            float face = text.fontSharedMaterial != null && text.fontSharedMaterial.HasProperty(FaceColor) ? text.fontSharedMaterial.GetColor(FaceColor).r : 1f;
            float most = Most(info, 0), glow = 0;
            // Lambanın en parlak yerinde ışıklı yazı siyahken bile mürekkepten açık (yansıma tabanı, BoardPaperLight.TextFloor): fazlası eksi ışımayla alınır
            if (most <= 0) most = Most(info, glow = Absorb);
            most = Mathf.Max(0.01f, most);
            // Lambanın altındaki koyu yazının köşe rengi 8 bitin ilk basamaklarında kalıyordu (ANALİST'in adı 41 yerine 53; Ek5-F12a)
            bool fit = follow || most * 255f < face * CoarseSteps;
            if (fit) face = most;
            if (fit || block != null) Face(info, face, glow);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            float x0 = float.MaxValue, x1 = float.MinValue;
            for (int i = 0; ramp && i < info.characterCount; i++)
            {
                if (!info.characterInfo[i].isVisible) continue;
                x0 = Mathf.Min(x0, info.characterInfo[i].bottomLeft.x);
                x1 = Mathf.Max(x1, info.characterInfo[i].topRight.x);
            }
            for (int i = 0; i < info.characterCount; i++)
            {
                ref var ch = ref info.characterInfo[i];
                if (!ch.isVisible) continue;
                ref var mesh = ref info.meshInfo[ch.materialReferenceIndex];
                for (int v = ch.vertexIndex; v < ch.vertexIndex + 4; v++)
                {
                    var at = mesh.vertices[v];
                    var want = ramp ? BoardPaperLight.BaseLinear(Color.Lerp(design, right, Mathf.InverseLerp(x0, x1, at.x))) : baseLinear;
                    var need = BoardPaperLight.InkNeed(want, BoardLayout.LocalToMm(written.MultiplyPoint3x4(at)), map, glow) / face;
                    // TMP köşe rengini doğrusal uzayda doğrusal yazar (Color32 kırpar)
                    Color32 c = linear ? need : need.gamma;
                    c.a = mesh.colors32[v].a;
                    mesh.colors32[v] = c;
                }
            }
        }

        /// <summary>Yazının en açık köşesinin gerektirdiği yüz rengi çarpanı.</summary>
        float Most(TMP_TextInfo info, float glow)
        {
            float most = float.MinValue;
            var end = ramp ? BoardPaperLight.BaseLinear(right) : baseLinear;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref var ch = ref info.characterInfo[i];
                if (!ch.isVisible) continue;
                ref var mesh = ref info.meshInfo[ch.materialReferenceIndex];
                for (int v = ch.vertexIndex; v < ch.vertexIndex + 4; v++)
                {
                    var mm = BoardLayout.LocalToMm(written.MultiplyPoint3x4(mesh.vertices[v]));
                    most = Mathf.Max(most, BoardPaperLight.InkNeed(baseLinear, mm, map, glow).maxColorComponent);
                    if (ramp) most = Mathf.Max(most, BoardPaperLight.InkNeed(end, mm, map, glow).maxColorComponent);
                }
            }
            return most;
        }

        /// <summary>Yüz rengi çarpanını ve ışımayı yazının çizicilerine yazar.</summary>
        void Face(TMP_TextInfo info, float face, float glow)
        {
            block ??= new MaterialPropertyBlock();
            block.SetVector(FaceColor, new Vector4(face, face, face, 1));
            block.SetFloat(Emission, glow);
            // Gezen koyu yazı lambanın en parlak yerinde (ANALİST) ince kalıyordu: malzemenin ağırlığına yerin payı eklenir (Ek5-F12a)
            if (follow && text.fontSharedMaterial != null && text.fontSharedMaterial.HasProperty(Weight))
            {
                var weight = text.fontSharedMaterial.GetVector(Weight);
                weight.x += BoardPaperLight.BrightWeight(baseLinear, BoardLayout.LocalToMm(written.MultiplyPoint3x4(text.textBounds.center)), map);
                block.SetVector(Weight, weight);
            }
            if (ink == null) ink = GetComponent<Renderer>();
            ink.SetPropertyBlock(block);
            if (info.materialCount > 1)   // yedek fonttan gelen harfler ayrı çizicide
                foreach (var part in GetComponentsInChildren<TMP_SubMesh>()) part.renderer.SetPropertyBlock(block);
        }

        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 5e-5f) return false;
            return true;
        }
    }
}
