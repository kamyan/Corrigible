using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Karesinde duran kural nesnesi (Ek 5 · Ek5-G2a): CO₂ memesi, asansör durağı, konteyner. Kökünün çarpıştırıcısı <see cref="RaidCell"/> ile
    /// karesini söyler (üstüne gelme ve tıklama). İki yeri olan nesnede (A ve B) levhanın yazısı, asansörde kabin ve kapılar durumdan açılır;
    /// asansörün arkası doluyken üst yarısı saydamdır (<see cref="SetSeeThrough"/>). Durumu <see cref="RaidRuleModels"/> verir, kendisi bir şey okumaz.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaidRuleObject : MonoBehaviour
    {
        [Tooltip("Karesi (kökte, çarpıştırıcıyla).")]
        [SerializeField] RaidCell cell;
        [Tooltip("Yerin yazısı: 0 A, 1 B (memenin levhası, asansörün göstergesi).")]
        [SerializeField] GameObject[] signs = Array.Empty<GameObject>();
        [Tooltip("Kabinin içi ve ışığı: kabin duraktayken.")]
        [SerializeField] GameObject cabin;
        [Tooltip("Kapı kanatları ve derzi: kabin yokken kapalı.")]
        [SerializeField] Renderer[] doors = Array.Empty<Renderer>();
        [Tooltip("Kural etiketinin bağlandığı yükseklik (raid_tokens ruleObjects.labelTopU; tasarımın kartları).")]
        [SerializeField] float ruleLabelTop;

        [Header("Saydam hâl (Ek5-I5b, Ek5-S140 b): asansörün arkasındaki kare doluyken")]
        [Tooltip("Kapalı duran ikinci takımın kökü: kesilmiş opak alt yarılar ve saydam kabuk. Boşsa nesnenin saydam hâli yok.")]
        [SerializeField] GameObject cutaway;
        [Tooltip("Kesimin üstüne çıkan asıl ağlar: saydam hâlde yalnız gölge düşürürler (zemindeki gölge aynı kalır).")]
        [SerializeField] Renderer[] cutParts = Array.Empty<Renderer>();
        [Tooltip("Kesilmiş kabin (cabin gibi, kabin duraktayken) ve kesilmiş kapılar (doors gibi, kabin yokken).")]
        [SerializeField] GameObject cutawayCabin;
        [SerializeField] Renderer cutawayDoors;
        [Tooltip("Kesimin üstündeki saydam kabuk (e5_asansor_saydam_*; saydamlığı malzemede: raid_tokens ruleObjects.lift.shellAlpha).")]
        [SerializeField] Renderer shell;
        [Tooltip("Saydamlaşmanın süresi, saniye (ruleObjects.lift.fadeSeconds); düzenleme kipinde anında.")]
        [SerializeField, Min(0)] float fadeSeconds;

        ShadowCastingMode[] cutModes;
        MaterialPropertyBlock shellBlock;
        Coroutine fade;
        float shown;

        public RaidCell Cell => cell;
        /// <summary>Saydam hâlde (ya da ona geçiyor).</summary>
        public bool SeeThrough { get; private set; }
        /// <summary>Saydam hâlin payı: 0 bugünkü nesne, 1 saydam (testler okur).</summary>
        public float SeeThroughShare => shown;
        public float RuleLabelTop => ruleLabelTop;
        public int Sign { get; private set; } = -1;
        public bool HasCabin => cabin != null && cabin.activeSelf;
        public bool DoorsShut => doors.Length > 0 && doors[0] != null && doors[0].enabled;

        /// <summary>Nesnenin karesi (Core x, y) ve yeri (0 A, 1 B).</summary>
        public void Place(int x, int y, int sign)
        {
            if (cell != null) { cell.X = x; cell.Y = y; }
            Sign = sign;
            for (int i = 0; i < signs.Length; i++) if (signs[i] != null && signs[i].activeSelf != (i == sign)) signs[i].SetActive(i == sign);
        }

        /// <summary>Asansör: kabin burada mı; değilse kapılar kapalı, <paramref name="occupied"/> durakta birim varsa (kabin beklerken) açık.</summary>
        public void SetCabin(bool here, bool occupied)
        {
            if (cabin != null && cabin.activeSelf != here) cabin.SetActive(here);
            foreach (var d in doors) if (d != null) d.enabled = !here && !occupied;
            if (cutawayCabin != null && cutawayCabin.activeSelf != here) cutawayCabin.SetActive(here);
            if (cutawayDoors != null) cutawayDoors.enabled = !here && !occupied;
        }

        /// <summary>
        /// Arkasındaki karede görülecek bir şey varken üst yarısı saydam (Ek5-S140 b; ne zaman: <see cref="RaidRuleModels.LiftHides"/>). Kesilen
        /// asıl ağlar yalnız gölgeye döner, kapalı duran takım açılır, kabuk <see cref="fadeSeconds"/>'ta saydamlaşır; geri dönüşte önce kabuk
        /// doluya gelir, sonra asıl ağlar kendi gölge kipleriyle döner. Takımı olmayan nesnede bir şey yapmaz.
        /// </summary>
        public void SetSeeThrough(bool on)
        {
            if (cutaway == null || SeeThrough == on) return;
            SeeThrough = on;
            if (fade != null) { StopCoroutine(fade); fade = null; }
            if (Application.isPlaying && fadeSeconds > 0 && isActiveAndEnabled) fade = StartCoroutine(Fade(on ? 1 : 0));
            else Show(on ? 1 : 0);
        }

        IEnumerator Fade(float to)
        {
            while (!Mathf.Approximately(shown, to))
            {
                Show(Mathf.MoveTowards(shown, to, Time.unscaledDeltaTime / fadeSeconds));
                yield return null;
            }
            fade = null;
        }

        void Show(float share)
        {
            shown = share;
            bool cut = share > 0;
            if (cut != cutaway.activeSelf)
            {
                if (cut)
                {
                    cutModes = Array.ConvertAll(cutParts, r => r.shadowCastingMode);
                    foreach (var r in cutParts) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else for (int i = 0; i < cutParts.Length; i++) cutParts[i].shadowCastingMode = cutModes[i];
                if (shell != null) shell.sharedMaterials = Array.ConvertAll(shell.sharedMaterials, DepthWriting);
                cutaway.SetActive(cut);
            }
            if (!cut || shell == null) return;
            // Yerleşik hâlde blok yok: kabuğun saydamlığı malzemenin kendisinde
            var materials = shell.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (share >= 1) { shell.SetPropertyBlock(null, i); continue; }
                shellBlock ??= new MaterialPropertyBlock();
                var c = materials[i].GetColor(BaseColor);
                c.a = Mathf.Lerp(1, c.a, share);
                shellBlock.Clear();
                shellBlock.SetColor(BaseColor, c);
                shell.SetPropertyBlock(shellBlock, i);
            }
        }
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>
        /// Kabuğun derinlik yazan kopyası: yüzleri birbirinin arkasından görünmesin. Asset'te duramaz: URP/Lit'in denetçisi saydam malzemenin
        /// <c>_ZWrite</c>'ını her yüklemede 0'a çeker. Kopyalar bütün duraklarda ortak.
        /// </summary>
        static Material DepthWriting(Material source)
        {
            if (source == null || depthWriting.ContainsValue(source)) return source;
            if (!depthWriting.TryGetValue(source, out var copy) || copy == null)
            {
                copy = new Material(source) { name = source.name };
                copy.SetFloat(ZWrite, 1);
                depthWriting[source] = copy;
            }
            return copy;
        }
        static readonly Dictionary<Material, Material> depthWriting = new Dictionary<Material, Material>();
        static readonly int ZWrite = Shader.PropertyToID("_ZWrite");
    }
}
