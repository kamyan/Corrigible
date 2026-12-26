using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>Tahtada yanan şeyin görünüşü (SonSalter_IlkSaatler PROMPT §2).</summary>
    public enum RaidCueLook
    {
        /// <summary>Kare: amber dolgu ve çerçeve (yürünecek yer, çıkış, kurulu hamlenin hedefi).</summary>
        Tile,
        /// <summary>Nesne (kasa, istasyon, sunucu): az amber, kontur, altında hale; karesi yanmaz.</summary>
        Thing,
        /// <summary>İşi olan kişi: tabanının çevresinde amber halka, ondan çıkan tek dalga, kendisinde kontur.</summary>
        Person,
        /// <summary>Yerde yatan arkadaş: kontur ve hale.</summary>
        Fallen,
    }

    /// <summary>İşaretin bir yeri: kare, görünüşü ve üstündeki parça (karede yalnız ise null).</summary>
    public readonly struct RaidCueMark
    {
        public readonly int X, Y;
        public readonly RaidCueLook Look;
        public readonly RaidPiece Piece;
        public RaidCueMark(int x, int y, RaidCueLook look, RaidPiece piece = null) { X = x; Y = y; Look = look; Piece = piece; }
    }

    /// <summary>İşaretin renkleri ve ölçüleri (raid_tokens <c>hud.ek5.cue</c>; birim, kare yarıçapı).</summary>
    public struct RaidCueStyle
    {
        /// <summary>Parçanın yüzünün çaldığı amber; çizgilerin, halenin ve karenin amberi (ton eşlemeden önce).</summary>
        public Color Color, Edge;
        public float TileAlpha, PieceBlend, OutlineUnits, HaloUnits, HaloAlpha, WaveFrom, WaveTo;
    }

    /// <summary>
    /// Sıradaki işin tahtadaki işareti (ilk saatler planı, aşama 2; görünüşü SonSalter_IlkSaatler PROMPT §2). Neyin yanacağını <c>RaidCue</c>
    /// her karede söyler; tahta kuralı bilmez. Kendi havuzudur: <see cref="Sync"/> ve <see cref="RefreshDesign"/> ona dokunmaz,
    /// <see cref="Build"/> kökleri temizleyince havuz boş kalır ve yeniden kurulur. Kontur parçaların altında değil
    /// <see cref="CueOutline"/>'ın altındadır.
    /// </summary>
    public sealed partial class RaidBoard3D
    {
        [Header("Sıradaki işin işareti (SonSalter_IlkSaatler)")]
        [Tooltip("isaret_is: karenin amber dolgusu ve çerçevesi (URP Unlit Transparent, beyaz doku).")]
        [SerializeField] Material cueTile;
        [Tooltip("isaret_hale: nesnenin ve düşen arkadaşın altındaki hale.")]
        [SerializeField] Material cueHalo;
        [Tooltip("isaret_dalga: kişinin tabanındaki amber halka ve ondan çıkan dalga.")]
        [SerializeField] Material cueWave;
        [SerializeField] CueOutline cueOutline;

        /// <summary>İşaret öteki yer işaretlerinin üstünde (birim): hale, dalga, halka, kare.</summary>
        const float HaloY = 0.0095f, WaveY = 0.0100f, RingY = 0.0105f, TileY = 0.0110f;
        /// <summary>isaret_dalga'nın çizgisinin ortası (doku eninin payı); kişinin halkasının yarıçapı (kare; seçimin sarısının yerinde).</summary>
        const float WaveMid = 0.448f, RingRadius = 0.40f;

        readonly List<MeshRenderer> cueQuads = new List<MeshRenderer>();
        readonly HashSet<RaidPiece> cuePieces = new HashSet<RaidPiece>();
        readonly List<RaidCueMark> cueMarks = new List<RaidCueMark>();
        readonly List<(int x, int y)> cueShown = new List<(int, int)>();
        readonly List<CueOutline.Root> cueRoots = new List<CueOutline.Root>();
        MaterialPropertyBlock cueBlock;
        int cueUsed;

        static readonly int CueBase = Shader.PropertyToID("_BaseColor");

        /// <summary>Şu an yanan yerler: kişinin ve nesnenin karesi de içinde (testler okur).</summary>
        public IReadOnlyList<(int x, int y)> CueTiles => cueShown;
        public IReadOnlyList<RaidCueMark> CueMarks => cueMarks;
        /// <summary>Şu an yanan parçalar (testler okur).</summary>
        public IReadOnlyCollection<RaidPiece> CuePieces => cuePieces;
        /// <summary>Nabzın son düzeyi (testler okur).</summary>
        public float CueLevel { get; private set; }
        /// <summary>İşaretin konturu (testler okur).</summary>
        public CueOutline CueOutline => cueOutline;

        /// <summary>
        /// Yalnız bu yerleri yakar, öncekileri söndürür; <paramref name="gate"/> çıkış kapısının konturu. <paramref name="level"/> nabız (0 hepsini
        /// kapatır), <paramref name="wave"/> dalganın yolu (0–1).
        /// </summary>
        public void ShowCue(IReadOnlyList<RaidCueMark> marks, bool gate, in RaidCueStyle style, float level, float wave)
        {
            cueMarks.Clear(); cueShown.Clear(); cueRoots.Clear();
            cueUsed = 0;
            cuePieces.Clear();
            CueLevel = level;
            if (level > 0 && marks != null && marksRoot != null)
                foreach (var m in marks) if (InBoard(m.X, m.Y)) { cueMarks.Add(m); if (!cueShown.Contains((m.X, m.Y))) cueShown.Add((m.X, m.Y)); }

            foreach (var m in cueMarks)
            {
                switch (m.Look)
                {
                    case RaidCueLook.Tile: Quad(cueTile, m, TileY, designMarks.guideSize, style.Edge, level * style.TileAlpha); break;
                    case RaidCueLook.Person:
                        Quad(cueWave, m, RingY, RingRadius / WaveMid, style.Edge, level);
                        Quad(cueWave, m, WaveY, Mathf.Lerp(style.WaveFrom, style.WaveTo, wave) / WaveMid, style.Edge, level * (1 - wave));
                        break;
                    default: Quad(cueHalo, m, HaloY, style.HaloUnits, style.Edge, level * style.HaloAlpha); break;
                }
                if (m.Piece == null) continue;
                cuePieces.Add(m.Piece);
                cueRoots.Add(new CueOutline.Root(m.Piece.transform, style.PieceBlend));
            }
            for (int i = cueUsed; i < cueQuads.Count; i++) if (cueQuads[i] != null && cueQuads[i].gameObject.activeSelf) cueQuads[i].gameObject.SetActive(false);

            if (cueOutline == null) return;
            if (gate && level > 0 && EntryDoor != null) cueRoots.Add(new CueOutline.Root(EntryDoor.transform));
            cueOutline.Show(cueRoots, style.Edge, style.Color, style.OutlineUnits, level);
        }

        void Quad(Material material, in RaidCueMark m, float y, float size, Color color, float alpha)
        {
            if (material == null) return;
            if (cueUsed == cueQuads.Count) cueQuads.Add(null);
            var r = cueQuads[cueUsed] != null ? cueQuads[cueUsed] : cueQuads[cueUsed] = NewCueQuad();
            cueUsed++;
            if (r.sharedMaterial != material) r.sharedMaterial = material;
            // Nesne ve kişi işareti kendi parçasıyla gider (itilen, yürüyen)
            var p = m.Piece != null ? m.Piece.transform.localPosition : W(m.X, m.Y);
            r.transform.localPosition = new Vector3(p.x, Roof(Key(m.X, m.Y)) + y, p.z);
            r.transform.localScale = new Vector3(size, 1, size);
            cueBlock ??= new MaterialPropertyBlock();
            color.a = alpha;
            cueBlock.SetColor(CueBase, color);
            r.SetPropertyBlock(cueBlock);
            if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
        }

        MeshRenderer NewCueQuad()
        {
            var go = new GameObject("Cue mark", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(marksRoot, false);
            go.GetComponent<MeshFilter>().sharedMesh = RaidDesignMarkLayer.UnitQuad();
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }
    }
}
