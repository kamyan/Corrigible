using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 5 (Ek5-D2a): tahta etiketlerinin çelik görünüşü (PROMPT_rev6_ek5.md §3.6; tasarımın <c>sr7.js</c> tag / orderBox / label / dmg ve
    /// rehber sekmesi çizimi, <c>th_celik.js</c> U.tag). Değerler raid_tokens <c>labels.ek5</c>'ten; tek seferlik betik
    /// <see cref="RaidScreenLabel"/> prefab'ına yazar, test token'la alan alan karşılaştırır. Dokuları aynı token'lardan
    /// <c>Tools/ek5/etiket_doku.py</c> üretir (2 ×). Ölçüler 1080p referans px (etiket katmanı 1920 × 1080 ölçekli), renk ve alfalar tasarımın
    /// tuvalindeki değerler. <see cref="steel"/> kapalıysa (ya da dokular eksikse) etiket eski kâğıt görünüşündedir.
    /// </summary>
    [Serializable]
    public sealed class RaidLabelStyle
    {
        [Tooltip("Çelik etiket açık (dokular ve yazı tipi atanmışsa).")]
        public bool steel;
        [Tooltip("IBM Plex Mono 600 (labels.ek5.font).")]
        public TMP_FontAsset font;
        [Tooltip("Koyu kutudaki açık yazının ince malzemesi (Ek5-E2b): temanın bu font için verdiği (RaidTheme.steelText). Boşsa fontun kendi malzemesi; rehber sekmesinin koyu yazısı hep onda.")]
        public Material lightText;

        [Header("Dokular (Art/Rev6/Ek5/Baskin/UI; beyaz + alfa, renk aşağıdan)")]
        [Tooltip("Yuvarlak köşeli dolgu (r 4; dilimli).")] public Sprite fill;
        [Tooltip("Kenar 1,5 px (yolu 0,75 içeride; kenar payı edgeMargin).")] public Sprite edge;
        [Tooltip("Seçili kenar 2,4 px (aynı yol).")] public Sprite edgeSelected;
        [Tooltip("Etiketin gölgesi (bulanıklık 8, kenar payı shadowMargin).")] public Sprite shadow;
        [Tooltip("2 px kare çerçeve (boş can karesi; dilimli).")] public Sprite frame;
        [Tooltip("Uzmanın kaybettiği ilk can karesi: çerçeve + %35 iç.")] public Sprite wound;
        [Tooltip("Sıra kutusunun 2,2 px çerçevesi (kenar payı edgeMargin).")] public Sprite orderFrame;
        [Tooltip("Keskin köşeli kutunun gölgesi (bulanıklık 8, ofsetsiz; sıra kutusu ve rehber sekmesi; dilimli).")] public Sprite orderShadow;
        [Tooltip("Sırası gelen kutunun kırmızı parıltısı (32 × 32, bulanıklık 18).")] public Sprite orderGlow;
        [Tooltip("Hasar kutusu (50 × 34): parıltı ve 2,4 px kenar.")] public Sprite damageGlow, damageEdge;
        [Tooltip("Yer etiketi simgeleri: uyarı (renkli), sandık, röle, sivil sunucu; yük çantası; zırh kalkanı (beyaz, renk verilir).")]
        public Sprite warn, crate, relay, civil, brief, shield;
        [Tooltip("Ek5-G6: kural etiketinin ▲'i (rules.label.iconPx 16, iconHalfPx 7; beyaz, rengi şeridin ui'si).")] public Sprite rule;
        [Tooltip("Ek5-G6: kural hasarı kutusunun parıltısı (rules.damage: boy 32, bulanıklık 12; yatay dilimli), açık, orta (Ek5-G7, Ek5-S152 (a)) ve çok koyu zeminin üssüyle pişmiş.")]
        public Sprite ruleGlowLight, ruleGlowMid, ruleGlowDark;

        [Header("Renk (labels.ek5)")]
        public Color fillColor = new Color32(0x1F, 0x23, 0x26, 0xFF);
        public Color edgeColor = new Color32(0x5B, 0x64, 0x69, 0xFF);
        public Color selectedColor = new Color32(0xF5, 0xD6, 0x46, 0xFF);
        public Color shadowColor = new Color(0, 0, 0, 0.5f);
        public Color ink = new Color32(0xE9, 0xED, 0xEB, 0xFF);
        public Color ink2 = new Color32(0xAE, 0xB8, 0xBC, 0xFF);
        public Color mute = new Color32(0x8A, 0x95, 0x9A, 0xFF);
        public Color ok = new Color32(0x3D, 0xD6, 0x8C, 0xFF);
        public Color ai = new Color32(0xEF, 0x4B, 0x3C, 0xFF);
        public Color obj = new Color32(0xF0, 0xA8, 0x30, 0xFF);
        [Tooltip("Sivil sunucu (yazı, kenar ve simge).")] public Color civ = new Color32(0x5A, 0xA2, 0xF0, 0xFF);
        [Tooltip("Kopya dolabı: yazı ve kenar.")] public Color copyInk = new Color32(0xE3, 0xAE, 0x74, 0xFF);
        public Color copyEdge = new Color32(0xB5, 0x65, 0x1D, 0xFF);
        public Color orderGlowColor = new Color(0.937f, 0.294f, 0.235f, 0.75f);
        public Color damageGlowColor = new Color(0.937f, 0.294f, 0.235f, 0.6f);
        [Tooltip("Rehber sekmesi.")] public Color guideColor = new Color32(0xF5, 0xD6, 0x46, 0xFF);
        public Color guideInk = new Color32(0x14, 0x18, 0x1A, 0xFF);

        [Header("Doğrusal karışım (a' = 1 − (1 − a)^k; tasarımın tuvali sRGB'de karıştırır, arayüz doğrusal uzayda)")]
        public float shadowLinearK = 2.2f;
        public float doneLinearK = 1.8f;
        [Tooltip("Kırmızı parıltı: sırası gelen kutu (açık plakanın üstünde) ve hasar kutusu (koyu parçaların üstünde açılır; daha küçük üs).")]
        public float glowLinearK = 1, damageGlowLinearK = 0.75f;

        [Header("Parça etiketi (labels.ek5.unit; SonSalter_BaskinYenileme veri/hud_olculer.json › etiket)")]
        [Tooltip("IBM Plex Mono 700: sıra rakamı ve hasar damgası.")] public TMP_FontAsset boldFont;
        [Tooltip("Damganın açık yazısının ince malzemesi (RaidTheme.steelText); koyu rakam fontun kendisiyle.")] public Material boldLightText;
        [Tooltip("Düz yüzey (alfası doğrusal karışımda).")] public Color unitFill = new Color(0x14 / 255f, 0x1A / 255f, 0x1C / 255f, 0.985f);
        public Color teamColor = new Color32(0x87, 0xE7, 0xAB, 0xFF), machineColor = new Color32(0xFF, 0x5C, 0x4A, 0xFF);
        [Tooltip("Boş can karesi (yüzeyin üstünde karışmış hâli) ve zırh kalkanı.")] public Color unitEmpty = new Color32(0x4E, 0x50, 0x4F, 0xFF), unitShield = new Color32(0xD7, 0xDE, 0xDF, 0xFF);
        [Tooltip("Boy; can karesi, arası, boş karenin kenarı; soldan ve sağdan pay; ekibin sol çizgisi.")]
        public float unitHeight = 44, unitPip = 18, unitPipGap = 5, unitPipStroke = 2.5f, unitPad = 10, unitTail = 8, unitLine = 5;
        [Tooltip("Zırh kalkanı ile yük çantası: boyu ve ayrılan yer.")] public Vector2 unitArmor = new Vector2(17, 22);
        public float unitArmorWidth = 25, unitLoadPixels = 22, unitLoadWidth = 30;

        [Header("Etiket (tag; px)")]
        public float height = 32, edgeMargin = 1, shadowMargin = 16, shadowOffsetY = 2;
        [Tooltip("Harfin puntosu, tabanı ve ortası; harf ya da simge için ayrılan yer; simgenin ortası ve dokusunun boyu.")]
        public float leadPixels = 17, leadBaseline = 6, leadCenter = 8, leadWidth = 24, iconCenter = 9, iconPixels = 26;
        [Tooltip("Genişlik = inset + harf + can × (pip + pipGap) + zırh + yük + tail; içerik padLeft'ten başlar.")]
        public float inset = 14, padLeft = 11, tail = 6;
        public float pip = 14, pipGap = 4, pipAfter = 4;
        [Tooltip("Zırh kalkanı: ayrılan yer, boyu ve ortasının kutunun ortasından aşağı kayması.")]
        public float armorWidth = 20;
        public Vector2 armor = new Vector2(13, 17);
        public float armorDrop = 1.5f;
        [Tooltip("Yük çantası: ayrılan yer, ortası ve dokusunun boyu.")]
        public float loadWidth = 24, loadCenter = 9, loadPixels = 18;
        [Tooltip("Harf yerine yazı taşıyan etikette (aygıtın ve tutsağın kalan turu, CIVATALI; tasarımda yok) yazıyla pipler arası.")]
        public float nameGap = 8;

        [Header("Yer ve bina etiketi (label; px)")]
        public float placePixels = 16;
        public float letterSpacing = 1, placeBaseline = 6, placePad = 12, placeIcon = 28, placeIconCenter = 22, placePip = 12, placePipStep = 16, placePipLead = 8;

        [Header("Sıra kutusu (orderBox; px)")]
        public float orderBox = 44;
        [Tooltip("Kırmızı kutunun rakamı.")] public Color orderInk = new Color32(0x1A, 0x07, 0x05, 0xFF);
        public float orderPixels = 25, orderBaseline = 9, orderShadowMargin = 16, orderGlowMargin = 36;
        [Tooltip("Oynamış kutunun rakamındaki çizgi (uçları yuvarlak: iki yanda yarım kalınlık taşar).")]
        public Vector2 strike = new Vector2(-10, 10);
        public float strikeY = 1, strikeWidth = 2;
        [Range(0, 1)] public float doneBoxAlpha = 0.55f, doneTextAlpha = 0.75f;
        [Tooltip("Kutunun ortası bağlantı noktasının bu kadar üstünde (etiketsiz kutu).")] public float orderLift = 24;
        [Tooltip("Kutunun ortası etiketin sol kenarının bu kadar solunda (etikete yapışık kutu; ikisi birlikte ortalanır).")] public float orderSide = 22;
        [Tooltip("İki etiket arası boşluk: durum yazısı (UYANDI / GELDİ) kutunun solunda, aynı karenin yazıları üst üste (tasarımda yok).")] public float labelGap = 5;

        [Header("Hasar damgası (labels.ek5.damage; px, sn)")]
        public Vector2 damageBox = new Vector2(78, 56);
        [Tooltip("Kutunun ortası çapadan sağa ve yukarı.")] public Vector2 damageOffset = new Vector2(0, 27);
        public Color damageFill = new Color32(0xD8, 0x30, 0x1F, 0xFF), damageInk = Color.white, damageFrame = new Color32(0xFC, 0xE1, 0xD6, 0xFF);
        public float damagePixels = 40, damageBaseline = 15, damageFramePixels = 3;
        [Tooltip("Ömrü, tepe boyuna varışı, oturması ve sönmesi (sn); giriş ve tepe boyu; ömrü boyunca yükselişi (px).")]
        public float damageSeconds = 1.05f, damagePopSeconds = .09f, damageSettleSeconds = .2f, damageFadeSeconds = .25f, damageStart = .4f, damagePeak = 1.28f, damageRise = 26;
        [Tooltip("Kural hasarının parıltısının kenar payı.")] public float damageGlowMargin = 28;

        [Header("Rehber sekmesi (px)")]
        public float guideHeight = 32;
        public float guidePad = 12, guidePixels = 16, guideSpacing = 1.5f, guideBaseline = 6;
        [Tooltip("Sekmenin sol kenarı çapadan sağa, ortası yukarı.")] public Vector2 guideOffset = new Vector2(6, 20);

        /// <summary>Çelik görünüş kullanılabilir mi (açık ve temel dokular ile yazı tipi atanmış).</summary>
        public bool Ready => steel && font != null && fill != null && edge != null && shadow != null && frame != null && orderFrame != null;

        /// <summary>TMP harf aralığı (em/100) verilen puntoda <paramref name="spacing"/> px.</summary>
        public static float Em(float spacing, float pixels) => pixels > 0 ? 100f * spacing / pixels : 0;

        /// <summary>Tasarımın alfasının doğrusal karışımdaki karşılığı: a' = 1 − (1 − a)^k (dokuların kenar profili aynı üsle pişirilir).</summary>
        public static Color Linear(Color c, float k) => new Color(c.r, c.g, c.b, 1 - Mathf.Pow(1 - Mathf.Clamp01(c.a), k));
    }
}
