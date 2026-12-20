using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek5-H3a · Ek 5'in kit sayfaları (AK1; H3b AK2 ve TK, H3c EK): tasarımın <c>sa8.js?r=AK1</c>'i, yer kartlarıyla aynı kamera, ışık,
    /// pafta ve son işlemle (<c>aboard8.js</c> buildScene; <c>sahne/AK1.json</c>). Sayfa Editor'de, HideAndDontSave kökte (31. katman, sahneye
    /// yazılmaz) kurulur: Baskin'in kamerası ve ışıkları (değerler <c>raid_tokens.json › kitPages.ek5</c>, baskının <c>camera.*</c>,
    /// <c>light.*</c>, <c>post.*</c>'unun kopyası), Baskin'in paftası (<c>pafta_bos</c> + <see cref="RaidSteelBoard"/>, <c>board.*</c>) ve
    /// masası (<c>table.*</c>). Her parça kendi tesisinin kitiyle (nesne başına kit; oyunun tahtası odada tek kit kullanır, kanca yalnız burada):
    /// duvar karoları <see cref="RaidTileSkin"/>, kanal <see cref="RaidChannelMesh"/>, gedik molozu <see cref="RaidPieceLibrary.BreachRubble"/>,
    /// kapı <see cref="RaidRoomKit.entryDoor"/> (<see cref="RaidBoard3D.DoorPose"/>). Şart nesneleri, işaretleri ve zemin örtüleri oyunun
    /// üreteçleriyle (<see cref="RaidRuleMesh"/>, <see cref="RaidRuleMarkTexture"/>, <see cref="RaidFloorOverlays"/>). Rev6Son kamerada
    /// (<c>post.rev6SonPose</c>), etiketler ve başlık şeridi sonra 2B olarak: kutu dikdörtgenleri tokendan (tasarımın <c>sekiller2B</c>'si),
    /// yazılar sabit Editor metni (oyuncuya görünmez, <c>Loc</c> yok; Ek4-V158). Sayfanın içeriği (hangi kare, hangi kit) tasarımın durum
    /// dosyasının kopyası (<see cref="Ak1"/>, <see cref="Ak2"/>, <see cref="Tk"/>, <see cref="Ek"/>; <c>Rev6Ek4RaidScenes</c>'in yer kartları gibi kodda).
    /// Ek5-H3b: AK2 ve TK; kural nesneleri (robot kol, hurda, kalas), ikmal kasası, konteyner, TESSEL'in elektrikli kanalı, kartın zemin örtüsü
    /// ve şart etiketi (sa8.js kind 'rule').
    /// Ek5-H3c: EK (EDDY terminali; <see cref="Ek"/>): yürüyen yol (<see cref="RaidRuleMesh.Walkway"/>) ve w × 1 bant işaretleri (durmuş bant
    /// <c>beltStop</c>), tasarımın duvar3'ü (kartın modeli, <see cref="Rev6Ek4RaidScenes.Wall3SeaPath"/>), kitin sivil sunucusu ve kopya kabini
    /// (<see cref="RaidRoomKit.civilianModel"/>, <see cref="RaidRoomKit.spawnerModel"/>), doğum karesinin halkası (<see cref="RaidDesignMarkLayer"/>,
    /// Ek5-S167 a) ve sivil etiketi (sa8.js kind 'civ').
    /// </summary>
    public static class Rev6Ek5KitPages
    {
        /// <summary>Token bloğu.</summary>
        public const string Prefix = "kitPages.ek5.";

        /// <summary>Bu kurucunun çizdiği kartlar (Ek 5 paketinin kit sayfaları; <see cref="Rev6CardMap"/> bunları buraya yönlendirir).</summary>
        public static readonly string[] Cards = { "AK1", "AK2", "TK", "EK" };

        public static bool Has(string card) => PageOf(card) != null;

        public static Page PageOf(string card) => card switch { "AK1" => Ak1(), "AK2" => Ak2(), "TK" => Tk(), "EK" => Ek(), _ => null };

        // ------------------------------------------------------------------ sayfanın içeriği

        /// <summary>
        /// Sayfadaki parçanın türü. Ek5-H3b: <see cref="Part.Object"/> Core nesnesi (robot kol "kol", hurda, kalas;
        /// <see cref="RaidBoard3D.ObjectPrefab"/>), <see cref="Part.Crate"/> ikmal kasası (<see cref="RaidPieceLibrary.lootCrate"/>),
        /// <see cref="Part.Container"/> yerdeki konteyner (<see cref="RaidRuleParts.container"/>), <see cref="Part.LiveChannel"/> TESSEL'in
        /// elektrikli kanalı (<c>assets.liveChannelPrefab</c>), <see cref="Part.Floor"/> kartın zemin örtüsü (<see cref="RaidFloorOverlays.Card"/>).
        /// Ek5-H3c: <see cref="Part.Belt"/> yürüyen yol (<see cref="RaidRuleMesh.Walkway"/>, <see cref="RaidRuleParts.belt"/>), <see cref="Part.Ring"/>
        /// doğum karesinin halkası (<c>assets.ringMaterial</c>).
        /// </summary>
        public enum Part { Wall, Channel, Rubble, Door, Nozzle, Cloud, Mark, Machine, Brink, Object, Crate, Container, LiveChannel, Floor, Belt, Ring }

        /// <summary>Bir parça: tür, tesisin kiti (kitsiz parça boş), Core karesi (x sütun, y = 8 − satır), uzunluk ya da kapı kareleri.</summary>
        public sealed class Item
        {
            public Part Kind;
            public string Kit;
            public int X, Y, Len = 1;
            /// <summary>Kapının geçit kareleri (<see cref="RaidBoard3D.DoorPose"/>).</summary>
            public (int x, int y)[] Gate;
            /// <summary>Makinenin ve nesnenin Core türü, işaretin hâli.</summary>
            public string Type;
            /// <summary>İşaretin simgesi, memenin harfi.</summary>
            public string Icon;
            /// <summary>Unity Y derecesi (nesne ve kasada toplam yön: prefab'ın gövde yaw'ı düşülür, kartın nesneleri gibi).</summary>
            public float Yaw;
            /// <summary>Bulutun tohumu (rtex.js rng).</summary>
            public uint Seed;
            /// <summary>Ek5-H3b: tasarımın duvar2'si: kitin ayrık bloğu, komşusuna bağlanmaz (<c>Rev6Ek4RaidScenes.CardTiles</c> gibi; düz duvar ayrık olmaz).</summary>
            public bool Isolated;
            /// <summary>Ek5-H3b: robot kolun uzandığı kare (tasarımın <c>dir</c>'i; <see cref="RaidPiece.AimAt"/>).</summary>
            public (int x, int y)? Aim;
            /// <summary>Ek5-H3b: zemin örtüsünün görseli (<c>assets.floorImages</c> + ad + .png), alanı (tasarımın x, z, w, d'si) ve opaklığı.</summary>
            public string Image;
            public Rect Area;
            public float Opacity = 1;
            /// <summary>Ek5-H3c: bandın ve bant işaretinin akışı (1 doğu, −1 batı; tasarımın <c>flow</c> / <c>dir</c>'i). Uzunluk <see cref="Len"/>.</summary>
            public int Flow = 1;
            /// <summary>Ek5-H3c: tasarımın duvar3'ü: kitte yuvası yok, kartın modeli (<see cref="Rev6Ek4RaidScenes.Wall3SeaPath"/>, yaw 0); karo
            /// ayrık giydirilir, gövdesi ve köprüleri gizli (<see cref="RaidBoard3D.SetCardModels"/> gibi).</summary>
            public bool Wall3;
            public override string ToString() => Kind + (Kit != null ? " " + Kit : "") + " " + X + "," + Y + (Len > 1 ? " ×" + Len : "") + (Type != null ? " " + Type : "");
        }

        /// <summary>Etiketin türü (sa8.js label() kind): düz, makine (C.ai çizgi ve yazı), şart (şeridin renkleri ve ▲), sivil (Ek5-H3c; C.civ
        /// çizgi ve yazı).</summary>
        public enum LabelKind { Plain, Ai, Rule, Civ }

        /// <summary>Etiket: sabit Editor yazısı; <see cref="Ai"/> makine etiketi (C.ai çizgi ve yazı), <see cref="Rule"/> şart etiketi
        /// (Ek5-H3b; sayfanın şartının şerit renkleri, <c>ruleLabel</c>).</summary>
        public readonly struct Label
        {
            public readonly string Text;
            public readonly LabelKind Kind;
            public bool Ai => Kind == LabelKind.Ai;
            public bool Rule => Kind == LabelKind.Rule;
            public bool Civ => Kind == LabelKind.Civ;
            public Label(string text, bool ai = false) : this(text, ai ? LabelKind.Ai : LabelKind.Plain) { }
            public Label(string text, LabelKind kind) { Text = text; Kind = kind; }
        }

        /// <summary>Kit sayfası: kart, başlık, odanın şart anahtarı (işaret stili), parçalar ve etiketler (tokenların kutu sırasıyla).</summary>
        public sealed class Page
        {
            public string Card, Title, Rule;
            public readonly List<Item> Items = new List<Item>();
            public readonly List<Label> Labels = new List<Label>();
            public IEnumerable<Item> Of(Part kind) => Items.Where(i => i.Kind == kind);
        }

        /// <summary>Tasarımın kare adı (A–H, 1–8) → Core karesi: x sütun, y = 8 − satır (astates8.js S()).</summary>
        public static (int x, int y) Square(string name) => ("ABCDEFGH".IndexOf(name[0]), 8 - (name[1] - '0'));

        /// <summary>
        /// Gedik molozunun tasarımdaki yönü: durum dosyasında <c>o.r</c> yok (three 0); kitlerin GLB molozu (sarısız varyant) Unity'de 180°
        /// döndürülünce tasarımın görünüşü (Ek5-G5 §3.2, <c>moloz_kart.cs</c> "tasarim"). Oyunun tahtası kendi yönünü <see cref="RaidPieceLibrary.BreachRubbleYaw"/>'dan alır.
        /// </summary>
        public const float DesignRubbleYaw = 180f;

        static Item At(Part kind, string kit, string square, Action<Item> more = null)
        {
            var (x, y) = Square(square);
            var item = new Item { Kind = kind, Kit = kit, X = x, Y = y };
            more?.Invoke(item);
            return item;
        }

        /// <summary>
        /// AK1 · KİT · VERITY / WAYPOINT (astates8.js :226–231). Kuzey yarı VERITY (weu): B7–C7 veri bloğu ve köprüsü, E7 ayrık çelik kasa,
        /// D6 gedik, B5 iki karelik kanal, kuzey kenarında kapı (D8/E8); G7 CO₂ memesi (A), G6 bulut (tohum 9). Güney yarı WAYPOINT (na):
        /// B3–C3 streçli palet ve film köprü, E3 ayrık kafes palet, F2 gedik, B1 üç karelik kılavuz ray, doğu kenarında vagon kapısı (H3).
        /// Zırhlı dron G8 (r 0,8π), tampon G3 (r 0,75π); güney kenarında E1–H1 açık kenar; G7 ve G6 kalıcı işaret (şerit C).
        /// </summary>
        public static Page Ak1()
        {
            var p = new Page { Card = "AK1", Title = "AK1 · KİT · VERITY / WAYPOINT", Rule = "bulut" };
            const string V = "weu", N = "na";
            p.Items.Add(At(Part.Wall, V, "B7"));
            p.Items.Add(At(Part.Wall, V, "C7"));
            p.Items.Add(At(Part.Wall, V, "E7", i => i.Isolated = true));
            p.Items.Add(At(Part.Rubble, V, "D6"));
            p.Items.Add(At(Part.Channel, V, "B5", i => i.Len = 2));
            p.Items.Add(At(Part.Door, V, "D8", i => i.Gate = new[] { Square("D8"), Square("E8") }));
            p.Items.Add(At(Part.Nozzle, null, "G7", i => i.Icon = "A"));
            p.Items.Add(At(Part.Cloud, null, "G6", i => i.Seed = 9));
            p.Items.Add(At(Part.Wall, N, "B3"));
            p.Items.Add(At(Part.Wall, N, "C3"));
            p.Items.Add(At(Part.Wall, N, "E3", i => i.Isolated = true));
            p.Items.Add(At(Part.Rubble, N, "F2"));
            p.Items.Add(At(Part.Channel, N, "B1", i => i.Len = 3));
            p.Items.Add(At(Part.Door, N, "H3", i => i.Gate = new[] { Square("H3") }));
            p.Items.Add(At(Part.Machine, null, "G8", i => { i.Type = "zdron"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI * 0.8f); }));
            p.Items.Add(At(Part.Machine, null, "G3", i => { i.Type = "tampon"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI * 0.75f); }));
            p.Items.Add(At(Part.Brink, null, "E1", i => i.Len = 4));
            p.Items.Add(At(Part.Mark, null, "G7", i => { i.Type = "perm"; i.Icon = "A"; }));
            p.Items.Add(At(Part.Mark, null, "G6", i => { i.Type = "perm"; i.Icon = "cloud"; }));
            foreach (var (text, ai) in new[]
            {
                ("VERITY · VERİ BLOĞU", false), ("KÖPRÜ", false), ("AYRIK · ÇELİK KASA", false), ("GEDİK", false), ("CO₂ MEMESİ", false),
                ("BULUT", false), ("KANAL", false), ("GİRİŞ · KROM KAFES", false), ("ZIRHLI DRON", true), ("WAYPOINT · STREÇLİ PALET", false),
                ("FİLM KÖPRÜ", false), ("AYRIK · KAFES PALET", false), ("GEDİK", false), ("KANAL · KILAVUZ RAY", false), ("GİRİŞ · VAGON KAPISI", false),
                ("TAMPON", true), ("AÇIK KENAR", false),
            })
                p.Labels.Add(new Label(text, ai));
            return p;
        }

        /// <summary>
        /// AK2 · KİT · HALCYON / PARAGON (astates8.js :233–238; şerit B, ısı: şartın anahtarı <c>kaynak</c>). Kuzey yarı HALCYON (oc): B7 kızak ve
        /// kasa, C7 ayrık kablo makarası (duvar2, B7'ye bağlanmaz), E6 gedik, B5 üç karelik ızgara kanal, kuzey kenarında lombozlu kapı (D8/E8).
        /// Güney yarı PARAGON (cn): B3 parça kafesi, C3 ayrık ham kaporta, F1 gedik, B1 üç karelik kablo zinciri, doğu kenarında sarmal kapı (H3).
        /// Robot kol E3 (dir 0: doğuya, F3'e uzanır), hurda G2; çapa robotu G7 (r −π/2 − 0,4), montajcı H4 (r 1,2π). Zemin: sarı-siyah hat
        /// (hazard x 0, z 4,45, w 8, d 0,1; op 0,9; Yerler/AK2_zemin_01). İşaretler F3 event (kıvılcım), E2 next.
        /// </summary>
        public static Page Ak2()
        {
            var p = new Page { Card = "AK2", Title = "AK2 · KİT · HALCYON / PARAGON", Rule = "kaynak" };
            const string H = "oc", P = "cn";
            p.Items.Add(At(Part.Wall, H, "B7"));
            p.Items.Add(At(Part.Wall, H, "C7", i => i.Isolated = true));
            p.Items.Add(At(Part.Rubble, H, "E6"));
            p.Items.Add(At(Part.Channel, H, "B5", i => i.Len = 3));
            p.Items.Add(At(Part.Door, H, "D8", i => i.Gate = new[] { Square("D8"), Square("E8") }));
            p.Items.Add(At(Part.Wall, P, "B3"));
            p.Items.Add(At(Part.Wall, P, "C3", i => i.Isolated = true));
            p.Items.Add(At(Part.Rubble, P, "F1"));
            p.Items.Add(At(Part.Channel, P, "B1", i => i.Len = 3));
            p.Items.Add(At(Part.Door, P, "H3", i => i.Gate = new[] { Square("H3") }));
            p.Items.Add(At(Part.Object, null, "E3", i => { i.Type = "kol"; i.Aim = Square("F3"); }));
            p.Items.Add(At(Part.Object, null, "G2", i => i.Type = "hurda"));
            p.Items.Add(At(Part.Machine, null, "G7", i => { i.Type = "capa"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(-Mathf.PI / 2 - 0.4f); }));
            p.Items.Add(At(Part.Machine, null, "H4", i => { i.Type = "montaj"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI * 1.2f); }));
            p.Items.Add(At(Part.Floor, null, "A4", i => { i.Image = "AK2_zemin_01"; i.Area = new Rect(0f, 4.45f, 8f, 0.1f); i.Opacity = 0.9f; }));
            p.Items.Add(At(Part.Mark, null, "F3", i => { i.Type = "event"; i.Icon = "strike"; }));
            p.Items.Add(At(Part.Mark, null, "E2", i => i.Type = "next"));
            foreach (var (text, ai) in new[]
            {
                ("HALCYON · KIZAK VE KASA", false), ("AYRIK · KABLO MAKARASI", false), ("GEDİK", false), ("KANAL · IZGARA, ALTI DENİZ", false),
                ("GİRİŞ · LOMBOZLU KAPI", false), ("ÇAPA ROBOTU", true), ("PARAGON · PARÇA KAFESİ", false), ("AYRIK · HAM KAPORTA", false),
                ("GEDİK", false), ("KANAL · KABLO ZİNCİRİ", false), ("GİRİŞ · SARMAL KAPI", false), ("ROBOT KOL", false), ("HURDA", false),
                ("MONTAJCI", true), ("SARI-SİYAH HAT", false),
            })
                p.Labels.Add(new Label(text, ai));
            return p;
        }

        /// <summary>
        /// TK · KİT · TESSEL (astates8.js :239–242; şerit A, hareket: şartın anahtarı <c>vinc</c>). Tek tesis (jk): B7–C7 iki kat konteyner istifi
        /// ve twistlok köprü, E7 ayrık soğutmalı konteyner, D6 gedik, B5 üç karelik vinç rayı, B3 üç karelik elektrikli kanal (bara;
        /// <c>assets.liveChannelPrefab</c>), kuzey kenarında liman kapısı (D8/E8). G7 yerdeki konteyner (cargo x 6,5 z 1,5, hang 0, top 1,3),
        /// G3 ikmal kasası (r π/2), C1 kalas; mühürleyici D1 (r −π/2 − 0,25). İşaretler G5 ve G3 land (kanca).
        /// </summary>
        public static Page Tk()
        {
            var p = new Page { Card = "TK", Title = "TK · KİT · TESSEL", Rule = "vinc" };
            const string T = "jk";
            p.Items.Add(At(Part.Wall, T, "B7"));
            p.Items.Add(At(Part.Wall, T, "C7"));
            p.Items.Add(At(Part.Wall, T, "E7", i => i.Isolated = true));
            p.Items.Add(At(Part.Rubble, T, "D6"));
            p.Items.Add(At(Part.Channel, T, "B5", i => i.Len = 3));
            p.Items.Add(At(Part.LiveChannel, T, "B3", i => i.Len = 3));
            p.Items.Add(At(Part.Door, T, "D8", i => i.Gate = new[] { Square("D8"), Square("E8") }));
            p.Items.Add(At(Part.Container, null, "G7"));
            p.Items.Add(At(Part.Crate, null, "G3", i => { i.Type = "crate"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI / 2); }));
            p.Items.Add(At(Part.Object, null, "C1", i => i.Type = "kalas"));
            p.Items.Add(At(Part.Machine, null, "D1", i => { i.Type = "muhur"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(-Mathf.PI / 2 - 0.25f); }));
            p.Items.Add(At(Part.Mark, null, "G5", i => { i.Type = "land"; i.Icon = "hook"; }));
            p.Items.Add(At(Part.Mark, null, "G3", i => { i.Type = "land"; i.Icon = "hook"; }));
            foreach (var (text, kind) in new[]
            {
                ("İSTİF · İKİ KAT KONTEYNER", LabelKind.Plain), ("TWİSTLOK KÖPRÜ", LabelKind.Plain), ("ÇEŞİT · SOĞUTMALI", LabelKind.Plain),
                ("GEDİK · EZİK SAC", LabelKind.Plain), ("KANAL · VİNÇ RAYI", LabelKind.Plain), ("ELEKTRİKLİ KANAL · BARA", LabelKind.Plain),
                ("GİRİŞ · LİMAN KAPISI", LabelKind.Plain), ("KONTEYNER · GEÇİLMEZ", LabelKind.Plain), ("İNİŞ YERİ · ÇİFT ÇERÇEVE", LabelKind.Rule),
                ("VİNÇ BEKLER", LabelKind.Rule), ("MÜHÜRLEYİCİ", LabelKind.Ai), ("KALAS · KIRILIR", LabelKind.Plain),
            })
                p.Labels.Add(new Label(text, kind));
            return p;
        }

        /// <summary>
        /// Ek5-H3c · EK · KİT · EDDY TERMİNALİ (astates8.js :243–245; şerit A, hareket: şartın anahtarı <c>bant</c>). Tek tesis (sea): B7–C7 bavul
        /// arabası ve streç köprü, D7 ayrık brandalı araba (duvar2), F7 kafes (duvar3, kartın modeli), G7 sivil sunucu (civilT; kitin
        /// <see cref="RaidRoomKit.civilianModel"/>'i), F2 üç karelik kablo demeti kanalı, F5 gedik, G5 kopya kabini (copyT, r 0; kitin
        /// <see cref="RaidRoomKit.spawnerModel"/>'i, Ek5-S162 a), kuzey kenarında kayar cam kapı (D8/E8). Yürüyen yollar x boyunca (zdir yok):
        /// B4–E4 doğuya, B3–D3 batıya, B2–D2 doğuya ve durmuş (savunma); işaretleri belt / belt / beltStop (w × 1, y 0,0058). Doğum karesi G4'te
        /// tasarımın halkası (hl.rings, Ek5-S167 a). Makine ve ekip yok.
        /// </summary>
        public static Page Ek()
        {
            var p = new Page { Card = "EK", Title = "EK · KİT · EDDY TERMİNALİ", Rule = "bant" };
            const string E = "sea";
            p.Items.Add(At(Part.Wall, E, "B7"));
            p.Items.Add(At(Part.Wall, E, "C7"));
            p.Items.Add(At(Part.Wall, E, "D7", i => i.Isolated = true));
            p.Items.Add(At(Part.Wall, E, "F7", i => i.Wall3 = true));
            p.Items.Add(At(Part.Object, E, "G7", i => i.Type = "civ"));
            p.Items.Add(At(Part.Channel, E, "F2", i => i.Len = 3));
            p.Items.Add(At(Part.Rubble, E, "F5"));
            p.Items.Add(At(Part.Object, E, "G5", i => { i.Type = "spawner"; i.Yaw = Rev6Ek4RaidScenes.ThreeYaw(0); }));
            foreach (var (sq, len, flow, mark) in new[] { ("B4", 4, 1, "belt"), ("B3", 3, -1, "belt"), ("B2", 3, 1, "beltStop") })
            {
                p.Items.Add(At(Part.Belt, null, sq, i => { i.Len = len; i.Flow = flow; }));
                p.Items.Add(At(Part.Mark, null, sq, i => { i.Type = mark; i.Len = len; i.Flow = flow; }));
            }
            p.Items.Add(At(Part.Door, E, "D8", i => i.Gate = new[] { Square("D8"), Square("E8") }));
            p.Items.Add(At(Part.Ring, null, "G4"));
            foreach (var (text, kind) in new[]
            {
                ("DÜZ · BAVUL İSTİFİ", LabelKind.Plain), ("KÖPRÜ", LabelKind.Plain), ("BRANDALI ARABA", LabelKind.Plain), ("AYRIK BLOK · KAFES", LabelKind.Plain),
                ("SİVİL SUNUCU", LabelKind.Civ), ("KANAL · KABLO DEMETİ", LabelKind.Plain), ("GEDİK", LabelKind.Plain), ("KOPYA DOLABI", LabelKind.Plain),
                ("GİRİŞ · KAYAR CAM", LabelKind.Plain), ("BAŞ", LabelKind.Plain), ("GÖVDE", LabelKind.Plain), ("SON", LabelKind.Plain),
                ("BATIYA AKAN", LabelKind.Plain), ("DURMUŞ · SAVUNMA", LabelKind.Plain),
            })
                p.Labels.Add(new Label(text, kind));
            return p;
        }

        // ------------------------------------------------------------------ tokenlar

        /// <summary>Sayfanın tokenları (<c>kitPages.ek5</c>); eksik anahtar hata verir.</summary>
        public sealed class Settings
        {
            public int Width, Height, Layer;
            public Vector3 Euler;
            public float OrthoSize, Distance, Near, Far;
            public Vector2 BoardCenterPx;
            public Color Background;
            public Color KeyColor; public float KeyIntensity; public Vector3 KeyDir; public float KeyShadowStrength, KeyShadowBias, KeyShadowNormalBias;
            public Vector3 TopPosBoard; public Color TopColor; public float TopIntensity, TopOuter, TopInner, TopRange; public string TopCookie;
            public Color AmbientSky, AmbientEquator, AmbientGround; public float GradientEnvK, AmbientIntensity, ReflectionIntensity; public string ReflectionCube;
            /// <summary>Yönlü ortam sondası (<c>light.ambient.probe</c>, doğrusal ışınım ÷ envK; Ek5-I1b). Kip SH iken dolu: çizim boyunca
            /// <c>AmbientMode.Custom</c> ve bu sonda. Boşken ortam üç renkli Gradient'tir.</summary>
            public SphericalHarmonicsL2? AmbientProbe;
            public string Profile, Pose; public int RendererIndex; public float VolumePriority;
            public string TableMaterial, BodyMaterial, RuleMarkMaterial, RuleMarkLetters;
            /// <summary>Ek5-H3b: TESSEL'in elektrikli kanalının prefab'ı ve kartın zemin örtülerinin klasörü (<c>assets.*</c>).</summary>
            public string LiveChannelPrefab, FloorImages;
            /// <summary>Ek5-H3c: doğum karesinin halkasının malzemesi (<c>assets.ringMaterial</c>; Baskin'in <c>designMarks.rings</c>'i).</summary>
            public string RingMaterial;

            /// <summary>Kameranın piksel / birim oranı (boy / 2 · orthoSize).</summary>
            public float PixelsPerUnit => Height / (2f * OrthoSize);
            /// <summary>Doğrusal ortam renkleri ÷ envK (Baskin'in Gradient'i; sahneye <c>.gamma</c> ile yazılır, Ek4-V217).</summary>
            public (Color sky, Color equator, Color ground) AmbientLinear => (AmbientSky / GradientEnvK, AmbientEquator / GradientEnvK, AmbientGround / GradientEnvK);
        }

        /// <summary>Sayfanın kutuları: başlık şeridi ve etiketler (px, [x, y, w, h]; tasarımın sekiller2B'si).</summary>
        public sealed class Boxes
        {
            public Rect Title;
            public readonly List<Rect> Labels = new List<Rect>();
        }

        /// <summary>Tam anahtarlı sayı (bloğun dışındaki baskın tokenları: <c>table.*</c>, <c>rules.marks.*</c>); eksik anahtar hata verir, kodda yedek değer yok.</summary>
        static float NeedAt(RaidTheme t, string key) => t != null && t.TryNumber(key, out var v) ? v : throw new InvalidOperationException("token yok: " + key);
        static float Need(RaidTheme t, string key) => NeedAt(t, Prefix + key);
        static Color NeedColor(RaidTheme t, string key) => t != null && t.TryGet(Prefix + key, out var c) ? c : throw new InvalidOperationException("token yok: " + Prefix + key);
        static string NeedText(RaidTheme t, string key) => t != null && t.TryText(Prefix + key, out var s) && !string.IsNullOrEmpty(s) ? s : throw new InvalidOperationException("token yok: " + Prefix + key);
        static Vector3 Vec(RaidTheme t, string key) => new Vector3(Need(t, key + "[0]"), Need(t, key + "[1]"), Need(t, key + "[2]"));
        static Color Rgb(RaidTheme t, string key) => new Color(Need(t, key + "[0]"), Need(t, key + "[1]"), Need(t, key + "[2]"), 1);

        public static Settings Read(RaidTheme t)
        {
            return new Settings
            {
                Width = Mathf.RoundToInt(Need(t, "canvasPx[0]")), Height = Mathf.RoundToInt(Need(t, "canvasPx[1]")), Layer = Mathf.RoundToInt(Need(t, "layer")),
                Euler = Vec(t, "camera.eulerDeg"), OrthoSize = Need(t, "camera.orthographicSizeAt1080"), Distance = Need(t, "camera.distance"),
                Near = Need(t, "camera.nearFar[0]"), Far = Need(t, "camera.nearFar[1]"),
                BoardCenterPx = new Vector2(Need(t, "camera.boardCenterAt1080[0]"), Need(t, "camera.boardCenterAt1080[1]")),
                Background = NeedColor(t, "camera.background"),
                KeyColor = NeedColor(t, "light.key.color"), KeyIntensity = Need(t, "light.key.intensity"), KeyDir = Vec(t, "light.key.dir"),
                KeyShadowStrength = Need(t, "light.key.shadowStrength"), KeyShadowBias = Need(t, "light.key.shadowBias"), KeyShadowNormalBias = Need(t, "light.key.shadowNormalBias"),
                TopPosBoard = Vec(t, "light.top.posBoard"), TopColor = NeedColor(t, "light.top.color"), TopIntensity = Need(t, "light.top.urpI"),
                TopOuter = Need(t, "light.top.outerDeg"), TopInner = Need(t, "light.top.innerDeg"), TopRange = Need(t, "light.top.rangeM"), TopCookie = NeedText(t, "light.top.cookieUnity"),
                AmbientSky = Rgb(t, "light.ambient.sky"), AmbientEquator = Rgb(t, "light.ambient.equator"), AmbientGround = Rgb(t, "light.ambient.ground"),
                GradientEnvK = Need(t, "light.ambient.gradientEnvK"), AmbientIntensity = Need(t, "light.ambient.intensity"),
                AmbientProbe = Probe(NeedText(t, "light.ambient.mode"), NeedText(t, "light.ambient.probe")),
                ReflectionCube = NeedText(t, "light.ambient.reflectionCube"), ReflectionIntensity = Need(t, "light.ambient.reflectionIntensity"),
                Profile = NeedText(t, "post.profile"), RendererIndex = Mathf.RoundToInt(Need(t, "post.rendererIndex")), VolumePriority = Need(t, "post.volumePriority"),
                Pose = NeedText(t, "post.rev6SonPose"),
                TableMaterial = NeedText(t, "assets.tableMaterial"), BodyMaterial = NeedText(t, "assets.bodyMaterial"),
                RuleMarkMaterial = NeedText(t, "assets.ruleMarkMaterial"), RuleMarkLetters = NeedText(t, "assets.ruleMarkLetters"),
                LiveChannelPrefab = NeedText(t, "assets.liveChannelPrefab"), FloorImages = NeedText(t, "assets.floorImages"),
                RingMaterial = NeedText(t, "assets.ringMaterial"),
            };
        }

        /// <summary><c>light.ambient.mode</c>: "SH" kayıtlı sonda, "Gradient" üç renk; başka kip ya da eksik varlık hata verir.</summary>
        static SphericalHarmonicsL2? Probe(string mode, string path)
        {
            if (mode == "Gradient") return null;
            if (mode != "SH") throw new InvalidOperationException("ortam kipi bilinmiyor: " + mode);
            var sh = AssetDatabase.LoadAssetAtPath<Rev6AmbientSh>(path);
            return sh != null ? sh.Probe : throw new InvalidOperationException("ortam sondası yok: " + path);
        }

        public static Boxes ReadBoxes(RaidTheme t, string card)
        {
            Rect R(string key) => new Rect(Need(t, key + "[0]"), Need(t, key + "[1]"), Need(t, key + "[2]"), Need(t, key + "[3]"));
            var b = new Boxes { Title = R("pages." + card + ".title") };
            for (int i = 0; t.TryNumber(Prefix + "pages." + card + ".labels[" + i + "][0]", out _); i++) b.Labels.Add(R("pages." + card + ".labels[" + i + "]"));
            return b;
        }

        // ------------------------------------------------------------------ kurulum

        /// <summary>Kurulan sayfa: kök (HideAndDontSave, <see cref="Settings.Layer"/>), kamera, ışıklar, hacim, pafta ve parçalar. Dispose kökü ve
        /// çalışma anı ağlarını yok eder.</summary>
        public sealed class Built : IDisposable
        {
            public GameObject Root;
            public Vector3 Origin;
            public Camera Camera;
            public Light Key, Top;
            public Volume Volume;
            public Renderer Table;
            public RaidSteelBoard Steel;
            public readonly List<(Item item, GameObject go)> Parts = new List<(Item, GameObject)>();
            public readonly List<GameObject> MarkPlanes = new List<GameObject>(), Overlays = new List<GameObject>();
            /// <summary>Ek5-H3c: doğum karelerinin halkaları (<see cref="Part.Ring"/>).</summary>
            public readonly List<GameObject> Rings = new List<GameObject>();
            public Settings Settings;

            public GameObject Of(Part kind, string square)
            {
                var (x, y) = Square(square);
                return Parts.FirstOrDefault(p => p.item.Kind == kind && p.item.X == x && p.item.Y == y).go;
            }

            public void Dispose()
            {
                if (Steel != null && Steel.Body != null && Steel.Body.sharedMesh != null) UnityEngine.Object.DestroyImmediate(Steel.Body.sharedMesh);
                if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
                Root = null;
            }
        }

        /// <summary>Kökün yeri: açık sahnenin (oda) nesnelerinden ve yansıma probundan uzak (<see cref="RaidKitPreview"/> gibi).</summary>
        public static readonly Vector3 Origin = new Vector3(0, -500, 0);

        /// <summary>Sayfayı kurar (çizmez). Işıklar ve hacim kökte; sahnenin ışıkları ve ortamı yalnız çizim boyunca (<see cref="Shoot"/>) değişir.</summary>
        public static Built Build(Page page, RaidTheme theme = null, RaidPieceLibrary lib = null)
        {
            theme ??= RaidTheme.Active;
            lib ??= AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath);
            if (lib == null) throw new InvalidOperationException("parça kütüphanesi yok: " + RaidKitPreview.LibraryPath);
            var s = Read(theme);
            var b = new Built { Settings = s, Origin = Origin };
            b.Root = new GameObject("Ek5 kit sayfası " + page.Card) { hideFlags = HideFlags.HideAndDontSave, layer = s.Layer };
            b.Root.transform.position = Origin;
            var root = b.Root.transform;
            try
            {
                Vector3 W(float x, float y) => Origin + RaidBoard3D.W(x, y);
                // Kimliği tutmayan kit varsayılana düşmesin (KitById bilinmeyen kimlikte varsayılan kiti verir)
                RaidRoomKit KitOf(Item i)
                {
                    if (i.Kit == null) return null;
                    var kit = lib.KitById(i.Kit);
                    return kit != null && kit.id == i.Kit ? kit : throw new InvalidOperationException("kit yok: " + i.Kit);
                }

                // Kamera: Baskin'in Raid Camera'sı (dik, Euler, uzaklık; tahtanın merkezi boardCenterAt1080'de)
                var cam = new GameObject("Camera").AddComponent<Camera>();
                cam.transform.SetParent(root, false);
                cam.transform.rotation = Quaternion.Euler(s.Euler);
                float ppu = s.PixelsPerUnit;
                var look = Origin - cam.transform.right * ((s.BoardCenterPx.x - s.Width / 2f) / ppu) - cam.transform.up * ((s.Height / 2f - s.BoardCenterPx.y) / ppu);
                cam.transform.position = look - cam.transform.forward * s.Distance;
                cam.orthographic = true;
                cam.orthographicSize = s.OrthoSize;
                cam.aspect = (float)s.Width / s.Height;
                cam.nearClipPlane = s.Near; cam.farClipPlane = s.Far;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = s.Background;
                cam.allowHDR = true; cam.allowMSAA = true;
                cam.cullingMask = 1 << s.Layer;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderShadows = true;
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
                data.SetRenderer(s.RendererIndex);
                data.volumeLayerMask = 1 << s.Layer;
                data.volumeTrigger = cam.transform;
                b.Camera = cam;

                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(s.Profile) ?? throw new InvalidOperationException("hacim profili yok: " + s.Profile);
                // Hacim VolumeManager'a OnEnable'da nesnesinin katmanıyla kaydolur (katman sonradan değişirse Edit modda ancak bir sonraki
                // Update'te taşınır): nesne baştan sayfanın katmanında
                var volumeObject = new GameObject("Raid volume") { layer = s.Layer, hideFlags = HideFlags.HideAndDontSave };
                volumeObject.transform.SetParent(root, false);
                var volume = volumeObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = s.VolumePriority;
                volume.sharedProfile = profile;
                b.Volume = volume;

                // Işıklar: masa lambası (anahtar, yumuşak gölge, kendi gölge ayarı) ve tepe spotu (çerezli, gölgesiz)
                var key = new GameObject("Desk Lamp").AddComponent<Light>();
                key.transform.SetParent(root, false);
                key.type = LightType.Directional;
                key.color = s.KeyColor; key.intensity = s.KeyIntensity;
                key.transform.rotation = Quaternion.LookRotation(s.KeyDir.normalized);
                key.shadows = LightShadows.Soft;
                key.shadowStrength = s.KeyShadowStrength; key.shadowBias = s.KeyShadowBias; key.shadowNormalBias = s.KeyShadowNormalBias;
                key.cullingMask = 1 << s.Layer;
                var keyData = key.GetUniversalAdditionalLightData();
                if (keyData != null) keyData.usePipelineSettings = false;
                b.Key = key;
                var top = new GameObject("Top Spot").AddComponent<Light>();
                top.transform.SetParent(root, false);
                top.type = LightType.Spot;
                top.transform.SetPositionAndRotation(Origin + s.TopPosBoard, Quaternion.Euler(90, 0, 0));
                top.color = s.TopColor; top.intensity = s.TopIntensity; top.range = s.TopRange;
                top.spotAngle = s.TopOuter; top.innerSpotAngle = s.TopInner;
                top.cookie = AssetDatabase.LoadAssetAtPath<Texture>(s.TopCookie) ?? throw new InvalidOperationException("çerez yok: " + s.TopCookie);
                top.shadows = LightShadows.None;
                top.cullingMask = 1 << s.Layer;
                b.Top = top;

                // Masa: tahta dünyasında table.centerBoard, planeM × planeM, gölge düşürmez
                var table = GameObject.CreatePrimitive(PrimitiveType.Plane);
                UnityEngine.Object.DestroyImmediate(table.GetComponent<Collider>());
                table.name = "SteelTable";
                table.transform.SetParent(root, false);
                table.transform.position = Origin + new Vector3(NeedAt(theme, "table.centerBoard[0]"), NeedAt(theme, "table.centerBoard[1]"), NeedAt(theme, "table.centerBoard[2]"));
                table.transform.localScale = new Vector3(NeedAt(theme, "table.planeM[0]") / 10f, 1, NeedAt(theme, "table.planeM[1]") / 10f);
                var tr = table.GetComponent<MeshRenderer>();
                tr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(s.TableMaterial) ?? throw new InvalidOperationException("masa malzemesi yok: " + s.TableMaterial);
                tr.shadowCastingMode = NeedAt(theme, "table.castShadows") != 0 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                tr.receiveShadows = true;
                b.Table = tr;

                // Pafta: Baskin'in SteelBoard'u (pafta_bos + RaidSteelBoard; Ek5-B2b'nin sınıflaması), kanal kareleri (elektrikli kanal da) delik
                var channel = page.Items.Where(c => c.Kind == Part.Channel || c.Kind == Part.LiveChannel)
                    .SelectMany(c => Enumerable.Range(0, c.Len).Select(i => (c.X + i, c.Y))).ToList();
                b.Steel = SteelBoard(root, theme, s);
                b.Steel.Build(channel);

                // Karoların türü: duvar, kanal; ötekiler zemin (maske bütün sayfadan). Duvar2 (ayrık blok) ve duvar3 (kartın modeli; CardTiles'ta
                // duvar2 gibi) komşusunun maskesine girmez
                var kinds = new Dictionary<(int, int), string>();
                foreach (var w in page.Of(Part.Wall)) kinds[(w.X, w.Y)] = w.Isolated || w.Wall3 ? "wall2" : "wall";
                foreach (var c in channel) kinds[c] = "cable";
                string KindAt(int x, int y) => kinds.TryGetValue((x, y), out var k) ? k : "floor";
                var cards = new List<RaidFloorOverlays.Card>();

                foreach (var item in page.Items)
                {
                    var kit = KitOf(item);
                    GameObject go = null;
                    switch (item.Kind)
                    {
                        case Part.Wall:
                            go = UnityEngine.Object.Instantiate(lib.wall, W(item.X, item.Y), Quaternion.identity, root);
                            go.name = $"Tile {item.X},{item.Y} · {item.Kit}";
                            var skin = go.GetComponent<RaidTileSkin>() ?? throw new InvalidOperationException("duvar karosunda RaidTileSkin yok");
                            // Tasarımın giydirmesi (Rev6Ek4RaidScenes.CardTiles gibi): duvar2 kitin ayrık bloğu (maske 0), düz duvar hiç ayrık değil,
                            // komşu düz duvarlara maskeyle bağlanır (köprü kitte varsa)
                            var mask = RaidTileMask.For(KindAt, null, item.X, item.Y);
                            skin.Apply(item.Isolated || item.Wall3 ? new RaidTileMask.Dress(0, true, RaidTileMask.AxisNone, RaidTileMask.PairNone)
                                : new RaidTileMask.Dress(mask.Mask, false, mask.ShelfAxis, mask.Pair), kit, (item.X, item.Y));
                            if (item.Wall3) Wall3(go, skin, item, W(item.X, item.Y));
                            break;
                        case Part.Channel:
                            go = Channel(root, kit, item, W);
                            break;
                        case Part.Rubble:
                            var rubble = lib.BreachRubble(kit, out var scale) ?? throw new InvalidOperationException("gedik molozu yok: " + item.Kit);
                            go = UnityEngine.Object.Instantiate(rubble, W(item.X, item.Y), Quaternion.Euler(0, DesignRubbleYaw, 0), root);
                            go.name = $"Breach rubble {item.X},{item.Y} · {item.Kit}";
                            go.transform.localScale = scale;
                            break;
                        case Part.Door:
                            if (kit.entryDoor == null || !(RaidBoard3D.DoorPose(item.Gate.Select(g => new Core.Baskin.Pt(g.x, g.y)).ToList(), kit) is (Vector3 at, float yaw)))
                                throw new InvalidOperationException("kapı kurulamadı: " + item);
                            go = UnityEngine.Object.Instantiate(kit.entryDoor, Origin + at, Quaternion.Euler(0, yaw, 0), root);
                            go.name = "Door · " + item.Kit;
                            if (go.TryGetComponent(out RaidDoorState door)) door.Show(false, lib.pieceState);
                            break;
                        case Part.Nozzle:
                            var nozzle = UnityEngine.Object.Instantiate(lib.rules.nozzle ?? throw new InvalidOperationException("meme yok"), root);
                            nozzle.transform.SetPositionAndRotation(W(item.X, item.Y), Quaternion.identity);
                            nozzle.Place(item.X, item.Y, item.Icon == "B" ? 1 : 0);
                            go = nozzle.gameObject;
                            go.name = "Nozzle " + item.Icon;
                            break;
                        case Part.Cloud:
                            go = Cloud(root, lib, item, W(item.X, item.Y), -cam.transform.forward);
                            break;
                        case Part.Machine:
                            var prefab = lib.Unit(item.Type) ?? throw new InvalidOperationException("makine parçası yok: " + item.Type);
                            var piece = UnityEngine.Object.Instantiate(prefab, W(item.X, item.Y), Quaternion.Euler(0, item.Yaw, 0), root);
                            if (!lib.HasOwnPiece(item.Type)) piece.transform.localScale = lib.FallbackScale(item.Type);
                            piece.Kind = item.Type; piece.X = item.X; piece.Y = item.Y;
                            piece.name = item.Type + " " + item.X + "," + item.Y;
                            piece.SetStateStyle(lib.pieceState);
                            piece.SetMachineTurn(RaidPieceState.Turn.Waiting);
                            piece.SetSelected(false);
                            piece.SetWorldLabelsVisible(false);
                            go = piece.gameObject;
                            break;
                        case Part.Object:
                        case Part.Crate:
                            // Kartın nesneleri gibi (RaidBoard3D, Ek5-C4): toplam yön Yaw, prefab'ın gövde yaw'ı düşülür; robot kol hedef kareye uzanır
                            var objectPrefab = item.Kind == Part.Crate ? lib.lootCrate : RaidBoard3D.ObjectPrefab(lib, kit, item.Type);
                            if (objectPrefab == null) throw new InvalidOperationException("nesne parçası yok: " + item);
                            var obj = UnityEngine.Object.Instantiate(objectPrefab, W(item.X, item.Y), Quaternion.identity, root);
                            if (item.Kind == Part.Object && !lib.HasOwnPiece(item.Type)) obj.transform.localScale = lib.FallbackScale(item.Type);
                            obj.transform.rotation = Quaternion.Euler(0, item.Yaw - (obj.Body != obj.transform ? obj.Body.localEulerAngles.y : 0), 0);
                            obj.Kind = item.Type; obj.X = item.X; obj.Y = item.Y;
                            obj.name = item.Type + " " + item.X + "," + item.Y;
                            if (item.Aim.HasValue && !obj.AimAt(W(item.Aim.Value.x, item.Aim.Value.y))) throw new InvalidOperationException("kol uzanamadı: " + item);
                            obj.SetWorldLabelsVisible(false);
                            go = obj.gameObject;
                            break;
                        case Part.Container:
                            // Yerdeki konteyner (RaidRuleModels.SyncContainer gibi): batı–doğu boyunca, karenin ortasında
                            var container = UnityEngine.Object.Instantiate(lib.rules.container ?? throw new InvalidOperationException("konteyner yok"), root);
                            container.transform.SetPositionAndRotation(W(item.X, item.Y), Quaternion.identity);
                            container.Place(item.X, item.Y, -1);
                            go = container.gameObject;
                            go.name = "Container " + item.X + "," + item.Y;
                            break;
                        case Part.LiveChannel:
                            go = LiveChannel(root, s, item, W);
                            break;
                        case Part.Belt:
                            go = Belt(root, lib, item, W);
                            break;
                        case Part.Floor:
                            var image = AssetDatabase.LoadAssetAtPath<Texture2D>(s.FloorImages + item.Image + ".png")
                                ?? throw new InvalidOperationException("zemin görseli yok: " + s.FloorImages + item.Image + ".png");
                            cards.Add(new RaidFloorOverlays.Card { Texture = image, X = item.Area.x, Z = item.Area.y, W = item.Area.width, D = item.Area.height, Opacity = item.Opacity });
                            break;
                    }
                    if (go != null) b.Parts.Add((item, go));
                }

                // Şart işaretleri (Ek5-G4b'nin düzlemleri; şeridin stili odanın şartından) ve zemin örtüleri (Ek5-G5'in kenar şeridi)
                var marks = page.Of(Part.Mark).ToList();
                if (marks.Count > 0)
                {
                    var spec = new RaidRuleMarks
                    {
                        material = AssetDatabase.LoadAssetAtPath<Material>(s.RuleMarkMaterial) ?? throw new InvalidOperationException("işaret malzemesi yok: " + s.RuleMarkMaterial),
                        letters = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(s.RuleMarkLetters) ?? throw new InvalidOperationException("işaret harfleri yok: " + s.RuleMarkLetters),
                        scale = NeedAt(theme, "rules.marks.scale"), y = NeedAt(theme, "rules.marks.y"), order = Mathf.RoundToInt(NeedAt(theme, "rules.marks.order")),
                        yBelt = NeedAt(theme, "rules.marks.heights.belt"), yFlood = NeedAt(theme, "rules.marks.heights.flood"), yStop = NeedAt(theme, "rules.marks.heights.stop"),
                    };
                    var style = RaidRuleStyles.Active?.For(page.Rule) ?? throw new InvalidOperationException("şart stili yok: " + page.Rule);
                    var layer = new RaidRuleMarkLayer(spec, root);
                    layer.Begin();
                    foreach (var m in marks)
                    {
                        // Ek5-H3c: bant işareti akış boyunca w × 1 (tasarımın hl.rule belt / beltStop'u: dir, y 0,0058 = rules.marks.heights.belt)
                        bool belt = m.Type == "belt" || m.Type == "beltStop";
                        var plane = new RaidRuleMarkLayout.Plane
                        {
                            Kind = m.Type, StyleKind = m.Type, X = m.X, Y = m.Y, W = m.Len, D = 1,
                            Spec = new RaidRuleMarkTexture.Spec(m.Type, m.Len, 1, null, m.Icon, belt ? m.Flow : 1),
                            Height = belt ? RaidRuleMarkLayout.Height.Belt : RaidRuleMarkLayout.Height.Default,
                        };
                        var tex = RaidRuleMarkTexture.Get(style, plane.Spec, spec.letters) ?? throw new InvalidOperationException("işaret dokusu üretilmedi: " + m);
                        var go = layer.Put(plane, tex, 0);
                        if (go != null) b.MarkPlanes.Add(go);
                    }
                    layer.End();
                }
                // Ek5-H3c: doğum karesinin halkası (tahtanın tasarım işareti, RaidDesignMarkLayer Kind.Rings; boyu ve yüksekliği oyunun tokenları)
                var rings = page.Of(Part.Ring).ToList();
                if (rings.Count > 0)
                {
                    var ringMaterial = AssetDatabase.LoadAssetAtPath<Material>(s.RingMaterial) ?? throw new InvalidOperationException("halka malzemesi yok: " + s.RingMaterial);
                    var design = new RaidDesignMarkLayer(new RaidDesignMarks
                    {
                        rings = ringMaterial, ringsSize = NeedAt(theme, "marks.rev6.sizes.rings"), yRings = NeedAt(theme, "marks.rev6.y.rings"),
                    }, root);
                    design.Begin();
                    foreach (var r in rings) design.Put(RaidDesignMarkLayer.Kind.Rings, r.X, r.Y);
                    design.End();
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false).Where(m => m.sharedMaterial == ringMaterial)) b.Rings.Add(r.gameObject);
                    if (b.Rings.Count != rings.Count) throw new InvalidOperationException($"halka kurulamadı: {b.Rings.Count} / {rings.Count}");
                }
                var brink = page.Of(Part.Brink).SelectMany(e => Enumerable.Range(0, e.Len).Select(i => (e.X + i, e.Y, e.Y == 0))).ToList();
                if (brink.Count > 0 || cards.Count > 0)
                {
                    if (lib.floorOverlays == null || !lib.floorOverlays.Ready) throw new InvalidOperationException("zemin örtüleri hazır değil");
                    var overlays = new RaidFloorOverlayLayer(lib.floorOverlays, root);
                    overlays.Begin();
                    // Kartın zemin örtüleri (Ek5-H3b; RaidBoard3D.SetCardFloor'un yolu: tasarımın x, z, w, d'si, opaklık)
                    foreach (var o in lib.floorOverlays.Layout(null, brink, -1, -1, cards))
                    {
                        var go = overlays.Put(o);
                        if (go != null) b.Overlays.Add(go);
                    }
                    overlays.End();
                }

                // Bütün parçalar yalıtılmış katmanda ve sahneye kaydedilmez; sayfa resimdir, prefab'ların çarpıştırıcıları (tıklama kutuları)
                // Edit modun fizik dünyasında kalmaz; dünya yazıları (memenin harfi, kapı levhası) ağlarını kurar
                foreach (var col in b.Root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                foreach (var t in b.Root.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = s.Layer; t.gameObject.hideFlags = HideFlags.HideAndDontSave; }
                foreach (var text in b.Root.GetComponentsInChildren<TMP_Text>(false)) text.ForceMeshUpdate();
                return b;
            }
            catch
            {
                b.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Baskin'in paftası: <c>board.plates.prefab</c> (pafta_bos) kökün altında, parçaları Ek5-B2b'nin ölçüleriyle sınıflanır (plaka
        /// <c>board.plates.sizeUnits</c>, derz <c>board.joints.sizeUnits</c>, gövde dış boy × kalınlık, pah şeridi <c>board.edgeStrip</c>);
        /// <see cref="RaidSteelBoard"/> tonlarla (<c>board.plates.toneMaterials</c>, tohum) ve çalışma anı gövdesiyle (<c>assets.bodyMaterial</c>).
        /// </summary>
        static RaidSteelBoard SteelBoard(Transform root, RaidTheme theme, Settings s)
        {
            float N(string key) => theme.TryNumber(key, out var v) ? v : throw new InvalidOperationException("token yok: " + key);
            string prefabPath = theme.Text("board.plates.prefab") ?? throw new InvalidOperationException("token yok: board.plates.prefab");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) ?? throw new InvalidOperationException("pafta yok: " + prefabPath);
            var steelObject = new GameObject("SteelBoard");
            steelObject.transform.SetParent(root, false);
            var instance = UnityEngine.Object.Instantiate(prefab, steelObject.transform, false);
            instance.name = prefab.name;
            var plateSize = new Vector3(N("board.plates.sizeUnits[0]"), N("board.plates.sizeUnits[1]"), N("board.plates.sizeUnits[2]"));
            var jointSize = new Vector3(N("board.joints.sizeUnits[0]"), N("board.joints.sizeUnits[1]"), N("board.joints.sizeUnits[2]"));
            float outer = N("board.topSizeUnits"), thick = N("board.thickness");
            var stripSize = new Vector3(N("board.edgeStrip.sizeUnits[0]"), N("board.edgeStrip.sizeUnits[1]"), N("board.edgeStrip.sizeUnits[2]"));
            bool Is(Bounds bb, Vector3 size) => (bb.size - size).magnitude < 1e-3f;
            var plates = new MeshRenderer[64]; var joints = new MeshRenderer[64]; var strip = new List<MeshRenderer>(); MeshRenderer glbBody = null;
            foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var bb = r.bounds;
                bb.center -= Origin;
                bool plate = Is(bb, plateSize), joint = Is(bb, jointSize);
                if (plate || joint)
                {
                    int x = Mathf.RoundToInt(bb.center.x + 3.5f), y = Mathf.RoundToInt(3.5f - bb.center.z);
                    var w = RaidBoard3D.W(x, y);
                    if (x < 0 || y < 0 || x > 7 || y > 7 || new Vector2(bb.center.x - w.x, bb.center.z - w.z).magnitude > 1e-3f)
                        throw new InvalidOperationException(r.name + " kare merkezinde değil " + bb);
                    var list = plate ? plates : joints;
                    if (list[8 * y + x] != null) throw new InvalidOperationException("aynı karede iki parça: " + r.name);
                    list[8 * y + x] = r;
                }
                else if (Is(bb, new Vector3(outer, thick, outer))) glbBody = r;
                else if (Is(bb, stripSize) || Is(bb, new Vector3(stripSize.z, stripSize.y, stripSize.x))) strip.Add(r);
            }
            if (plates.Any(p => p == null) || joints.Any(j => j == null) || glbBody == null || strip.Count != Mathf.RoundToInt(N("board.edgeStrip.count")))
                throw new InvalidOperationException($"pafta eksik: plaka {plates.Count(p => p != null)} derz {joints.Count(j => j != null)} gövde {glbBody != null} pah {strip.Count}");
            var tones = new List<Material>();
            for (int i = 0; theme.TryText("board.plates.toneMaterials[" + i + "]", out var path); i++)
                tones.Add(AssetDatabase.LoadAssetAtPath<Material>(path) ?? throw new InvalidOperationException("ton yok: " + path));

            var body = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer));
            body.transform.SetParent(steelObject.transform, false);
            body.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(s.BodyMaterial) ?? throw new InvalidOperationException("gövde malzemesi yok: " + s.BodyMaterial);

            var steel = steelObject.AddComponent<RaidSteelBoard>();
            var so = new SerializedObject(steel);
            void Fill(string field, IReadOnlyList<UnityEngine.Object> items)
            {
                var p = so.FindProperty(field);
                p.arraySize = items.Count;
                for (int i = 0; i < items.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
            Fill("plates", plates); Fill("joints", joints); Fill("edgeStrip", strip); Fill("tones", tones);
            so.FindProperty("glbBody").objectReferenceValue = glbBody;
            so.FindProperty("body").objectReferenceValue = body.GetComponent<MeshFilter>();
            so.FindProperty("toneSeed").intValue = Mathf.RoundToInt(N("board.plates.toneSeed"));
            so.FindProperty("rim").floatValue = N("board.rimUnits");
            so.FindProperty("thickness").floatValue = thick;
            so.FindProperty("bodyDrop").floatValue = N("board.bodyDropUnits");
            so.ApplyModifiedPropertiesWithoutUndo();
            return steel;
        }

        /// <summary>Tesisin kanalı (<see cref="RaidBoard3D"/>'ün BuildChannels'ı gibi): düz dizi tek parça, kitin kanal malzemeleriyle.</summary>
        static GameObject Channel(Transform root, RaidRoomKit kit, Item item, Func<float, float, Vector3> w)
        {
            var mats = kit.channelMaterials;
            if (mats == null || mats.Length < RaidChannelMesh.SlotCount(kit.channelStyle) || mats.Any(m => m == null))
                throw new InvalidOperationException("kitin kanal malzemeleri eksik: " + kit.id);
            var cells = Enumerable.Range(0, item.Len).Select(i => (item.X + i, item.Y)).ToList();
            GameObject first = null;
            foreach (var (x, y, len, south) in RaidChannelMesh.Runs(cells))
            {
                var go = new GameObject($"Kanal {x},{y} · {len} · {kit.id}");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(w(x + (south ? 0 : (len - 1) / 2f), y + (south ? (len - 1) / 2f : 0)), Quaternion.Euler(0, south ? -90 : 0, 0));
                foreach (var part in RaidChannelMesh.Build(kit.channelStyle, len))
                {
                    var child = new GameObject(part.Name, typeof(MeshFilter), typeof(MeshRenderer));
                    child.transform.SetParent(go.transform, false);
                    child.GetComponent<MeshFilter>().sharedMesh = part.Mesh;
                    var r = child.GetComponent<MeshRenderer>();
                    r.sharedMaterials = part.Slots.Select(i => mats[i]).ToArray();
                    r.shadowCastingMode = part.Casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
                first ??= go;
            }
            return first;
        }

        /// <summary>
        /// Paketin GLB'lerinin Unity'deki yönü: three'nin +z'si (güney) içe aktarımda Unity'nin +z'sine (kuzey) düşer, x aynalanır; Y'de 180°
        /// tasarımın yönü (kapı prefab'larının <c>GLB_kok</c>'u gibi, Ek5-G2b).
        /// </summary>
        public const float GlbYaw = 180f;

        /// <summary>
        /// Ek5-H3b · TESSEL'in elektrikli kanalı (sk.js <c>tChannelLive(3)</c>: vinç rayı kanalı, kuzey yanında bakır bara ve yalıtkanları, güney
        /// duvarında yüksek gerilim levhaları): paketin <c>kanal_elektrikli_3kare</c> GLB'sinin prefab'ı (<c>assets.liveChannelPrefab</c>), dizinin
        /// ortasında, <see cref="GlbYaw"/> ile. Oyunda karşılığı yok (kitlerin kanal biçimlerinde bara yok); GLB üç karelik, başka boy hata verir.
        /// </summary>
        static GameObject LiveChannel(Transform root, Settings s, Item item, Func<float, float, Vector3> w)
        {
            if (item.Len != 3) throw new InvalidOperationException("elektrikli kanal üç karelik (GLB): " + item);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.LiveChannelPrefab) ?? throw new InvalidOperationException("elektrikli kanal yok: " + s.LiveChannelPrefab);
            var go = UnityEngine.Object.Instantiate(prefab, w(item.X + (item.Len - 1) / 2f, item.Y), Quaternion.Euler(0, GlbYaw, 0), root);
            go.name = $"Elektrikli kanal {item.X},{item.Y} · {item.Len} · {item.Kit}";
            return go;
        }

        /// <summary>
        /// Ek5-H3c · tasarımın duvar3'ü (EDDY'nin kafesi; yer kartlarının <see cref="Rev6Ek4RaidScenes.CardModels"/>'ı ve
        /// <see cref="RaidBoard3D.SetCardModels"/>'ın yolu): karonun gövdesi ve köprüleri gizlenir, <see cref="Rev6Ek4RaidScenes.Wall3SeaPath"/>
        /// karenin ortasında, yaw 0 (karonun çocuğu). Yalnız EDDY'de (sea); başka kitte hata.
        /// </summary>
        static void Wall3(GameObject tile, RaidTileSkin skin, Item item, Vector3 at)
        {
            if (item.Kit != "sea") throw new InvalidOperationException("duvar3 yalnız EDDY'de (sea): " + item);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Rev6Ek4RaidScenes.Wall3SeaPath) ?? throw new InvalidOperationException("duvar3 modeli yok: " + Rev6Ek4RaidScenes.Wall3SeaPath);
            if (skin.Body != null) skin.Body.gameObject.SetActive(false);
            skin.HideBridges();
            var model = UnityEngine.Object.Instantiate(prefab, at, Quaternion.identity, tile.transform);
            model.name = $"Kart modeli {item.X},{item.Y} · duvar3";
        }

        /// <summary>
        /// Ek5-H3c · yürüyen yol (<see cref="RaidRuleModels"/>'in bandı gibi): <see cref="RaidRuleMesh.Walkway"/> x boyunca <see cref="Item.Len"/> kare,
        /// akış <see cref="Item.Flow"/>, kök ilk karede (yaw 0), malzemeler kütüphanenin <see cref="RaidRuleParts.belt"/>'i. Durmuş bant aynı ağ
        /// (Ek5-G2a; durduğunu işareti söyler).
        /// </summary>
        static GameObject Belt(Transform root, RaidPieceLibrary lib, Item item, Func<float, float, Vector3> w)
        {
            var materials = lib.rules?.belt;
            if (materials == null || materials.Length == 0 || materials.Any(m => m == null)) throw new InvalidOperationException("bant malzemeleri eksik");
            var mesh = RaidRuleMesh.Walkway(item.Len, item.Flow, RaidRuleModels.Tiling(materials));
            if (mesh.Any(p => p.Slots.Any(i => i >= materials.Length))) throw new InvalidOperationException("bant malzemeleri eksik: " + materials.Length);
            var go = new GameObject($"Bant {item.X},{item.Y} · {item.Len} · akış {item.Flow}");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(w(item.X, item.Y), Quaternion.identity);
            foreach (var p in mesh)
            {
                var part = new GameObject(p.Name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(go.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterials = p.Slots.Select(i => materials[i]).ToArray();
                r.shadowCastingMode = p.Casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Söndürme bulutu (<see cref="RaidRuleModels"/>'in bulutu gibi; tohum sayfanın durumundan).</summary>
        static GameObject Cloud(Transform root, RaidPieceLibrary lib, Item item, Vector3 at, Vector3 toCamera)
        {
            var material = lib.rules.cloud ?? throw new InvalidOperationException("bulut malzemesi yok");
            var go = new GameObject("Bulut " + item.X + "," + item.Y);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, Quaternion.identity);
            foreach (var p in RaidRuleMesh.Cloud(new[] { (item.X, item.Y) }, item.Seed, toCamera))
            {
                var part = new GameObject(p.Name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(go.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterials = p.Slots.Select(_ => material).ToArray();
                r.shadowCastingMode = p.Casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return go;
        }

        // ------------------------------------------------------------------ çizim

        [MenuItem("Corrigible/Rev6/Ek5 kit sayfası · AK1")]
        static void MenuAk1() => Debug.Log("Ek5 kit sayfası: " + Render("AK1", "Temp/ek5_kit_AK1.png"));

        [MenuItem("Corrigible/Rev6/Ek5 kit sayfası · AK2")]
        static void MenuAk2() => Debug.Log("Ek5 kit sayfası: " + Render("AK2", "Temp/ek5_kit_AK2.png"));

        [MenuItem("Corrigible/Rev6/Ek5 kit sayfası · TK")]
        static void MenuTk() => Debug.Log("Ek5 kit sayfası: " + Render("TK", "Temp/ek5_kit_TK.png"));

        [MenuItem("Corrigible/Rev6/Ek5 kit sayfası · EK")]
        static void MenuEk() => Debug.Log("Ek5 kit sayfası: " + Render("EK", "Temp/ek5_kit_EK.png"));

        /// <summary>Kartın sayfasını kurar, çizer (<see cref="Shoot"/>) ve PNG yazar (1920 × 1080, sRGB). Döner: kısa özet.</summary>
        public static string Render(string card, string path, bool labels = true)
        {
            var page = PageOf(card) ?? throw new ArgumentException("kit sayfası yok: " + card);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using var built = Build(page);
            Shoot(built, page, path, labels);
            return $"{card} · {path} · {built.Parts.Count} parça, {built.MarkPlanes.Count} işaret, {built.Overlays.Count} örtü, {built.Rings.Count} halka · {watch.ElapsedMilliseconds} ms";
        }

        /// <summary>
        /// Kurulu sayfayı çizer ve PNG yazar. <paramref name="labels"/> kapalıysa başlık ve etiketler çizilmez, <paramref name="post"/> kapalıysa
        /// son işlem (hacim ve Rev6Son) yok (ölçüm kareleri). Sahnenin açık ışıkları çizim boyunca kapanır, ortam Baskin'inkine döner
        /// (Gradient ÷ envK, yansıma küpü); sonra eski hâline. Döner: yukarıdan aşağı sRGB pikseller.
        /// </summary>
        public static Color[] Shoot(Built built, Page page, string path, bool labels = true, bool post = true)
        {
            var theme = RaidTheme.Active;
            var s = built.Settings;
            var cam = built.Camera;
            var data = cam.GetUniversalAdditionalCameraData();
            Environment env = null;
            Rev6SonDriver driver = null;
            var son = Rev6Son.Current;
            RenderTexture rt = null, ldr = null;
            Texture2D read = null;
            try
            {
                env = new Environment(built, s);
                data.renderPostProcessing = post;
                if (post) driver = Rev6Ek4PreviewPost.Drive(cam, s.Pose);
                rt = new RenderTexture(s.Width, s.Height, 24, Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam)) { antiAliasing = Mathf.Max(1, Corrigible.EditorTools.CorrigibleDebug.ScreenMsaa(cam)) };
                ldr = RenderTexture.GetTemporary(s.Width, s.Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render(); cam.Render();
                cam.targetTexture = null;
                Graphics.Blit(rt, ldr);
                read = new Texture2D(s.Width, s.Height, TextureFormat.RGBA32, false);
                var prev = RenderTexture.active;
                RenderTexture.active = ldr;
                read.ReadPixels(new Rect(0, 0, s.Width, s.Height), 0, 0);
                read.Apply();
                RenderTexture.active = prev;
                // Yukarıdan aşağı sRGB pikseller (tuvalin sırası)
                var src = read.GetPixels();
                var px = new Color[s.Width * s.Height];
                for (int y = 0; y < s.Height; y++) Array.Copy(src, (s.Height - 1 - y) * s.Width, px, y * s.Width, s.Width);
                if (labels) Decorate(px, s.Width, s.Height, page, theme);
                if (path != null) Write(path, px, s.Width, s.Height);
                return px;
            }
            finally
            {
                cam.targetTexture = null;
                data.renderPostProcessing = true;
                if (driver != null) { Rev6Ek4PreviewPost.Release(driver, son); UnityEngine.Object.DestroyImmediate(driver); }
                env?.Dispose();
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (ldr != null) RenderTexture.ReleaseTemporary(ldr);
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
            }
        }

        /// <summary>
        /// Çizim boyunca Baskin'in ortamı: sahnenin açık ışıkları kapanır (sayfanın ışıkları açık), yönlü ortam sondası (Gradient renkleri doğrusal ÷
        /// envK, <c>.gamma</c> ile; Baskin.unity'nin RenderSettings'i gibi ikisi de yazılır), yansıma küpü ve şiddeti, sis kapalı, güneş masa lambası.
        /// Dispose eski hâle döndürür.
        /// </summary>
        sealed class Environment : IDisposable
        {
            readonly List<Light> lights;
            readonly AmbientMode mode;
            readonly Color sky, equator, ground;
            readonly float intensity, reflection;
            readonly SphericalHarmonicsL2 probe;
            readonly DefaultReflectionMode reflectionMode;
            readonly Texture cube;
            readonly bool fog;
            readonly Light sun;

            public Environment(Built b, Settings s)
            {
                (mode, sky, equator, ground, intensity, probe) = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor,
                    RenderSettings.ambientGroundColor, RenderSettings.ambientIntensity, RenderSettings.ambientProbe);
                (reflectionMode, cube, reflection, fog, sun) = (RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture,
                    RenderSettings.reflectionIntensity, RenderSettings.fog, RenderSettings.sun);
                lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.transform.root != b.Root.transform).ToList();
                foreach (var l in lights) l.enabled = false;
                var a = s.AmbientLinear;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = a.sky.gamma;
                RenderSettings.ambientEquatorColor = a.equator.gamma;
                RenderSettings.ambientGroundColor = a.ground.gamma;
                RenderSettings.ambientIntensity = s.AmbientIntensity;
                if (s.AmbientProbe is { } directional)
                {
                    RenderSettings.ambientMode = AmbientMode.Custom;
                    RenderSettings.ambientProbe = directional;
                }
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Texture>(s.ReflectionCube) ?? throw new InvalidOperationException("yansıma küpü yok: " + s.ReflectionCube);
                RenderSettings.reflectionIntensity = s.ReflectionIntensity;
                RenderSettings.fog = false;
                RenderSettings.sun = b.Key;
            }

            public void Dispose()
            {
                foreach (var l in lights) if (l != null) l.enabled = true;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientIntensity = intensity;
                RenderSettings.ambientProbe = probe;
                RenderSettings.defaultReflectionMode = reflectionMode;
                RenderSettings.customReflectionTexture = cube;
                RenderSettings.reflectionIntensity = reflection;
                RenderSettings.fog = fog;
                RenderSettings.sun = sun;
            }
        }

        // ------------------------------------------------------------------ 2B katman (başlık şeridi, etiketler)

        /// <summary>
        /// Tasarımın 2B katmanı (sa8.js :74–87, th_celik.js :18, :25): tuval gibi sRGB'de, sırayla gölge, dolgu, çizgi; yazılar en son TMP ile.
        /// Kutular <c>pages.&lt;kart&gt;</c>'tan, biçimler <c>title</c> ve <c>label</c>'dan.
        /// </summary>
        static void Decorate(Color[] page, int width, int height, Page p, RaidTheme t)
        {
            var boxes = ReadBoxes(t, p.Card);
            if (boxes.Labels.Count != p.Labels.Count) throw new InvalidOperationException($"{p.Card}: {p.Labels.Count} etiket, tokenda {boxes.Labels.Count} kutu");
            var canvas = new Canvas2D(page, width, height);
            LastSpacing.Clear();
            var texts = new List<TextItem>();
            for (int i = 0; i < boxes.Labels.Count; i++)
            {
                var r = boxes.Labels[i];
                if (p.Labels[i].Rule)
                {
                    RuleLabel(canvas, texts, r, p.Labels[i].Text, p.Rule, t);
                    continue;
                }
                // Çizgi ve yazı türün renginde: makine C.ai, sivil C.civ (Ek5-H3c), öbürleri U.tag'ın
                var kind = p.Labels[i].Kind;
                string stroke = kind == LabelKind.Ai ? "label.strokeAi" : kind == LabelKind.Civ ? "label.strokeCiv" : "label.stroke";
                string ink = kind == LabelKind.Ai ? "label.inkAi" : kind == LabelKind.Civ ? "label.inkCiv" : "label.ink";
                canvas.Shadow(r, Need(t, "label.radiusPx"), NeedColor(t, "label.shadow"), Need(t, "label.shadowBlurPx"), new Vector2(Need(t, "label.shadowOffsetPx[0]"), Need(t, "label.shadowOffsetPx[1]")));
                canvas.Fill(r, Need(t, "label.radiusPx"), NeedColor(t, "label.fill"), NeedColor(t, "label.fill"));
                canvas.Stroke(r, Need(t, "label.radiusPx"), Need(t, "label.strokePx"), NeedColor(t, stroke));
                texts.Add(new TextItem(p.Labels[i].Text, Need(t, "label.textPx"), NeedColor(t, ink), r.x + Need(t, "label.padPx"),
                    r.y + Need(t, "label.baselinePx"), Need(t, "label.letterSpacingPx"), r.width - 2 * Need(t, "label.padPx")));
            }
            var title = boxes.Title;
            canvas.Shadow(title, Need(t, "title.radiusPx"), NeedColor(t, "title.shadow"), Need(t, "title.shadowBlurPx"), new Vector2(Need(t, "title.shadowOffsetPx[0]"), Need(t, "title.shadowOffsetPx[1]")));
            canvas.Fill(title, Need(t, "title.radiusPx"), NeedColor(t, "title.fillTop"), NeedColor(t, "title.fillBottom"));
            canvas.Stroke(title, Need(t, "title.radiusPx"), Need(t, "title.strokePx"), NeedColor(t, "title.stroke"));
            float inset = Need(t, "title.highlightInsetPx[0]"), hy = title.y + Need(t, "title.highlightInsetPx[1]");
            canvas.HLine(title.x + inset, title.xMax - inset, hy, NeedColor(t, "title.highlight"));
            texts.Add(new TextItem(p.Title, Need(t, "title.textPx"), NeedColor(t, "title.ink"), title.x + Need(t, "title.padPx"), title.y + Need(t, "title.baselinePx"),
                Need(t, "title.letterSpacingPx"), title.width - 2 * Need(t, "title.padPx")));
            // Yazı düzeneği sayfanın kökünün bir sayfa boyu altında: dik kamerası (boy / 2 yarıçap) sayfanın parçalarını görmez; aynı katmandalar
            Overlay(page, TextLayer(texts, width, height, s: 2, weight: Need(t, "text.weightNormal"), layer: Mathf.RoundToInt(Need(t, "layer")), at: Origin + Vector3.down * height));
        }

        /// <summary>
        /// Ek5-H3b · şart etiketi (sa8.js label() kind 'rule', :76–78; <c>ruleLabel</c>): gölge (label'ın bulanıklığı ve kayması,
        /// <c>ruleLabel.shadowAlpha</c>), dolgu şeridin zemini (chipBg), çizgi şeridin çizgisi (chipStroke, <c>ruleLabel.edgePx</c>, yolu
        /// <c>edgePathInsetPx</c> içeride), ▲ şeridin arayüz rengiyle (ui; ICO.rule), yazı şeridin etiket rengiyle (chipText) simgenin ardında.
        /// Şerit sayfanın şartının ailesi (<see cref="RaidRuleStyles"/>; tasarımın LANE'i).
        /// </summary>
        static void RuleLabel(Canvas2D canvas, List<TextItem> texts, Rect r, string text, string rule, RaidTheme t)
        {
            var style = RaidRuleStyles.Active?.For(rule) ?? throw new InvalidOperationException("şart stili yok: " + rule);
            float radius = Need(t, "label.radiusPx");
            canvas.Shadow(r, radius, new Color(0, 0, 0, Need(t, "ruleLabel.shadowAlpha")), Need(t, "label.shadowBlurPx"),
                new Vector2(Need(t, "label.shadowOffsetPx[0]"), Need(t, "label.shadowOffsetPx[1]")));
            canvas.Fill(r, radius, style.ChipBg, style.ChipBg);
            float inset = Need(t, "ruleLabel.edgePathInsetPx");
            canvas.StrokePath(new Rect(r.x + inset, r.y + inset, r.width - 2 * inset, r.height - 2 * inset), radius, Need(t, "ruleLabel.edgePx"), style.ChipStroke);
            float cx = r.x + Need(t, "ruleLabel.iconCenterPx"), cy = r.center.y, half = Need(t, "ruleLabel.iconHalfPx");
            canvas.Triangle(new Vector2(cx - half, cy + half), new Vector2(cx, cy - half), new Vector2(cx + half, cy + half), style.Ui);
            float pad = Need(t, "label.padPx"), icon = Need(t, "ruleLabel.iconWidthPx");
            texts.Add(new TextItem(text, Need(t, "label.textPx"), style.ChipText, r.x + pad + icon, r.y + Need(t, "label.baselinePx"),
                Need(t, "label.letterSpacingPx"), r.width - 2 * pad - icon));
        }

        /// <summary>Tuvalin yolları: yuvarlak köşeli dikdörtgenin dolgusu, gölgesi (Gauss, σ = bulanıklık / 2) ve çizgisi (0,75 içeride),
        /// kapsama oranıyla; renkler sRGB'de karışır. Ek5-H3b: yolu verilen çizgi (<see cref="StrokePath"/>) ve dolu üçgen (<see cref="Triangle"/>).</summary>
        sealed class Canvas2D
        {
            readonly Color[] px;
            readonly int w, h;
            public Canvas2D(Color[] px, int w, int h) { this.px = px; this.w = w; this.h = h; }

            /// <summary>Yuvarlak köşeli dikdörtgenin işaretli uzaklığı (içeride negatif).</summary>
            static float Sd(float x, float y, Rect r, float radius)
            {
                float cx = r.center.x, cy = r.center.y;
                float qx = Mathf.Abs(x - cx) - (r.width / 2 - radius), qy = Mathf.Abs(y - cy) - (r.height / 2 - radius);
                float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
            }

            void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || a <= 0) return;
                int i = y * w + x;
                var d = px[i];
                px[i] = new Color(Mathf.Lerp(d.r, c.r, a), Mathf.Lerp(d.g, c.g, a), Mathf.Lerp(d.b, c.b, a), 1);
            }

            public void Fill(Rect r, float radius, Color topColor, Color bottomColor)
            {
                for (int y = Mathf.FloorToInt(r.yMin) - 1; y <= Mathf.CeilToInt(r.yMax); y++)
                    for (int x = Mathf.FloorToInt(r.xMin) - 1; x <= Mathf.CeilToInt(r.xMax); x++)
                    {
                        float cover = Mathf.Clamp01(0.5f - Sd(x + 0.5f, y + 0.5f, r, radius));
                        var c = Color.Lerp(topColor, bottomColor, Mathf.Clamp01((y + 0.5f - r.yMin) / r.height));
                        Blend(x, y, c, cover * c.a);
                    }
            }

            public void Stroke(Rect r, float radius, float lineWidth, Color c)
            {
                var inner = new Rect(r.x + lineWidth / 2, r.y + lineWidth / 2, r.width - lineWidth, r.height - lineWidth);
                for (int y = Mathf.FloorToInt(r.yMin) - 1; y <= Mathf.CeilToInt(r.yMax); y++)
                    for (int x = Mathf.FloorToInt(r.xMin) - 1; x <= Mathf.CeilToInt(r.xMax); x++)
                    {
                        float d = Mathf.Abs(Sd(x + 0.5f, y + 0.5f, inner, radius));
                        Blend(x, y, c, Mathf.Clamp01(lineWidth / 2 + 0.5f - d) * c.a);
                    }
            }

            /// <summary>Çizgi, yolu <paramref name="path"/> (tuvalin stroke'u gibi: çizgi yolun iki yanına yayılır).</summary>
            public void StrokePath(Rect path, float radius, float lineWidth, Color c)
            {
                int pad = Mathf.CeilToInt(lineWidth / 2) + 2;
                for (int y = Mathf.FloorToInt(path.yMin) - pad; y <= Mathf.CeilToInt(path.yMax) + pad; y++)
                    for (int x = Mathf.FloorToInt(path.xMin) - pad; x <= Mathf.CeilToInt(path.xMax) + pad; x++)
                    {
                        float d = Mathf.Abs(Sd(x + 0.5f, y + 0.5f, path, radius));
                        Blend(x, y, c, Mathf.Clamp01(lineWidth / 2 + 0.5f - d) * c.a);
                    }
            }

            /// <summary>Dolu üçgen (tuvalin fill'i): kapsama pikselde 8 × 8 örnekle.</summary>
            public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
            {
                const int n = 8;
                float Edge(Vector2 p, Vector2 q, float x, float y) => (q.x - p.x) * (y - p.y) - (q.y - p.y) * (x - p.x);
                float area = Edge(a, b, c.x, c.y);
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int inside = 0;
                        for (int j = 0; j < n; j++)
                            for (int i = 0; i < n; i++)
                            {
                                float sx = x + (i + 0.5f) / n, sy = y + (j + 0.5f) / n;
                                float e0 = Edge(a, b, sx, sy) * area, e1 = Edge(b, c, sx, sy) * area, e2 = Edge(c, a, sx, sy) * area;
                                if (e0 >= 0 && e1 >= 0 && e2 >= 0) inside++;
                            }
                        Blend(x, y, color, inside / (float)(n * n) * color.a);
                    }
            }

            public void Shadow(Rect r, float radius, Color c, float blur, Vector2 offset)
            {
                float sigma = blur / 2;
                int pad = Mathf.CeilToInt(sigma * 3) + 2;
                var sr = new Rect(r.x + offset.x, r.y + offset.y, r.width, r.height);
                int x0 = Mathf.FloorToInt(sr.xMin) - pad, y0 = Mathf.FloorToInt(sr.yMin) - pad, bw = Mathf.CeilToInt(sr.width) + 2 * pad + 1, bh = Mathf.CeilToInt(sr.height) + 2 * pad + 1;
                var mask = new float[bw * bh];
                for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) mask[y * bw + x] = Mathf.Clamp01(0.5f - Sd(x0 + x + 0.5f, y0 + y + 0.5f, sr, radius));
                int k = Mathf.CeilToInt(sigma * 3);
                var kernel = new float[2 * k + 1];
                float sum = 0;
                for (int i = -k; i <= k; i++) { kernel[i + k] = Mathf.Exp(-i * i / (2 * sigma * sigma)); sum += kernel[i + k]; }
                for (int i = 0; i < kernel.Length; i++) kernel[i] /= sum;
                var tmp = new float[bw * bh];
                for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) { float a = 0; for (int i = -k; i <= k; i++) { int xx = x + i; if (xx >= 0 && xx < bw) a += mask[y * bw + xx] * kernel[i + k]; } tmp[y * bw + x] = a; }
                for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) { float a = 0; for (int i = -k; i <= k; i++) { int yy = y + i; if (yy >= 0 && yy < bh) a += tmp[yy * bw + x] * kernel[i + k]; } mask[y * bw + x] = a; }
                for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) Blend(x0 + x, y0 + y, c, mask[y * bw + x] * c.a);
            }

            /// <summary>1 px yatay çizgi, <paramref name="y"/> çizginin ortası (tuvalin moveTo/lineTo'su, lineWidth 1).</summary>
            public void HLine(float xa, float xb, float y, Color c)
            {
                for (int yy = Mathf.FloorToInt(y - 0.5f); yy <= Mathf.CeilToInt(y + 0.5f); yy++)
                {
                    float cy = Mathf.Clamp01(Mathf.Min(yy + 1, y + 0.5f) - Mathf.Max(yy, y - 0.5f));
                    for (int x = Mathf.FloorToInt(xa); x <= Mathf.CeilToInt(xb); x++)
                    {
                        float cx = Mathf.Clamp01(Mathf.Min(x + 1, xb) - Mathf.Max(x, xa));
                        Blend(x, yy, c, cx * cy * c.a);
                    }
                }
            }
        }

        readonly struct TextItem
        {
            public readonly string Text;
            public readonly float Size, X, Y, Spacing, Width;
            public readonly Color Color;
            /// <param name="width">Yazının tasarımdaki genişliği (kutu − 2 · iç boşluk; tasarım kutuyu <c>meas(yazı) + 2 · pad</c> ile açar);
            /// harf aralığı bu genişliğe çözülür (<see cref="FitSpacing"/>). 0: <paramref name="spacing"/> olduğu gibi.</param>
            public TextItem(string text, float size, Color color, float x, float y, float spacing, float width)
            { Text = text; Size = size; Color = color; X = x; Y = y; Spacing = spacing; Width = width; }
        }

        /// <summary>
        /// Başlık ve etiket yazılarının yüzü: Plex Mono 600. Tasarımın sayfası (<c>kaynak/three/page.html</c>) Plex'i yalnız 300 / 400 / 600
        /// yükler; <c>sa8.js</c>'in "700" yazıları tuvalde 600 yüzüyle çizilir (Ek5-V19). Kalınlık <c>text.weightNormal</c>'den (Ek5-H3a düzeltme).
        /// </summary>
        public const DeskFont TextFont = DeskFont.PlexMonoSemiBold;

        /// <summary>Son çözülen harf aralıkları (px, yazı başına; ölçüm ve günlük için).</summary>
        public static readonly List<(string text, float spacingPx, float widthPx)> LastSpacing = new List<(string, float, float)>();

        /// <summary>
        /// Harf aralığı (TMP birimi, em/100) yazının genişliği <paramref name="width"/> olacak biçimde: tasarımın tuvali Plex Mono'yu (600 yüzü)
        /// kendi font yığınıyla ölçer (İ, Ş, ·, ₂ gibi harflerde genişlik bizim atlasımızdan farklı), kutuyu o ölçüyle açar. Genişlik aralıkla
        /// doğrusal: iki ölçümden çözülür.
        /// </summary>
        static float FitSpacing(TextMeshProUGUI tmp, float width)
        {
            float spacing = tmp.characterSpacing;
            float w0 = tmp.GetPreferredValues(tmp.text).x;
            tmp.characterSpacing = spacing + 10;
            float w1 = tmp.GetPreferredValues(tmp.text).x;
            float fitted = Mathf.Abs(w1 - w0) > 1e-3f ? spacing + 10 * (width - w0) / (w1 - w0) : spacing;
            tmp.characterSpacing = fitted;
            LastSpacing.Add((tmp.text, fitted * tmp.fontSize / 100f, tmp.GetPreferredValues(tmp.text).x));
            return fitted;
        }

        /// <summary>
        /// Yazı katmanı (<see cref="Rev6Ek4KitDesignPage"/>'in yolu): dünya uzayı tuvalinde <see cref="TextFont"/> TextMeshProUGUI (1 birim = 1 sayfa
        /// pikseli), dik kamerayla <paramref name="s"/> × ölçekte saydam zemine; küçültülür. Döner önceden çarpılmış doğrusal renk ve kapsama
        /// (yukarıdan aşağı). Yazılar fontun malzemesinin geçici kopyasıyla, <paramref name="weight"/> _WeightNormal'iyle (<c>text.weightNormal</c>;
        /// varlık değişmez). TMP'nin çizerken kirlettiği font malzemesi eski değerlerine döner. Düzenek <paramref name="layer"/> katmanında
        /// (<c>kitPages.ek5.layer</c>), <paramref name="at"/>'te: sayfa aynı katmanda olduğundan düzeneğin kamerası sayfanın kökünü görmemeli.
        /// </summary>
        static (Color[] color, float[] alpha) TextLayer(List<TextItem> items, int width, int height, int s, float weight, int layer, Vector3 at)
        {
            var theme = DeskTheme.Active;
            var font = theme != null ? theme.Font(TextFont) : TMP_Settings.defaultFontAsset;
            Material material = null, copy = null;
            if (font != null && font.material != null && EditorUtility.IsPersistent(font.material) && !EditorUtility.IsDirty(font.material))
            {
                material = font.material;
                copy = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
            }
            var face = font != null && font.material != null ? new Material(font.material) { hideFlags = HideFlags.HideAndDontSave } : null;
            if (face != null) face.SetFloat(ShaderUtilities.ID_WeightNormal, weight);
            var root = new GameObject("Ek5 kit page text") { hideFlags = HideFlags.HideAndDontSave, layer = layer };
            root.transform.position = at;
            RenderTexture rt = null;
            Texture2D read = null;
            try
            {
                int w = width * s, h = height * s;
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
                var cam = new GameObject("Text camera") { layer = layer, hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.transform.localPosition = new Vector3(0, 0, -10);
                cam.orthographic = true;
                cam.orthographicSize = height / 2f;
                cam.nearClipPlane = 1; cam.farClipPlane = 20;
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.allowHDR = false; cam.allowMSAA = false;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.antialiasing = AntialiasingMode.None;
                cam.targetTexture = rt;
                var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)) { layer = layer, hideFlags = HideFlags.HideAndDontSave };
                canvasObject.transform.SetParent(root.transform, false);
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = cam;
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                var canvasRect = (RectTransform)canvasObject.transform;
                canvasRect.sizeDelta = new Vector2(width, height);
                canvasRect.localPosition = Vector3.zero;
                var texts = new List<TextMeshProUGUI>();
                foreach (var item in items)
                {
                    var go = new GameObject("Text", typeof(RectTransform)) { layer = layer, hideFlags = HideFlags.HideAndDontSave };
                    go.transform.SetParent(canvasObject.transform, false);
                    var tmp = go.AddComponent<TextMeshProUGUI>();
                    tmp.font = font;
                    if (face != null) tmp.fontSharedMaterial = face;
                    tmp.fontSize = item.Size;
                    tmp.color = item.Color;
                    tmp.characterSpacing = item.Spacing / item.Size * 100f;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                    tmp.richText = false;
                    tmp.raycastTarget = false;
                    tmp.alignment = TextAlignmentOptions.BaselineLeft;
                    tmp.text = item.Text;
                    if (item.Width > 0) tmp.characterSpacing = FitSpacing(tmp, item.Width);
                    var rect = (RectTransform)go.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                    rect.pivot = new Vector2(0, 0.5f);
                    rect.sizeDelta = new Vector2(width, 40);
                    rect.anchoredPosition = new Vector2(item.X, -item.Y);
                    texts.Add(tmp);
                }
                Canvas.ForceUpdateCanvases();
                foreach (var t in texts) t.ForceMeshUpdate();
                cam.Render();
                cam.targetTexture = null;
                read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
                var active = RenderTexture.active;
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                RenderTexture.active = active;
                var src = read.GetPixels();
                var color = new Color[width * height];
                var alpha = new float[width * height];
                float inv = 1f / (s * s);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        var c = Color.clear;
                        for (int j = 0; j < s; j++)
                        {
                            int row0 = (h - 1 - (y * s + j)) * w + x * s;
                            for (int i = 0; i < s; i++) c += src[row0 + i];
                        }
                        c *= inv;
                        color[y * width + x] = c;
                        alpha[y * width + x] = Mathf.Clamp01(c.a);
                    }
                return (color, alpha);
            }
            finally
            {
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
                UnityEngine.Object.DestroyImmediate(root);
                if (face != null) UnityEngine.Object.DestroyImmediate(face);
                if (material != null)
                {
                    if (EditorUtility.IsDirty(material)) { material.CopyPropertiesFromMaterial(copy); EditorUtility.ClearDirty(material); }
                    UnityEngine.Object.DestroyImmediate(copy);
                }
            }
        }

        /// <summary>Yazı katmanını sRGB'de bindirir (tuvalin fillText'i gibi: renk × kapsama).</summary>
        static void Overlay(Color[] page, (Color[] color, float[] alpha) layer)
        {
            for (int i = 0; i < page.Length; i++)
            {
                float a = layer.alpha[i];
                if (a < 1f / 1024f) continue;
                var c = layer.color[i];
                var text = new Color(c.r / a, c.g / a, c.b / a, 1).gamma;
                page[i] = Color.Lerp(page[i], text, a);
            }
        }

        /// <summary>sRGB, yukarıdan aşağı pikselleri PNG'ye yazar.</summary>
        static void Write(string path, Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                var flipped = new Color[w * h];
                for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                tex.SetPixels(flipped);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
    }
}
