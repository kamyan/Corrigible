# Son Şalter · Revizyon 6 · Unity uygulama talimatı

Claude Code için. Tarih: 28 Kasım 2026. Kaynak: "Son Şalter · Revizyon 6" tasarım tuvali (sürüm 56). Ek 1, Ek 2 ve Ek 3 (son hâl) bu belgeye işlendi; tek talimat budur.

Bu paket `Docs/UI_Rev6/uygulama/` klasörüne açılmıştır. Bu belgedeki bütün yollar o klasöre göredir. Proje yolları (`Assets/…`, `Docs/…`) repo köküne göredir.

---

## 0. Görev

Revizyon 6 tasarımını oyuna uygula:

- menü;
- komuta odası;
- baskın tahtası;
- on iki baskın yeri ve şart işaretleri (Ek 1, Ek 3 son hâl);
- EDDY terminali (Ek 2);
- son şalter ve Mars finali (Ek 3);
- son gözden geçirme.

Oyun: "Son Şalter" (EN "Corrigible"). Teknik çerçeve:

- Unity 6, URP, uGUI + TextMeshPro.
- 1920×1080 referans çözünürlük; yalnız fareyle oynanır.
- Sahneler: `Giris` (menü), `DeskGame` (komuta odası), `Baskin` (baskın tahtası; odanın üstüne yüklenir).

**Oyunun bugünkü hâli** (brif Ek 3 §1):

- On iki yerin kuralları, Mars'ın kuralı ve son şalterin akışı oyunda çalışıyor. Motorları yeniden yazma. Keşifte brifle karşılaştır, uyuşmazlığı soruya yaz.
- Oyunda olmayanlar, bu talimatla gelir:
  - Revizyon 6 görünüşünün tamamı;
  - şart işaretlerinin desen, glif ve renk dili;
  - İtki dronu, konteyner, kereste yığını, Mühürleyici ve kalas modelleri;
  - TESSEL'in kendi kiti;
  - Mars'ın kitleri ve sesi;
  - Mars'ın haritadaki yeri;
  - süzülme işareti;
  - damgadan sonra kolun inik, lambanın kırmızı kalması.

Çalışma biçimi:

1. **Aşama 0 · Keşif.** Önce projeyi tara ve tasarımın her parçasını mevcut kodla eşleştir. Bu aşamada kodu değiştirme.
2. **Aşama 1–8 · Uygulama.** Sonra aşama aşama uygula. Her aşamanın sonunda dur, raporu yaz, geliştiricinin onayını bekle.
3. **Kurallar.** Oyun kurallarını, sayılarını ve oyuna giren adları ve metinleri değiştirme (brif Ek 3 §5).
   - Tek davranış değişikliği: damgadan sonra kol inik ve lamba kırmızı kalır (Aşama 7).
   - "Öneri" işaretli her şey varsayılandır ve bir ayar ya da token arkasında durur (§8).
4. **Belirsizlik.** Emin olmadığın bir şeyi `Docs/UI_Rev6/ACIK_SORULAR.md` dosyasına yaz. O arada karedeki hâli uygula ve devam et.

---

## 1. Paket

```
PROMPT.md                 bu belge (tek talimat)
BENIOKU.md                geliştirici için kısa not
tokens/ek3_tokens.json    Ek 3 token yaması: rules.*, kits.mars, kits.jk, kits.sea.wings (Aşama 1)
kareler/                  hedef görüntüler (1920×1080; bileşen sayfaları daha uzun)
  menu/  oda/  baskin/  ek1/  ek2/  final/  bilesen/  ozet/
notlar/KARTLAR.md         her karenin tasarım notları: ölçü, durum, metin, renk
notlar/TABLOLAR.md        özet, kararlar, gözden geçirme, durum tabloları, token önerileri, model listesi, gerekçe
notlar/kart_dizini.json   kart adı → görsel dosyaları
notlar/brif/              Revizyon 6 brifi ve üç eki (kopya; repodaki asılları da geçerli)
modeller/                 GLB (1 birim = 1 kare; salter/ 1 birim = 1 m) + manifest.json
kaynak/three/             kareleri üreten three.js kaynakları (salt okunur referans)
kaynak/isaretler/         13 kuralın şart işareti dokuları, SVG: <kural>_kalici|gelecek|olay.svg
kaynak/glifler/           tur şeridi glifleri (kural_*.svg) ve makine glifleri (makine_*.svg); beyaz, boyanarak kullanılır
```

- **Kart adı.** Kart adları tuvaldeki dosya adlarıdır (`K8A-oku`, `R10`, `E-bant`, `S-durum` …). `notlar/KARTLAR.md` içinde her kartın başlığı `### <kart> — <ad>` biçimindedir.
- **Model ve kaynakların niteliği.** Modeller ve three.js kaynakları maket ve referanstır. Geometri, renk ve ölçü için doğrudur; üretim bütçesine uyması için yeniden kurulabilir (§6).

---

## 2. Doğruluk sırası

Kaynaklar çelişirse üstteki geçerlidir:

1. Bu belge: özellikle §3 Değişmez kurallar ve §4 Eskimiş içerik.
2. Brif Ek 3: `notlar/brif/BRIEF_rev6_ek3_son_hal.md`.
   - Kesindir.
   - Ek 1 ya da Ek 2 ile çelişirse Ek 3 geçerlidir.
3. `notlar/TABLOLAR.md`:
   - **Gozden-gecirme** ve **Kararlar**;
   - **S-kararlar** (Ek 3: sol sütun kesin, sağ sütun öneri);
   - **E1D-kararlar** (Ek 1 devamı);
   - **C-sart-token** (Ek 3 token önerisi).
   - KARAR VERİLDİ ve "kesin" maddeleri kesindir.
   - "Öneri" maddeleri karelerde uygulanmış varsayılandır. Değerini tek bir token ya da ayarın arkasında tut (§8).
4. `notlar/KARTLAR.md`: karenin kendi notları. Yeni kart eskisinin önüne geçer. Sıra:
   1. Ek 3 kartları: S-durum, S1–S6, S-1212, S-damga, S-harita, S-ifsa, A13, A13B, A13C, MK, MK-kanatlar, A10B, TK, MDL-ek3, C-sart ve A1–A12'nin Ek 3 hâli;
   2. Ek 1 devamı (A9–A12, AK1, AK2);
   3. gözden geçirme;
   4. Ek 2;
   5. Ek 1;
   6. R, K ve M kareleri;
   7. bileşen sayfaları.
5. Brifler, kural ve mekanik için: `notlar/brif/`.
   - Repodaki asıllar: `Docs/UI_Rev6/BRIEF_rev6.md`, `Docs/UI_Rev6/BRIEF_rev6_ek1_baskin_yerleri.md`, Ek 2 ve Ek 3 dosyaları.
   - Briflerin gösterdiği motor belgeleri: `Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md` §B.9, `Docs/BASKIN-MEKANLARI.md` §3 ve §7, `Docs/TESIS-BASKINLARI-TASARIMI.md` §2.4 ve §10.
6. Bileşen, durum, token ve model sayfaları (`TABLOLAR.md`). Başlarındaki ESKİMİŞ notu geçerlidir.
7. Kareler: görünüşün hedefi.
8. `modeller/`, `kaynak/three/`, `kaynak/isaretler/`, `kaynak/glifler/`: tam ölçü, renk ve yerleşim değerleri.

İki kural her zaman geçerli:

