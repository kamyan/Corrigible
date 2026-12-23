using System;
using System.Collections;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Telsiz istasyonunun canı modelde (22 Aralık 2026; <c>Docs/UI_Rev6/SonSalter_TelsizIstasyonu/PROMPT.md</c> §2). Direk üç bölüm: <c>alt</c>,
    /// <c>orta</c> ve ortanın çocuğu <c>ust</c>; orta ve üst menteşe gibi kendi yerel X eksenlerinde döner, kopan bölümün lambası söner. Can
    /// bitince istasyon gizlenir, enkaz görünür.
    /// <para>Görünüş candan türer, kendi sayacı yoktur: tahta her eşitlemede Core'daki canla <see cref="Show"/> çağırır (kayıttan dönüş ve Geri al
    /// canlandırmasız son hâli çizer). Vuruşta <see cref="Hit"/> kopan bölümü hızlanarak düşürür, sonunda geri sektirir; lambası düşerken
    /// kırpıp söner. Satırlar bu bileşende (prefab), lambaların renkleri <see cref="RaidPieceState.Style"/>'da (raid_tokens pieceState.station);
    /// lambaları <see cref="RaidPiece.SetLamps"/> boyar.</para>
    /// </summary>
    public sealed class RaidStationLook : MonoBehaviour
    {
        /// <summary>Canın bir satırı: direğin iki menteşesinin açısı (derece) ve alttan yanan lamba sayısı.</summary>
        [Serializable]
        public struct Row
        {
            public float middle, top;
            [Range(0, 3)] public int lit;
        }

        /// <summary><see cref="RowOf"/>'un can bitince döndürdüğü satır: istasyon gizli, enkaz görünür.</summary>
        public const int Fallen = 3;

        [SerializeField] RaidPiece piece;
        [Tooltip("Ayakta duran istasyon (GLB_kok → telsiz_istasyonu).")]
        [SerializeField] GameObject standing;
        [Tooltip("Enkaz (Enkaz_kok → telsiz_istasyonu_enkaz); can 0'da görünür.")]
        [SerializeField] GameObject wreck;
        [Tooltip("Direğin orta bölümü (menteşe: yerel X).")]
        [SerializeField] Transform middle;
        [Tooltip("Direğin üst bölümü, ortanın çocuğu (menteşe: yerel X).")]
        [SerializeField] Transform top;
        [Tooltip("Satırlar (PROMPT §2): canın 2/3'ünden fazlası, 1/3'ünden fazlası, 0'dan fazlası. Kopan bölüm ekranda sağa düşer.")]
        [SerializeField] Row[] rows =
        {
            new Row { middle = 0, top = 0, lit = 3 },
            new Row { middle = 0, top = 122, lit = 2 },
            new Row { middle = 112, top = 40, lit = 1 },
        };
        [Tooltip("Kopan bölümün düşüşü (s; hızlanarak). Olağan hızda bu kadar sürer; yalnız hızlı makine evresinde (boşluk) kısalır.")]
        [Min(0.01f)] [SerializeField] float fallSeconds = 0.35f;
        [Tooltip("Düşüşün sonundaki geri sekme (derece).")]
        [SerializeField] float bounceDegrees = 6;
        [Tooltip("Geri sekmenin süresi (s).")]
        [Min(0.01f)] [SerializeField] float bounceSeconds = 0.12f;
        [Tooltip("Sönen lamba düşerken kaç kez kırpar.")]
        [Min(0)] [SerializeField] int blinks = 2;

        int shown = -1, hp, max;
        bool ready;
        Quaternion middleRest, topRest;
        Coroutine falling;

        public RaidPiece Piece => piece;
        public GameObject Standing => standing;
        public GameObject Wreck => wreck;
        public Transform Middle => middle;
        public Transform Top => top;
        public Row[] Rows => rows;
        public float FallSeconds => fallSeconds;
        public float BounceDegrees => bounceDegrees;
        /// <summary>Düşüş ve sekme birlikte (s; hızlı makine evresinin çarpanından önce).</summary>
        public float Seconds => fallSeconds + bounceSeconds;
        /// <summary>Çizilen satır (<see cref="Fallen"/>: enkaz); henüz çizilmediyse −1. Düşüş sürerken varacağı satır.</summary>
        public int Shown => shown;
        /// <summary>Son çizilen can (vuruşlar arasında; her eşitleme Core'dan yeniden yazar).</summary>
        public int Hp => hp;
        public bool Falling => falling != null;

        /// <summary>Canın satırı: 2/3'ten fazlası 0, 1/3'ten fazlası 1, 0'dan fazlası 2, değilse <see cref="Fallen"/>. En çok can 3 değilse oran.</summary>
        public static int RowOf(int hp, int max)
        {
            if (hp <= 0) return Fallen;
            max = Math.Max(max, 1);
            if (hp * 3 > max * 2) return 0;
            if (hp * 3 > max) return 1;
            return 2;
        }

        /// <summary>Alttan <paramref name="lit"/> lambanın bit maskesi (<see cref="RaidPieceState.LitLamps"/>).</summary>
        public static int LampMask(int lit) => lit <= 0 ? 0 : (1 << lit) - 1;

        /// <summary>Candan son hâli canlandırmasız çizer (tahtanın eşitlemesi, kayıttan dönüş, Geri al); süren düşüşü keser.</summary>
        public void Show(int hp, int max)
        {
            this.hp = hp; this.max = max;
            Cut();
            Pose(RowOf(hp, max));
        }

        /// <summary>
        /// Vuruş: yeni can. Satır değiştiyse kopan bölüm düşer (yalnız oyunda; düzenleme kipinde anında). Can bittiyse poz kalır:
        /// yıkılmayı tahta oynatır, ardından <see cref="Show"/> enkazı gösterir. <paramref name="timeScale"/> hızlı makine evresinin çarpanı
        /// (1: olağan; PROMPT'un 0,35 s'si olağan hızdır).
        /// </summary>
        public void Hit(int hp, float timeScale = 1)
        {
            this.hp = hp;
            int to = RowOf(hp, max);
            if (to == Fallen) return;
            Cut();
            int from = shown;
            if (from < 0 || from == Fallen || to <= from || !Application.isPlaying || !isActiveAndEnabled) { Pose(to); return; }
            falling = StartCoroutine(Fall(from, to, Mathf.Max(0.01f, timeScale)));
        }

        /// <summary>Süren düşüşü varacağı hâlde bırakır.</summary>
        void Cut()
        {
            if (falling == null) return;
            StopCoroutine(falling);
            falling = null;
            Pose(shown);
        }

        void Pose(int row)
        {
            Ready();
            shown = row;
            bool fallen = row < 0 || row >= rows.Length;
            if (standing != null && standing.activeSelf == fallen) standing.SetActive(!fallen);
            if (wreck != null && wreck.activeSelf != fallen) wreck.SetActive(fallen);
            if (fallen) { if (piece != null) piece.SetLamps(0); return; }
            Angles(rows[row].middle, rows[row].top);
            if (piece != null) piece.SetLamps(LampMask(rows[row].lit));
        }

        void Ready()
        {
            if (ready) return;
            ready = true;
            if (middle != null) middleRest = middle.localRotation;
            if (top != null) topRest = top.localRotation;
        }

        void Angles(float m, float t)
        {
            if (middle != null) middle.localRotation = middleRest * Quaternion.Euler(m, 0, 0);
            if (top != null) top.localRotation = topRest * Quaternion.Euler(t, 0, 0);
        }

        /// <summary>Kopan bölüm hızlanarak düşer (açı ∝ t²), lambası düşerken <see cref="blinks"/> kez kırpıp söner; sonunda kopan menteşe
        /// geldiği yöne <see cref="bounceDegrees"/> seker. Kırpmanın dilimleri karede en çok bir ilerler: kare hızı düşük ya da düşüş kısa
        /// (hızlı evre) olsa da sönük dilim atlanmaz.</summary>
        IEnumerator Fall(int from, int to, float timeScale)
        {
            shown = to;
            Row a = rows[from], b = rows[to];
            int keep = LampMask(b.lit), dying = LampMask(a.lit) & ~keep;
            int slices = 2 * blinks + 1, slice = -1;
            float time = fallSeconds * timeScale;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                float e = t * t;
                Angles(Mathf.Lerp(a.middle, b.middle, e), Mathf.Lerp(a.top, b.top, e));
                // Dilimler: yanık, sönük, yanık, sönük, yanık; varınca söner
                slice = Mathf.Min(Mathf.FloorToInt(t * slices), slice + 1);
                piece.SetLamps(slice % 2 == 1 ? keep : keep | dying);
                yield return null;
            }
            Angles(b.middle, b.top);
            piece.SetLamps(keep);
            // Kopan menteşe: tabandan ilk dönen (orta, yoksa üst)
            bool middleBreaks = !Mathf.Approximately(a.middle, b.middle);
            float sign = Mathf.Sign(middleBreaks ? b.middle - a.middle : b.top - a.top);
            time = bounceSeconds * timeScale;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                float back = sign * bounceDegrees * Mathf.Sin(t * Mathf.PI);
                if (middleBreaks) Angles(b.middle - back, b.top);
                else Angles(b.middle, b.top - back);
                yield return null;
            }
            falling = null;
            Pose(to);
        }
    }
}
