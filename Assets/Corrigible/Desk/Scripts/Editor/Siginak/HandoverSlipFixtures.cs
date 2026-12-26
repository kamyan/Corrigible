using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Devir fişinin (R19c) sunum fikstürleri (Revizyon 3 · Aşama 4, Karar D8 karma "B" kolu; Rev6 · S35 dört bölüm: GÖREVLER,
    /// ERZAK | İYİLEŞME, UYARILAR): tasarımın iki örnek fişinin (<c>tasarim/kagit_kaynak/devir_fisi_v001_*.html</c>,
    /// <c>devir_fisi_v031_*.html</c>; görüntüleri <c>threejs/r10/papers_new/devir_fisi_*@2x.png</c>) dilden bağımsız verisi ve en kötü
    /// gerçekçi fiş (E13). Core'a dokunmaz: veri elle kurulur, simülasyondan okunmaz (V.031'e gerçek komutlarla birebir ulaşmak
    /// UNVERIFIED; D8).
    /// <list type="bullet">
    /// <item><see cref="V001"/>, <see cref="V031"/>, <see cref="Worst"/>: veri (punto taraması, ekran kâğıdı ölçümü ve görüntüler aynı
    /// veriyi kullanır). Ölü EĞİTİM verisi yok; gelişimdeki kişi BOŞTA'da, İYİLEŞME ve GÖZETİM ayrıntısı veride.</item>
    /// <item><see cref="Present"/> (Play): verilen fişi odadaki canlı fişin (dünya ve Rev6 K6 ekran kâğıdı) ve tepsideki kopyanın yüzüne
    /// yazar, isteğe bağlı masanın geç görünüşü (<c>CampaignWear.Show</c>); bir sonraki <c>game.Changed</c> ya da dil değişimi gerçek
    /// fişe döner.</item>
    /// <item><see cref="RenderFlat"/>: dünya yüzünün düz, dik çizimi (960 × 1440) ve referansla yan yana kopyası (<c>A4_R19c_*</c>
    /// görüntüleri için). Önizleme sahnesinde kurar, açık sahneye dokunmaz. Okunan yüz ekran kâğıdıdır (<see cref="ScreenPrefabPath"/>).</item>
    /// </list>
    /// Kişi adları çevrilmez (R19c "isimler Türkçe"); sözcükleri <see cref="HandoverSlipFormat"/> o anki dilde yazar.
    /// </summary>
    public static class HandoverSlipFixtures
    {
        /// <summary>Fiş görünümünün prefab'ı (W3 kurucusu).</summary>
        public const string PrefabPath = DeskSpriteManifest.Root + "/Prefabs/Siginak/HandoverSlipView.prefab";
        /// <summary>Rev6 K6: elde gösterilen ekran kâğıdının yüzü (tuvalsiz, ölçek 4,8; <c>Rev6A3K6DevirOnce</c> üretti).</summary>
        public const string ScreenPrefabPath = DeskSpriteManifest.Root + "/Prefabs/Siginak/HeldSlipFace.prefab";
        /// <summary>Tasarımın fiş görüntüleri (@2x, 960 × 1440).</summary>
        public const string ReferenceDir = DocsPaths.Root + "/UI_Siginak_Rev3/threejs/r10/papers_new";
        /// <summary>Düz çizimlerin varsayılan klasörü (entegratör görüntüleri <c>screens_unity_rev3/</c>'e taşır).</summary>
        public const string OutDir = "Temp";

        /// <summary>Fikstür adları: <c>V001</c>, <c>V031</c> (R19c) ve <c>worst</c> (E13).</summary>
        public static readonly string[] Names = { "V001", "V031", "worst" };

        /// <summary>Adı verilen fikstür (büyük/küçük harf duyarsız); bilinmiyorsa null.</summary>
        public static HandoverSlipFacts Named(string name)
        {
            switch ((name ?? "").Trim().ToLowerInvariant())
            {
                case "v001": return V001();
                case "v031": return V031();
                case "worst": return Worst();
                case "v014": return V014();
                default: return null;
            }
        }

        /// <summary>Bütün fikstürler (ad, veri) sırayla.</summary>
        public static IEnumerable<(string name, HandoverSlipFacts facts)> All()
        {
            foreach (var n in Names) yield return (n, Named(n));
        }

        static SlipFieldRow Field(string role, string name, params string[] items) =>
            new SlipFieldRow { role = role, name = name, items = items.ToList() };

        static SlipShelterRow Shelter(string name, string job, string subject = null, SlipPersonState state = SlipPersonState.None, int shifts = 0) =>
            new SlipShelterRow { name = name, job = job, subject = subject, state = state, stateShifts = shifts };

        /// <summary>
        /// R19c V.001 (ilk vardiya; <c>devir_fisi_v001_tr.html</c>, C §7.3; Rev6 · S35 dört bölüm): 8/10 kişi, erzak 24/60 → 21,9
        /// (−2,1); SAHA Cem kit · zırh, İpek kit · zırh, Zeynep kit; ÜRETİM Suna (iş emri yok · çıktı yok), MUTFAK Deniz, BOŞTA Eren,
        /// Nermin ve Selin (gelişimde · HAREKET); İYİLEŞME yaralı yok; kapıda aday yok; uyarı yok.
        /// </summary>
        public static HandoverSlipFacts V001()
        {
            var f = new HandoverSlipFacts
            {
                receiptId = "vardiya-0", shift = 1, copy = 1, alive = 8, capacity = 10,
                supplies = 24.0, suppliesCapacity = 60, suppliesAfter = 21.9,
                production = new SlipProduction { kind = SlipProductionKind.None },
                openApplications = 0,
                healKnown = true,
            };
            f.field.Add(Field("tek", "Cem", "kit_tek", "armor"));
            f.field.Add(Field("emp", "İpek", "kit_emp", "armor"));
            f.field.Add(Field("ana", "Zeynep", "kit_ana"));
            f.shelter.Add(Shelter("Suna", "craft"));
            f.shelter.Add(Shelter("Deniz", "cook"));
            f.shelter.Add(Shelter("Selin", PlanningBoardData.DevelopMove));
            f.shelter.Add(Shelter("Eren", "rest"));
            f.shelter.Add(Shelter("Nermin", "rest"));
            return f;
        }

        /// <summary>
        /// R19c V.031 (geç harekât; <c>devir_fisi_v031_tr.html</c>, PNG; Rev6 · S35): 9/10 kişi, erzak 17/60 → 15,6 (−1,4); SAHA Deniz
        /// kit · zırh, Cem kit · zırh · örme seti, Zeynep kit · örme seti (S74: bakım kiti yok); ÜRETİM Rauf (Zırh plakası 0/1 → 1/1),
        /// MUTFAK Nermin, BOŞTA Selin yaralı, İpek yatıyor 2, Aylin kısıtlı 2 ve Suna gelişimde · CAN; İYİLEŞME Selin, İpek +1 can; 1 aday,
        /// uyarı KAPI (grubun son vardiyası; bu yüzden "aday bekliyor" satırı yok). Tasarımdaki DOSYA kutusu (inceleme fişi) eski kabule
        /// aitti, aşama 7'de söküldü.
        /// </summary>
        public static HandoverSlipFacts V031()
        {
            var f = new HandoverSlipFacts
            {
                receiptId = "vardiya-30", shift = 31, copy = 1, alive = 9, capacity = 10,
                supplies = 17.0, suppliesCapacity = 60, suppliesAfter = 15.6,
                production = new SlipProduction { kind = SlipProductionKind.Progress, itemType = "armor", maker = "Rauf", done = 0, after = 1, turns = 1 },
                openApplications = 1,
                healKnown = true,
            };
            f.field.Add(Field("tek", "Deniz", "kit_tek", "armor"));
            f.field.Add(Field("emp", "Cem", "kit_emp", "armor", FacilityGear.Wire));
            f.field.Add(Field("ana", "Zeynep", "kit_ana", FacilityGear.Wire));
            f.shelter.Add(Shelter("Rauf", "craft"));
            f.shelter.Add(Shelter("Nermin", "cook"));
            f.shelter.Add(Shelter("Suna", PlanningBoardData.DevelopHp));
            f.shelter.Add(Shelter("Selin", "rest", null, SlipPersonState.Hurt));
            f.shelter.Add(Shelter("İpek", "rest", null, SlipPersonState.Down, 2));
            f.shelter.Add(Shelter("Aylin", "rest", null, SlipPersonState.Restricted, 2));
            f.heal.Add(new SlipHeal { name = "Selin", amount = 1 });
            f.heal.Add(new SlipHeal { name = "İpek", amount = 1 });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });
            return f;
        }

        /// <summary>
        /// Ek 4 · E3 adım 0b (S6t, K6 kartı): tasarımın V.014 fişinin satır yapısı, oyunun türleriyle (yalnız sunum; yazı kabulünün "aynı
        /// yer" eşlemesi tasarımın satır yapısını ister, bu yapı gerçek oyunda birebir kurulamaz). V.014 → V.015, 8/10 kişi; SAHA Agnes,
        /// Walter, Quinn ve tek satır ayrıntı (rol kitleri); ÜRETİM Nell (zırh · çıktı yok); MUTFAK Robin (durum eki "yaralı", E3 7d); GÖZETİM Victor ("kapanışta
        /// PAFTA 1 çıkar"); BOŞTA Margot, Iris; ERZAK 22,0 → 19,5; İYİLEŞME iki satır (Quinn +1, Agnes +0 · yarım tayın); UYARILAR KAPI
        /// (2 aday bekliyor), ERZAK (yarım tayın 3 V), İFŞA. <see cref="Names"/>'te değildir: punto taraması (<c>HeldSlipScan</c>) eski üç
        /// fişle kalır.
        /// </summary>
        public static HandoverSlipFacts V014()
        {
            var f = new HandoverSlipFacts
            {
                receiptId = "vardiya-13", shift = 14, copy = 1, alive = 8, capacity = 10,
                supplies = 22.0, suppliesCapacity = 60, suppliesAfter = 19.5,
                production = new SlipProduction { kind = SlipProductionKind.NoOutput, itemType = "armor", maker = "Nell" },
                openApplications = 2,
                healKnown = true,
                watchOpen = true, watchSheet = 1, watchSheets = 1, watchIntel = 0, watchCost = 1, watchGain = 1,
                halfRationLeft = 3,
            };
            f.field.Add(Field("tek", "Agnes", "kit_tek"));
            f.field.Add(Field("emp", "Walter", "kit_emp"));
            f.field.Add(Field("ana", "Quinn", "kit_ana"));
            f.shelter.Add(Shelter("Nell", "craft"));
            // Ek 4 · E3 7d: tasarımın MUTFAK satırı iki satırlı (ad + tek satır ayrıntı; plan §1.7 "MUTFAK bir kişi + tek ayrıntı (durum eki)"):
            // oyunun durum ekiyle (yalnız sunum). Bu olmadan sonraki satırlar tasarımdan bir ayrıntı satırı (24 px) yukarıda kalıyordu.
            f.shelter.Add(Shelter("Robin", "cook", null, SlipPersonState.Hurt));
            f.shelter.Add(Shelter("Victor", BoardLayout.WatchJob));
            f.shelter.Add(Shelter("Margot", "rest"));
            f.shelter.Add(Shelter("Iris", "rest"));
            f.heal.Add(new SlipHeal { name = "Quinn", amount = 1 });
            f.heal.Add(new SlipHeal { name = "Agnes", amount = 0 });
            // Kutu sırası tasarımınki: KAPI (aday bekliyor; biçimci başa ekler), ERZAK, İFŞA
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Rations });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Exposure });
            return f;
        }

        /// <summary>
        /// En kötü gerçekçi fiş (E13; Rev6 · S35): 10 canlı (3 saha + 7 sığınak), en uzun adlar (aday havuzu + sayı eki), her görev ×
        /// olası durum (Core: yatan yalnız dinlenir, kısıtlı yalnız Boşta, yaralı her işe girer), GÖZETİM'de yaralı görevli (dinleme
        /// 0/1 → PAFTA 1), gelişimde bir kişi, üretim; beş uyarı: KARŞI SALDIRI, KAPI (son vardiya), İFŞA (konum çözüldü · 2 vardiya),
        /// SIĞINAK EKSİK 2/3 ve dört parçalı ERZAK (aç 2 V, sürerse Levent 30 ayrılır, yarım tayın 3 V, karartma). Yarım tayında
        /// ayaktaki yaralılar can almaz (+0 · yarım tayın), yatan Gülizar 1 canla kalkar (Core kuralı). Ekran kâğıdı bununla en uzun
        /// hâline uzar; punto taraması fişi bununla da ölçer.
        /// </summary>
        public static HandoverSlipFacts Worst()
        {
            var f = new HandoverSlipFacts
            {
                receiptId = "vardiya-118", shift = 119, copy = 1, alive = 10, capacity = 10,
                supplies = 59.9, suppliesCapacity = 60, suppliesAfter = 60.0,
                production = new SlipProduction { kind = SlipProductionKind.Progress, itemType = "armor", maker = "Nermin 18", done = 0, after = 1, turns = 1 },
                openApplications = 1,
                healKnown = true,
                watchOpen = true, watchSheet = 1, watchSheets = 1, watchIntel = 0, watchCost = 1, watchGain = 1,
                siegeTrust = 1,
                exposurePending = true, exposureShiftsLeft = 2,
                hungryStreak = 2, nextDeserter = "Levent 30", halfRationLeft = 3, blackout = true,
            };
            f.field.Add(Field("tek", "Levent 30", "kit_tek", "armor", FacilityGear.Wire));
            f.field.Add(Field("emp", "Yalcin 12", "kit_emp", "armor", FacilityGear.Wire));
            f.field.Add(Field("ana", "Feride 21", "kit_ana", "armor", FacilityGear.Wire));
            // Kurucunun sırası: cepler (craft, cook, gelişim, GÖZETİM), sonra BOŞTA destesi (yatan ve kısıtlılar sonda)
            f.shelter.Add(Shelter("Nermin 18", "craft", null, SlipPersonState.Hurt));
            f.shelter.Add(Shelter("Zeynep 27", "cook", null, SlipPersonState.Hurt));
            f.shelter.Add(Shelter("Levent 31", PlanningBoardData.DevelopMove, null, SlipPersonState.Hurt));
            f.shelter.Add(Shelter("Kerem 22", BoardLayout.WatchJob, null, SlipPersonState.Hurt));
            f.shelter.Add(Shelter("Gülizar", "rest", null, SlipPersonState.Down, 12));
            f.shelter.Add(Shelter("Mehmet 19", "rest", null, SlipPersonState.Restricted, 12));
            f.shelter.Add(Shelter("Orhan 25", "rest", null, SlipPersonState.RestrictionEnded));
            // İYİLEŞME: yarım tayında ayaktakiler 0 (Orhan 25'in canı da eksik; durum eki önceliği kısıtı yazar), yatan 1 canla kalkar
            foreach (var n in new[] { "Nermin 18", "Zeynep 27", "Levent 31", "Kerem 22" }) f.heal.Add(new SlipHeal { name = n, amount = 0 });
            f.heal.Add(new SlipHeal { name = "Gülizar", amount = 1 });
            f.heal.Add(new SlipHeal { name = "Orhan 25", amount = 0 });
            f.shelterShort = 2; f.shelterShortMax = 3;
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Siege });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Exposure });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.ShelterShort });
            f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Rations, name = f.nextDeserter });
            return f;
        }

        /// <summary>Tasarımın fiş görüntüsü (yalnız V001 ve V031; öteki için null).</summary>
        public static string ReferencePng(string name, bool english)
        {
            string n = (name ?? "").Trim().ToLowerInvariant();
            if (n != "v001" && n != "v031") return null;
            return ReferenceDir + "/devir_fisi_" + n + "_" + (english ? "en" : "tr") + "@2x.png";
        }

        // ================================================================== Play: canlı fişe sunum

        static readonly FieldInfo CloseMachine = typeof(SiginakShiftClose).GetField("machine", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo CloseTray = typeof(SiginakShiftClose).GetField("tray", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo PaperFace = typeof(ShiftReceiptPaper).GetField("face", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo TrayFiled = typeof(EvrakTray).GetField("filedSlip", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Play içinde (yalnız sunum): <paramref name="name"/> fikstürünü odadaki fişin yüzüne (basılı fiş dilde ya da elde, ya da
        /// okunan arşiv fişi), Rev6 K6 ekran kâğıdına (gizliyse de bağlanır, açılınca yerleşir) ve tepsideki kopyaya yazar;
        /// <paramref name="wear"/> ise masanın geç görünüşü fişin vardiyasıyla (<c>CampaignWear.Show(shift, true)</c>; ör. V031 → kupa,
        /// kâğıt yığını). Simülasyon değişmez, komut yazılmaz; bir sonraki <c>game.Changed</c> ya da dil değişimi gerçek fişi geri getirir.
        /// Fişi görmek için önce basıp ele al (A4_R19c_* ve K6 görüntüleri).
        /// </summary>
        public static string Present(string name, bool wear = true)
        {
            if (!Application.isPlaying) return "Play gerekli";
            var facts = Named(name);
            if (facts == null) return "Bilinmeyen fiş fikstürü: " + name + " (" + string.Join(", ", Names) + ")";
            var close = Object.FindFirstObjectByType<SiginakShiftClose>(FindObjectsInactive.Include);
            if (close == null) return "Sahnede SiginakShiftClose yok (W6 sahne adımı)";
            int bound = 0, screen = 0;
            var machine = CloseMachine?.GetValue(close) as ShiftReceiptMachine;
            var paper = machine != null ? machine.Paper : null;
            if (paper != null && PaperFace?.GetValue(paper) is HandoverSlipFace face && face != null) { face.Bind(facts); bound++; }
            var held = paper != null ? paper.Held : null;
            if (held != null && held.Face != null) { held.Face.Bind(facts); bound++; screen++; }
            var tray = CloseTray?.GetValue(close) as EvrakTray;
            if (tray != null && TrayFiled?.GetValue(tray) is HandoverSlipFace filed && filed != null && filed.gameObject.activeInHierarchy) { filed.Bind(facts); bound++; }
            if (wear)
            {
                var campaign = Object.FindFirstObjectByType<CampaignWear>(FindObjectsInactive.Include);
                if (campaign != null) campaign.Show(facts.shift, true);
            }
            string where = paper == null ? "fiş yok" : paper.State.ToString();
            return $"{name}: {bound} yüz yazıldı (ekran kâğıdı {screen}{(held != null && held.Shown ? ", gösteriliyor" : "")}; fiş {where}); vardiya {facts.shift:000}, dil {Corrigible.Core.Loc.Lang}";
        }

        // ================================================================== düz çizim (960 × 1440)

        /// <summary>
        /// Fiş yüzünün düz, dik çizimi: prefab önizleme sahnesinde verilen fikstürle bağlanır, fişin önünden dik (ortografik) kamerayla
        /// <paramref name="width"/> × 1,5·<paramref name="width"/> çizilir (varsayılan 960 × 1440 = tasarım PNG'sinin @2x boyu). Işık:
        /// önizleme sahnesine eklenen tek yönlü beyaz ışık (oda ışığı değil; renk karşılaştırması için değil, yerleşim için). Referans
        /// görüntü varsa yanına konup <c>…_yan.png</c> da yazılır (sol Unity, sağ tasarım). Dil <c>Loc</c> ile geçici değişir.
        /// Bilerek 8 bit LDR (ARGB32 sRGB, sabit 4×): renk ölçümü için değil (renk için oda karesi; Ek 4 · E2 adım 0a).
        /// Işıklı uGUI yazısının önizleme sahnesinde çizimi UNVERIFIED (W3 sapma 6); yazılar görünmüyorsa kare odada alınmalı.
        /// </summary>
        public static string RenderFlat(string name, bool english, string path = null, int width = 960)
        {
            var facts = Named(name);
            if (facts == null) return "Bilinmeyen fiş fikstürü: " + name + " (" + string.Join(", ", Names) + ")";
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return "Fiş prefab'ı yok: " + PrefabPath + " (Aşama 4'ün tek seferlik kurulumu; script silindi)";
            width = Mathf.Clamp(width, 120, 4096);
            int height = Mathf.RoundToInt(width * 1.5f);
            string tag = english ? "EN" : "TR";
            path ??= Path.Combine(OutDir, "A4_R19c_" + name.ToUpperInvariant() + "_" + tag + "_flat.png");

            string previous = Corrigible.Core.Loc.Lang;
            var preview = EditorSceneManager.NewPreviewScene();
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            var active = RenderTexture.active;
            Texture2D tex = null, reference = null, pair = null;
            try
            {
                SiginakTextScan.UseLanguage(english ? Corrigible.Core.Loc.English : Corrigible.Core.Loc.Turkish);
                var go = Object.Instantiate(prefab);
                foreach (var tr in go.GetComponentsInChildren<Transform>(true)) tr.gameObject.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(go, preview);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (!go.activeSelf) go.SetActive(true);
                var face = go.GetComponent<HandoverSlipFace>();
                if (face == null) return "Prefab'ın kökünde HandoverSlipFace yok: " + PrefabPath;
                face.Bind(facts);
                Canvas.ForceUpdateCanvases();

                // Yüz −z'de: kamera önde (−z), +z'ye bakar; üst +y
                var camGo = new GameObject("Slip flat camera") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(camGo, preview);
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.scene = preview;
                cam.orthographic = true;
                cam.orthographicSize = 0.075f;
                cam.aspect = width / (float)height;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 2f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.11f, 0.10f, 1);
                camGo.transform.SetPositionAndRotation(new Vector3(0, 0, -0.5f), Quaternion.LookRotation(Vector3.forward, Vector3.up));

                var lightGo = new GameObject("Slip flat light") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(lightGo, preview);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = Color.white;
                light.intensity = 1.2f;
                light.shadows = LightShadows.None;
                lightGo.transform.rotation = Quaternion.LookRotation(new Vector3(0.15f, -0.2f, 1f).normalized, Vector3.up);

                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                string result = path + (face.Overflowing ? " · TAŞMA" : "") + $" · içerik altı {face.ContentBottomMm:0.0} mm / alt blok {face.FooterTopMm:0.0} mm";

                string refPath = ReferencePng(name, english);
                if (refPath != null && File.Exists(refPath))
                {
                    reference = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (reference.LoadImage(File.ReadAllBytes(refPath)))
                    {
                        pair = SideBySide(tex, reference);
                        string pairPath = Path.Combine(dir ?? "", Path.GetFileNameWithoutExtension(path).Replace("_flat", "") + "_yan.png");
                        File.WriteAllBytes(pairPath, pair.EncodeToPNG());
                        result += " · yan yana " + pairPath;
                    }
                }
                return result;
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                if (reference != null) Object.DestroyImmediate(reference);
                if (pair != null) Object.DestroyImmediate(pair);
                EditorSceneManager.ClosePreviewScene(preview);
                SiginakTextScan.UseLanguage(previous);
            }
        }

        /// <summary>Bütün R19c düz çizimleri (V001, V031 × TR, EN).</summary>
        public static string RenderAllFlat(string dir = OutDir)
        {
            var lines = new List<string>();
            foreach (var n in new[] { "V001", "V031" })
                foreach (bool en in new[] { false, true })
                    lines.Add(RenderFlat(n, en, Path.Combine(dir, "A4_R19c_" + n + "_" + (en ? "EN" : "TR") + "_flat.png")));
            return string.Join("\n", lines);
        }

        /// <summary>İki görüntü yan yana (sol <paramref name="left"/>, sağ <paramref name="right"/> sol yüksekliğine en yakın komşuyla ölçeklenir).</summary>
        static Texture2D SideBySide(Texture2D left, Texture2D right)
        {
            int h = left.height;
            int rw = Mathf.Max(1, Mathf.RoundToInt(right.width * (h / (float)right.height)));
            var pair = new Texture2D(left.width + rw, h, TextureFormat.RGB24, false);
            pair.SetPixels(0, 0, left.width, h, left.GetPixels());
            var scaled = new Color[rw * h];
            for (int y = 0; y < h; y++)
            {
                int sy = Mathf.Min(right.height - 1, Mathf.FloorToInt(y * right.height / (float)h));
                for (int x = 0; x < rw; x++)
                {
                    int sx = Mathf.Min(right.width - 1, Mathf.FloorToInt(x * right.width / (float)rw));
                    scaled[y * rw + x] = right.GetPixel(sx, sy);
                }
            }
            pair.SetPixels(left.width, 0, rw, h, scaled);
            pair.Apply();
            return pair;
        }
    }
}