- **Görüntü ve not.** Bir kare ile notu çelişirse not geçerlidir.
- **Tasarım ve oyun kodu.** Tasarım ile oyun kodu çelişirse oyun kuralı ve sayısı geçerlidir (istisna: Aşama 7'deki kol inik / lamba kırmızı). Görünüşte tasarım geçerlidir.

---

## 3. Değişmez kurallar

**Dil**

- Türkçe kaynak dildir, İngilizce çeviridir. Her ekran iki dilde çalışmalı.
- İngilizce metin %30'a kadar uzun olabilir. Punto küçülmez, satır sarar.
  - Tek satırlık plakada önce iç pay daralır, sonra harf aralığı en çok 0,5 px azalır. Punto yine küçülmez.
- Çevrilmeyenler:
  - YZ adları (WAYPOINT, HEADWATER, VERITY, QUORUM, BOREALIS, EMBER, CAIRN, SOLACE, PARAGON, TESSEL, EDDY, HALCYON) ve son YZ LODESTAR;
  - kişi adları;
  - "DİL · LANGUAGE", TÜRKÇE / ENGLISH.
- Başlık: TR "SON ŞALTER", EN "CORRIGIBLE".
- Yer ve kanat adları Türkçe yazılır, İngilizceye çevrilir.
- Ondalık ayırıcı: TR'de virgül, EN'de nokta.
- Hiçbir yerde KATAR 07, DÜN, BAKICI kullanılmaz. WAYPOINT'in "Katar"ı (sevkiyat treni kuralı) ayrı bir şeydir ve kalır.
- Gerçek kurum adı, amblemi ve bayrağı kullanılmaz.
- Mars ve LODESTAR şalter çekilene dek hiçbir metinde, haritada ya da kartta geçmez. Mühürlü plaka yalnız bölge sayısını verir.

**Okunurluk.** Ölçüler 1920×1080'de, nesnenin okunduğu pozdadır:

| Öğe | En küçük |
|---|---|
| Gövde | 18 px |
| İkincil | 14 px |
| Kart adı | 18 px |
| Kart değeri | 14 px |
| Kalam (el yazısı) | 15 px |

**Renk anlamı**

| Renk | Anlam |
|---|---|
| Kırmızı | Yalnız YZ ve tehdit |
| Amber | Uyarı |
| Mavi #1A4789 | Yürüyüş, seçim, geri alınan |
| Yeşil | İyi ve "yapılabilir" |
| Sarı #F5D646 | Rehber |
| #854005 | Kalkan ve kopya niyeti |
| Şart şeritleri (öneri, `rules.family`): A hareket mor #7A44C8 · B ısı gülkurusu #CB57B5 · C ortam camgöbeği #13909A | Baskın yeri kuralının türü; kuralın kimliği desende ve glifte (Aşama 5) |

Renk tek başına anlam taşımaz; kelime ve biçim de ayırır.

**Etkileşim**

- Her işlevin tıklanan bir nesnesi vardır.
- Komuta odası ekrana klavye ipucu yazmaz; baskın tahtası tuş ipuçlarını yazar.
- Sağ tık ve Esc bir seviye geri gider. MASA tuşu doğrudan K1'e döner.
- Okumak ve kâğıdı ele almak zamanı ilerletmez. Zaman yalnız devir fişi EVRAK'a bırakılınca ilerler.

**Bilgi gizliliği**

- Aynı kademedeki insanla sızmacı arasında hiçbir görsel fark olmaz.
- Devir fişi geleceği açıklamaz.
- Bina planı paftasında robot ve niyet çizilmez.

**Rehber**

- İşaretçi tıklamayı yutmaz.
- Not ekranın bir köşesinde durur. Hedefi örterse karşı köşeye kaçar.

**Teknik**

- Poz başına en çok 4 gölgeli ışık (Spot).
- Kare süresi medyanı ≤ 16,7 ms.
- Üçgen bütçesi: büyük nesne ~4.000; kit parçası 200–320; büyük kural nesnesi (vinç, asansör, yürüyen yol) ≤ ~4.000.
- Kit karosu başına en çok 3 renderer (gövde atlası, metal, alfa).
- Kit parçalarında emission yok. Lamba ve makine gözü emission kullanabilir.
- Özel shader yok. İstisna: baskın kalemi (mevcut). UV kaydırma serbesttir.

**Paket modelleri**

- Kapsam: Leartes "Cold War Underground Bunker" (`Assets/LeartesStudios/ColdWarUndergroundBunker`) ve daktilo paketi (`Assets/Typewriter`).
- Geometrileri ve dokuları değişmez; yerleri ve ölçekleri serbesttir.
- Bizim modellerimiz yeniden tasarlanabilir.

**Metin yüzeyleri**

- Dünya metinleri World Space tuvalde: 1 birim = 1 mm, ışıksız.
- Ekran kâğıtları ekran üstü tuvalde.

**Kit kabul kapısı (baskın kitleri)**

| Ölçüt | Değer |
|---|---|
| Duvar bloğu | İki katlı; ayak izi 0,94 kare; düz üst 0,56 |
| Süs | Yalnız batı, güney ve üst yüzde (kameranın gördüğü yüzler) |
| Çeşitler | Düz blok, köprü, çeşit, ayrık blok |
| Üst yüz | L* 58–74, C* ≤ 22 |
| Yan yüz | L* ≥ 40 |
| Kanal | L* ≤ 30 |
| Ayrılmış renklere ΔE00 (#1A4789, #3D7BE0, kırmızılar, #854005, #F5D646, şart şeritlerinin işaret renkleri) | ≥ 20 (karelerde ≥ 20,7) |
| Ahşaba ΔE00 (raid_tokens.json → kits._rule) | ≥ 15 (karelerde ≥ 17,7) |

**Portreler**

- Kaynak: Unity Asset Store paketi "296 Unique NPC Portraits".
- Karelerdeki portreler yer tutucudur.
- Her kişiye bir portre atanır ve oyun boyunca değişmez.
- Kademe portreden okunmaz.

**Kareye özgü yazılar.** Bazı yazılar yalnız karede görünür, oyuna girmez:

- "örnek içerik" notları;
- kare başlıkları;
- tuval notları.

---

## 4. Eskimiş içerik

Tasarım ilerlerken bazı kararlar değişti. Aşağıdakileri **uygulama**; sağdaki geçerlidir.

**Revizyon 6 ve Ek 1–2**

| Eskimiş | Geçerli |
|---|---|
| Menüde kapı, zil, interkom, kapı çarkıyla giriş dizisi (brif §4.1, Gerekçe, Durum-baskın MENÜ, Model listesinde menü SM_Door) | Kapısız sahanlık. Saat grubu (DEVAM · YENİ HAREKÂT) ve dolap grubu (AYARLAR · ÇIKIŞ) yan yana. Giriş dizisi kapısız (M3). Kararlar 4 |
| Baskın tahtası keçe + kontrplak + ozalit (brif §4.3, Gerekçe) | Çelik saha masası, açık gri çelik pafta (R01–R10). Kararlar 5 |
| Baskında telsiz masası: YAYINDA lambası, makaralı teyp | YAYINDA → TELSİZ düğmesinin lambası; KAYIT → antetteki 01/02/03 kutuları; saha günlüğü → L ile açılan çekmece (C-hud) |
| K4'te EĞİTİM alanı ya da REVİR ÇİZELGESİ (Gerekçe, Token, Model) | REVİR kalktı. İŞ EMRİ sola genişledi. KARAKTER GELİŞTİRME depo rafının altında (K4). Kararlar 1 |
| VERITY'de gri çelik dolaplar | İki katlı veri bloğu (altta kiralık kasa, üstte delikli dolap), köprü, tek duranı çelik kasa (Aşama 4 · VERITY kiti; R01) |
| HEADWATER: su arıtma; filtre tankı, kimyasal varil paleti, sel kepengi | Ek 1: kereste fabrikası kiti. Kareler: R10, A2, Baskin-ortamlari |
| Her YZ'ye ayrı makine modelleri (VERITY sunucu rafı, HEADWATER pompası …) | Makineler bütün YZ'lerde ortak: BAKIM ROBOTU, DRON, TAŞIYICI, HAVAN. İmza makineleri ayrı (Ek 1, Ek 3) |
| EDDY: sel basmış çarşı, Girdap (Ek 1 §4.9, A6 eski hâli) | Ek 2: havalimanı terminali, yürüyen yol (E1–E3). A6 kartının görseli E2'dir |
| Token type.edgeLine 18 px | 19 px (Kararlar 9, K1, gözden geçirme) |
| K23 ve OP karelerinde HEADWATER binası "arıtma tesisi" | "Kereste fabrikası" (Ek 1). Karelerde düzeltilmedi; Unity'de düzelt |
| WAYPOINT "lojistik deposu" önerisi: kafesli araba, rampa kapısı (Baskin-ortamlari karesinin WAYPOINT sütunu) | Ek 1 sevkiyat katarı kiti (AK1, A10) |
| PARAGON kaynak kolu (bugünkü olay nesnesi) | Robot kol (A12) |

**Ek 3 ile değişenler**

| Eskimiş | Geçerli |
|---|---|
| Son şalter: 5. vardiyadan sonra gönüllü ÇEKİLME / TAHLİYE; "5. vardiyadan önce mühürlü"; plaka "çekilirse: …"; ÇEKİLDİ ve TAHLİYE damgaları, emirleri ve raporları (eski KLS, brif §2 madde 8–9, Ek 1) | Şalter harekât boyunca mühürlü, 12/12'de açılır, çekilince Mars finali başlar. ÇEKİLME ve TAHLİYE yok (Aşama 7) |
| Son şalter plakası üç satır (SON ŞALTER · durum · neden): "MÜHÜRLÜ · 07/12", "AÇIK · ÇEK · kapağı kaldır, kolu indir", "MÜHÜRLENDİ · 11/12", "FİNAL · KANAT n/3" | İki satır: SON ŞALTER + durum satırı ("mühürlü · 7/12 bölge", "açık · çek", "kanat 2/3 · İFŞA 4/6" …). Neden, üzerine gelme etiketinde ve telekste (Aşama 7) |
| Damgadan sonra CRT'de "BEKLİYORDUM.", "HAT 00 · PHOBOS · GECİKME 14 DK", alt plaka "HAT AÇIK · GERİ ALINMAZ", emirde el yazısı kurgu cümlesi, ikmal kapsülü kurgusu | Işıklar bir an söner, teleks LODESTAR satırını alarm olarak basar; CRT ipucu "YÖRÜNGE HATTI · KANAT n/3"; emir kâğıdında Ek 3 metinleri (Aşama 7) |
| Son YZ için "SON YZ" geçici etiketi, yedek ad TETHER; mıknatıs dronu (`makine/miknatis_dronu.glb`) | LODESTAR (kesin); İtki dronu (`makine/itki_dronu.glb`) |
| Mars kuralı yalnız AĞIRLIKSIZLIK ("ÇARPAR −1", "SÜZÜLÜR · n KARE"); hedefler oksijen kasası ve reaktör bağlantısı | AĞIRLIKSIZLIK VE FIRTINA (şerit FIRTINA); hedefler İkmal sandığı, İkmal sandığı, Çekirdek (Aşama 7) |
| 12/12'den sonra kuşatma sürer, bir sektör düşerse yeniden mühür | 12/12'den sonra YZ alarmı donar; yalnız 12/12'den önce kurulmuş kuşatma bırakılır ya da kaybedilirse "mühürlü · 11/12 bölge" |
| İFŞA yuvasında "FİNAL SAATİ"; KONUM ÇÖZÜLDÜ'de "son şalter TAHLİYE" (Durum-oda eski satırı) | "AÇIK HAT · FİNAL" / "İFŞA n/6"; 6'da "KONUM ÇÖZÜLDÜ · n VARDİYA KALDI"; teleks "son baskın ya da sorgu" |
| Son rapor başlığı "BEDELLİ ZAFER · 12/12 bölge"; "çekirdek susturuldu"; SİCİL'de "en yüksek İFŞA" (eski FIN, S6) | "Hat kesildi. Mars susuyor." ve slogan "AĞA BAĞLANMA · ANALOG KAL"; KIRILMA ANLARI; SİCİL'de "İfşa (şalter çekilirken)" (S6, S6-tonlar) |
| Şart işaretlerinin hepsi mor; olay turunda üçgen glif; hep açık kurallarda ince mor kenar | Üç hâl, desen ve glif dili, renk ailesi önerisi (Aşama 5 · Şart işaretleri; C-sart) |
| Şart kartı adları OLUK, SU, SOĞUK, BULUT; Mars AĞIRLIKSIZLIK | DÖKÜM OLUĞU, SU BASMIŞ BÖLME, SOĞUK KORİDOR, SÖNDÜRME BULUTU; Mars AĞIRLIKSIZLIK VE FIRTINA |
| EMBER ve PARAGON bina adı "açık"; TESSEL "Liman kontrol kulesi" | Akaryakıt deposu, Otomobil fabrikası; "Kontrol kulesi" |
| EDDY kanatları "Yürüyen yol iskelesi · Bagaj ayrıştırma holü" (Ek 2 önerisi, E-token) | Gidiş holü · Kapı iskelesi · Bagaj holü |
| WAYPOINT dönüşünde "ATLAR" çipi (E1D-kararlar 2) | "TAKİP EDER" ve geçit çubuğunda AYIR (A10B) |
| Oyundaki yer tutucular: konteyner için arşiv rafı, kereste yığını için kalas, İtki dronu için dron parçası; TESSEL kit dokusu ve metinleri çip fabrikasından; Mars varsayılan kit, sessiz | Kendi modelleri ve kitleri (Aşama 5.15–5.16, Aşama 7) |

**Kapsam dışı.** Aşağıdakileri uygulama:

- **Baskın ekranı önerileri** B1–B3 ve B-karşılaştırma (MAKET, TELSİZ HARİTASI, FOSFOR): beklemede.
- **Malzeme alternatifleri** BY1–BY7 ve BY-model: çelik seçildi; modeller R karelerinde.

**Bütün hâllerin karesi var.** WAYPOINT dönüşü A10B'de; Mars görev fişi ve paftaları S-harita'da; Mars'ın üç kanadı A13C, A13B, A13 ve MK-kanatlar'da.

---

## 5. Kareler ve notlar

| Sahne | Kareler | Notlar |
|---|---|---|
| Menü | `kareler/menu/` M0, M0-EN, M1, M2, MS, M3 | KARTLAR.md · MENÜ |
| Komuta odası | `kareler/oda/` K1, K1-rehber, K1-EN, K23, K23-EN, K4, K4_sade_oneri, K6, K8-amber, K8-yesil, K8A, K8A-oku, K8R, K9, KLS, OP, FIN | KARTLAR.md · KOMUTA ODASI |
| Baskın | `kareler/baskin/` R01–R10, R02-EN, Baskin-ortamlari, MDL-makine, MDL-nesne, MDL-ek3 | KARTLAR.md · BASKIN TAHTASI |
| On iki yer | `kareler/ek1/` A1–A5, A7–A12 (Ek 3 etiketleri), A10B; kit sayfaları AK1, AK2, TK | KARTLAR.md · EK 1 |
| Ek 2 | `kareler/ek2/` E1, E2, E3, E-kit, E-bant_sayfa + 9 kesit | KARTLAR.md · EK 2 |
| Son şalter ve Mars | `kareler/final/` S-durum, S1-muhurlu, S2-acik, S-1212, S3-emir, S-damga, S4-damga-sonrasi, S-harita, S5-final, S-ifsa, A13C, A13B, A13, MK, MK-kanatlar, S6-son-rapor, S6-tonlar, S-model, S-once-sonra | KARTLAR.md · SON ŞALTER VE MARS FİNALİ |
| Bileşenler | `kareler/bilesen/` C-kagit1, C-kagit2, C-kisi, C-plaka, C-hud, C-isaret, C-sart | KARTLAR.md · BİLEŞEN |
| Özet | `kareler/ozet/Gozden-gecirme.png` | TABLOLAR.md |

Karelerle ilgili notlar:

- Komuta odası kareleri oyunun ekran görüntüleri üstüne boyanmıştır. Bu karelerdeki yeni modeller (belge çekmecesi, damga rafı …) için ölçüler `notlar/TABLOLAR.md` → Model tablosundadır.
- Menü, baskın ve son şalter kareleri `kaynak/three/` ile üretildi; ölçüleri oradan oku.
- KLS ve FIN kartlarının görseli artık S1 ve S6'dır (son şalter ve Mars son raporu).

---

## 6. Modeller (`modeller/`)

- **İçerik ve bütçe.** `modeller/manifest.json` her model için şunları verir: dosya, Türkçe ad, maket üçgeni, mesh ve malzeme sayısı, emission var mı, boyut (kare).
- **Gruplar:**
  - `ortak/`: ortak tahta parçaları, uzman taşları, köpek (kepenkler tesis kitlerinde);
  - `makine/`: ortak makineler ve imza makineleri;
  - `VERITY/`, `HEADWATER/`, `TESSEL/`, `CAIRN/`, `EMBER/`, `SOLACE/`, `EDDY/`, `QUORUM/`, `BOREALIS/`, `WAYPOINT/`, `HALCYON/`, `PARAGON/`, `MARS/`: bina kitleri (duvar, duvar2/3, köprü, kanal, gedik molozu, giriş kapısı);
  - `kural/`: kural nesneleri;
  - `salter/`: son şalter gövdesi ve takılıp çıkan parçaları (aşağıda **Son şalter**).
- **Ek 3 modelleri:**

  | Model | Dosya | Bugünkü yer tutucu |
  |---|---|---|
  | İtki dronu (LODESTAR imzası) | `makine/itki_dronu.glb` | dron parçası |
  | Mühürleyici (TESSEL imzası) ve kalas | `makine/muhurleyici.glb`, `kural/kalas.glb` | ortak makine, bugünkü kalas |
  | Konteyner (askıda, inmiş) | `kural/konteyner.glb`, `kural/konteyner_inmis.glb` | arşiv rafı |
  | Kereste yığını (normal, yanıyor) | `kural/kereste_yigini.glb`, `kural/kereste_yigini_yaniyor.glb` | kalas |
  | TESSEL kiti (jk) | `TESSEL/duvar2.glb`, `kopru.glb`, `gedik_molozu.glb`, `kanal_elektrikli_3kare.glb` (+ duvar, kanal, giriş) | çip fabrikası kiti |
  | Mars kanat kitleri | `MARS/*` (Yaşam halkası), `MARS/reaktor_*`, `MARS/cekirdek_*` | varsayılan kit |
  | Çekirdeğin hâlleri | `kural/cekirdek_2x2.glb`, `cekirdek_2x2_hasarli.glb`, `cekirdek_2x2_dustu.glb` | — |
- **İçe alma.** GLB'yi glTFast (`com.unity.cloud.gltfast`) ile içe al; projede yoksa paketi ekle.
  - Birim: 1 GLB birimi = 1 kare. Projedeki kare ölçüsüne ölçekle.
  - Süslü yüzler kameraya bakmalı: üç.js'te batı −x, güney +z. glTFast Z'yi çevirir; tahtada süslü yüz kameraya bakmıyorsa prefab kökünü döndür.
- **Üretime indirme.** Maket üçgenleri bütçeden yüksek olabilir. Üretimde:
  1. Her parçayı karo başına ≤ 3 renderer'a birleştir.
  2. Dokuları atlasla.
  3. Bütçeye indir. Bütçe: `TABLOLAR.md` → Model listesi ve `KARTLAR.md` → E-kit tablosu; VERITY için Aşama 4.
  4. Tutamak, tekerlek, kıvrım ve yazı dokuya iner.
- **Model yenilemesi.** Makineler ve tahta nesneleri aynı renk, siluet ve ayak iziyle yeniden yapıldı (kartlar MDL-makine, MDL-nesne; bütün baskın kareleri yeni modellerle).
  - Malzeme: boyalı metal, kenar aşınması, alt kir, çizik; büyük yüzde panel derzi ve köşe perçini. GLB'de renk, pürüzlülük/metal ve normal dokusu gömülü.
  - Yürür takım: tekerlek lastik, sırt, çelik jant ve cıvata; palet sırtlı kayış, dört makara ve çamurluk.
  - Üretimde dokular atlasa iner; derz, perçin ve sırt normal haritada kalır, geometri eklenmez.
- **Son şalter** (`modeller/salter/`; kartlar S-model, S-once-sonra). Birim metre (kare değil); kök arka plakanın arka yüz merkezi; +Z duvardan dışarı.
  - `son_salter.glb` gövdedir. Düğümler:
    - `kapak`: menteşe pivotu, X'te döner; kapalı 0, açık −1,45 rad;
    - `kol`: Y'de 0,187 m aşağı kayar (yukarı = kapalı devre I, aşağı = O);
    - `lamba` ve camı `lamba_cam`: yayılım rengi sönük, amber #FFA53A, kırmızı #FF3A22;
    - `arka_plaka`, `kutu`, `plaka` (GERİ ALINMAZ yazılı küçük plaka).
  - Takılıp çıkan parçalar ayrı GLB ve aynı kökte: `son_salter_bant`, `son_salter_bant_dusmus`, `son_salter_muhur`, `son_salter_muhur_kesik`, `son_salter_tabela` (boş; iki satır metin TMP ile).
  - Durum eşlemesi Aşama 7'deki tabloda. Kareler (KLS, S1–S5) bu modelden çizildi; kamera `kaynak/three/cam_kls.json` ve `cam_k1.json`.
- **Kepenk levhaları.** GİRİŞ, GEÇİT, ÇIKIŞ levhası modelin dokusunda gelir. Unity'de dünya metni (TMP) yap.
  - EN karşılıkları: ENTRY, GATE, EXIT.
- **Kaynak kod.** Modellerin üretildiği kod `kaynak/three/` içindedir:
  - `bmodels.js`, `smodels.js`, `rmodels.js`: ortak parçalar ve makineler;
  - `senv.js`: VERITY ve HEADWATER ortamı;
  - `sk.js`: Ek 1 ve Ek 2 kitleri ve kural nesneleri; TESSEL'in kendi kiti (jk) ve kalas;
  - `sig.js`: imza makineleri;
  - `sk2.js`: VERITY, WAYPOINT, HALCYON, PARAGON ve Mars kitleri (MARS, MARS_R reaktör, MARS_C çekirdek); kural nesneleri (CO₂ memesi, bulut, robot kol, hurda, çekirdek ve hâlleri); imza makineleri (zırhlı dron, Tampon, çapa robotu, montajcı, İtki dronu, Mühürleyici);
  - `sastates.js`, `sastates2.js`: bütün baskın karelerinin durumları (A1–A13, A10B, A13B, A13C, E1–E3, kit sayfaları, MKY/MKR/MKC, TK); `LANE` (şart şeritleri);
  - `kls.js`: son şalter ve masa kareleri: `plate2`, `hoverTag`, `shake`, `telex`, `orderPaper`, `lightsOut`, `orbitChart2`, `ifsaKLS`, `ifsaK1`, `finMars`, `k23Mars`;
  - `sboard2.js` (`ruleTex`, `rulePat`), `sa.js` (`rchip`, `rArrow`, `rdmg`, makine glifleri `ICO`), `sui2.js` (şart kartı, tur şeridi, geçit çubuğu): şart işaretleri ve HUD;
  - `mk_csart.py`: C-sart bileşen sayfasının çizimi (`glyph`, `tile`); `kaynak/isaretler` ve `kaynak/glifler` bundan üretildi;
  - `mmat.js`: makine ve nesnelerin ortak malzemesi (boyalı metal, derz, perçin, sırtlı lastik, ızgara);
  - `salter.js`: son şalter modeli, durumları ve kare kamerasıyla çizimi.
- **Yüksek üçgenli maketler.** Bulut (12.600) ve çekirdek (10.900; hasarlı 13.300, düştü 14.600) maketi yalnız görünüş içindir: bulutu 3–5 billboard ya da parçacıkla, çekirdeği ve hâllerini ≤ 4.000 üçgenle kur. İmza makineleri bugünkü makine bütçesine iner.
- **Paket modelleri** (masa, kapı, CRT, telsiz, lamba, ayarlar kutusu SM_PowerBox3 …) burada yok. Projede zaten var.

---

## 7. Aşamalar

Her aşamada şu sırayla çalış:

1. **Plan.** İlgili kartları oku (`KARTLAR.md`), değişecek dosyaları ve planı rapora yaz.
2. **Uygula.** Küçük adımlarla uygula. Projede sürüm denetimi varsa her alt adımı ayrı kayıt olarak işle; kayıt mesajları Türkçe.
3. **Doğrula.** Aşama 1'de kurulan araçları çalıştır: ekran görüntüsü, okunurluk denetimi, renk kapısı. Projede test varsa testleri de.
4. **Rapor.** `Docs/UI_Rev6/rapor/asama<n>.md` dosyasına yaz:
   - ne değişti;
   - hangi dosyalar;
   - kare ile oyun görüntüsü yan yana (yollarıyla);
   - açık kalanlar.
5. **Dur.** Onay gelmeden sonraki aşamaya geçme.

### Aşama 0 · Keşif ve eşleme (kod değişmez)

Çıktı: `Docs/UI_Rev6/UYGULAMA_HARITASI.md`. İçeriği:

1. **Sahneler ve pozlar.**
   - `Giris`, `DeskGame`, `Baskin` sahneleri.
   - Kamera poz sistemi (M0–M3, MS; K1–K9, KLS, K8A/K8R/K8D).
   - Giriş dizisi ve sahne geçişleri.
2. **Veri.**
   - `tokens_siginak.json`, `raid_tokens.json` (bilinen yer: `Assets/Corrigible/Desk/Data/Sade/raid_tokens.json`), `tokens_sade.json`.
   - Sürüm numaraları; anahtar işaretleme düzeni (`_new_1_3`, `_changed_1_3`, `_was_1_3`).
3. **Yerelleştirme.** TR/EN nasıl çalışıyor; dünya metinleri, plakalar, kâğıtlar.
4. **UI.** TMP font varlıkları ve fallback'ler:
   - Courier Prime, Libre Franklin, Kalam, Big Shoulders Stencil;
   - IBM Plex Mono: baskın tahtası etiketleri.
5. **Baskın.**
   - Tahta kurucu: kare, kit, kapı, nesne, makine ve işaretlerin nasıl üretildiği.
   - Kit tanımları (`kits.*`; kimlikler: `jk` TESSEL, `sea` EDDY, `mars`), kural ve şart sistemi.
   - Şart işaretleri bugün yer tutucu renklerle çiziliyor (istif mor, fırtına turuncu, soğuk koridor çelik mavisi, su deniz mavisi, döküm bakır). Nasıl çizildiklerini ve tur şeridi glifini bul.
   - On iki yerin ve Mars'ın kural motoru (oyunda): brif Ek 3 §3–§4 ile karşılaştır, farkları listele.
   - Yer tutucu modeller: İtki dronu = dron parçası, konteyner = arşiv rafı, kereste yığını = kalas; TESSEL kiti (`jk`) çip fabrikası dokusu ve metinleri; Mars varsayılan kit, ses yok.
   - HUD, niyet, yürüyüş yolu, oda geçişi, savunma kipi.
6. **Komuta odası.** Sayaçlar, teleks/alt kenar satırı, harita etiketleri, pano (K4), belge çekmecesi, kabul tezgâhı, damga rafı, rehber (35 adım). Son şalter:
   - durum makinesi (damgadan sonra kol bugün yukarı kalkıyor);
   - plaka ve üzerine gelme metinleri, BAĞLANTI EMRİ;
   - harita ve görev fişi (Mars bugün haritada yok);
   - İFŞA şeridi, son rapor.
7. **Eşleme tablosu.** Her kart için (`notlar/kart_dizini.json` sırasıyla) dört sütun:
   - ilgili sınıf, prefab ve veri;
   - bugünkü hâl;
   - yapılacak değişiklik;
   - risk.
8. **Sorular.** Projede bulunamayan ya da tasarımla çelişen her şey `Docs/UI_Rev6/ACIK_SORULAR.md` dosyasına.

Kabul: harita her kartı kapsar; hiçbir dosya değişmemiştir.

### Aşama 1 · Ortak temel

1. **Tokenlar 1.4.**
   - `TABLOLAR.md` → Token ve E-token tablolarını dosyalara işle (§4'teki düzeltmelerle).
   - Projenin işaretleme düzeniyle: `_new_1_4`, `_changed_1_4`, `_was_1_4`.
   - Bu belgedeki ölçüler de tokena girer: Aşama 2 (menü), Aşama 3 (teleks şeridi, K1, K8A-oku), Aşama 4 (VERITY kiti), Aşama 5 (şart işaretleri), Aşama 7 (son şalter plakası, Mars).
   - `kits.sea` anahtarının adı korunur. Eski değerleri dosyadan doldur.
   - `tokens/ek3_tokens.json`'u işle (tablosu TABLOLAR → C-sart-token):
     - `rules.*` yeni grup: şart şeritleri, hâller, kural başına desen ve glif;
     - `kits.mars` yeni;
     - `kits.jk` (TESSEL) ve `kits.sea.wings` değişti.
   - Kodda şart renkleri ve desenleri yalnız `rules.*`'tan okunur; sabit renk kalmaz.
2. **Yerelleştirme anahtarları.** Kartlardaki bütün yeni metinler TR/EN: plakalar, etiketler, şart kartları, üzerine gelme kartı satırları, hover etiketleri.
   - Yer ve kanat adları (EN dahil) brif tablolarından gelir.
3. **Okunurluk denetimi.** Editör aracı "Rev6/Okunurluk":
   - Her pozda, 1920×1080'de, görünen her TMP metninin ekrandaki punto yüksekliğini ölçer. Dünya metinlerinde izdüşümle ölçer.
   - §3'teki eşiklerin altındakileri listeler.
   - Çıktı: `Docs/UI_Rev6/rapor/okunurluk.md`.
4. **Ekran görüntüsü aracı.** "Rev6/Kareler":
   - Her poz ve durum için 1920×1080 PNG: `Docs/UI_Rev6/uygulama_kareleri/`.
   - Aynı adlı hedef kareyle yan yana bir HTML dizini: `Docs/UI_Rev6/uygulama_kareleri/index.html`.
5. **Renk kapısı.** Editör aracı "Rev6/Renk kapısı":
   - Kit malzemelerinin taban renkleri için L*, C* ve ΔE00 (CIEDE2000) hesaplar; §3 tablosuna göre geçer/kalır.
   - Doku ortalaması, ana dolgu renkleri ayrı ayrı.
   - Şart şeritlerinin işaret renklerini de ayrılmış renklere göre ölçer (C-sart notu: B en yakın YZ kırmızısına 31, C yürüme mavisine 26; A, Ek 1/2 moru, ekip mavisine 19, desenle ayrılır).

Kabul: araçlar çalışır, ilk çıktıları rapora eklenmiştir. Okunurluk raporu bugünkü ihlalleri listeler; düzeltme sonraki aşamalarda.

### Aşama 2 · Menü (`Giris`)

Kareler: M0, M0-EN, M1, M2, MS, M3.

**Sahne**

- Kapı yok.
- Başlık "SON ŞALTER" duvarda, stencil sprey. Altında "SIĞINAK 07 · KYGA SİVİL SAVUNMA"; EN "SHELTER 07 · KYGA CIVIL DEFENCE".
- Altyazı ölçüsü: büyük harf yüksekliği 33 mm (1920×1080'de ~24 px); harf aralığı puntonun %15'i; yerden 2,294 m.
- Soldan sağa: kart rafı (V.014), puantaj saati (PUANTAJ), boş kart rafı (V.001), AYARLAR dolabı, ÇIKIŞ ana şalter kutusu (paket SM_PowerBox3 gövdesi).
- Doğal objektif: ≈43 mm, göz hizası 1,64 m, dikeyler dik.
- Eskime: su izi, pas akıntısı, nem bandı, kalıp paneli ton farkı.

**Referans yerleşim** (`kaynak/three/rmenu2.js`; metre, duvar z=0, yer y=0)

| Öğe | x |
|---|---|
| Sol kart rafı | −1,02 |
| Saat | −0,59 |
| Sağ kart rafı | −0,16 |
| AYARLAR | 0,37 |
| ÇIKIŞ | 0,93 |
| Sol lamba | −0,59 |
| Sağ lamba | 0,62 |

- Lamba hattı y 2,12.
- Levha merkezleri y 0,952; x −0,88 / −0,34 / 0,35 / 0,89.

**Dört emaye levha**

| Levha | Alt satır (TR) |
|---|---|
| DEVAM | kartını saate bas |
| YENİ HAREKÂT | boş kartı saate bas |
| AYARLAR | ses · dil |
| ÇIKIŞ | ana şalteri indir |

- EN: CONTINUE · NEW CAMPAIGN · SETTINGS · EXIT; alt satırlar talimat.
- Levha 520 × 150 mm; krem emaye.
- Ana satır Courier Prime 700, punto 56 mm, harf aralığı 3,5 mm.
- Alt satır Libre Franklin 600, punto ≤ 49 mm. Genişliğe sığdır; 1920×1080'de 18–22 px.
- En uzun levha NEW CAMPAIGN sığmalı.

**Işık**

- İki kafesli lamba ana ışıktır; dolgu zayıf.
- Sol lamba saat grubunu biraz daha aydınlatır: şiddet sol ×1,10, sağ ×0,92. Amaç DEVAM ile YENİ HAREKÂT'ın önce okunması.

**M2 · üzerine gelme (DEVAM)**

- V.014 kartı raftan 45 mm kalkar, 8 mm öne gelir, −0,035 rad döner.
- Kâğıt etiket kartın solunda, boş duvarda. Hiçbir cihazı örtmez.
- Etiket metni: "DEVAM · V.014" / "tıkla: kart saate basılır"; EN "CONTINUE · S.014" / "click: the card is punched".
- Etiket stili:
  - kâğıt #ECE3CB, işaretçi ucu nesneye bakar;
  - başlık Courier Prime 700 24 px;
  - satırlar Libre Franklin 19/18 px.

**M2 · işlev** (KARTLAR.md → M2)

- Karta ya da saate tık = devam.
- Boş deste = yeni harekât. Kayıt varken iki tık ister; ilk tıkta SİLİNİR fişi sarkar.
- Kayıt yoksa DEVAM'ın kepengi iner.
- Zımbada amber lamba yanar.

**MS · ÇIKIŞ**

- İki adım: ilk tıkta sarı kilit dili kalkar (1,2 rad), kol serbest kalır. İkinci tıkta kol iner, lambalar söner, oyun kapanır.
- Başka yere basınca dil geri iner.
- Etiket kolun sağında, üç satır: "ÇIKIŞ / kol serbest: aşağı çek / vazgeç: başka yere bas"; EN "EXIT / lever free: pull down / cancel: click elsewhere".
- Kolun kırmızısı paketindir; menüde başka kırmızı eklenmez.

**M1 · AYARLAR dolabı** (KARTLAR.md → M1)

- Kapak 118°.
- Dört kanal: GENEL, MÜZİK, ORTAM, EFEKT. Her kanalda gösterge, yeşil lamba, 0–10 çubuk sürgü.
- Anahtarlar: SES, DİL · LANGUAGE, YALNIZ OYUNDA.
- Kapak kapanınca ayar kaydedilir.
- Gözden geçirme düzeltmesi: etiketler bugün 12–13 px; en az 16 px olacak.

**M3 · giriş dizisi**

- Tek tık, kesme yok, kamera kıpırdamaz.
- Adımlar:
  1. Kart saate basılır (0,0 s).
  2. Saat zili (0,6 s); sahanlık lambaları önce sağ, sonra sol söner.
  3. Kararma (1,2 s).
  4. K1 masa lambası yanar (1,8 s).
- Süreler öneridir; tokena koy.

Kabul:

- M0, M0-EN, M1, M2, MS ekran görüntüleri karelerle yan yana uyumlu.
- Okunurluk denetimi Giris'te 0 ihlal.
- EN'de NEW CAMPAIGN sığar.

### Aşama 3 · Komuta odası (`DeskGame`)

Kareler: K1 … FIN. Her kartın notunu uygula; öne çıkanlar aşağıda.

**Alt kenar satırı = teleks şeridi** (bütün pozlar)

- Konum: 1920×1080'de x 480, y 1021, 960 × 44 px; kâğıt şerit.
- Uçlar: iki uçta üçer delik, Ø 5,6 px, #A49A84.
- Kod: Courier Prime 700 19 px, #6E665A, harf aralığı 0,5 px. Örnek "014/03".
- Tür etiketi: Courier Prime 700 19 px.

  | Etiket | Renk |
  |---|---|
  | DEVİR | #2B2722 |
  | BELGE | #8A4A12 |
  | KARAR | #2E6B35 |
  | KAPI | #8A4A12 |
  | OLAY | #8A4A12 |
  | RAPOR | #26407A |
  | HAREKÂT | #2B2722 |

- İleti: Courier Prime 400 19 px, #2B2722.
- Örnekler: "KYGA-07 · HAT AÇIK"; EN "KYGA-07 · LINE OPEN".
- Işık: sahne karanlıkken şerit de aynı oranda kararır.

**K1**

- Sayaç plakaları: 26 px yüksek; etiket Courier Prime 700, 16 px.
  - TR: VARDİYA, FON, ERZAK, HAMMADDE, ÖZGÜR BÖLGE, GÜVEN.
  - EN: SHIFT, FUNDS, RATIONS, RAW MATERIAL, FREE REGIONS, TRUST.
  - EN'de punto küçülmez; plaka iç payı 8 px'e iner.
- Harita etiketleri bugün ~8–9 px; en az 14 px olacak. Bölge adı tam yazılır.
- Bölge adları YZ adlarıdır (çevrilmez); harita lejantında TEHDİT n/3.

**K1-rehber**

- İşaretçi: dört sarı köşe parantezi, #F5D646, 6 px; nabız 1 Hz.
- Sekme: iğneli kâğıt, Courier Prime 700 16 px.
- Not: Kalam 19 px, "REHBER · ADIM n/35".

**K2/K3**

- Görev fişi sabit yükseklikte (600 × 944 px). EN'de beş SAHA satırı sığar; BASKIN EMRİ VER fişin içinde kalır.
- Paftalar ozalit. Bilinmeyen oda PLAN YOK.
- HEADWATER bina adı "Kereste fabrikası" (§4).

**K4** (bugünkü pano, `kareler/oda/K4.jpg`)

- REVİR kalktı; İŞ EMRİ sola genişledi:
  - tarif kartı defterden forma sürüklenir;
  - hammadde kartı depodan yuvaya sürüklenir;
  - eksik yuva amber kesik çizgili ve "depoda 0" yazar.
- KARAKTER GELİŞTİRME: HAREKET +1 ve CAN +1 yuvaları, 3 kutulu sayaç.
- Ustalık sütunu 5 satır (T E A Ü M): pip 6,2 mm kare; öneri.
- BOŞTA plakası "BOŞTA" (EN "UNASSIGNED"); öneri.
- Kişi kartı 84 × 128 mm (C-kisi).

**K6**

- Devir fişi elde, ekranın sol üstünde, 560 px.
- EVRAK hedefinde: amber lamba; fiş üstündeyken mavi kesik çerçeve ve "EVRAK · BIRAK".

**K8**

- Belge çekmecesi kapı ile tezgâhın arasında.
- Çerçeve 468 × 195 mm, kayan tabla, kafesli amber/yeşil lamba, kırmızı topuzlu kol.
- Beş durum: boş, belge var, açık, karar hazır, gönderiliyor (Durum-oda). Lamba 0,8 s yanıp söner; tabla 200 mm dışarı çıkar.
- Kabul tezgâhı 0,36 m sağa.
- Yeni tavan spotu R10 (26°, gölgeli); bu pozda R9 gölgesiz.
- Kapı koridora açılır.

**K8A · tezgâh**

- Damga rafı iki yuvalı: KABUL mavi, GERİ ÇEVİR koyu.
- Kapı fişi YER VAR n/10 ya da YER YOK.

**K8A-oku · yeni okuma pozu**

- Tezgâhtaki karta tık: kart ele gelir, sahne %58 kararır.
- Kart: 700 × 640 px, ekranda (470, 150), −0,7° dönük, kâğıt #EEE6D0.
- Kart içeriği (yukarıdan aşağı):

  | Öğe | Biçim |
  |---|---|
  | Üst satır "KYGA · ADAY KARTI" / "V.014 · kapı" | Courier Prime 700 15 px, #6E665A |
  | Portre | 150 × 186 px |
  | Ad | Courier Prime 700 40 px |
  | Meslek | Libre Franklin 600 22 px |
  | CAN · HAR · GÜÇ | Courier Prime 700 18 px |
  | KADEME | 3 kutu, 200 × 50 px; etkin kutu mavi tikli ve mürekkepli |
  | NEDEN, GETİRİ, BEDEL | Satır değerleri Libre Franklin 500 20 px |
  | Alt not | 18 px |

- Damgalar kartın sağında, 300 × 92 px:
  - KABUL #2C4C8E: "karta bas · BOŞTA destesine";
  - GERİ ÇEVİR #2B2722: "fişe bas · gönderilir".
- Altlarında "kapı fişi: YER VAR 8/10" ve "sağ tık / ESC: kartı bırak".
- Teleks: "KAPI · Elsie okunuyor · KABUL ya da GERİ ÇEVİR".
- Karedeki içerik örnektir. Kartı oyun verisi doldurur.

**K8R / K8D**

- Olay tutanağı çekmeceye dönük okunur.
- Metin 20 px; BEDEL ve RİSK ayrı sütunda.
- KAPALI seçenek nedeniyle yazılır.
- KARAR kutusu: "önce bir satır seç" → KARARI DAMGALA.

**K9**

- M1'deki dolabın aynısı, kör kapağın yerinde kapaklı MENÜYE DÖN düğmesi.
- Masa lambası CRT'yi örtmez.

**KLS**

- Plaka iki satır: SON ŞALTER (Courier Prime 52 px) ve durum satırı (40 px'ten 26 px'e sığar).
- Durumlar, geçişler, emir, damga ve final Aşama 7'de. ÇEKİLME ve TAHLİYE yok.
- Gözden geçirme düzeltmesi: lamba şalteri örtüyor. Kamerayı 12° sağa al ya da lambayı kaydır.

**OP ve FIN**

- Harita pozunda, arka plan kararır.
- Tek damga, tek düğme.
- Kişi sonuçları; işgal şeridi (12 bölge × vardiya). FIN (son rapor) Aşama 7'de.

Kabul:

- Bütün oda pozları karelerle yan yana uyumlu.
- DeskGame'de okunurluk 0 ihlal; EN pozları da.
- Belge çekmecesinin beş durumu ve K8A-oku akışı oynanır.

### Aşama 3b · K4 sade (öneri; geliştirici onaylarsa)

- Kaynak: `kareler/oda/K4_sade_oneri.png` ve `TABLOLAR.md` → Gozden-gecirme. Görsel tel kafestir: yerleşimi gösterir, renk ve dokuyu değil.
- Ön plan: yalnız beş görev sütunu (SAHA · ÜRETİM · MUTFAK · GÖZETİM · BOŞTA).
- Kişi kartı büyür: ad 20 px; meslek ve CAN · HAR · GÜÇ 16 px; portre 64 px.
- İŞ EMRİ, DEPO, GELİŞİM, KAYIPLAR alt sekmelere taşınır:
  - tek panel açık kalır ve panonun üstüne kayar;
  - tarif defteri İŞ EMRİ'nde, hurda DEPO'da;
  - uyarı sekmenin rozetinde (EKSİK, YENİ).
- KİŞİ DOSYASI kişiye tıklayınca açılır panel olur; ESC kapatır.
- Mantar pano, kâğıt ve iğne dili aynı kalır.
- Çalışma sırası:
  1. Yalnız yerleşimi yer tutucu kutularla kur.
  2. Ekran görüntüsünü rapora koy.
  3. Onay bekle.

### Aşama 4 · Baskın tahtası (`Baskin`)

Kareler: R01–R10, R02-EN, Baskin-ortamlari. Bileşenler: C-hud, C-isaret. Durumlar: Durum-baskın.

**Tahta**

- Çelik saha masası; açık gri çelik pafta; kazınmış ızgara ve kenar koordinatları (A–H, 1–8).
- Işık kuzeybatıdan.
- Kare elması 125 × 71,7 px.
- Tahta [408..1512] sütununda kalır, HUD'un altına girmez.

**HUD iki katman** (konumlar `TABLOLAR.md` → Token, raid_tokens layout1080)

- Kalıcı:
  - hedef formu (sol üst 392 × 304);
  - antet (sağ üst 376 × 220);
  - ekip kartları + köpek (alt, 300 × 146);
  - Geri al ve EMRİ İLET (sağ alt).
- Bağlamsal:
  - yetenek kartı (yalnız seçiliyken);
  - inceleme kartı (üzerine gelince);
  - notlar.
- Telsiz masası yok (§4).

**İşaretler**

- Yürüyüş yolu: #1A4789, 5 px; köşeler dolu; uçlu.
- Rehber elması eğik kareye oturur.
- Niyet okları üst katmanda.
- GEÇİT ve ÇIKIŞ: yeşil kesik çerçeve.
- Savunmada GELDİ ve "GELİYOR · +1 TUR" (kesik kırmızı kare).

**Oda geçişi ve tur**

- Oda geçişi kayarak olur; kayma boyunca HUD kilitli.
- Döndürülmüş odada giriş her kenarda olabilir.
- Tur şeridi: 6 hücrede 34 px; 10 hücrede 25 px.

**Ortamlar**

- Makineler ortak: BAKIM ROBOTU, DRON, TAŞIYICI, HAVAN (`modeller/makine/`).
- Tesis değişir: duvarlar, paletler ve kapılar tesisin kendi eşyasıdır. Kenarda duvar yok.

**VERITY kiti** (`modeller/VERITY/`, `kaynak/three/senv.js`)

- **Blok** (iki katlı veri bloğu):
  - Kat ölçüleri:

    | Kat | Ölçü |
    |---|---|
    | Taban | 0,90 × 0,90, yükseklik 0–0,035 |
    | Alt kat: kiralık kasa | 0,94 × 0,94, yükseklik 0,035–0,29; 4 × 2 kapak, 101… numara plakası, anahtar deliği |
    | Ara bant | 0,955 × 0,955, yükseklik 0,29–0,302 |
    | Üst kat: delikli veri dolabı | 0,94 × 0,94, yükseklik 0,302–0,547; iki kapak, krom kol, beyaz LED, "VR-07 04" etiketi |
    | Üst plaka | 0,95 × 0,95, yükseklik 0,545–0,56 (düz üst 0,56); fırçalı çelik, kenar çizgisi, dört vida |

  - Süs yalnız batı ve güney yüzde; doğu ve kuzey düz.
- **Köprü:** yan yana iki blok arasında, 0,07 × 0,5 × 0,88 dolgu paneli ve üst kapak.
  - x yönündeki bitişik çift için (u+1, v+0,5); z yönündeki için (u+0,5, v+1).
- **Ayrık blok:** komşusu olmayan blok çelik kasadır; kadranlı kapı, üç kollu çark, menteşeler.
- **Renkler** (nötr gri; kabul kapısından geçer):

  | Yüzey | Renk | Not |
  |---|---|---|
  | Üst | #9CA09F | L* 65,5 |
  | Kasa zemini | #8E9291 | |
  | Kasa kapakları | #BBBEBC | |
  | Kapak aralığı | #4F5352 | |
  | Dolap çerçevesi | #5F6565 | |
  | Delikli kapak | #767A79 | delikler #3F4342 |
  | Ara bant | #4F5352 | |
  | Taban | #262928 | |
  | Köprü paneli | #5F6565 | kapak #9CA09F |
  | Kasa gövdesi | #5F6565 | kapak #6B6F6E |

  - Ayrılmış renklere ΔE00 ≥ 22. Yan yüz ortalaması L* ≈ 46 (üst kat), 72 (alt kat).
- **Bütçe:** blok 300, köprü 220, kasa 300 üçgen; karo başına ≤ 3 renderer; emission yok.
- **Kepenk:** krom kafes ızgara ve kart okuyucu.
  - GİRİŞ amber lambalı; GEÇİT ve ÇIKIŞ yeşil lambalı ve yeşil levhalı.

**HEADWATER**

- Ek 1 kereste fabrikası kiti (`modeller/HEADWATER/`).
- Duvar: branda örtülü, çelik bantlı kereste istifi.
- Palet yerine iki karelik istif.
- Kapı: ahşap sürgü kapı.
- Kural nesnesi: kereste yığını (`kural/kereste_yigini.glb`; yanan hâli ve kuralı Aşama 5'te).
- Tesis adı: KERESTE FABRİKASI (R10).

**Kareler**

- R10 savunma: saha rölesi 2 × 2, kırmızı yok.
- R02-EN: sütun genişlikleri sabit (392/376 px).

Kabul:

- R01–R10 durumları oynanır.
- Ekran görüntüleri karelerle yan yana uyumlu.
- Okunurluk 0 ihlal; renk kapısı VERITY ve HEADWATER'da geçer.
- Karo başına renderer ≤ 3.

### Aşama 5 · On iki baskın yeri ve şart işaretleri (Ek 1, Ek 3)

- **Kareler:** A1–A5, A7–A12 (Ek 3 etiketleriyle) ve A10B (WAYPOINT dönüşü).
- **Kit sayfaları:** AK1 (VERITY, WAYPOINT), AK2 (HALCYON, PARAGON), TK (TESSEL).
- **Modeller:** MDL-ek3. **Bileşen:** C-sart.
- **Notlar:** E1D-kararlar, C-sart-token.
- **Brif:** Ek 1 `notlar/brif/BRIEF_rev6_ek1_baskin_yerleri.md` (yerlerin tarifleri) ve Ek 3 `notlar/brif/BRIEF_rev6_ek3_son_hal.md` §2–§3 (son hâl, kesin).
- **Kural motorları oyunda.** Bu aşama görünüşü, işaretleri, modelleri ve kitleri kurar.
  - Motoru brif Ek 3 ile karşılaştır.
  - Uyuşmazlığı `ACIK_SORULAR.md` dosyasına yaz; kendiliğinden düzeltme.
- **Bu aşamada olmayanlar:** EDDY Aşama 6'da; Mars ve FIRTINA Aşama 7'de.

**Ortak dil** (brif Ek 3 §2)

- **Kuralın kapsamı.** Kural yalnız ara odada ve hedef odada kurulur; giriş odası sadedir.
  - Savunmada kural işlemez, ama parçaları planda durur.
  - Odalar 6 tur (giriş, ara) ve 10 tur (hedef) sürer.
  - Olay adımı son turda işlemez.
- **Tavan.** Bir birim olay adımı başına en çok 1 olay hasarı alır. Zırh plakası ve buz kabuğu olay hasarını da karşılar.
- **Kural tarafa bakmaz.** Ekip taşı ve makine için işaret aynıdır.
- **Önizleme.** Üzerine gelme kartı ve hamle önizlemesi kuralın sonucunu gösterir: "DÜŞER", "EYLEM YOK", "DARBE +1", itme oku.
- **Şart kartı** (sağ sütunda, antetin altında):
  - ad, oyundaki kural adı: İSTİF, YANGIN, DÖKÜM OLUĞU, VARİL, ASANSÖR, SU BASMIŞ BÖLME, SOĞUK KORİDOR, SÖNDÜRME BULUTU, KATAR, YALPA, ROBOT KOL (EDDY YÜRÜYEN YOL, Aşama 6; Mars AĞIRLIKSIZLIK VE FIRTINA, Aşama 7);
  - ad gerekirse iki satıra kırılır, ikinci satır +27 px;
  - kural cümlesi oyundaki gibi, TR ve EN;
  - durum çipi bu turun etiketini taşır ("VİNÇ 1", "BULUT 2", "HEP AÇIK");
  - kapsam "ara oda · hedef";
  - kart rengi şeritten gelir (`ui`, `uiMark`, `uiBg`);
  - kartta kural varsa kalıcıdır (öneri).
- **İLK KEZ notu.** Yerin ilk ziyaretinde rehber bir "İLK KEZ" notu açar.
- **Kit ile kural nesnesi şekille ayrılır.** Renk tek başına yetmez.
- **Bina planı paftası** (K2/K3): kuralın parçaları ozalitte çizilir; robot ve niyet çizilmez.

**Şart işaretleri** (C-sart)

- Token: `rules.family`, `rules.state`, `rules.<kural>`.
- Çizim: `kaynak/three/sboard2.js` → `ruleTex`, `rulePat`.
- Dokular: `kaynak/isaretler/*.svg`.

*Renk ailesi* (öneri). Renk kuralın türünü söyler, kimlik desende ve glifte:

| Şerit (token) | Kurallar | ink · mark · fill |
|---|---|---|
| A hareket (`move`; Ek 1/2 moru, aynen) | VİNÇ, KABİN, BANT, YALPA, KATAR, süzülme | #3D1C70 · #7A44C8 · #C7A8F0 |
| B ısı (`heat`; gülkurusu) | YANGIN, DÖKÜM, VARİL, KAYNAK, FIRTINA | #7B2458 · #CB57B5 · #F9BCEA |
| C ortam (`env`; camgöbeği) | SU, SOĞUK, BULUT | #0B4F57 · #13909A · #A9DCE3 |

- Her şeridin öbür değerleri: `chip`, `chipBg`, `chipStroke`, `chipText` (tahta çipleri) ve `ui`, `uiMark`, `uiBg` (şart kartı ve tur şeridi).
- Oyundaki yer tutucu renkler (istif mor, fırtına turuncu, soğuk koridor çelik mavisi, su deniz mavisi, döküm bakır) kalkar. Bakır ahşaba (ΔE00 8,7), çelik mavisi yürüme mavisine (5,7) çok yakın.
- Öneri kapalıyken bütün kurallar `move` ailesine döner (bugünkü mor).

*Üç hâl* (`rules.state`):

| Hâl | Çerçeve | Dolgu | Desen | Çip | Ne zaman |
|---|---|---|---|---|---|
| kalıcı | tek çerçeve | %26 | ince tarama %30 | düz çerçeveli | hep açık kurallar ve duran parçalar |
| gelecek "… 2" | kesik | %12 | soluk | kesik çerçeve | olaydan bir tur önce |
| olay "… 1" | çift | %40 | çapraz tarama, köşe ışınlarıyla titreme | dolu | olay turunda |

Ek türler:

- `land`: çift çerçeve, %14 (iniş yeri, durak, siper);
- `flat`: düz dolgu, %34 (SU, SOĞUK, bulut alanı);
- `thin`: ince kesik çerçeve (kereste yığını);
- `solid`: kalın koyu kenar, %60, titremez (DÖKÜM).

*Kimlik* (desen ve tur şeridi glifi; `kaynak/glifler/kural_*.svg`):

| Kural | Desen | Glif |
|---|---|---|
| VİNÇ | iniş yeri çift çerçeve | kanca |
| KABİN | iki durak | kabin |
| BANT | şerit okları | — |
| YALPA | kenar okları | eğim |
| KATAR | açık kenar (kesik çizgi, dışa tırnak) | — |
| YANGIN | ince kesik çerçeve | alev |
| DÖKÜM | dolgu ve koyu kenar | — |
| VARİL | artı alanı | varil |
| KAYNAK | kıvılcım | kıvılcım |
| FIRTINA | siper | yarım daire ve şimşek |
| SU | iki dalga | — |
| SOĞUK | üç yatay çizgi | — |
| BULUT | noktalar | bulut |

*Çipler* (`sa.js` → `rchip`):

- IBM Plex Mono 700, 16 px, 32 px yükseklik.
- Dolu çip: `chip` zemin, beyaz yazı, solda beyaz üçgen.
- Kesik çip: `chipBg` zemin, `chipStroke` kesik çerçeve (6/4), `chipText` yazı.

*Tur şeridi* (`sui2.js`):

- Olay turunun altındaki üçgen kuralın glifine döner, `ui` rengiyle boyanır.
- Geçmiş olay %45 saydam. Bu turun olayında hücrenin çevresinde `ui` renginde halka.
- Hep açık kuralların glifi yok.

*VİNÇ 1 titremesi* (öneri): kırmızı yerine şerit mürekkebiyle titrer; kırmızı yalnız YZ'nin. Ayar: `rules.state.event.flicker` = `"ink"`, eski hâl `"red"`.

**Yer başına iş sırası**

1. Kit: duvar, varsa köprü/çeşit/ayrık blok, kanal, gedik, giriş kapısı.
2. Kural nesnesi.
3. İmza makinesi.
4. Kural motorunu brifle karşılaştır (değiştirme).
5. İşaretler, önizleme ve şart kartı (TR/EN).
6. Pafta çizimi.
7. Adlar: bina ve kanat (TR; EN oyundaki çeviriden).
8. Ekran görüntüsü.

**Yerler** (kural metinleri brif Ek 3 §3'te, kesin)

| # | YZ | Kare | Bina | Kural (şerit) | Tahtada | İmza makinesi | Modeller |
|---|---|---|---|---|---|---|---|
| 5.1 | TESSEL | A1 | Konteyner limanı | İstif (VİNÇ): çift turların sonunda vinç işaretli konteyneri öbür işaretli yere taşır; iniş yerindeki birim 1 hasar alır ve gidiş yönünde bir kare itilir; itilemezse vinç o sefer bekler; iniş yerinde nesne varsa vinç bekler, kimse hasar almaz; konteyner dinamitle yıkılmaz | "VİNÇ 1" (dolgu, titreyen çerçeve), "VİNÇ BEKLER", boş iniş yeri çift çerçeve, itme oku | Mühürleyici | `TESSEL/*`, `kural/konteyner*.glb`, `kural/vinc_ayagi.glb`, `makine/muhurleyici.glb`, `kural/kalas.glb` |
| 5.2 | HEADWATER | A2 | Kereste fabrikası | Yangın (YANGIN): atış, alev ya da patlama değen yığın bir tur sonra yanar ve yok olur; ara odada 3, hedefte 4 yığın; sabotaj, koşu darbesi, çarpma, dinamit ve EMP tutuşturmaz | yığın ince kesik çerçeve; "YANAR n" ve titreyen halka; kül izi | Alev robotu | `HEADWATER/*`, `kural/kereste_yigini*.glb`, `kural/kul_izi.glb`, `makine/alev_robotu.glb` |
| 5.3 | CAIRN | A3 | Bakır izabe tesisi | Döküm oluğu (DÖKÜM, hep açık): tur sonunda olukta duran 1 hasar alır; geçilir, üstünde durulmaz; ara odada 1, hedefte 2 oluk | dolgu ve koyu kenar, titremez; oluk modeli ışıksız, emission yok (sıcaklık renkle) | Havan robotu (ortak) | `CAIRN/*`, `kural/dokum_olugu_4kare.glb`, `makine/kizgin_robot.glb` |
| 5.4 | EMBER | A4 | Akaryakıt deposu | Varil (VARİL): darbe alan varil bir tur sonra patlar; dört yanındaki herkes 1 hasar | "VARİL n", artı biçimli patlama alanı | Patlayan robot | `EMBER/*`, `kural/varil*.glb`, `makine/patlayan_robot.glb` |
| 5.5 | SOLACE | A5 | Gökdelen | Asansör (KABİN): kabin çift turların sonunda içindekini öbür durağa taşır; iniş durağı doluysa bekler | iki durak, kabin, "KABİN 1", "KABİN BEKLER" | Kalkan dronu (kahverengi kalkan niyeti) | `SOLACE/*`, `kural/asansor_kabini.glb`, `makine/kalkan_dronu.glb` |
| 5.6 | QUORUM | A7 | Denizaltı | Su basmış bölme (SU, hep açık): suda duran birim eylem yapamaz, yalnız yürür; ıslanan alet ve robot kısa devre yapar | iki dalga; birimde "EYLEM YOK" | Kilitleyici | `QUORUM/*`, `kural/su_havuzu_2x3.glb`, `makine/kilitleyici.glb` |
| 5.7 | BOREALIS | A8 | Kutup veri merkezi | Soğuk koridor (SOĞUK, hep açık): koridorda duran birim aldığı darbeden 1 fazla hasar alır (evre başına bir kez) | üç yatay çizgi; birimde "DARBE +1"; kırağı buzu çift tarama ve kırmızı kesik çerçeve, koridordan ayrı | Kırağı dronu | `BOREALIS/*`, `makine/kiragi_dronu.glb` |
| 5.8 | VERITY | A9 | Banka veri merkezi | Söndürme bulutu (BULUT): tek turların sonunda tavandaki memeler bir alanı bulutla doldurur; bir tur boyunca buluta ve buluttan nişan alınmaz; bitişik nesneye iş (sabotaj, onarım) serbest | noktalı alan, "DAĞILIR"; sıradaki alan "BULUT 2"; olay turunda "BULUT 1"; meme tavandan iner, kare boş kalır | Zırhlı dron | `VERITY/*`, `kural/co2_memesi.glb`, `kural/bulut_*.glb`, `makine/zirhli_dron.glb` |
| 5.9 | WAYPOINT | A10, A10B | Sevkiyat katarı | Katar (KATAR, hep açık): kuzey ve güney kenarı açık; dışarı itilen düşer (makine yok olur, ekip üyesi yaralı döner); dönüşte bağlantıya yakın makineler sonraki vagona geçer; Teknisyen vagonu ayırabilir (AYIR); giriş vagonunda kenar kapalı | açık kenar, "DÜŞER", "TAKİP EDER", AYIR (5.17) | Tampon | `WAYPOINT/*`, `makine/tampon.glb` |
| 5.10 | HALCYON | A11 | Yüzer maden platformu | Yalpa (YALPA): 2., 4. ve 6. tur sonunda batıya, doğuya, batıya yatar; sabitlenmemiş her şey 1 kare kayar, engele çarpan 1 hasar alır; yatış turunda kamera ~2,5° yuvarlanır (HUD düz) | kenar okları "YALPA 2" ve "YALPA 1", kayma hatları | Çapa robotu (SABİT) | `HALCYON/*`, `makine/capa_robotu.glb` |
| 5.11 | PARAGON | A12 | Otomobil fabrikası | Robot kol (KAYNAK): her tur sonunda önündeki kareye vurur (1 hasar) ve saat yönünde çeyrek döner; kaide hasar almaz; düşen makine hurda bırakır | "KAYNAK", sonraki kare soluk, dönüş oku; hasar "−1 · HURDA" | Montajcı: hurdadan dron kurar, niyeti kopya niyeti dilinde | `PARAGON/*`, `kural/robot_kol.glb`, `kural/hurda.glb`, `makine/montajci.glb` |

- **5.12 · Şart işaretleri.** Yukarıdaki dil bütün yerlerde (EDDY dahil) ve Mars'ta tek token grubundan okunur.
- **5.13 · Adlar** (kesin; brif Ek 3 §3):
  - Bina ve kanat adları Ek 3 tablosundaki gibi. EMBER "Akaryakıt deposu", PARAGON "Otomobil fabrikası", TESSEL kanatları "İstif sahası · Vinç altı · Kontrol kulesi".
  - EMBER'in bina notu: "YZ'nin işlettiği bir akaryakıt deposu. Akaryakıt varilleri ambardan taşmış: darbe alan varil bir tur sonra patlar, dört yanındaki herkes 1 hasar alır."
  - PARAGON'un bina notu: "YZ'nin kendi robotlarını kaynakladığı eski bir otomobil fabrikası."
- **5.14 · Yeni kitler** (AK1, AK2; renkler kabul kapısından geçti, tam değerler `kaynak/three/sk2.js`):

  | Yer | Duvar | Çeşit / ayrık | Kanal | Kapı | Gedik |
  |---|---|---|---|---|---|
  | WAYPOINT | Ahşap palet (#77716A) üstünde iki kat koli: yan gri koli dokusu (#96958D, etiket), üst #AEB0AB, streç film yalnız yanlarda (saydam) | Kafes palet: çelik #7F8586, çuval #BDB7A6; köprü streç film | Kılavuz ray (#9AA0A2) ve traversler, iç #3A3D3D | Oluklu sac vagon geçiş kapısı, kauçuk körük | Devrik koliler, yırtık film |
  | HALCYON | Baklava sac kızak (#969C9B) üstünde kasalar (#5F6A5B, #6E6A5F), ara bant #646A69, kayış #8A8F86 | Kablo makarası (flanş #667070, kablo #6B706E) | Izgara, altında deniz (#16343A), iç #343A39 | Lombozlu, altı mandallı güverte kapısı | Eğik ızgara, devrik kasa, boru |
  | PARAGON | İki katlı tel kafes (çelik #6F7774): altta jant istifi (#B7B7B8), üstte kapı panelleri (#A9ADA9), üst #979D9A | Ham kaporta (#A9ADA8) kızakta | Kablo zinciri (#1C1D1F) ve üç kablo, iç #35393A | Hızlı sarmal kapı, sarı-siyah dikmeler | Devrik jantlar, panel |

  - PARAGON zemininde sarı-siyah hat: 0,1 kare geniş, #B8952A ve #17150F çizgili; kural işareti değil, kit boyası.
- **5.15 · TESSEL kiti (`jk`; TK kartı).**
  - Çip fabrikasının dokusu ve kit metinleri kalkar.
  - Doku: oluklu sac yanlar, sahiplik kodu "TSLU", pas izi, grileşmiş çatı. Renkler `kits.jk.texture`.
  - Kural nesneleri: konteyner, vinç ayağı (`kural/vinc_ayagi.glb`), boş iniş yeri çift çerçeve.

  | Parça | Dosya | Kit metni (TR) |
  |---|---|---|
  | duvar | `TESSEL/duvar.glb` | Konteyner istifi |
  | çeşit | `TESSEL/duvar2.glb` | Soğutmalı konteyner |
  | köprü | `TESSEL/kopru.glb` | Twistlok köprüsü |
  | gedik | `TESSEL/gedik_molozu.glb` | Ezik sac |
  | kanal | `TESSEL/kanal_3kare.glb` | Vinç rayı |
  | elektrikli kanal | `TESSEL/kanal_elektrikli_3kare.glb` | Bara (Elektrik şebekesi: fazladan elektrikli kanal; üstüne düşen 1 hasar) |
  | giriş | `TESSEL/kapi_giris.glb` | Liman kapısı |

- **5.16 · Eksik modeller** (MDL-ek3, TK; oyundaki yer tutucuların yerine):
  - **Konteyner** (`kural/konteyner.glb` askıda, `kural/konteyner_inmis.glb` inmiş):
    - duvar gibi geçilmez, atışı durdurur, dinamitle yıkılmaz;
    - askıdayken gölgesi iniş yerine düşer (`sastates.js` A1: `craneShadow`, `dropShadow`).
  - **Kereste yığını** (`kural/kereste_yigini.glb`, `kural/kereste_yigini_yaniyor.glb`):
    - siperdir;
    - yanarken kameraya dönük alev düzlemleri (`sk.js` → `flames`) ve sıcak nokta ışık taşır;
    - bir tur sonra yok olur, kül izi kalır.
  - **Mühürleyici** (`makine/muhurleyici.glb`):
    - paletli gövde, sırtta kalas şarjörü, önde çivi presi kolu; glifi `seal`;
    - bitişik zemine kırılabilir kalas (`kural/kalas.glb`) kurar; geçişleri kapatamaz.
- **5.17 · WAYPOINT dönüşü (A10B).** Geçit çubuğu öneridir, ayarla kapanır.
  - Dönüşte bağlantıya 2 kare ya da daha yakın makinede kesik çerçeve, "TAKİP EDER" ve geçide kavisli kesik ok. Uzaktaki makinede işaret yok.
  - Geçit çubuğu sağ altta, EMRİ İLET'in üstünde (1528, 884, 376×84):
    - GEÇ yeşil, AYIR şart renginde;
    - başlıkta "TAKİP EDER · n makine".
  - AYIR yalnız Teknisyen geçitteyse ve o tur yeteneğini kullanmadıysa açılır; değilse soluk.

Kabul:

- On bir yerin kareleri (A1–A5, A7–A12) ve A10B oyunda kurulur ve karelerle yan yana uyumludur.
- Kural motorları brif Ek 3 ile karşılaştırıldı; farklar raporda. Mevcut testler geçer; eksikse takvim, hasar, itme ve "bekler" için test yaz.
- Şart işaretleri C-sart'taki gibi: on bir yerin kuralları burada; BANT Aşama 6'da, FIRTINA Aşama 7'de aynı token grubundan çizilir.
  - Gri tonlamada kurallar desenden ayrılır.
  - Kural işaretinde kırmızı yok (VİNÇ 1 öneri kapalıyken kırmızı titrer).
  - `rules.family` değişince bütün işaretler yeni renge geçer.
- Otomatik test: "… 2" olaydan bir tur önce, "… 1" olay turunda görünür; son turda olay yok.
- Renk kapısı bütün kitlerde geçer. Şart kartı EN'de taşmaz.
- Eski yer tutucu modeller oyunda kalmaz.

### Aşama 6 · Ek 2 · EDDY havalimanı terminali

- Kareler: E1, E2, E3, E-kit, E-bant_sayfa ve kesitler.
- Brif: `notlar/brif/BRIEF_rev6_ek2_eddy_terminal.md`.
- Kararlar: `TABLOLAR.md` → E-kararlar (1. madde, kanat adları, Ek 3 ile kesin; ötekiler öneri).
- Token: E-token (`kits.sea` anahtar adı korunur) ve `tokens/ek3_tokens.json` → `kits.sea.wings`.
- Kural motoru oyunda (brif Ek 3 §1, §3.9). Aşağıdaki kural satırları karşılaştırma içindir: motoru yeniden yazma, farkı soruya yaz.

**Yer**

- Havalimanı terminali (Güneydoğu Asya); uçak yok, uçak silüeti de yok.
- Kanatlar (Ek 3, kesin): Gidiş holü · Kapı iskelesi · Bagaj holü (`kits.sea.wings`). EN oyundaki çeviriden.
- Bina notu: E-token.

**Kural: yürüyen yol** (hep açık)

- Bant 3–5 kare uzun, 1 kare geniş. Ara odada bir bant (doğuya). Hedef odada iki paralel, zıt bant.
- Bedava adım: bant karesinden okun yönündeki sonraki bant karesine atılan adım.
- Banda binmek 1 adımdır. Ters yön normal bedeldir. n karelik bant en çok n−1 bedava adım verir.
- Son adımıyla binen, okun yönünde bandın kalanını bedava geçer (E-kararlar 4; oyundaki kural geçerli).
- Kimse kendiliğinden kaymaz; itilen süzülmez.
- Bant geçit, menfez, kanal ve uyanma karelerine girmez; giriş odasında bant yok.
- Makineler de kullanır.
- Örme seti ile bant kesilir: bitişik bant karesine tel ya da kalas; baskın başına 2 hak.
- Savunmada bant durur ve işlemez.

**Görünüş**

- Her karede iki dolu, köşeli mor ok: #C7A8F0, kontur #3D1C70. İki kenarda #7A44C8 şerit. Baş ve sonda tarak plakası.
- Durmuş bant: ok #9AA1A5 %32, şerit ve şart rengi yok.
- Canlandırma (öneri): yüzey dokusu 0,25 kare/sn UV kayar; oklar durağan. Durmuş bantta ve "hareketi azalt" ayarında kayma yok.

**Yürüyüş**

- Alan bant boyunca okun yönünde uzar.
- Yolun bant üstündeki kısmı ince açık mavi kesik çizgi (#9CC2FF, 2,5 px). Sayılan adımlar kalın koyu mavi (#1A4789, 5 px).
- Uzman kartında mor "+3 BANT" çipi, bu tur ulaşılabilen en büyük kazancı yazar; banda ulaşılamıyorsa çip yok.
- İpucu: "1 + 3 bant + 2 = 3 adım".
- Tahtada bandın yanında "OK YÖNÜ · +3 BEDAVA".

**Metinler**

- Üzerine gelme: "Yürüyen yol: ok yönünde adım sayılmaz"; EN "Moving walkway: steps with the arrow are free".
- Şart kartı: "YÜRÜYEN YOL" / "MOVING WALKWAY". Şema: binmek 1 · ok yönü 0 · ters 1; HEP AÇIK.

**Çoğaltıcı** (2 kare yürür)

- Kopyalama niyeti bir tur önceden görünür: kahverengi #854005 noktalı ok (havada, tek uçlu) ve hayalet uyanma işareti.
- Kare tutulursa kopya doğmaz; tutan −1 alır.
- Kopya: 2 can, 3 kare, düz hatta ateş. Doğduğu evrede yürür, bantsa bandı kullanır.

**Fabrika**

- Hedef odada 3 kopya dolabı, odanın uzak yarısında.

**Kit** (`modeller/EDDY/`)

- Bavul istifi (düz).
- Streç film köprü.
- Brandalı bagaj arabası (çeşit).
- Bagaj kafesi (ayrık).
- Kablo demeti kanalı.
- Dağılmış bavul molozu.
- Kayar cam kapı.
- Bilgi kiosku (sivil sunucu).
- Tarayıcı kabin (kopya dolabı).
- Yürüyen yol: `kural/yuruyen_yol_4kare.glb`; baş, gövde, son parçaları; uzunluk 3–5.

**Pafta (K2/K3)**

- Bant iki ince çizgi arasında, kare başına bir ok, uçlarda kalın tarak çizgisi.

Kabul:

- E1, E2, E3 oyunda kurulur ve karelerle yan yana uyumludur.
- Bedava adım hesabı testli (E1, E3 örnek sayıları).
- Savunmada bant durur.
- EN satırları sığar.

### Aşama 7 · Son şalter ve Mars finali (Ek 3, kesin)

- Kareler (`kareler/final/`), oyundaki sırayla:
  - S-durum, S1-muhurlu, S2-acik, S-1212, S3-emir, S-damga, S4-damga-sonrasi, S-harita, S5-final, S-ifsa;
  - A13C, A13B, A13, MK, MK-kanatlar;
  - S6-son-rapor, S6-tonlar, S-model, S-once-sonra.
  - KLS ve FIN kartlarının görseli S1 ve S6.
- Brif: Ek 3 §4. Kararlar: `TABLOLAR.md` → S-kararlar. Token: `kits.mars`, `rules.firtina`.
- Kod: `kls.js`, `salter.js`, `sastates2.js` (A13, A13B, A13C, MK, MKY/MKR/MKC), `sk2.js`.

**Kesin**

- Şalter harekât boyunca mühürlüdür; on iki bölge özgür olunca açılır. 12/12'de oyun bitmez.
- Çekilince son hat açılır, LODESTAR uyanır. Mars'ın üç kanadı sırayla oynanır; çekirdek düşünce oyun biter ("Silme").
- Mars ve LODESTAR şalter çekilene dek hiçbir yerde geçmez.
- ÇEKİLME ve TAHLİYE yok.

**Plaka** (`plate2`)

- İki satır: SON ŞALTER (Courier Prime 52 px) ve durum satırı.
- Durum satırı 366 px'e sığar: 40 px'ten 26 px'e iner. 26 px'te sığmayan EN metni iki satıra kırılır.
- "açık · çek" kırmızı mürekkeple yazılır. Finalde plakada asma kilit simgesi.

**Durumlar** (S-durum; metinler brif Ek 3 §4.4)

| Durum | Plaka 2. satır | Üzerine gelme / teleks | Model (`modeller/salter/`) |
|---|---|---|---|
| Mühürlü | "mühürlü · 7/12 bölge" | "Şalter mühürlü: on iki bölge özgür olunca açılır (7/12)." Tık yalnız titretir; teleks nedeni basar | bant + mühür, lamba sönük |
| Öbür kilitler | "harekât bitti", "baskın sürüyor", "mühürlü · rehber", "belge açık", "masa meşgul" | bugünkü gibi | aynı |
| 12/12 · karar bekliyor | "mühürlü" | "Önce karşı saldırıya karar ver: savun ya da bırak." / "Önce sunucu ödülünü seç: tarif ya da kazanım." | aynı |
| Açık | "açık · çek" (kırmızı) | "Mühür kırıldı: şalter kesilen son hattı açar. Bu karar geri alınmaz." | düşmüş bant, kesik mühür, amber lamba yanıp söner |
| Kapak kalkık | "BAĞLANTI · kolu indir" | teleks "çekilirse son hat açılır: her vardiya İFŞA 1 artar. Geri alınmaz." | `kapak` −1,45 rad, lamba amber |
| Kol inik | "BAĞLANTI · damgala" | BAĞLANTI EMRİ masaya düşer | `kol` aşağıda |
| Final sürerken | "kanat 2/3 · İFŞA 4/6" (kilitli) | "Hat açık: her vardiya İFŞA 1 artar. Mars'ta 2 kanat kaldı." | **kol inik kalır, lamba kırmızı #FF3A22**; kapak iner. Oyunda bugün kol kalkıyor: uygula |
| Yeniden mühürlü | "mühürlü · 11/12 bölge" | teleks İŞGAL | bant ve yeni mühür geri gelir |

**Üzerine gelme etiketi** (`hoverTag`, `shake`)

- Plakanın solunda kâğıt etiket: 318 px genişlik, çentik ve bant, en çok 3 satır.
- Mühürlüyken tık kutuyu iki yana titretir.

**12/12 anı** (S-1212)

- Plaka "mühürlü · 11/12 bölge"den doğrudan "açık · çek"e geçer.
- Bant kayıp düşer, mühür teli kopar (kısa kıvılcım çizgileri), amber lamba yanmaya başlar.
- Teleks "MÜHÜR KIRILDI". Operasyon raporu: "… özgür. On iki bölge özgür: son şalterin mührü kırıldı." Ekip teleksi: "Ekip toparlandı · son şalter açık".
- On ikinci bölgenin sunucu ödülü ve YZ önlemi her bölge gibi gelir; karar bekliyorsa plaka "mühürlü" kalır.

**Yeniden mühürlenme**

- 12/12'den sonra YZ alarmı donar: yeni kuşatma ve karşı saldırı gelmez.
- Yalnız 12/12'den önce kurulmuş bir kuşatma bırakılırsa ya da savunması kaybedilirse bölge yeniden işgal edilir: "mühürlü · 11/12 bölge".

**BAĞLANTI EMRİ** (S3; `orderPaper`)

- Kol inince kâğıt masaya düşer. Emir belgesinin düzeni, manila dosyasız; kâğıt 680×800.
- Künye: KYGA · SIĞINAK 07; EMİR NO. V.0nn-S; BAĞLANTI EMRİ; KİME: Sığınak 07 kadrosu; KONU: "Son şalter · kesilen son hattın açılması"; damga SON.
- Paragraflar:
  - "Kurtarılan: 12 bölge, 36 sektör. Şalter, YZ'lerin kesilen son hattını yeniden açar; hattın öbür ucundaki son YZ uyanır."
  - "İçeridekiler (n): adlar…"
  - "Hat açıkken sığınak ağa bağlı kalır: her vardiya İFŞA 1 artar. Baskın yine telsiz ve ozalit paftayla oynanır."
  - "Damgalamadan vazgeç: Esc ya da sağ tık."
- Kapanış "Bu karar geri alınmaz."; imza SIĞINAK 07 · KOMUTA / Vardiya 0nn · analog hat. Damga yeri boş kutu.
- DAMGALA düğmesi yalnız fareyle çalışır; Enter bağlı değil. Esc ya da sağ tık kâğıdı bırakır; kol inik kalır.

**Damga anı** (S-damga; `lightsOut`)

- BAĞLANDI damgası lacivert mürekkeple (#1F2A44) hafif eğik iner.
- Işıklar bir an söner (~0,6 sn), güç kesilme sesi çalar. "Hareketi azalt" ayarında kararma yok.
- Teleks LODESTAR'ın satırını alarm (kırmızı) olarak basar: "Hat açık. On ikisini susturdunuz; ben sizi buradan da duyuyorum."
- Oyun sürer; son rapor açılmaz.

**Masa ve harita** (S4 = K1B, S-harita = K23M)

- Şalter plakası "kanat n/3 · İFŞA n/6"; CRT ipucu "YÖRÜNGE HATTI · KANAT n/3".
- Harekâtın cephesi Mars olur. Dünya haritası 12 bölge için kalır; Mars haritaya çizilmez; ekip figürü S-07'de durur.
- Harita kâğıdının köşesinde raptiyeli yörünge çizelgesi (`orbitChart2`):
  - MARS YÖRÜNGESİ, "Phobos · Yörünge istasyonu";
  - üç kanat kutusu (geçildi, burada, sırada) ve "sıradaki: …" satırı.
- Mars'ın görev fişi şunlardan açılır: çizelgeye ya da kanat kutusuna tık, harita tıkı, 3 kısayolu, figüre tık ya da figürü bırakmak.
- Fiş çizelgenin raptiyesine kırmızı iple bağlıdır. Fiş, bina planı paftaları ve baskın emri Mars'ın kanatlarını bugünkü bölgeler gibi gösterir (`k23Mars`).
- Fişin GÖREV satırı: "İkmal sandığını yağmala; ekibi kilide ulaştır. Ağırlık yok: itilen süzülür; fırtınada siperde dur." Çekirdek kanadında: "LODESTAR'ın çekirdeğini yık. …"
- Fişin öbür satırları: TEHDİT "3/3 · takviye: başta bir robot fazla"; KAZANIM "İkmal sandığı · sunucu ödülü yok".

**Final sürerken** (S5, S-ifsa; `ifsaKLS`, `ifsaK1`)

- İFŞA her vardiya kapanışında 1 artar; SİCİL'de kaynağı "açık hat (final)".
- İFŞA şeridi geri sayım gibi okunur: kırmızı ışıklı yazı "AÇIK HAT · FİNAL" / "İFŞA n/6".
- 6'da "KONUM ÇÖZÜLDÜ" ve "n VARDİYA KALDI": altı lamba kırmızı, iki vardiya sonra sığınak düşer. Teleks "son baskın ya da sorgu"; metinler son şalteri önermez.
- Kanatlar sırayla oynanır. Kaybedilen kanat yeniden denenir; bedeli vardiya, ölenler, baskın fonu ve İFŞA.
- Operasyon raporu kalan kanadı yazar ("Sıradaki modül açıldı: geriye çekirdek kaldı.").

**Mars baskınları** (A13C, A13B, A13, MK, MK-kanatlar; `kits.mars`)

- **Yer:**
  - YZ LODESTAR (çevrilmez); bina "Yörünge istasyonu"; bölge "Mars yörüngesi".
  - Not: "Mars yörüngesinde, Phobos'a kenetli eski bir araştırma istasyonu. Son YZ yaşam halkasının dönüşünü durdurdu: içeride ağırlık yok, güneş fırtınası gövdeyi döver."
  - Zorluk: en yüksek kademe. Bölge özelliği takviye (başta bir robot fazla). Savunma baskını yok.
  - Antet "Final · Kanat n/3 · Pafta m/3"; tesis YÖRÜNGE İSTASYONU; YZ LODESTAR (`sastates2.js` → `MLOC`).
- **Kanatlar** (sırayla):

  | Kanat | Odalar (giriş · ara · hedef) | Hedef | Kit (duvar · kanal) | Işık (öneri) |
  |---|---|---|---|---|
  | Yaşam halkası | Kenetlenme kilidi · Halka koridoru · Kumanya bölmesi | İkmal sandığı | `MARS/duvar.glb` kargo torbaları · `MARS/kanal_3kare.glb` hava kanalı | turuncu #FF7A4A |
  | Reaktör modülü | Bağlantı tüneli · Soğutucu galerisi · Reaktör denetimi | İkmal sandığı | `MARS/reaktor_duvar.glb` soğutucu tankları · `MARS/reaktor_kanal_3kare.glb` bakır borular | kırmızı #FF5A3A ve amber #FFB347 |
  | Çekirdek modülü | Hava kilidi · Kablo tüneli · Çekirdek odası | Çekirdek (sunucu ödülü yok) | `MARS/cekirdek_duvar.glb` veri sütunu · `MARS/cekirdek_kanal_3kare.glb` kablo tüneli | kırmızı #FF5A3A |

  - Ortak parçalar: kapitone panel `duvar2`, kayışlı kasa `duvar3`, kargo ağı köprü `kopru`, süzülen moloz `gedik_molozu`.
  - Hava kilitleri: `kapi_giris` (açık, yeşil lamba) ve `kapi_gecit_kapali` (amber basınç lambası).
  - Duvarların üstü düz, 0,56. Pafta yine ozalit, saha masası aynı.
- **Kural kartı:**
  - Ad "AĞIRLIKSIZLIK / VE FIRTINA" (iki satır); şerit etiketi FIRTINA.
  - Kart metni: "İtilen birim bir engele çarpana dek süzülür (bir itmede en çok 1 hasar). Güneş fırtınası 3., 6. ve 9. turun sonunda vurur: siperde durmayan herkes 1 hasar alır."
- **Siper ve fırtına:**
  - Oyunda: siper yan yana iki zemin karesidir; biri girişin üç adım, biri hedefin üç kare yakınında. Geçit, menfez ve uyanma yeri siper olmaz.
  - Siper `land` hâlidir (B şeridi, çift çerçeve, soluk dolgu); planda kare içinde yarım daire.
  - İlk siper karesinde "FIRTINA 2", fırtına turunda "FIRTINA 1". Tur şeridinde FIRTINA çipi ve 3 · 6 · 9 glifleri.
  - Fırtına anında (A13B) tahtanın ortasında "FIRTINA" dalgası. Siper dışındaki birimler yanar ve "−1" alır: ekip, makine, aygıt; plaka karşılar.
  - Makineler fırtına turunda sipere koşar.
- **Süzülme işareti** (öneri; C-sart sağ alt, A13, A13C):
  - Ara kareler kesik çerçeve ve iki köşeli ok (A şeridi); varış çift çerçeve; çarpma yerinde yıldız.
  - Çip "ÇARPAR n" itilenin hasarı; "+1" çarpılanın (birim ya da nesne). Duvara çarpmada yalnız "ÇARPAR 1".
  - Bir itmede itilen en çok 1 hasar alır, yoldaki kablo da sayılır.
  - Cıvatalı makine tutar; Çapa'nın çekmesi süzülmez.
  - Tampon, İtki ve koşu darbesi tek itme yapar, süzülme mesafeyi taşır. Sabotaj, EMP ve patlama itmeleri de süzülür.
  - Koşu darbesi kartı "Makine çarpana dek süzülür" yazar.
- **İtki dronu** (`makine/itki_dronu.glb`; kısa harf "İ"):
  - Kart: "Hattındaki ilk birimi bir kare iter. Ağırlıksızlıkta kendisi de geri teper."
  - Oyunda: menzil 4 kare; duvar ve nesne keser, sis ve bulut nişanı keser; cıvatalı ayak iki itmeyi de tutar.
  - Pervanesiz; havada duran sekizgen gövde; önde itki ağzı ve halkalar, arkada çan meme, altta üç, yanlarda iki meme. Kırağı ve Zırhlı dron pervaneli: siluetten ayrılır (MDL-ek3).
  - Glif `kaynak/glifler/makine_itki.svg` (`sa.js` `ICO.itki`): etikette ve niyet okunda. Niyet oku Tampon ve Çapa'yla aynı.
  - Atışta kısa çizgi ve "İTKİ" yazısı bugünkü gibi. Geri tepme kesik kırmızı ok ve varış çerçevesiyle gösterilir.
- **Çekirdeğin hâlleri** (2×2; MK-kanatlar):
  - `kural/cekirdek_2x2.glb` sağlam.
  - `kural/cekirdek_2x2_hasarli.glb`: ışık yarıda, iki diken eksik, çatlak, süzülen parçalar. Hasarlı eşiği öneri: canın yarısı ve altı.
  - `kural/cekirdek_2x2_dustu.glb`: ışık söner, kubbe kırık, kanatçıklar eğik, kafes bükük.
- **Ses** (öneri; `kits.mars.audio`; bugün Mars'ın sesi yok):
  - Olaylara ses ipucu kimlikleri bağla; dosyalar gelene dek yer tutucu ya da sessiz.
  - Ortam kanada göre: halka `hull_creak+air_recycler`, reaktör `coolant_pump_pulse`, çekirdek `server_fans+relay_ticks`.
  - Olaylar: `storm2` (FIRTINA 2), `storm1` (vuruş; siperdeki birim boğuk duyar), `float`, `hit`, `itki`, `airlock`, `coreDown`.

**Son rapor** (S6, S6-tonlar; `finMars`)

- Damga KAZANILDI. Başlık "Hat kesildi. Mars susuyor."; alt satır "AĞA BAĞLANMA · ANALOG KAL"; altında ton satırı.
- Üç ton:
  - TEMİZ ZAFER · 12/12 bölge · Mars 3/3 · Silme
  - BEDELLİ ZAFER · … · n kayıp · Silme
  - GÖLGELİ ZAFER · "Çekirdek düştü. İçeride {ad} hâlâ dinliyordu." (italik)
- İşgal şeridinin yanında FİNAL · MARS kutusu: üç kanat ve vardiyaları.
- KIRILMA ANLARI: "Son şalter çekildi · LODESTAR uyandı" ve "LODESTAR'ın çekirdeği düştü · Mars susuyor".
- SİCİL'de "İfşa (şalter çekilirken)": şalterin çekildiği andaki değer.
- Kalan sonlar: Silme, Dağılma (güven 0), Son kişi, Sığınak düştü (İFŞA), Terk (açlık).

**Model ve durum düğümleri** (§6 **Son şalter**):

- mühürlü: bant ve mühür;
- açık: düşmüş bant, kesik mühür, lamba amber;
- kapak kalkık: `kapak` −1,45 rad;
- kol inik: `kol` aşağıda;
- final: kapak iner, kol aşağıda kalır, lamba kırmızı.

Kabul:

- Sekiz durumun hepsine oyunda ulaşılır; geçişler kareler gibi görünür.
- Testler:
  - 11/12 mühürlü; 12/12 karar bekliyor ve açık; yeniden mühürlenme;
  - çek → emir → Esc (kol inik kalır) → damga → final; 3/3 → son rapor;
  - DAMGALA Enter'a tepki vermez;
  - finalde vardiya başına İFŞA +1;
  - kayıt yüklemeden sonra kol inik ve lamba kırmızı kalır.
- Mars ve LODESTAR şalter çekilmeden hiçbir metinde geçmez (yerelleştirme tablosunda otomatik tarama).
- Ağırlıksızlık ve fırtına oyundaki motorla çalışır; süzülme işareti duvara, birime, nesneye ve kenara çarpmada doğru yeri gösterir.
- Ekran görüntüleri S-durum, S1–S6, S-1212, S-damga, S-harita, S-ifsa, A13–A13C ve MK-kanatlar ile yan yana uyumlu.

### Aşama 8 · Son doğrulama

1. **Kareler.** Bütün poz ve durumların ekran görüntüleri (Ek 3 kareleri dahil, 1920×1080) yan yana dizine. Farkları `Docs/UI_Rev6/rapor/karsilastirma.md` dosyasına yaz.
2. **Okunurluk.** Üç sahnede, TR ve EN, 0 ihlal. Ek olarak:
   - plaka 2. satırı en az 26 px;
   - üzerine gelme etiketi en çok 3 satır;
   - şart kartı adı en çok 2 satır, cümlesi kartı taşırmaz;
   - çip metinleri kesilmez.
3. **Renk kapısı.** Bütün kitler. Gri tonlamada şart işaretleri desenden ayrılır.
4. **Performans:**
   - poz başına gölgeli ışık sayısı;
   - kare süresi medyanı (K1, K4, baskın R04, E2, A13);
   - kit karosu başına renderer;
   - üçgen sayıları.
5. **Rehber.** 35 adımın akışı. İşaretçi tıklamayı yutmaz; not hedefi örtmez.
6. **Kurallar.** Oyunun mevcut testleri ve Aşama 5, 6 ve 7'nin testleri.
7. **Öneri ayarları.** §8'deki her öneri açılıp kapanır. Kapalı hâlde bugünkü görünüşe döner.
8. **Son rapor.** `Docs/UI_Rev6/rapor/asama8.md`:
   - geri kalan sapmalar ve nedenleri;
   - `ACIK_SORULAR.md` özeti.

---

## 8. Kararlar ve öneriler

**Kesin** (Ek 3 ile karara bağlandı; ayar gerekmez):

- ÇEKİLME ve TAHLİYE yok.
- BAĞLANTI EMRİ ve BAĞLANDI damgası. Plaka iki satır.
- Finalde İFŞA her vardiya +1. Kaybedilen Mars baskını yeniden denenir. Yeniden mühürlenme kuralı (Aşama 7).
- Mars:
  - yörünge istasyonu, Mars yörüngesi;
  - LODESTAR ve İtki dronu;
  - üç kanat;
  - AĞIRLIKSIZLIK VE FIRTINA.
- Damgadan sonra kol inik, lamba kırmızı (brif Ek 3 §4.4: "uygulanacak"; S-kararlar 12 bunu gösterir).
- Adlar: EMBER, PARAGON, TESSEL üçüncü kanat, EDDY kanatları.
- Şart kartı adları ve kural cümleleri (brif Ek 3).
- E1D-kararlar 1–5 (meme tavandan; dönüşte TAKİP EDER ve AYIR; yalpa eğimi kamerada; kurma niyeti kopya dili; çarpma kuralı). E-kararlar 1 (kanat adları).

**Öneriler** (varsayılan açık; her biri tek bir token ya da ayar arkasında):

| Madde | Varsayılan | Kapalı hâl |
|---|---|---|
| Kararlar 2 | Ustalık 5 satır | bugünkü |
| Kararlar 3 | BOŞTA / UNASSIGNED | bugünkü |
| Kararlar 6 | Belge çekmecesi modeli | bugünkü |
| Kararlar 7 | PANO / ANTEN / VANA modelleri: `modeller/ortak/` | bugünkü |
| Kararlar 8 | Oda kapısı koridora açılır | bugünkü |
| Kararlar 9 | Alarm sayacı tam sayı; buçuk gösterilirse kademe penceresi yarıya dolar | bugünkü |
| E-kararlar 2, 3 | Bant canlandırması; bedava adım gösterimi ("+3 BANT", ince kesik yol) | durağan oklar; bugünkü yol |
| Şart kartı | Kartta kural varsa kalıcı | bugünkü |
| Şart renk ailesi | Üç şerit (`rules.family`) | bütün kurallar mor |
| VİNÇ 1 titremesi | Şerit mürekkebi | kırmızı |
| Tur şeridi glifleri | Kuralın glifi | üçgen |
| Süzülme işareti | Yol, varış, yıldız, "ÇARPAR n", "+1" | bugünkü önizleme |
| Geçit çubuğu (A10B) | GEÇ ve AYIR çubukta, "TAKİP EDER · n makine" | bugünkü yerleşim |
| Mars kanat ışıkları | Kanada göre (`kits.mars.wingLight`) | her kanatta tek turuncu ek ışık #FF7A4A |
| Mars ses ipuçları | `kits.mars.audio` | sessiz |
| Çekirdek hasarlı eşiği | Canın yarısı ve altı | yalnız sağlam ve düştü |

- "Bugünkü" oyundaki hâl demektir.
- E-kararlar 4 (son adımla binen) oyundaki kurala uyar. E-kararlar 5 (uçak silüeti yok) ayar gerektirmez.

---

## 9. Raporlama

Her aşamanın raporunda:

- yapılanların listesi;
- değişen dosyalar;
- ekran görüntüsü çiftleri;
- okunurluk ve renk kapısı çıktısı;
- performans notu;
- öneri ayarları (ad, varsayılan, kapalı hâl);
- açık sorular;
- bir sonraki aşamanın planı.

Kısa yaz. Geliştirici raporu okuyup onay verir.
