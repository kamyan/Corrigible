using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Arka duvardaki KURTARILAN BÖLGELER panosu (Revizyon 2 · S1; Ek 4 · E2 2c, K25): başlık şeridi, siyah kutuda sayaç (x/12) ve
    /// on iki yuva. Her yuvada simülasyonun bölge sırasıyla sabit bir bölge durur: özgür değilse krem fişte adı, özgürse büyük beyaz
    /// kartta adı ve mavi halka ÖZGÜR / V.### damgası; ikisi de yuvanın siyah raptiyesinde. Yeni özgürleşen bölgenin kartı üstten düşer; bölge özgürlüğünü kaybederse kartı
    /// panodan düşer ve fişi kalır. Eski kurşun kalem "sıradaki hedef" notu gösterilmez (bağı kalır). Değerleri bağlayıcı
    /// (SiginakDesk) yazar; pano yalnız gösterir.
    /// </summary>
    public sealed class FreedRegionsBoard : MonoBehaviour
    {
        /// <summary>Yuvadaki bölge: görünen ad (büyük harf), özgür mü, özgürleştiği vardiya (V.###; özgür değilse kullanılmaz).</summary>
        public readonly struct RegionCardData
        {
            public readonly string Name;
            public readonly bool Freed;
            public readonly int Shift;

            public RegionCardData(string name, bool freed, int shift)
            {
                Name = name;
                Freed = freed;
                Shift = shift;
            }
        }

        [Serializable]
        public sealed class Slot
        {
            [Tooltip("Özgür bölgenin büyük kartı: beyaz kâğıt, ad, mavi halka ÖZGÜR / V.### damgası (raptiyesi panonun, emptyPin).")]
            public Transform card;
            public TMP_Text name, shift;
            [Tooltip("Özgür olmayan bölgenin fişi (Ek 4 · E2 2c): krem kâğıt şerit, ad.")]
            public GameObject strip;
            public TMP_Text stripName;
            [Tooltip("Eski kurşun kalem notu (sıradaki hedef). Ek 4 · E2'den beri gösterilmez; bağı kalır.")]
            public GameObject next;
            public TMP_Text nextName;
            [Tooltip("Yuvanın siyah raptiyesi (fişin ve özgür kartın üst ortası): yuvada bölge varsa görünür.")]
            public GameObject emptyPin;
        }

        [SerializeField] TMP_Text count;
        [Tooltip("Üzerine gelince açıklama (tıklanmaz); satırı pano yazar.")]
        [SerializeField] DeskTarget target;
        [SerializeField] Slot[] slots = Array.Empty<Slot>();
        [Tooltip("Yeni kartın üstten düşüşü (S1 notu › hareket: 0,35 s).")]
        [SerializeField, Min(0.01f)] float dropSeconds = 0.35f;
        [SerializeField, Min(0)] float dropHeight = 0.06f;

        Vector3[] rest;
        Quaternion[] restRotation;
        float[] droppedAt, fallAt;
        bool shownOnce;

        static readonly string TargetLine = Corrigible.Core.Loc.N("On iki bölgenin kartı; özgür olanlar damgalı.");

        public int Count => slots.Length;

        void Awake()
        {
            rest = new Vector3[slots.Length];
            restRotation = new Quaternion[slots.Length];
            droppedAt = new float[slots.Length];
            fallAt = new float[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                rest[i] = slots[i].card != null ? slots[i].card.localPosition : Vector3.zero;
                restRotation[i] = slots[i].card != null ? slots[i].card.localRotation : Quaternion.identity;
                droppedAt[i] = -100;
                fallAt[i] = -1;
            }
        }

        /// <param name="regions">Bütün bölgeler, simülasyonun bölge sırasıyla (yuva i = bölge i); yuvadan fazlası gösterilmez, eksik
        /// yuvalar boş kalır.</param>
        /// <param name="animate">Yeni özgürleşen bölgenin kartı üstten düşer (vardiya raporu kapanınca); karşı saldırıda özgürlüğünü
        /// yitiren bölgenin kartı raptiyeden kurtulup panodan aşağı düşer (Revizyon 2 · S5b). İlk gösterim canlandırılmaz.</param>
        public void Show(IReadOnlyList<RegionCardData> regions, bool animate)
        {
            if (rest == null) Awake();
            int n = regions != null ? Mathf.Min(regions.Count, slots.Length) : 0, freedCount = 0;
            for (int i = 0; i < n; i++) if (regions[i].Freed) freedCount++;
            if (count != null) count.text = freedCount.ToString("00");
            if (target != null) target.LineOverride = Corrigible.Core.Loc.T(TargetLine);
            bool live = animate && shownOnce && Application.isPlaying;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                bool has = i < n, freed = has && regions[i].Freed;
                if (s.card != null)
                {
                    bool wasFreed = s.card.gameObject.activeSelf && fallAt[i] < 0;
                    if (!freed && wasFreed && live)
                    {
                        // Kart düşer; düşüş bitince kapanır
                        fallAt[i] = Time.unscaledTime;
                    }
                    else if (freed || fallAt[i] < 0)
                    {
                        if (freed && !wasFreed) s.card.localRotation = restRotation[i];
                        if (freed) fallAt[i] = -1;
                        s.card.gameObject.SetActive(freed);
                        if (freed && !wasFreed && live) droppedAt[i] = Time.unscaledTime;
                        if (!freed) { s.card.localPosition = rest[i]; s.card.localRotation = restRotation[i]; }
                    }
                }
                if (freed)
                {
                    if (s.name != null) s.name.text = regions[i].Name;
                    if (s.shift != null) s.shift.text = Corrigible.Core.Loc.F("V.{0:000}", regions[i].Shift);
                }
                if (has && s.stripName != null) s.stripName.text = regions[i].Name;
                if (s.strip != null) s.strip.SetActive(has && !freed);
                if (s.emptyPin != null) s.emptyPin.SetActive(has);
                if (s.next != null) s.next.SetActive(false);
            }
            shownOnce = true;
        }

        void Update()
        {
            if (rest == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                var card = slots[i].card;
                if (card == null || !card.gameObject.activeSelf) continue;
                if (fallAt[i] >= 0)
                {
                    // Düşüş: önce raptiye etrafında döner, sonra yerçekimiyle aşağı (0,6 s)
                    float f = (Time.unscaledTime - fallAt[i]) / 0.6f;
                    card.localRotation = restRotation[i] * Quaternion.Euler(0, 0, Mathf.Min(1, f * 3) * 24);
                    card.localPosition = rest[i] + Vector3.down * (0.5f * f * f);
                    if (f >= 1)
                    {
                        fallAt[i] = -1;
                        card.localPosition = rest[i];
                        card.localRotation = restRotation[i];
                        card.gameObject.SetActive(false);
                    }
                    continue;
                }
                float t = (Time.unscaledTime - droppedAt[i]) / dropSeconds;
                if (t >= 1)
                {
                    if (card.localPosition != rest[i]) card.localPosition = rest[i];
                    continue;
                }
                // Düşüş: yerçekimi gibi hızlanır, raptiyeye oturur
                card.localPosition = rest[i] + Vector3.up * (dropHeight * (1 - t * t));
            }
        }
    }
}
