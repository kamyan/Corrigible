#!/usr/bin/env python3
"""
Rev6 · Ek 4 · E5 · Adım B4 · Baskın GLB'lerinin manifest denetimi, malzeme ve doku üreticisi (E5_plan §4, plan/modeller.md §1–3).
menu_glb.py ve salter_glb.py'ın eşi.

Çalıştırma (proje kökünden):
  Tools/ek4-python -I -B Tools/ek4/baskin_glb.py                     # Assets'e yaz: GLB'ler, dokular, JSON; kendini sına
  Tools/ek4-python -I -B Tools/ek4/baskin_glb.py --sina              # yalnız kendini sına (manifest denetimi dahil), dosya yazma
  Tools/ek4-python -I -B Tools/ek4/baskin_glb.py --cikti <klasör>    # Assets yerine deneme klasörüne yaz (.meta yazılmaz)
  Tools/ek4-python -I -B Tools/ek4/baskin_glb.py --sina --cikti <klasör>   # klasörün içeriğini bayt bayt denetle
  … --rev9 [paket]   # REV9 kapalı bir denemede Rev9 kit renkleri; bugün gereksiz (REV9 = True, Ek5-C6). Paket verilirse Ek 5 paketi olduğu
                     # denetlenir.

Okur (salt okunur): Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity/modeller/{ortak,makine,<13 YZ>}/*.glb, kural/kereste_yigini.glb ve
manifest.json (üçgen, ölçü, malzeme sayısı). salter/ kapsam dışı (E5_plan §4). kural/'ın öteki 21 GLB'si (KURAL) Ek5-G2a'da katıldı.
Ek 5 katmanı (Ek5-B2a, Ek5-C1): Docs/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5/glb/baskin/**.glb ve aynı klasörün modeller.json'u. Katmandaki GLB
Rev6'daki karşılığının yerine geçer (ek5_key); referans dosyaları (EK5_REF) ve bayt aynısı (EK5_SAME) kopyalanmaz.
Telsiz istasyonu paketi (22 Aralık 2026): Docs/UI_Rev6/SonSalter_TelsizIstasyonu/glb/*.glb (TELSIZ; PROMPT.md §1). Rev6'da karşılığı yok.
Duvar hasarı paketi (23 Aralık 2026): Docs/UI_Rev6/SonSalter_DuvarHasari/glb/<TESİS>/*.glb ve modeller.json (DUVAR; PROMPT.md §1, §5).
İnsan figürleri paketi (25 Aralık 2026): Docs/UI_Rev6/SonSalter_InsanFigurleri/glb/*.glb ve modeller.json (FIGUR, grup figur; PROMPT.md §1).

Yazar (yalnız içerik değişince; bayt karşılaştırması):
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Glb/<grup>/<ad>.glb (+ .meta yoksa K9 GLB'lerinin glTFast ayarlarıyla yeni GUID)
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Textures/e5b_*.{png,jpg}
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/baskin_glb_malzeme.json (Rev6Ek4MenuGlb.BaskinSet biçimi; GLB anahtarı "<grup>/<ad>")

Kararlar:
  - envK (Ek5-B3, B7, C1): paketin malzeme dökümünden (ENVK_SRC), taban rengi + metallik eşleşmesiyle; malzemede Occlusion haritası olur
    (Rev6EnvK). Dökümde olmayan malzemede kaynağın varsayılanı ENVK_DEFAULT (mmat.js / rmodels.js M()). Işıksız malzeme ortamı hiç almaz: 0.
  - Aynı değerli glTF malzemeleri tek Unity malzemesi olur (ad: ilk kullananın "e5b_<grup>_<ad>_m<i>"'si); dokular piksel özetiyle tekilleşir.
  - Ad çivisi (Ek5-C1, yerler R8): adlar her koşuda Rev6 kümesinden (+ pafta) yeniden hesaplanır ve CIVI özetiyle kilitlidir. Katmanın rengi
    değişen GLB'si malzemesini aynı (düğüm, primitif) yuvasındaki Rev6 adına çiviler; modeli değişen GLB (EK5_REMODEL, EK5_NEW) değeri birebir
    tutan adı alır, tutmazsa yeni ad açar: doğal ad boşsa o, doluysa "e5b_<grup>_<ad>_ek5_m<i>". Var olan ad başka anlama geçmez.
    Kullanıcıları ayrışan ad bölünür: değeri değişmeyenler adı tutar, değişen yeni ad alır (SHARED'deki ad ortak kalır).
  - Rev9 kit renkleri (taban rengi, alfa; REV9 = True, Ek5-C6) paketin GLB'lerinden gelir, adlar Rev6'ya çivili kalır. Renk PROMPT §4.1'in
    tablosundan beş yüzeyde ayrılır: hedef kareler de GLB'nin rengini çiziyor, kare esas (raporlar/C/rev9_malzeme.tsv, Ek5-S103). JSON'un
    "rev9" alanı hangi durumda üretildiğini söyler; Assets'teki JSON Rev9'luyken Rev9'suz koşu hatadır (kit renklerini geri alırdı).
  - MR → MS (R = B · metallic, A = 255 − G · roughness; menu_glb.py ile aynı), EXT_materials_bump yüksekliği → normal (salter_glb.py'ın
    conduit_normal'ı), KHR_materials_unlit → URP/Lit'te siyah taban + aynı dokuyla ışıma (glTFast'in ışıksız shader'ı yok sayılır).
  - Doku ölçeği tam sayı değilse kayma (0; 1 − sv mod 1): glTFast V'yi çevirir (Unity t = 1 − v), glTF örneklemesi sv·v'nin karşılığı.
    KHR_texture_transform'un π/2 dönüşü dokuya pişer (havan, kilitleyici, taşıyıcı palet bandı).
  - Dokuya basılı Türkçe yazılar yazısız türeve geçer (Loc kuralı; salter_glb.py'ın yolu): kapı levhaları GİRİŞ/GEÇİT/ÇIKIŞ (yazı oyunun
    dünya etiketinde), KOPYA, İKMAL, SOĞUTMA. Ek 5'te ayrıca VERITY'nin ışıklı tabelaları (yazı Ek5-C5'te TMP), kasanın İKMAL ve "07-K"
    şablonları. Kodlar ve birimler (TSLU, B-14, CH-1 · 18 kW, −18°, VR-07) dokuda kalır. Işıma dokusu da aynı türevi kullanır.
  - Ek 5 paketinin yedek fontla bastığı dokunun doğru fontlu eşi Rev6'daysa o kullanılır (REV6_TWIN); GLB'nin kendisi değişmez.
  - Saydam malzemenin taban dokusu "saydam" rolüyle içe aktarılır (alfa örtü; Ek5-B2a bulgusu): yoksa düzlem dolu çizilir.
  - Kaynakta görünmeyen yüz (MeshBasicMaterial visible: false) GLTFExporter'dan beyaz ışıksız malzeme olarak çıkar; INVISIBLE onu tam
    saydam yazar (WAYPOINT/duvar'ın streç filminin üst ve alt yüzü; sk2.js nofilm).
  - ADD_NODES: GLB'ye adlı boş düğüm (alev robotunun "Alev ağzı"'sı, Ek5-S68 (b)). Yalnız hattın çıktısına; ikili bölüm ve ağlar aynı kalır.
  - TWO_FACED (Ek5-I2): iki yüzlü ince kabuk (montajcının hunisi) hattın çıktısında iki tek yüzlü kabuk olur, normaller üçgenin yüzünden.
    Manifest denetimi paketin GLB'sine yapılır.
  - Ek 5 paftası (Ek5-B2a): anahtarlar listenin sonunda (var olan e5b_* adları kaymaz). "pafta/pafta_bos" prefab'ı varyant değil, sarılı
    prefab'dır (ROOT_POSE: kök (−4; 0; 4) → GLB_kok (0; 180; 0) → GLB; Ek5-V14, V15). "pafta/pafta_tek_oda" yalnız test kâhini (ORACLE):
    kopyalanır ve düğüm → malzeme eşlemesi yazılır; prefab'ı, kendi malzemesi ve dokusu yok (koordinat yazısı pakette yedek serif fontla
    basılmış, pafta_bos'unki IBM Plex Mono 700). Gölge atmayan parçalar glTF'te taşınmaz, kaynağından yazılır (NO_CAST). Koordinat
    düzleminin alfası içe aktarılır ("saydam" rolü).
  - Kural nesneleri (KURAL, Ek5-G2a): ad çivisinin dışında ve listenin sonunda; değeri birebir tutan var olan adı paylaşır, tutmayan
    "e5b_kural_<ad>_m<i>". envK'ları kaynağın yazdığı değerdir (ENVK_SET: bulut 0,70, kül izi 1; ötekiler 0,35), saydamların çizim sırası
    kaynağın renderOrder'ıdır (QUEUE → malzemenin kuyruk kayması), gölge almayan bulut NO_RECV. Boyu değişen üç nesnenin (oluk, havuz, bant)
    ve bulutun ağını oyunda RaidRuleMesh kurar; sabit boylu GLB'leri malzemenin kaynağı ve kurucunun test kâhinidir. Meme levhasının
    "MEME A"sı ve asansör göstergesinin harfi yazısızdır (yazı parça prefab'ında TMP).
  - Telsiz istasyonu (TELSIZ, 22 Aralık 2026): ayakta duran istasyon ve enkazı, grup ortak. Anahtarlar listenin en sonunda (var olan adlar
    kaymaz); değeri birebir tutan var olan adı paylaşır, tutmayan "e5b_ortak_<ad>_m<i>". Manifest satırı paketin PROMPT.md'sindeki tablo
    (üçgen, ağlı düğüm, malzeme); ölçüyü PROMPT yuvarlak verdiği için satır GLB'nin sınır kutusudur. Düğüm adları ve iç içe yapı korunur
    (can modelde gösterilir: direk/alt, orta, ust ve lamba_N_cam).
  - Gedik molozu (Ek5-G5; Ek5-S143 (a)): kendi molozu olmayan altı tesis (RUBBLE_RECOLOR) RULE.rubble'ı (Rev6 EDDY/gedik_molozu, ham) o
    tesisin recolor8.js kuralıyla alır (moloz_renk.py; kâhin: EDDY kuralı Ek 5'in EDDY molozunu verir). Anahtarlar listenin en sonunda;
    değeri EDDY molozunun aynı yuvasındakiyle aynı olan malzeme onun adını alır, ayrılan (EMBER'in _maxL'i) yeni ad açar. Manifest satırı
    EDDY molozununki (aynı ağ).
  - Duvar hasarı (DUVAR, 23 Aralık 2026): her bölge duvarının ilk darbeden sonraki "_hasarli" ve yıkık "_yikik" modeli (48 GLB; VERITY'de
    paketin adı veri_blogu_*). Anahtarlar listenin en sonunda. Değeri birebir tutan malzeme önce aynı tesisin, sonra herhangi bir GLB'nin
    o anki adını paylaşır (Rev9 rengini almış çivili ad da: hasarlının dış yüzü sağlamla aynı malzemedir); tutmayan "e5b_<grup>_<ad>_m<i>".
    Manifest satırı paketin modeller.json'u (üçgen, alt ağ = malzeme, tek ağ; ölçü max − min). JSON'a alt ağ sırasıyla glTF malzeme adları
    yazılır (subMeshNames; kare başına rengin k0_uc …, bavul0 … yuvaları). Paketin EMBER/duvar2.glb'si Ek 5 katmanının yerine geçer
    (DUVAR_REPLACE; fark yalnız dört kapağın yüksekliği), patlayan kural varilinin kapağı aynı kadar kalkar (NODE_LIFT).
"""
import sys, os, io, json, struct, hashlib, uuid
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kapi_boy
import moloz_renk
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
SRC = os.path.join(BASE, 'Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity/modeller')
OUT = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin'
GLB_OUT = OUT + '/Glb'
TEX_DIR = OUT + '/Textures'
JSON_OUT = OUT + '/baskin_glb_malzeme.json'
PREFAB_DIR = 'Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin'
K9_META = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/K9/Glb/k9_dolap_kapak.glb.meta'
GROUPS = ['ortak', 'makine', 'VERITY', 'HEADWATER', 'WAYPOINT', 'CAIRN', 'EMBER', 'SOLACE', 'EDDY', 'QUORUM', 'BOREALIS', 'HALCYON',
          'PARAGON', 'TESSEL', 'MARS']
EXTRA = [('kural', 'kereste_yigini')]
# Kural nesneleri (Ek5-G2a; PROMPT_rev6_ek5 §7): Rev6 paketinin kural/ klasörü. kereste_yigini Ek 5 katmanından (EXTRA).
KURAL = ['asansor_kabini', 'bulut_arti', 'bulut_dagilan', 'cekirdek_2x2', 'cekirdek_2x2_dustu', 'cekirdek_2x2_hasarli', 'co2_memesi',
         'dokum_olugu_4kare', 'hurda', 'kalas', 'kereste_yigini_yaniyor', 'konteyner', 'konteyner_inmis', 'kul_izi', 'robot_kol',
         'su_havuzu_2x3', 'varil', 'varil_fitilli', 'vinc_ayagi', 'yuruyen_yol_4kare', 'yuruyen_yol_4kare_durmus']
KURAL_KEYS = {'kural/' + n for n in KURAL}
# BC7 alfayı 16 seviyeden çok saptırıyor (yanan yığının alevi, 17; sınır RaidMaterialEnvKTests): sıkıştırılmaz (128 × 256).
RAW_TEXTURES = {'18745f23c1'}
# Ek 5 paketinin GLB'leri. Yol SRC_EK5'e göre ve uzantısız; Unity anahtarı ek5_key(). Denetim SRC_EK5/modeller.json (60 GLB'nin 60'ı sınıflı).
EK5_PACKAGE = 'Docs/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5'
SRC_EK5 = os.path.join(BASE, EK5_PACKAGE, 'glb/baskin')
EK5_MAP = {'ortak/veri_blogu': 'VERITY/blok', 'ortak/veri_blogu_kopru_x': 'VERITY/kopru',
           'ortak/kapi_giris': 'VERITY/kapi_giris', 'ortak/kapi_cikis': 'VERITY/kapi_cikis'}
# Yalnız referans: piyon ve robotun durum görünüşleri (Ek5-C3 malzemeyle verir), İngilizce tabela (yazı Loc'tan, Ek5-C5)
EK5_REF = {'tas/tas_T_oynadi', 'makine/bakim_robotu_sirada', 'makine/bakim_robotu_bitti', 'ortak/kapi_entry_en', 'ortak/kapi_exit_en'}
# Rev6'dakinin bayt aynısı: kopyalanmaz, eşitliği denetlenir
EK5_SAME = {'tas/kopek': 'ortak/kopek'}
# Rev6'da karşılığı olmayan Unity anahtarları
EK5_NEW = {'pafta/pafta_bos', 'pafta/pafta_tek_oda', 'ortak/ikmal_kasasi_bos'}
# Modeli değişenler (ağlar ve malzeme listesi başka). Katmanın kalanında ağlar Rev6 ile aynı olmalı; yalnız renk, alfa ve doku değişir.
EK5_REMODEL = {'makine/bakim_robotu', 'makine/dron', 'makine/havan', 'makine/tasiyici', 'ortak/tas_T', 'ortak/tas_E', 'ortak/tas_A',
               'VERITY/blok', 'VERITY/kopru', 'VERITY/kapi_giris', 'VERITY/kapi_cikis', 'ortak/ikmal_kasasi_kapali', 'ortak/ikmal_kasasi_acik',
               'ortak/yuk', 'ortak/kopya_dolabi'}
PAFTA = ('pafta/pafta_bos', 'pafta/pafta_tek_oda')
# Yalnız test kâhini: prefab, malzeme ve doku üretilmez
ORACLE = {'pafta/pafta_tek_oda'}
# Rev9 kit renkleri (PROMPT_rev6_ek5 §4.1; Ek5-C6'da açıldı). False yapılırsa kitler Rev6 rengine döner; Assets'teki JSON buna karşı hata verir.
REV9 = True
# Kullanıcıları ayrıştığı hâlde bölünmeyen ad (yeni değer hepsinin): EDDY köprüsü WAYPOINT'in de köprüsüdür (PROMPT_rev6_ek5 §7.0)
SHARED = {'e5b_WAYPOINT_kopru_m0'}
# Kit kapılarının boyu (Ek5-G2b; PROMPT_rev6_ek5 §6.1 V1, §7.0): tasarımın tahtası kapıyı b8/astates8.js DOOR ölçüsüyle kurar. Rev6 paketi on bir
# kitin kapısını varsayılan ölçüyle (w 0,9 · h 1,2 · open 0,55) vermişti; kapi_boy.py aynı fonksiyonlarla yeniden kurar (kâhin: varsayılan ölçüde
# paketin GLB'si). Ad çivisi Rev6 kümesinden hesaplanır (değişmez); manifest denetimi paketin GLB'sine yapılır, yeni ölçü satıra yazılır.
KIT_DOOR = dict(w=1.62, h=1.3, open=0.78)
# Kendi molozu (KIT.<tesis>.rubble) olmayan tesisler (Ek5-G5; b8/aboard8.js :116–119): RULE.rubble + o tesisin recolor8.js kuralı
RUBBLE_RECOLOR = moloz_renk.FACILITIES
RUBBLE_SOURCE = 'EDDY/gedik_molozu'
# Telsiz istasyonu paketi (22 Aralık 2026): kaynak klasör ve manifest satırları. Üçgen, ağlı düğüm ve malzeme PROMPT.md'nin tablosundan
# (13.134 üçgen, 24 ağ, 10 malzeme; enkaz 4.922 üçgen, 7 ağ); ölçü ve en küçük köşe GLB'nin (PROMPT: taban 0,91 × 0,91, boy 1,41).
TELSIZ_PACKAGE = 'Docs/UI_Rev6/SonSalter_TelsizIstasyonu'
SRC_TELSIZ = os.path.join(BASE, TELSIZ_PACKAGE, 'glb')
TELSIZ = {'ortak/telsiz_istasyonu': dict(tris=13134, meshes=24, mats=10, size=[0.917768, 1.41, 0.908711], min=[-0.464808, -0.002, -0.453823]),
          'ortak/telsiz_istasyonu_enkaz': dict(tris=4922, meshes=7, mats=7, size=[0.906757, 0.33166, 0.900489], min=[-0.474857, -0.049394, -0.442209])}
# Duvar hasarı paketi (23 Aralık 2026): kaynak klasör; anahtarlar ve manifest satırları paketin modeller.json'undan (duvar_tablosu()).
DUVAR_PACKAGE = 'Docs/UI_Rev6/SonSalter_DuvarHasari'
SRC_DUVAR = os.path.join(BASE, DUVAR_PACKAGE, 'glb')
# İnsan figürleri paketi (25 Aralık 2026): kaynak klasör; anahtarlar figur/<dosya>, satırlar paketin modeller.json'undan (figur_table()).
FIGUR_PACKAGE = 'Docs/UI_Rev6/SonSalter_InsanFigurleri'
SRC_FIGUR = os.path.join(BASE, FIGUR_PACKAGE, 'glb')
# Baskın yenileme paketi (26 Aralık 2026): on beş makinenin yeni gövdesi ve iki nesne (kopya dolabı, YZ düğümü). Makinelerin tabanı, iç diski ve
# halkası bugünkü bakım robotununkidir (hedef sayfada on beşi de aynı tabanda durur); iç disk #0D0D0F. Gövde GLB'nin kök düğümüydü, burada `govde`.
YENILEME_PACKAGE = 'Docs/UI_Rev6/SonSalter_BaskinYenileme'
SRC_YENILEME = os.path.join(BASE, YENILEME_PACKAGE, 'glb')
YENILEME_BASE, YENILEME_BASE_NODES, YENILEME_DISC = 'makine/bakim_robotu', (('taban', 0), ('ic_disk', 1), ('halka', 2)), '#0D0D0F'
YENILEME_OBJECTS = ('kopya_dolabi', 'yz_dugumu')
# Eriyikten çıkan kızgın bakım robotu: bakım robotunun kopyası, boyasının ışıma dokusu ve gücü başka
YENILEME_HOT = ('makine/kizgin_robot', 'bakim_robotu', 'doku/bakim_robotu_kizgin.png', 1.1)
# Paketin Ek 5 katmanındaki GLB'nin yerine geçen sağlam modeli: yalnız bu düğümlerin yerel y'si dy kadar farklı, ikili bölüm aynı (PROMPT.md §5:
# varil istifinin dört kapağı gövdenin üstüyle aynı düzlemdeydi).
DUVAR_REPLACE = {'EMBER/duvar2': dict(nodes=(13, 22, 31, 40), dy=0.0025)}
# Hattın kaldırdığı düğüm: anahtar → (düğüm, eski yerel y, yeni yerel y). Patlayan kural varilinin kapağı (r 0,162, ± 0,004) gövdenin üstüyle
# (0,26 + 0,25) aynı düzlemde; EMBER'in varil istifindeki gibi yerelde 0,0025 yukarı (PROMPT.md §5). İkili bölüm ve ağlar aynı kalır.
NODE_LIFT = {'kural/varil': (5, 0.506, 0.5085), 'kural/varil_fitilli': (5, 0.506, 0.5085)}
# Rev6 kümesinin (+ pafta) ad tablosunun özeti ("<anahtar>#m<i> <ad>" satırları). Değişirse var olan .mat'lar başka malzemeye döner.
CIVI = '9faf8d1f2f32ad527180be4fd70b1509'
# Sarılı prefab: kökün tahta dünyasındaki yeri ve GLB_kok'un dönüşü. glTFast x'i çevirir, 180° yaw z'yi: three (x, z) → tahta (x − 4; 4 − z)
ROOT_POSE = {'pafta/pafta_bos': dict(position=[-4.0, 0.0, 4.0], euler=[0.0, 180.0, 0.0])}
# envK'nın kaynağı: paketin malzeme dökümleri (sıra önemli: baskın tahtası, sonra baskın yerleri); eşleşme taban rengi + metallik, metalliği
# haritadan gelen satır dokulu malzemeyle eşleşir. Ek5-B7 kararı: Baskin'in Gradient'i token ÷ light.ambient.gradientEnvK (0,35); baskında
# çizilen HER Lit malzeme envK taşımalı, envK'sız malzeme ortamı 2,9 kat alır.
ENVK_SRC = (EK5_PACKAGE + '/sahne/baskin_malzemeler.json', EK5_PACKAGE + '/sahne/yerler_malzemeler.json')
ENVK_DEFAULT = 0.35
# Baskın yenileme paketinin makine ve dolap boyası: paketin hedef karesi (ekran_1_sira.jpg) kopya dolabının üstünde bu payla tutuyor (0,35'te iki kat koyu)
ENVK_MAKINE = 0.7
# Işıksız malzeme (three MeshBasicMaterial) ortam ışığı ve yansıma almaz; URP/Lit'teki siyah tabanlı karşılığında Occlusion tam kapatır
ENVK_UNLIT = 0.0
# Pürüzsüzlüğü kareye göre ayarlanan malzeme: (kaynağın değeri, Unity'deki değer). URP'nin parıltısı ve küp yansıması bu krom yüzde (metallik 1,
# roughness 0,32) tasarımın kareyi çizdiği hâlden parlak: piyon harfinin üst yüzü 0,68'le ΔE00 8–9, 0,73'le 0,5–1,5 (VARSAYIM Ek5-V243).
# Yalnız piyon harfleri (ortak/tas_T, tas_E, tas_A) kullanır; ad ve birleştirme kaynağın değeriyle yapılır.
# Asansör kabininin kapı çerçevesi (kural/asansor_kabini m3; metallik 0,9, roughness 0,3) aynı nedenle A5'te beyaz parlıyor: üst yüz 0,70'le
# ΔE00 7,7 (B8'in eşiği 18,5), 0,82'yle 3,7 (eşik 3,8); batı ve güney yüzü 3,6 / 2,8 (VARSAYIM Ek5-V385, Ek5-G9 düzeltmesi). Yalnız asansör kullanır.
# Yürüyen yolun çelik rayı (kural/yuruyen_yol_4kare m1): 0,90'la üst yüz EK, E1, E2 ve E3'te ΔE00 0,8–3,8. Taban rengi kaynağında kalır: koyu taban
# E1 ve E3'ün batısını düşürür ama EK bandının güneyini 1,35'ten 4,15'e, rayın EK batısını 5,45'e çıkarır (VARSAYIM Ek5-V431, Ek5-I1b düzeltmesi).
SMOOTH_FIT = {'e5b_ortak_tas_A_m3': (0.68, 0.73), 'e5b_kural_asansor_kabini_m3': (0.7, 0.82), 'e5b_kural_yuruyen_yol_4kare_m1': (0.72, 0.9)}
# Metalliği kareye göre ayarlanan malzeme: (kaynağın değeri, Unity'deki değer). EDDY'nin kopya kabininin kırmızı gövdesi (EDDY/kopya_kabini m1;
# metallik 0,35, roughness 0,48): metallikle URP'nin küp yansıması gölgeye bakan yüzlere gri katıyor, E1 / E2 / E3'te güney yüzü ΔE00 5,24,
# eğrisi 5,07–5,27 (bizimki koyu ve soluk). 0,15'le güney 4,23, eğri 3,02, üst 2,24–2,41, batı 1,92; 0,05–0,30 arası dört yüzü ≤ 5 tutar
# (VARSAYIM Ek5-V393, Ek5-H2 düzeltmesi). Yalnız kopya kabini kullanır (Kit_sea'nin spawnerModel'i).
METAL_FIT = {'e5b_EDDY_kopya_kabini_m1': (0.35, 0.15)}
# Taban rengi kareye göre ayarlanan malzeme: (kaynağın değeri, Unity'deki değer). Ek5-I1b: yönlü ortam (Ek5-V408) üst yüzün ışınımını 0,53'ten 0,69'a
# çıkardı; eskiden de tasarımdan açık duran bu yüzler ΔE00 5'i aştı. Doğrusal çarpan: paftanın derzi (pafta_bos m1) ~0,65, iki kanal
# çerçevesi ve EDDY'nin giriş kapısı ~0,78. Kapının batı yüzü 8,65 → 4,25. Rev9 kit tablosunda ve kapısında bu dört malzeme yok
# (VARSAYIM Ek5-V431). Ad ve birleştirme kaynağın değeriyle yapılır; GLB girdisinin baseHex'i kaynağın değerinde kalır.
COLOR_FIT = {'e5b_pafta_pafta_bos_m1': ('#4A5054', '#3C4144'), 'e5b_ortak_kanal_3kare_m8': ('#FFFFFF', '#E4E4E4'),
             'e5b_HEADWATER_kanal_3kare_m2': ('#FFFFFF', '#E4E4E4'), 'e5b_EDDY_kapi_giris_m0': ('#BABEBD', '#A6A9A9'),
             # Koyu pafta (SonSalter_BaskinYenileme §1, 26 Aralık 2026): kaynak pafta_bos'un rengi, yeni board.* tokenı. Altı ton
             # board.base × board.plates.tones (doğrusal), 8 bit'e yuvarlanmış; m8 board.rim, m0 board.side, m9 board.edgeStrip, m12
             # board.cornerCap, m14 board.lightBand
             'e5b_pafta_pafta_bos_m2': ('#D7D9D4', '#7D878B'), 'e5b_pafta_pafta_bos_m6': ('#D8DAD5', '#7E888C'),
             'e5b_pafta_pafta_bos_m3': ('#D9DBD6', '#7F898D'), 'e5b_pafta_pafta_bos_m7': ('#DBDDD8', '#7F898D'),
             'e5b_pafta_pafta_bos_m5': ('#DCDED9', '#808A8E'), 'e5b_pafta_pafta_bos_m4': ('#DDDFDA', '#818B8F'),
             'e5b_pafta_pafta_bos_m8': ('#5D676C', '#4B545A'), 'e5b_pafta_pafta_bos_m0': ('#4A5257', '#3A4146'),
             'e5b_pafta_pafta_bos_m9': ('#D3DADD', '#C3CBCF'), 'e5b_pafta_pafta_bos_m12': ('#535C61', '#434B50'),
             'e5b_pafta_pafta_bos_m14': ('#9AA3A8', '#868F94'),
             # Varilin gri gövdesi yeni zeminle aynı aydınlıktaydı (1,3:1): bölge duvarlarının çarpanı, doğrusal × 0,5 (aynı paket, §1)
             'e5b_kural_varil_m0': ('#FFFFFF', '#BCBCBC'), 'e5b_kural_varil_m1': ('#8E9294', '#676A6B')}
# Işıması taban renginden gelen malzeme: COLOR_FIT rengiyle birlikte değişir (şerit; güç aynı)
EMISSION_FOLLOWS = {'e5b_pafta_pafta_bos_m9'}
# Değerleri tasarımın makine paletinden alınan malzeme: ad → (kaynaktaki taban rengi, paletin malzemesi). Ek5-I2 (Ek5-S173 (b), S178 (b)): mmat.js'nin
# MMAT()'ı önbelleğe alınmış tek nesneyi döndürür, sig.js'nin copier({copy})'si onun body / side alanlarını yerinde değiştirir; dışa aktarıcıda kopyadan
# sonra kurulan on model (dokuz makine ve kural/hurda) kopyanın açık grisini (#8D9196 / #777B80) aldı. Hedef kareler paleti çizer: gövde body, yan side
# (alev robotu m6, m9). Montajcının hunisi M({...c.side, side: DoubleSide}) (sk2.js assembler): yan, iki yüzlü. Alınanlar: taban rengi, metallik, dokular,
# döşeme, kenar kipi, bumpScale; envK (0,35) ve cull kendi değerinde kalır. Kendi grisini isteyen tek makine makine/cogaltici_kopyasi'dır; bugün
# çizilmiyor, çizilirse ayrı malzeme ister. Ad ve birleştirme kaynağın değeriyle yapılır; GLB girdisinin baseHex'i kaynağın değerinde kalır.
# Üçüncü değer ms dokusunun pürüzsüzlüğüne çarpan (Unity'de _Smoothness; paletin kendisinde 1). Ek5-I8: kameraya yalayarak bakan yüzlerde (N·V < 0,3)
# URP'nin çevre yansıması three'nin ortam BRDF yaklaşımından çok açılıyor, on iki yüzün on ikisi ΔE00 5'i aşıyordu. Üç denemeden kabul edilen:
# on bir kartın on iki makinesinde 293 yüzün 42'si > 5 iken 17'si; bugün ≤ 5 olan 251 yüzün hiçbiri aşmaz (VARSAYIM Ek5-V444).
PALETTE_FIT = {'e5b_makine_capa_robotu_m4': ('#8D9196', 'e5b_makine_alev_robotu_m6', 0.84),
               'e5b_makine_capa_robotu_m3': ('#777B80', 'e5b_makine_alev_robotu_m9', 0.72)}
PALETTE_KEYS = ('baseHex', 'metallic', 'smoothness', 'textures', 'tiling', 'offset', 'wrap', 'wrapV', 'bumpScale')
# İki yüzlü ince kabuk: GLB → malzeme dizini (Ek5-I2). three iki yüzlü çizimde arka yüzün normalini çevirir ve ince duvar kendi gölgesinde kalır;
# URP Lit normali çevirmez, gölge payı da duvarın kendi gölgesini yok eder: huninin içi ΔE00 21,6, dışı 8,4 açık kalıyordu. Ağ, dışa ve içe bakan
# iki kabuk olarak yazılır (malzeme tek yüzlü); normal üçgenin kendi yüzünden: ışığa arkası dönük yüz gölgesiz de karanlık (içi 2,7, dışı 1,3).
TWO_FACED = {}   # montajcının hunisi 26 Aralık 2026'da yeni modelle kalktı
# Kaynakta görünmeyen yüzlerin malzemesi (kaynak/three/sk2.js nofilm: MeshBasicMaterial({ visible: false }))
INVISIBLE = {('WAYPOINT/duvar', 5)}
# Hattın eklediği adlı boş düğümler: alev kolunun (düğüm 44) koni memesinin (düğüm 41) ucu, kol ekseni +z
ADD_NODES = {}   # alev robotunun ağzı yeni modelin kendi `uc` düğümü
# Gölge atmayan malzemeler (kaynak/three/b7/board7.js buildPafta, put(…, {cast: false})): derz 1, plakalar 2–7, pah şeridi 9, yan cıvata 15,
# kaide 16. Koordinatlar (10, 11) saydam olduğu için zaten atmaz.
# Kural nesneleri (sk.js, sk2.js): asansörün gösterge düzlemi ve düğmeleri, memenin levhası ve yer halkası, oluğun eriyiği, bandın kayışı,
# robot kolun uyarı levhası.
NO_CAST = {'pafta/pafta_bos': {1, 2, 3, 4, 5, 6, 7, 9, 15, 16}, 'kural/asansor_kabini': {4, 5, 6}, 'kural/co2_memesi': {7, 8},
           'kural/dokum_olugu_4kare': {2}, 'kural/yuruyen_yol_4kare': {0}, 'kural/yuruyen_yol_4kare_durmus': {0}, 'kural/robot_kol': {5}}
# Kural nesnelerinin envK'sı (kaynağın envMapIntensity'si; dökümün renk eşleşmesi burada başka malzemeyi bulabilir): kural/'da hep kaynağın
# varsayılanı, yalnız bulut 0,7 (sk2.js cloud) ve kül izi 1 (sk.js ashMark: envMapIntensity yazılmamış)
ENVK_SET = {('kural/bulut_arti', 0): 0.7, ('kural/bulut_dagilan', 0): 0.7, ('kural/kul_izi', 0): 1.0}
# Saydamların çizim sırası: kaynağın renderOrder'ı (cam korkuluk 3, bulut 5, alev 6) malzemenin kuyruk kayması olur. Kül izi (1) yerde,
# işaretlerin (kuyruk 3001, 3002) altında kalsın diye kaymasız.
QUEUE = {('kural/bulut_arti', 0): 5, ('kural/bulut_dagilan', 0): 5, ('kural/yuruyen_yol_4kare', 2): 3, ('kural/yuruyen_yol_4kare_durmus', 2): 3}
QUEUE.update({('kural/kereste_yigini_yaniyor', i): 6 for i in range(6, 15)})
QUEUE['kural/varil_fitilli', 7] = 6
# Gölge almayan malzemeler (kaynakta recv: false)
NO_RECV = {('kural/bulut_arti', 0), ('kural/bulut_dagilan', 0)}
SIZE_TOL = 0.003
# Yazısız türevler: taban dokusunun piksel özeti (ham GLB baytlarının md5'i, ilk 8) → (ad, yazının dikdörtgeni (x0, y0, x1, y1; ham doku
# koordinatı, glTF'te görüntü yukarıdan aşağı), yazının dili)
TEXT_FREE = {
    '48afbaf6': ('kapi_cikis_levha', (10, 10, 502, 118), 'ÇIKIŞ'),
    '576ddaab': ('kapi_gecit_levha', (10, 10, 502, 118), 'GEÇİT'),
    '95b86891': ('kapi_giris_levha', (10, 10, 502, 118), 'GİRİŞ'),
    '16a924a4': ('kopya_etiket', (2, 1, 126, 27), 'KOPYA'),
    '0245400d': ('ikmal_etiket', (4, 4, 252, 92), 'İKMAL'),
    '373ecb0a': ('sogutma_etiket', (2, 120, 254, 158), 'SOĞUTMA'),
    # Ek 5 (Ek5-C1). Yeni kopya dolabında yazı yok, yalnız simge.
    'd01be8c8': ('kapi_giris_tabela', (10, 10, 502, 118), 'GİRİŞ'),
    'e6eaa5ce': ('kapi_cikis_tabela', (10, 10, 502, 118), 'ÇIKIŞ'),
    'e83b649a': ('ikmal_sablon', (2, 2, 510, 158), 'İKMAL'),
    'c2a4dd2a': ('kasa_kod_sablon', (2, 2, 510, 158), '07-K'),
    # Kural nesneleri (Ek5-G2a): levhanın alt satırı (CO₂ dokuda kalır) ve göstergenin durak harfi
    '7cb68c33': ('meme_levha', (12, 12, 180, 47), 'MEME A'),
    'ac5262af': ('asansor_gosterge', (100, 8, 150, 56), 'A'),
}
# Ek 5 dokusu → yerine kullanılan Rev6 dokusu (özetler TEXT_FREE'deki gibi). Soğutma etiketi: düzen aynı, ama paket yazısını yedek serif fontla
# basmış; Rev6'nınki kaynağın istediği Libre Franklin (bmodels.js). Rengi GLB'deki taban renginden gelir.
REV6_TWIN = {'7740ffa9': '373ecb0a'}


def read_glb(path):
    return read_glb_bytes(open(path, 'rb').read())


def read_glb_bytes(data):
    magic, ver, length = struct.unpack_from('<III', data, 0)
    if magic != 0x46546C67: raise ValueError('GLB değil')
    off = 12; js = None; bin_ = None
    while off < length:
        clen, ctype = struct.unpack_from('<II', data, off); off += 8
        chunk = data[off:off + clen]; off += clen
        if ctype == 0x4E4F534A: js = json.loads(chunk.decode('utf-8'))
        elif ctype == 0x004E4942: bin_ = chunk
    return data, js, bin_


def lin2srgb(c):
    c = max(0.0, min(1.0, c))
    return 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def hexs(rgb):
    return '#' + ''.join('%02X' % round(lin2srgb(x) * 255) for x in rgb[:3])


def r6(x):
    return None if x is None else round(float(x), 6)


def envk_tables():
    """Döküm başına (taban rengi, metallik ya da 'harita') → envK değerleri. Metalliği haritadan gelen satır ("harita (B)") dokulu
    malzemenindir; ışıksız satırlar (URP/Unlit) alınmaz (ENVK_UNLIT)."""
    out = []
    for path in ENVK_SRC:
        t = {}
        for e in json.load(open(os.path.join(BASE, path), encoding='utf-8')):
            if e.get('shader') == 'URP/Unlit': continue
            m = r6(e['metallic']) if isinstance(e['metallic'], (int, float)) else 'harita'
            t.setdefault((e['baseColor'].upper(), m), set()).add(r6(e['envK']))
        out.append(t)
    return out


def envk_of(tables, base_hex, metal, mapped):
    """Malzemenin envK'sı ve kaynağı. Dökümlerde yoksa ENVK_DEFAULT; bir dökümde tek değilse None (hata)."""
    for path, t in zip(ENVK_SRC, tables):
        found = t.get((base_hex, r6(metal))) or (t.get((base_hex, 'harita')) if mapped else None) or set()
        if len(found) == 1: return next(iter(found)), os.path.basename(path)
        if found: return None, '%s: %s' % (os.path.basename(path), sorted(found))
    return ENVK_DEFAULT, 'varsayılan'


def pixhash(a):
    return hashlib.md5(np.ascontiguousarray(a).tobytes()).hexdigest()[:10]


def png_bytes(a):
    bio = io.BytesIO()
    mode = 'RGBA' if a.shape[2] == 4 else 'RGB'
    Image.fromarray(np.ascontiguousarray(a.astype(np.uint8)), mode).save(bio, format='PNG', compress_level=9)
    return bio.getvalue()


def bake_ms(mr, metallic_factor, roughness_factor):
    """MR → MS (URP Metallic Alpha): R = B · metallicFactor, G = B = 0, A = 255 − G · roughnessFactor (menu_glb.py ile aynı)."""
    out = np.zeros(mr.shape[:2] + (4,), np.uint8)
    out[..., 0] = np.round(mr[..., 2].astype(np.float64) * metallic_factor).astype(np.uint8)
    out[..., 3] = (255 - np.round(mr[..., 1].astype(np.float64) * roughness_factor)).astype(np.uint8)
    return out


def bump_normal(bump):
    """EXT_materials_bump yüksekliği → teğet uzayı normal (G çevrik: Flip Green ile içe aktarılır; salter_glb.py conduit_normal)."""
    h = bump[..., 0].astype(np.float64) / 255.0
    hp = np.pad(h, ((1, 1), (1, 1)), mode='wrap')
    hs = (hp[:-2, 1:-1] + 2 * hp[1:-1, 1:-1] + hp[2:, 1:-1]) / 4
    hs = np.pad(hs, ((1, 1), (1, 1)), mode='wrap')
    k = 5.0
    dx = (hs[1:-1, 2:] - hs[1:-1, :-2]) / 2 * k
    dr = (hs[2:, 1:-1] - hs[:-2, 1:-1]) / 2 * k
    n = np.stack([-dx, dr, np.ones_like(dx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    out = np.zeros(bump.shape[:2] + (4,), np.uint8)
    out[..., 0] = np.round((n[..., 0] * 0.5 + 0.5) * 255)
    out[..., 1] = np.round((-n[..., 1] * 0.5 + 0.5) * 255)
    out[..., 2] = np.round((n[..., 2] * 0.5 + 0.5) * 255)
    out[..., 3] = 255
    return out


def text_free(a, rect, thr=40, grow=2):
    """Dikdörtgenin içinde zeminden (dikdörtgenin ortanca rengi) ayrılan pikseller (yazı) zemin rengiyle doldurulur."""
    x0, y0, x1, y1 = rect
    res = a.copy()
    region = a[y0:y1, x0:x1, :3].astype(np.int32)
    bg = np.median(region.reshape(-1, 3), axis=0)
    mask = np.abs(region - bg).max(axis=-1) > thr
    m = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(2 * grow + 1))
    mask = np.asarray(m) > 0
    sub = res[y0:y1, x0:x1]
    sub[mask, :3] = np.round(bg).astype(np.uint8)
    res[y0:y1, x0:x1] = sub
    return res, int(mask.sum()), '#%02X%02X%02X' % tuple(int(round(c)) for c in bg)


def mat4(n):
    if 'matrix' in n: return np.array(n['matrix'], np.float64).reshape(4, 4).T
    t = n.get('translation', [0, 0, 0]); r = n.get('rotation', [0, 0, 0, 1]); s = n.get('scale', [1, 1, 1])
    x, y, z, w = r
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    M = np.eye(4); M[:3, :3] = R * np.array(s); M[:3, 3] = t
    return M


def add_node(raw, parent, tip, name, translation):
    """GLB'ye `parent`in çocuğu olan adlı boş düğüm ekler (en sona: var olan dizinler kaymaz). İkili bölüm aynı kalır; noktanın `tip` ağının
    ekseninde (x, y) ve +z ucunda olduğu denetlenir."""
    clen = struct.unpack_from('<I', raw, 12)[0]
    js = json.loads(raw[20:20 + clen].decode('utf-8'))
    nodes = js['nodes']
    box = js['accessors'][js['meshes'][nodes[tip]['mesh']]['primitives'][0]['attributes']['POSITION']]
    c = np.array([[x, y, z, 1] for x in (box['min'][0], box['max'][0]) for y in (box['min'][1], box['max'][1])
                  for z in (box['min'][2], box['max'][2])]) @ mat4(nodes[tip]).T
    end = [*((c.min(0) + c.max(0)) / 2)[:2], c.max(0)[2]]
    if tip not in nodes[parent]['children'] or any(abs(u - v) > 1e-3 for u, v in zip(end, translation)):
        raise ValueError('%s: düğüm %d\'in ucu %s, beklenen %s' % (name, tip, np.round(end, 4).tolist(), translation))
    nodes.append(dict(name=name, translation=translation))
    nodes[parent]['children'].append(len(nodes) - 1)
    chunk = json.dumps(js, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    chunk += b' ' * (-len(chunk) % 4)
    rest = raw[20 + clen:]
    return struct.pack('<IIIII', 0x46546C67, 2, 20 + len(chunk) + len(rest), len(chunk), 0x4E4F534A) + chunk + rest


def lift_node(raw, node, old_y, new_y):
    """Düğümün yerel y'sini `old_y`'den `new_y`'ye taşır (matris ya da translation; NODE_LIFT). İkili bölüm aynı kalır; eski değer tutmazsa hata."""
    clen = struct.unpack_from('<I', raw, 12)[0]
    js = json.loads(raw[20:20 + clen].decode('utf-8'))
    n = js['nodes'][node]
    if 'matrix' in n: cur, slot, at = n['matrix'], 'matrix', 13
    else: cur, slot, at = n.setdefault('translation', [0, 0, 0]), 'translation', 1
    if abs(cur[at] - old_y) > 1e-6: raise ValueError('düğüm %d\'in y\'si %s, beklenen %s' % (node, cur[at], old_y))
    cur[at] = new_y
    chunk = json.dumps(js, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    chunk += b' ' * (-len(chunk) % 4)
    rest = raw[20 + clen:]
    return struct.pack('<IIIII', 0x46546C67, 2, 20 + len(chunk) + len(rest), len(chunk), 0x4E4F534A) + chunk + rest


def two_faced(raw, mi):
    """`mi` malzemesinin üçgenlerini dışa ve içe bakan iki kabuğa çevirir: köşeler üçgen başına ayrı, normal üçgenin yüzünden (ikinci kabukta
    ters). Yeni veri ikili bölümün sonuna eklenir; düğüm, ağ, malzeme ve öteki primitiflerin dizinleri kaymaz. Dönen: (GLB, üçgen sayısı)."""
    _, js, bin_ = read_glb_bytes(raw)
    bin_ = bin_[:js['buffers'][0]['byteLength']]
    users = [p for m in js['meshes'] for p in m['primitives'] if p.get('material') == mi]
    if not users or not js['materials'][mi].get('doubleSided'): raise ValueError('malzeme %d iki yüzlü değil ya da kullanılmıyor' % mi)

    def read(i):
        a = js['accessors'][i]; v = js['bufferViews'][a['bufferView']]
        dt, n = {5126: '<f4', 5125: '<u4', 5123: '<u2'}[a['componentType']], {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]
        if v.get('byteStride', n * np.dtype(dt).itemsize) != n * np.dtype(dt).itemsize: raise ValueError('aralıklı köşe düzeni')
        return np.frombuffer(bin_, dt, a['count'] * n, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, n)

    def add(arr, kind, target):
        nonlocal bin_
        bin_ += b'\0' * (-len(bin_) % 4)
        js['bufferViews'].append(dict(buffer=0, byteOffset=len(bin_), byteLength=arr.nbytes, target=target))
        bin_ += arr.tobytes()
        acc = dict(bufferView=len(js['bufferViews']) - 1, componentType=5126 if kind != 'SCALAR' else 5123, count=len(arr), type=kind)
        if kind == 'VEC3': acc.update(min=arr.min(0).tolist(), max=arr.max(0).tolist())
        js['accessors'].append(acc)
        return len(js['accessors']) - 1

    total = 0
    for p in users:
        if set(p['attributes']) != {'POSITION', 'NORMAL', 'TEXCOORD_0'} or p.get('mode', 4) != 4: raise ValueError('beklenmeyen primitif %s' % p)
        pos, uv, tri = read(p['attributes']['POSITION']), read(p['attributes']['TEXCOORD_0']), read(p['indices']).reshape(-1, 3)
        face = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]).astype(np.float64)
        face /= np.linalg.norm(face, axis=1, keepdims=True)
        order = np.concatenate([tri, tri[:, ::-1]]).ravel()
        normal = np.repeat(np.concatenate([face, -face]), 3, axis=0).astype('<f4')
        p['attributes'] = dict(POSITION=add(pos[order], 'VEC3', 34962), NORMAL=add(normal, 'VEC3', 34962), TEXCOORD_0=add(uv[order], 'VEC2', 34962))
        p['indices'] = add(np.arange(len(order), dtype='<u2'), 'SCALAR', 34963)
        total += 2 * len(tri)
    del js['materials'][mi]['doubleSided']
    js['buffers'][0]['byteLength'] = len(bin_)
    chunk = json.dumps(js, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    chunk += b' ' * (-len(chunk) % 4)
    bin_ += b'\0' * (-len(bin_) % 4)
    return (struct.pack('<IIIII', 0x46546C67, 2, 28 + len(chunk) + len(bin_), len(chunk), 0x4E4F534A) + chunk +
            struct.pack('<II', len(bin_), 0x004E4942) + bin_, total)


def ek5_key(path):
    """Ek 5 yolu (glb/baskin'e göre, uzantısız) → Unity anahtarı "<grup>/<ad>"."""
    if path in EK5_MAP: return EK5_MAP[path]
    grp, name = path.rsplit('/', 1)
    if grp.startswith('kitler/'): return grp[len('kitler/'):] + '/' + name
    return ('ortak/' if grp == 'tas' else grp + '/') + name


def duvar_table():
    """Duvar hasarı paketinin modeller.json'u → {"<TESİS>/<ad>": manifest satırı}. Paketin biçimi dosya / ucgen / altAg / min / max (renkAdlari:
    yıkıkta kalan kare renkleri); satır tek ağlı (meshes 1), malzeme sayısı alt ağ sayısı, ölçü max − min."""
    rows = json.load(open(os.path.join(BASE, DUVAR_PACKAGE, 'modeller.json'), encoding='utf-8'))
    out = {}
    for e in rows:
        key = e['dosya'][len('glb/'):-len('.glb')]
        out[key] = dict(tris=e['ucgen'], meshes=1, mats=e['altAg'], min=e['min'], size=[round(b - a, 6) for a, b in zip(e['min'], e['max'])],
                        colourNames=e.get('renkAdlari'))
    return out


def figur_table():
    """İnsan figürleri paketinin modeller.json'u → {"figur/<dosya>": dosyanın kaydı} (malzemeler, dugumler)."""
    rows = json.load(open(os.path.join(BASE, FIGUR_PACKAGE, 'modeller.json'), encoding='utf-8'))['dosyalar']
    return {'figur/' + name[:-len('.glb')]: row for name, row in rows.items()}


def figur_problems(glb, row):
    """GLB ile modeller.json'un farkları: malzeme adları, düğümler, düğüm başına alt ağ → üçgen, sınır kutusu, çapalar ve sargı."""
    js, out = glb.js, []
    names = [m.get('name') for m in js['materials']]
    if names != list(row['malzemeler']): out.append('malzemeler %s, modeller.json %s' % (names, list(row['malzemeler'])))
    top = {js['nodes'][i]['name']: js['nodes'][i] for i in js['scenes'][js.get('scene', 0)]['nodes']}
    if set(top) != set(row['dugumler']): out.append('kök düğümler farklı: %s' % sorted(set(top) ^ set(row['dugumler'])))

    def count(p): return js['accessors'][p['indices']]['count'] // 3

    for name, want in row['dugumler'].items():
        n = top.get(name)
        if n is None or 'mesh' not in n: out.append('%s: ağı yok' % name); continue
        prims = js['meshes'][n['mesh']]['primitives']
        got = {names[p['material']]: count(p) for p in prims}
        if list(got.items()) != list(want['alt_ag'].items()): out.append('%s: alt ağlar %s, modeller.json %s' % (name, got, want['alt_ag']))
        acc = [js['accessors'][p['attributes']['POSITION']] for p in prims]
        lo, hi = np.min([a['min'] for a in acc], 0), np.max([a['max'] for a in acc], 0)
        if np.abs(np.array([lo, hi]) - np.array(want['kutu'])).max() > SIZE_TOL: out.append('%s: kutu %s %s, modeller.json %s' % (name, lo, hi, want['kutu']))
        kids = [js['nodes'][c] for c in n.get('children', [])]
        anchors = {k['name']: k.get('translation', [0, 0, 0]) for k in kids if 'mesh' not in k}
        there = want.get('capa') or {}
        if set(anchors) != set(there) or any(np.abs(np.array(anchors[k]) - np.array(there[k])).max() > SIZE_TOL for k in anchors):
            out.append('%s: çapalar %s, modeller.json %s' % (name, anchors, there))
        wraps = [k for k in kids if 'mesh' in k]
        got = sum(count(p) for k in wraps for p in js['meshes'][k['mesh']]['primitives'])
        if got != (want.get('sargi_ucgen') or 0) or any(k['name'] != 'sargi' for k in wraps): out.append('%s: sargı %d üçgen, modeller.json %s' % (name, got, want.get('sargi_ucgen')))
    return out


def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def yenileme_problems(glb, row):
    """Yeni makine GLB'sinin modeller.json'la farkları: üçgen, sınır kutusu, adlı düğümler ve yerleri, malzemeler, tek kök."""
    js, out = glb.js, []
    tris, lo, hi, _ = glb.stats()
    if tris != row['ucgen']: out.append('üçgen %d, modeller.json %d' % (tris, row['ucgen']))
    if np.abs(np.array([lo, hi]) - np.array([row['enAlt'], row['enUst']])).max() > SIZE_TOL: out.append('kutu %s %s, modeller.json %s %s' % (lo, hi, row['enAlt'], row['enUst']))
    if [m.get('name') for m in js['materials']] != list(row['malzeme']): out.append('malzemeler farklı')
    roots = js['scenes'][js.get('scene', 0)]['nodes']
    if len(roots) != 1 or js['nodes'][roots[0]].get('name') != glb.name or 'mesh' not in js['nodes'][roots[0]]: return out + ['tek, adlı ve ağlı kökü yok']
    kids = {js['nodes'][c]['name']: js['nodes'][c].get('translation', [0, 0, 0]) for c in js['nodes'][roots[0]].get('children', [])}
    want = row.get('dugum') or {}
    if set(kids) != set(want) or any(np.abs(np.array(kids[k]) - np.array(want[k])).max() > SIZE_TOL for k in kids): out.append('düğümler %s, modeller.json %s' % (kids, want))
    return out


def on_base(base, body, name, disc, hot=None):
    """Gövdeyi (yeni GLB) bugünkü tabanın üstüne kurar: kök `name` → taban, ic_disk, halka (base'in düğümleri), govde (body'nin kökü, çocuklarıyla).
    Malzeme sırası taban, iç disk (`disc` rengiyle), halka, boya, ışık. `hot`: (png baytları, güç) boyanın ışıma dokusu."""
    js = dict(asset=dict(version='2.0', generator='baskin_glb.py'), scene=0, scenes=[dict(nodes=[0])], nodes=[dict(name=name, children=[])],
              meshes=[], materials=[], textures=[], samplers=[], images=[], bufferViews=[], accessors=[], extensionsUsed=[])
    out = bytearray()

    def view(src, i):
        v = dict(src.js['bufferViews'][i]); o = v.get('byteOffset', 0)
        out.extend(b'\0' * (-len(out) % 4))
        v.update(buffer=0, byteOffset=len(out)); out.extend(src.bin[o:o + v['byteLength']])
        js['bufferViews'].append(v); return len(js['bufferViews']) - 1

    def importer(src):
        views, accs, texs, mats = {}, {}, {}, {}

        def acc(i):
            if i not in accs:
                a = dict(src.js['accessors'][i])
                if a['bufferView'] not in views: views[a['bufferView']] = view(src, a['bufferView'])
                a['bufferView'] = views[a['bufferView']]; js['accessors'].append(a); accs[i] = len(js['accessors']) - 1
            return accs[i]

        def tex(i):
            if i not in texs:
                t = src.js['textures'][i]; im = dict(src.js['images'][t['source']]); im['bufferView'] = view(src, im['bufferView'])
                js['images'].append(im); js['samplers'].append(src.js['samplers'][t['sampler']])
                js['textures'].append(dict(source=len(js['images']) - 1, sampler=len(js['samplers']) - 1)); texs[i] = len(js['textures']) - 1
            return texs[i]

        def mat(i):
            if i not in mats:
                m = json.loads(json.dumps(src.js['materials'][i]))
                for box in (m, m.get('pbrMetallicRoughness', {})):
                    for v in box.values():
                        if isinstance(v, dict) and 'index' in v: v['index'] = tex(v['index'])
                if 'EXT_materials_bump' in (m.get('extensions') or {}): raise ValueError('%s: bump taşınmaz' % src.key)
                js['materials'].append(m); mats[i] = len(js['materials']) - 1
            return mats[i]

        def mesh(i):
            ps = [dict(p, attributes={k: acc(v) for k, v in p['attributes'].items()}, material=mat(p['material']), **({'indices': acc(p['indices'])} if 'indices' in p else {}))
                  for p in src.js['meshes'][i]['primitives']]
            js['meshes'].append(dict(primitives=ps)); return len(js['meshes']) - 1

        for e in src.js.get('extensionsUsed', []):
            if e != 'EXT_materials_bump' and e not in js['extensionsUsed']: js['extensionsUsed'].append(e)
        return mesh, mat

    def node(parent, n):
        js['nodes'].append(n); js['nodes'][parent].setdefault('children', []).append(len(js['nodes']) - 1); return len(js['nodes']) - 1

    mesh, mat = importer(base)
    for label, i in YENILEME_BASE_NODES:
        n = base.js['nodes'][i]
        node(0, dict({k: n[k] for k in ('matrix', 'translation', 'rotation', 'scale') if k in n}, name=label, mesh=mesh(n['mesh'])))
    js['materials'][mat(base.js['meshes'][base.js['nodes'][1]['mesh']]['primitives'][0]['material'])] = dict(name='makine_ic_disk', pbrMetallicRoughness=dict(
        baseColorFactor=[lin(int(disc[i:i + 2], 16) / 255) for i in (1, 3, 5)] + [1], metallicFactor=0, roughnessFactor=0.5))
    mesh, mat = importer(body)

    def walk(i, parent, label=None):
        n = dict(body.js['nodes'][i]); kids = n.pop('children', [])
        if label: n['name'] = label
        if 'mesh' in n: n['mesh'] = mesh(n['mesh'])
        at = node(parent, n)
        for c in kids: walk(c, at)

    walk(body.js['scenes'][body.js.get('scene', 0)]['nodes'][0], 0, 'govde')
    if hot:
        png, power = hot
        paint = js['materials'][mat(0)]
        out.extend(b'\0' * (-len(out) % 4)); js['bufferViews'].append(dict(buffer=0, byteOffset=len(out), byteLength=len(png))); out.extend(png)
        js['images'].append(dict(bufferView=len(js['bufferViews']) - 1, mimeType='image/png'))
        js['textures'].append(dict(source=len(js['images']) - 1, sampler=js['textures'][paint['pbrMetallicRoughness']['baseColorTexture']['index']]['sampler']))
        paint.update(name='makine_boya_kizgin', emissiveTexture=dict(index=len(js['textures']) - 1), emissiveFactor=[1, 1, 1],
                     extensions=dict(KHR_materials_emissive_strength=dict(emissiveStrength=power)))
    js['buffers'] = [dict(byteLength=len(out))]
    chunk = json.dumps(js, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    chunk += b' ' * (-len(chunk) % 4)
    out.extend(b'\0' * (-len(out) % 4))
    return (struct.pack('<IIIII', 0x46546C67, 2, 28 + len(chunk) + len(out), len(chunk), 0x4E4F534A) + chunk +
            struct.pack('<II', len(out), 0x004E4942) + bytes(out))


class Glb:
    def __init__(self, grp, name, src=SRC, file=None, raw=None):
        """`file`: kaynak yolu Unity anahtarından başkaysa (Ek 5 katmanı), src'ye göre ve uzantısız. `raw`: dosyadan değil, hazır baytlardan."""
        self.grp, self.name, self.key = grp, name, grp + '/' + name
        self.file = file or self.key
        self.raw, self.js, self.bin = read_glb_bytes(raw) if raw else read_glb(os.path.join(src, self.file + '.glb'))
        if self.key in ADD_NODES:
            self.raw = add_node(self.raw, **ADD_NODES[self.key])
            self.js['nodes'] = json.loads(self.raw[20:20 + struct.unpack_from('<I', self.raw, 12)[0]].decode('utf-8'))['nodes']
        if self.key in NODE_LIFT:
            self.raw = lift_node(self.raw, *NODE_LIFT[self.key])
            self.js['nodes'] = json.loads(self.raw[20:20 + struct.unpack_from('<I', self.raw, 12)[0]].decode('utf-8'))['nodes']
        self.images = []
        for i, im in enumerate(self.js.get('images', [])):
            bv = self.js['bufferViews'][im['bufferView']]
            o = bv.get('byteOffset', 0)
            b = self.bin[o:o + bv['byteLength']]
            a = np.asarray(Image.open(io.BytesIO(b)).convert('RGBA'))
            ext = 'png' if b[:8] == b'\x89PNG\r\n\x1a\n' else 'jpg'
            self.images.append(dict(i=i, bytes=b, arr=a, w=a.shape[1], h=a.shape[0], ext=ext, hash=pixhash(a),
                                    rawhash=hashlib.md5(b).hexdigest()[:8]))

    def tex(self, ti, problems, where):
        if ti.get('texCoord', 0) != 0: problems.append('%s: texCoord %d' % (where, ti['texCoord']))
        tx = self.js['textures'][ti['index']]
        smp = self.js['samplers'][tx['sampler']] if 'sampler' in tx else {}
        wrapS = 'Repeat' if smp.get('wrapS', 10497) == 10497 else 'Clamp'
        wrapT = 'Repeat' if smp.get('wrapT', 10497) == 10497 else 'Clamp'
        tt = (ti.get('extensions') or {}).get('KHR_texture_transform', {})
        if tt.get('offset') and any(abs(v) > 1e-6 for v in tt['offset']): problems.append('%s: doku kayması %s' % (where, tt['offset']))
        img = self.images[tx['source']]
        rot = tt.get('rotation', 0)
        if abs(rot) > 1e-6:
            # URP malzemesi UV döndürmez: π/2 dokuya pişer (uv' = R·S·uv → I'(p, q) = I(q, 1 − p), np.rot90(−1)); ölçek aynı kalır
            if abs(rot - np.pi / 2) > 1e-6: problems.append('%s: doku dönüşü %g' % (where, rot))
            else:
                a = np.rot90(img['arr'], -1)
                img = dict(img, arr=a, hash=pixhash(a), bytes=None, ext='png', rot90=True)
        return img, wrapS, wrapT, tt.get('scale')

    def node_prims(self):
        out = {}
        for ni, n in enumerate(self.js['nodes']):
            if 'mesh' in n:
                out[ni] = [p.get('material', -1) for p in self.js['meshes'][n['mesh']]['primitives']]
        return out

    def stats(self):
        """Sahnenin üçgen sayısı ve dünya sınır kutusu (düğüm dönüşümleriyle, erişimci min/max köşelerinden)."""
        js = self.js; tris = 0; lo = np.full(3, np.inf); hi = np.full(3, -np.inf); layouts = []

        def walk(i, parent):
            nonlocal tris, lo, hi
            n = js['nodes'][i]; M = parent @ mat4(n)
            if 'mesh' in n:
                attrs = set()
                for p in js['meshes'][n['mesh']]['primitives']:
                    acc = p['indices'] if 'indices' in p else p['attributes']['POSITION']
                    tris += js['accessors'][acc]['count'] // 3
                    a = js['accessors'][p['attributes']['POSITION']]
                    mn, mx = a['min'], a['max']
                    for cx in (mn[0], mx[0]):
                        for cy in (mn[1], mx[1]):
                            for cz in (mn[2], mx[2]):
                                v = M @ np.array([cx, cy, cz, 1.0])
                                lo = np.minimum(lo, v[:3]); hi = np.maximum(hi, v[:3])
                    attrs.add(tuple(sorted(p['attributes'])))
                layouts.append((i, attrs))
            for c in n.get('children', []): walk(c, M)

        for r in js['scenes'][js.get('scene', 0)]['nodes']: walk(r, np.eye(4))
        return tris, lo, hi, layouts


class Textures:
    """Dosya adı → doku. Aynı ad iki farklı içerikle gelirse hata."""
    def __init__(self, errors):
        self.items, self.errors = {}, errors

    def add(self, name, role, arr, wrap, wrapV, source, raw=None, kind='kaynak'):
        t = self.items.get(name)
        if t is not None:
            if t['hash'] != pixhash(arr): self.errors.append('aynı adla iki farklı doku: %s (%s; %s)' % (name, t['sources'][0], source))
            if t['role'] != role: self.errors.append('aynı doku iki rolde: %s (%s, %s)' % (name, t['role'], role))
            if source not in t['sources']: t['sources'].append(source)
        else:
            self.items[name] = dict(file=TEX_DIR + '/' + name, role=role, w=int(arr.shape[1]), h=int(arr.shape[0]), wrap=wrap, wrapV=wrapV,
                                    hash=pixhash(arr), kind=kind, sources=[source], data=raw if raw is not None else png_bytes(arr))
        return TEX_DIR + '/' + name


def read_material(glb, mi, textures, envk, problems, derived, envk_from):
    """glTF malzemesi → Unity malzemesinin değerleri (JSON'daki unityMaterials alanları). Dokular `textures`e yazılır."""
    m = glb.js['materials'][mi]
    where = '%s#m%d' % (glb.key, mi)
    pbr = m.get('pbrMetallicRoughness', {})
    bcf = pbr.get('baseColorFactor', [1, 1, 1, 1])
    metal, rough = pbr.get('metallicFactor', 1.0), pbr.get('roughnessFactor', 1.0)
    ext = m.get('extensions') or {}
    unlit = 'KHR_materials_unlit' in ext
    blend = m.get('alphaMode') == 'BLEND'
    if m.get('alphaMode') == 'MASK': problems.append('%s: alphaMode MASK' % where)
    tex_files, tiling, wrap, wrapV, bump_scale = {}, None, None, None, None
    for role, ti in (('baseColor', pbr.get('baseColorTexture')), ('metallicRoughness', pbr.get('metallicRoughnessTexture')),
                     ('normal', m.get('normalTexture')), ('emissive', m.get('emissiveTexture'))):
        if ti is None: continue
        img, wS, wT, scale = glb.tex(ti, problems, where)
        if scale:
            t = [r6(scale[0]), r6(scale[1])]
            if tiling is not None and tiling != t: problems.append('%s: dokularda farklı ölçek' % where)
            tiling = t
        wrap = wS if wrap is None else wrap
        wrapV = wT if wrapV is None else wrapV
        src = '%s#image%d' % (glb.key, img['i']) + (' (Rev6 dokusu)' if img.get('twin') else '') + (
            ' (KHR_texture_transform π/2 pişti)' if img.get('rot90') else '')
        h = img['hash']
        if role == 'metallicRoughness':
            tex_files['ms'] = textures.add('e5b_%s_ms_%03d_%03d.png' % (h, round(metal * 100), round(rough * 100)), 'ms',
                                           bake_ms(img['arr'], metal, rough), wS, wT,
                                           src + ' MR → MS (R = B·%g, A = 255 − G·%g)' % (metal, rough), kind='pişirme')
        elif role == 'normal':
            tex_files['normal'] = textures.add('e5b_%s_normal.%s' % (h, img['ext']), 'normal', img['arr'], wS, wT, src, raw=img['bytes'])
            if abs(ti.get('scale', 1.0) - 1.0) > 1e-6: bump_scale = r6(ti.get('scale', 1.0))
        else:
            # Taban ya da ışıma. Saydam malzemenin tabanı alfasıyla içe aktarılır; ışıma dokusunun alfası okunmaz.
            part_role = 'saydam' if role == 'baseColor' and blend else 'taban'
            if img['rawhash'] in TEXT_FREE:
                part, rect, word = TEXT_FREE[img['rawhash']]
                arr, n, bg = text_free(img['arr'], rect)
                f = textures.add('e5b_%s_yazisiz_%s.png' % (part, part_role), part_role, arr, wS, wT,
                                 '%s yazısız ("%s" zemin %s ile dolduruldu, %d px)' % (src, word, bg, n), kind='türev')
                derived[img['rawhash']] = (part, word, n, bg)
            else:
                f = textures.add('e5b_%s_%s.%s' % (h, part_role, img['ext']), part_role, img['arr'], wS, wT, src, raw=img['bytes'])
            tex_files['taban' if role == 'baseColor' else 'isima'] = f
    bump = ext.get('EXT_materials_bump')
    if bump:
        img, wS, wT, scale = glb.tex(bump['bumpTexture'], problems, where)
        if scale: tiling = [r6(scale[0]), r6(scale[1])]
        if 'normal' in tex_files: problems.append('%s: hem normal hem bump' % where)
        tex_files['normal'] = textures.add('e5b_%s_bump_normal.png' % img['hash'], 'normal', bump_normal(img['arr']), wS, wT,
                                           '%s#image%d EXT_materials_bump (bumpFactor %g) → normal, k 5, G çevrik%s' %
                                           (glb.key, img['i'], bump.get('bumpFactor', 1), ' (π/2 pişti)' if img.get('rot90') else ''), kind='türev')
        wrap, wrapV = wS, wT
    hasMR = 'ms' in tex_files
    es = ext.get('KHR_materials_emissive_strength', {}).get('emissiveStrength', 1.0)
    em = m.get('emissiveFactor', [0, 0, 0])
    emission = [r6(em[0]), r6(em[1]), r6(em[2]), r6(es)] if any(em) and es > 0 else None
    base_hex, alpha = hexs(bcf), r6(bcf[3] if len(bcf) > 3 else 1.0)
    if unlit: env_k, envk_from[where] = ENVK_UNLIT, 'ışıksız'
    elif glb.key in KURAL_KEYS: env_k, envk_from[where] = ENVK_SET.get((glb.key, mi), ENVK_DEFAULT), 'kaynak (kural)'
    elif glb.grp == 'figur': env_k, envk_from[where] = ENVK_DEFAULT, 'figür'
    elif (m.get('name') or '').startswith('makine_'): env_k, envk_from[where] = ENVK_MAKINE, 'yeni makine'
    else:
        env_k, envk_from[where] = envk_of(envk, base_hex, metal, hasMR)
        if env_k is None: problems.append('%s: envK tek değil (%s, m %g; %s)' % (where, base_hex, metal, envk_from[where]))
        elif glb.key in PAFTA and envk_from[where] == 'varsayılan': problems.append('%s: envK dökümde yok (%s, m %g)' % (where, base_hex, metal))
    if unlit:
        # Işıksız: taban siyah (ışık almaz), aynı renk ve doku ışıma olarak
        emission = [r6(bcf[0]), r6(bcf[1]), r6(bcf[2]), 1.0]
        if 'taban' in tex_files: tex_files['isima'] = tex_files['taban']
        base_hex = '#000000'
    if (glb.key, mi) in INVISIBLE:
        if not unlit or tex_files: problems.append('%s: INVISIBLE ama ışıksız ve dokusuz değil' % where)
        emission, alpha, blend = None, 0.0, True
    offset = None
    if tiling is not None and abs(tiling[1] - round(tiling[1])) > 1e-6:
        offset = [0.0, r6((1 - tiling[1]) % 1.0)]
    return dict(catalogId=None, catalogName=None, baseHex=base_hex, alpha=alpha,
                metallic=None if (hasMR and metal == 1) else r6(0 if unlit else metal),
                smoothness=None if hasMR else r6(0 if unlit else 1 - rough),
                envK=env_k, emissionLinear=emission, textures=dict(sorted(tex_files.items())), tiling=tiling, offset=offset,
                wrap=wrap if tex_files else None, surface='Transparent' if blend else 'Opaque', queueOffset=QUEUE.get((glb.key, mi)),
                receiveShadows=(glb.key, mi) not in NO_RECV, bumpScale=bump_scale, cull='Off' if m.get('doubleSided') else None)


def signature(vals):
    return json.dumps(vals, sort_keys=True)


def arg_value(flag):
    """--flag'in ardındaki değer (başka bir --seçenek değilse)."""
    if flag not in sys.argv: return None
    i = sys.argv.index(flag) + 1
    return sys.argv[i] if i < len(sys.argv) and not sys.argv[i].startswith('--') else None


def disk_diff(root, files):
    """Klasörün beklenen içerikle farkı: (eksik, farklı, fazla). .meta ve pipeline dışı dosyalar (e5b_ ile başlamayan doku) sayılmaz."""
    missing, other = [], []
    for rel, data in files.items():
        p = os.path.join(root, rel)
        if not os.path.exists(p): missing.append(rel)
        elif open(p, 'rb').read() != data: other.append(rel)
    extra = []
    for sub, pick in (('Glb', lambda f: f.endswith('.glb')), ('Textures', lambda f: f.startswith('e5b_') and not f.endswith('.meta'))):
        for d, _, names in os.walk(os.path.join(root, sub)):
            extra += [r for r in (os.path.relpath(os.path.join(d, f), root) for f in names if pick(f)) if r not in files]
    return sorted(missing), sorted(other), sorted(extra)


def main():
    only_check = '--sina' in sys.argv
    rev9 = REV9 or '--rev9' in sys.argv
    out_dir = arg_value('--cikti')
    if '--cikti' in sys.argv and out_dir is None: sys.exit('--cikti klasör ister')
    if out_dir: out_dir = os.path.abspath(out_dir)
    package = arg_value('--rev9')
    if package and os.path.abspath(package) != os.path.join(BASE, EK5_PACKAGE): sys.exit('--rev9: paket %s olmalı' % EK5_PACKAGE)
    os.chdir(ROOT)
    if out_dir and os.path.commonpath([out_dir, os.path.join(ROOT, 'Assets')]) == os.path.join(ROOT, 'Assets'):
        sys.exit('--cikti Assets içinde olamaz')
    errors, log, notes = [], [], []

    # ---------------------------------------------------------------------------------------------------------------------------
    # Kaynaklar: Rev6 kümesi, üstüne Ek 5 katmanı
    # ---------------------------------------------------------------------------------------------------------------------------
    rev6_keys = [(g, f[:-4]) for g in GROUPS for f in sorted(os.listdir(os.path.join(SRC, g))) if f.endswith('.glb')] + EXTRA
    rev6 = {g + '/' + n: Glb(g, n) for g, n in rev6_keys}
    manifest = {e['file'][:-4]: e for e in json.load(open(os.path.join(SRC, 'manifest.json'), encoding='utf-8'))}
    ek5_list = {e['grp'] + '/' + e['name']: e for e in json.load(open(os.path.join(SRC_EK5, 'modeller.json'), encoding='utf-8'))}
    ek5_files = sorted(os.path.relpath(os.path.join(d, f), SRC_EK5)[:-4].replace(os.sep, '/') for d, _, names in os.walk(SRC_EK5) for f in names
                       if f.endswith('.glb'))
    if set(ek5_files) != set(ek5_list): errors.append('Ek 5: klasör ve modeller.json farklı: %s' % sorted(set(ek5_files) ^ set(ek5_list)))
    layer = {}
    for path in ek5_files:
        if path in EK5_REF: continue
        if path in EK5_SAME:
            if open(os.path.join(SRC_EK5, path + '.glb'), 'rb').read() != rev6[EK5_SAME[path]].raw:
                errors.append('Ek 5: %s, Rev6 %s ile bayt aynı değil' % (path, EK5_SAME[path]))
            continue
        key = ek5_key(path)
        if key in layer: errors.append('Ek 5: iki dosya aynı anahtarda: ' + key)
        if (key in rev6) == (key in EK5_NEW): errors.append('Ek 5: %s → %s: Rev6 karşılığı %s' % (path, key, 'var' if key in rev6 else 'yok'))
        layer[key] = Glb(*key.split('/'), SRC_EK5, path)
        manifest[key] = ek5_list.get(path)
    # Duvar hasarı paketinin düzelttiği sağlam modeller (PROMPT.md §5): Ek 5 katmanındakinin yerine; fark yalnız tablodaki düğümlerin yerel y'si
    replaced = {}
    for key, spec in DUVAR_REPLACE.items():
        if key not in layer: errors.append('DUVAR_REPLACE: %s Ek 5 katmanında yok' % key); continue
        old, new = layer[key], Glb(*key.split('/'), SRC_DUVAR, key)
        moved = [i for i, (a, b) in enumerate(zip(old.js['nodes'], new.js['nodes'])) if a != b]
        bad = [i for i in moved if set(old.js['nodes'][i]) != {'matrix', 'mesh'} or
               [v for j, v in enumerate(old.js['nodes'][i]['matrix']) if j != 13] != [v for j, v in enumerate(new.js['nodes'][i]['matrix']) if j != 13] or
               abs(new.js['nodes'][i]['matrix'][13] - old.js['nodes'][i]['matrix'][13] - spec['dy']) > 1e-6]
        if old.bin != new.bin or len(old.js['nodes']) != len(new.js['nodes']) or tuple(moved) != tuple(spec['nodes']) or bad or \
                any(old.js.get(k) != new.js.get(k) for k in set(old.js) | set(new.js) if k != 'nodes'):
            errors.append('DUVAR_REPLACE: %s Ek 5\'tekinden başka farklar taşıyor (değişen düğümler %s, uymayan %s)' % (key, moved, bad)); continue
        replaced[key] = old.file
        layer[key] = new
        log.append('duvar hasarı paketi: %s Ek 5 katmanının yerine (düğüm %s yerel y + %g; ikili bölüm aynı)' % (key, ', '.join(map(str, moved)), spec['dy']))
    rev6_images = {im['rawhash']: im for g in rev6.values() for im in g.images}
    twins = {}
    for key, glb in layer.items():
        for n, im in enumerate(glb.images):
            if im['rawhash'] not in REV6_TWIN: continue
            twin = rev6_images[REV6_TWIN[im['rawhash']]]
            if twin['arr'].shape != im['arr'].shape: errors.append('%s#image%d: Rev6 eşinin ölçüsü başka' % (key, n))
            twins[im['rawhash']] = '%s#image%d %s → %s' % (key, n, im['rawhash'], twin['rawhash'])
            glb.images[n] = dict(twin, i=n, twin=True)
    if set(twins) != set(REV6_TWIN): errors.append('REV6_TWIN\'de katmanda olmayan doku: %s' % sorted(set(REV6_TWIN) - set(twins)))
    for name, table in (('EK5_NEW', EK5_NEW), ('EK5_REMODEL', EK5_REMODEL)):
        if table - set(layer): errors.append('%s: katmanda yok: %s' % (name, sorted(table - set(layer))))
    if (EK5_REF | set(EK5_SAME) | set(EK5_MAP)) - set(ek5_files): errors.append('Ek 5 tablolarında paketin içinde olmayan yol var')
    # Sıra ad çivisinin parçası: Rev6 sırası, sonra yeni modeller, pafta en sonda (kâhin paylaştığı adları bulsun)
    glbs = {k: layer.get(k, g) for k, g in rev6.items()}
    glbs.update({k: layer[k] for k in sorted(EK5_NEW - set(PAFTA)) + list(PAFTA) if k in layer})
    resized = {}
    for grp in kapi_boy.DOORS:
        key = grp + '/kapi_giris'
        if key in layer: errors.append('%s: Ek 5 katmanında; kapi_boy Rev6 GLB\'sini bekler' % key); continue
        raw, problems_door, line = kapi_boy.resize(grp, glbs[key].js, glbs[key].bin, **KIT_DOOR)
        if problems_door: errors.extend(problems_door); continue
        door = Glb.__new__(Glb)
        door.__dict__.update(glbs[key].__dict__)
        door.raw = raw
        _, door.js, door.bin = read_glb_bytes(raw)
        glbs[key] = resized[key] = door
        log.append('kapı boyu (Ek5-G2b) w %g · h %g · open %g: %s' % (KIT_DOOR['w'], KIT_DOOR['h'], KIT_DOOR['open'], line))
    # Kural nesneleri en sonda: var olan bütün adlar önce yerleşir
    if KURAL_KEYS & set(glbs): errors.append('KURAL: anahtar iki kez: %s' % sorted(KURAL_KEYS & set(glbs)))
    glbs.update({'kural/' + n: Glb('kural', n) for n in KURAL})
    # Gedik molozu (Ek5-G5): RULE.rubble'ın (Rev6 ham) tesisin kuralıyla boyanmışı; geometri ve dokular Ek 5'in EDDY molozu. En sonda.
    recoloured = {}
    for fac in RUBBLE_RECOLOR:
        key = fac + '/gedik_molozu'
        if key in glbs: errors.append('%s: zaten var; RUBBLE_RECOLOR kendi molozu olmayan tesis ister' % key); continue
        raw, problems_rubble, line = moloz_renk.recolor_glb(fac, rev6[RUBBLE_SOURCE].raw, glbs[RUBBLE_SOURCE].raw)
        if problems_rubble: errors.extend(problems_rubble); continue
        g = Glb.__new__(Glb)
        g.__dict__.update(glbs[RUBBLE_SOURCE].__dict__)
        g.grp, g.name, g.key, g.file = fac, 'gedik_molozu', key, RUBBLE_SOURCE
        g.raw = raw
        _, g.js, g.bin = read_glb_bytes(raw)
        glbs[key] = recoloured[key] = g
        manifest[key] = manifest[RUBBLE_SOURCE]
        log.append('gedik molozu (Ek5-G5) ' + line)
    # Telsiz istasyonu (22 Aralık 2026): en sonda, var olan bütün adlar önce yerleşir
    for key in TELSIZ:
        if key in glbs: errors.append('TELSIZ: %s zaten var' % key); continue
        glbs[key] = Glb(*key.split('/'), SRC_TELSIZ, key.split('/')[1])
        manifest[key] = TELSIZ[key]
    found = sorted(f[:-4] for f in os.listdir(SRC_TELSIZ) if f.endswith('.glb'))
    if found != sorted(k.split('/')[1] for k in TELSIZ): errors.append('TELSIZ: paketin GLB\'leri tabloyla aynı değil: %s' % found)
    # Duvar hasarı (23 Aralık 2026): en sonda. Paketin her GLB'si ya tabloda (modeller.json) ya sağlamın düzeltilmişi (DUVAR_REPLACE).
    duvar = duvar_table()
    found = sorted(os.path.relpath(os.path.join(d, f), SRC_DUVAR)[:-4].replace(os.sep, '/') for d, _, names in os.walk(SRC_DUVAR) for f in names
                   if f.endswith('.glb'))
    if found != sorted(set(duvar) | set(DUVAR_REPLACE)): errors.append('DUVAR: paketin GLB\'leri modeller.json ile aynı değil: %s' % sorted(set(found) ^ (set(duvar) | set(DUVAR_REPLACE))))
    duvar_twins = []
    for key, row in duvar.items():
        if key in glbs: errors.append('DUVAR: %s zaten var' % key); continue
        g = glbs[key] = Glb(*key.split('/'), SRC_DUVAR, key)
        manifest[key] = row
        nodes = [n for n in g.js['nodes'] if 'mesh' in n]
        prims = g.js['meshes'][0]['primitives'] if len(g.js['meshes']) == 1 else []
        if len(g.js['nodes']) != 1 or len(nodes) != 1 or any(k in nodes[0] for k in ('matrix', 'translation', 'rotation', 'scale')) or \
                nodes[0].get('name') != key.split('/')[1]:
            errors.append('DUVAR: %s tek, dönüşümsüz ve dosyanın adını taşıyan kök düğüm değil' % key)
        if sorted(p.get('material') for p in prims) != list(range(len(g.js.get('materials', [])))):
            errors.append('DUVAR: %s her malzemesi tek alt ağ değil' % key)
        names = [g.js['materials'][p['material']].get('name') for p in prims]
        kinds = sorted(n for n in names if n and (n.startswith('k') and '_' in n or n.startswith('bavul')))
        if row['colourNames'] is not None and sorted(row['colourNames']) != kinds:
            errors.append('DUVAR: %s kare renk adları %s, modeller.json %s' % (key, kinds, sorted(row['colourNames'])))
        for n, im in enumerate(g.images):
            if im['rawhash'] in REV6_TWIN:
                twin = rev6_images[REV6_TWIN[im['rawhash']]]
                if twin['arr'].shape != im['arr'].shape: errors.append('%s#image%d: Rev6 eşinin ölçüsü başka' % (key, n))
                duvar_twins.append('%s#image%d' % (key, n))
                g.images[n] = dict(twin, i=n, twin=True)
    log.append('duvar hasarı paketi: %d GLB (%d hasarlı, %d yıkık); Rev6 eşinden doku %d%s' % (
        len(duvar), sum(k.endswith('_hasarli') for k in duvar), sum(k.endswith('_yikik') for k in duvar), len(duvar_twins),
        ' (' + ', '.join(duvar_twins) + ')' if duvar_twins else ''))
    # İnsan figürleri (25 Aralık 2026): en sonda. Düğümleri modeller.json'a karşı figur_problems denetler; dosyanın toplamı GLB'nin kendisinden
    # (düğümler ön izleme için yan yana dizili, toplam ölçünün paketteki karşılığı yok).
    figur = figur_table()
    found = sorted('figur/' + f[:-4] for f in os.listdir(SRC_FIGUR) if f.endswith('.glb'))
    if found != sorted(figur): errors.append('FIGUR: paketin GLB\'leri modeller.json ile aynı değil: %s' % sorted(set(found) ^ set(figur)))
    for key, row in figur.items():
        if key in glbs: errors.append('FIGUR: %s zaten var' % key); continue
        g = glbs[key] = Glb(*key.split('/'), SRC_FIGUR, key.split('/')[1])
        errors.extend('FIGUR: %s: %s' % (key, p) for p in figur_problems(g, row))
        tris, lo, hi, _ = g.stats()
        manifest[key] = dict(tris=sum(d['ucgen'] + (d.get('sargi_ucgen') or 0) for d in row['dugumler'].values()), mats=len(row['malzemeler']),
                             size=(hi - lo).tolist(), min=lo.tolist())
    log.append('insan figürleri paketi: %d GLB, %d düğüm' % (len(figur), sum(len(r['dugumler']) for r in figur.values())))
    # Baskın yenileme (26 Aralık 2026): en sonda. Makinenin GLB'si bugünkü ortak taban + yeni gövde; nesneler paketin dosyasının kendisi.
    rows_y = json.load(open(os.path.join(BASE, YENILEME_PACKAGE, 'veri/modeller.json'), encoding='utf-8'))
    found = sorted(f[:-4] for f in os.listdir(SRC_YENILEME) if f.endswith('.glb'))
    if found != sorted(rows_y): errors.append('YENILEME: paketin GLB\'leri modeller.json ile aynı değil: %s' % sorted(set(found) ^ set(rows_y)))
    yenileme, stand = {}, glbs[YENILEME_BASE]

    def renew(key, body, raw=None):
        g = glbs[key] = yenileme[key] = Glb(*key.split('/'), SRC_YENILEME, body.name, raw)
        tris, lo, hi, _ = g.stats()
        manifest[key] = dict(tris=tris, mats=len(g.js['materials']), size=(hi - lo).tolist(), min=lo.tolist())

    for name, row in rows_y.items():
        key = ('ortak/' if name in YENILEME_OBJECTS else 'makine/') + name
        body = Glb(*key.split('/'), SRC_YENILEME, name)
        errors.extend('YENILEME: %s: %s' % (key, p) for p in yenileme_problems(body, row))
        renew(key, body, None if name in YENILEME_OBJECTS else on_base(stand, body, name, YENILEME_DISC))
        if name == YENILEME_HOT[1]:
            png = open(os.path.join(BASE, YENILEME_PACKAGE, YENILEME_HOT[2]), 'rb').read()
            renew(YENILEME_HOT[0], body, on_base(stand, body, YENILEME_HOT[0].split('/')[1], YENILEME_DISC, (png, YENILEME_HOT[3])))
    log.append('baskın yenileme paketi: %d GLB (%d makine ortak tabanda, kızgın robot, %d nesne)' % (len(rows_y), len(rows_y) - len(YENILEME_OBJECTS), len(YENILEME_OBJECTS)))
    recolour = set(layer) - EK5_REMODEL - EK5_NEW - set(yenileme)
    log.append('Ek 5 katmanı: %d GLB = %d yerinde (%d modeli değişen, %d yalnız renk/doku) + %d yeni + %d bayt aynısı + %d referans' % (
        len(ek5_files), len(layer) - len(EK5_NEW), len(EK5_REMODEL), len(recolour), len(EK5_NEW), len(EK5_SAME), len(EK5_REF)))

    # ---------------------------------------------------------------------------------------------------------------------------
    # Manifest denetimi: üçgen, ölçü (sınır kutusu), malzeme sayısı; köşe düzeni (glTFast alt ağ), köşe rengi
    # ---------------------------------------------------------------------------------------------------------------------------
    check_rows, vcol = [], []
    for key, glb in glbs.items():
        e = manifest.get(key)
        if e is None: errors.append('%s: manifestte yok' % key); continue
        # Boyu değişen kapı: manifest paketin GLB'sini anlatır; denetim onadır, satıra yeni ölçü yazılır
        tris, lo, hi, layouts = (rev6[key] if key in resized else glb).stats()
        size = hi - lo
        mats = len(glb.js.get('materials', []))
        ok_t = tris == e['tris']; ok_m = mats == e['mats']
        ok_s = all(abs(size[i] - e['size'][i]) <= SIZE_TOL for i in range(3)) and all(abs(lo[i] - e['min'][i]) <= SIZE_TOL for i in range(3))
        if not ok_t: errors.append('%s: üçgen %d, manifest %d' % (key, tris, e['tris']))
        if 'meshes' in e and len(layouts) != e['meshes']: errors.append('%s: ağlı düğüm %d, manifest %d' % (key, len(layouts), e['meshes']))
        if not ok_m:
            used = len(set(p.get('material') for me in glb.js['meshes'] for p in me['primitives']))
            text = '%s: malzeme %d (kullanılan %d), manifest %d' % (key, mats, used, e['mats'])
            if key in layer or key in TELSIZ or key in duvar or key in figur: errors.append(text)
            else: notes.append(text + ': GLB esas alınır')
        if not ok_s: errors.append('%s: ölçü %s min %s, manifest %s min %s' % (key, np.round(size, 3).tolist(), np.round(lo, 3).tolist(), e['size'], e['min']))
        for ni, attrs in layouts:
            if len(attrs) > 1: errors.append('%s/Node-%d: primitiflerin köşe düzeni farklı (glTFast ayrı ağ yapar)' % (key, ni))
            if any('COLOR_0' in a for a in attrs): vcol.append('%s/Node-%d' % (key, ni))
        row = dict(glb=key, tris=tris, mats=mats, size=[r6(v) for v in size], min=[r6(v) for v in lo], ok=ok_t and ok_m and ok_s)
        if key in resized:
            t2, lo2, hi2, _ = glb.stats()
            row['resized'] = dict(KIT_DOOR, tris=t2, size=[r6(v) for v in hi2 - lo2], min=[r6(v) for v in lo2])
        check_rows.append(row)
    if vcol: notes.append('köşe rengi olan düğüm: %d (URP/Lit okumaz): %s' % (len(vcol), ', '.join(vcol[:12])))
    ok_rows = {r['glb'] for r in check_rows if r['ok']}
    log.append('manifest denetimi: %d GLB, %d/%d tutuyor (üçgen, ölçü ± %g, malzeme sayısı); Ek 5 katmanı %d/%d (modeller.json; ağlı düğüm de)' % (
        len(check_rows), len(ok_rows), len(check_rows), SIZE_TOL, len(ok_rows & set(layer)), len(layer)))

    # ---------------------------------------------------------------------------------------------------------------------------
    # Ad çivisi: Rev6 kümesinin ve paftanın adları (aynı değerliler ilk kullananın adını alır)
    # ---------------------------------------------------------------------------------------------------------------------------
    envk = envk_tables()
    problems, base_derived, derived, envk_from = [], {}, {}, {}
    base_tex = Textures(problems)
    base_name, base_vals, base_sig = {}, {}, {}
    for key, glb in list(rev6.items()) + [(k, layer[k]) for k in PAFTA if k in layer and k not in ORACLE]:
        for mi in range(len(glb.js.get('materials', []))):
            vals = read_material(glb, mi, base_tex, envk, problems, base_derived, {})
            name = base_sig.setdefault(signature(vals), 'e5b_%s_%s_m%d' % (glb.grp, glb.name, mi))
            base_name[key, mi] = name
            base_vals.setdefault(name, vals)
    civi = hashlib.md5('\n'.join('%s#m%d %s' % (k, mi, n) for (k, mi), n in sorted(base_name.items())).encode('utf-8')).hexdigest()
    if civi != CIVI: errors.append('ad çivisi kaydı: %s, beklenen %s' % (civi, CIVI))

    # ---------------------------------------------------------------------------------------------------------------------------
    # Katmanlı kümenin malzemeleri: önce değerler ve çiviler, sonra bölünen ve yeni adlar
    # ---------------------------------------------------------------------------------------------------------------------------
    textures = Textures(problems)
    rows = {}        # (anahtar, m) → (değerler, çivi ya da None)
    changed = {}     # çivi → Rev9 ya da doku değişikliği gören (anahtar, m)'ler
    rev9_names = set()
    for key, glb in glbs.items():
        oracle = key in ORACLE
        registry = Textures(problems) if oracle else textures
        slots = {}
        if key in recolour:
            new, old = glb.node_prims(), rev6[key].node_prims()
            if {n: len(v) for n, v in new.items()} != {n: len(v) for n, v in old.items()}:
                errors.append('%s: düğüm ve primitif düzeni Rev6 ile aynı değil (EK5_REMODEL mi?)' % key); continue
            for ni in new:
                for a, b in zip(new[ni], old[ni]): slots.setdefault(a, set()).add(b)
        for mi in range(len(glb.js.get('materials', []))):
            where = '%s#m%d' % (key, mi)
            vals = read_material(glb, mi, registry, envk, problems, {} if oracle else derived, {} if oracle else envk_from)
            pin = None
            if key in recolour:
                pins = {base_name[key, b] for b in slots.get(mi, ())}
                if len(pins) != 1: errors.append('%s: çivi tek değil: %s' % (where, sorted(pins))); continue
                pin = next(iter(pins))
                was = base_vals[pin]
                diff = {k for k in vals if vals[k] != was[k]}
                if diff - {'baseHex', 'alpha', 'textures'}: errors.append('%s: renk dışında fark: %s' % (where, sorted(diff)))
                if diff: changed.setdefault(pin, []).append(where)
                if diff & {'baseHex', 'alpha'}:
                    rev9_names.add(pin)
                    if not rev9: vals = dict(vals, baseHex=was['baseHex'], alpha=was['alpha'])
            elif key in rev6 and key not in layer and key not in yenileme: pin = base_name[key, mi]
            elif key in PAFTA and not oracle: pin = base_name[key, mi]
            rows[key, mi] = [vals, pin]
    # Boyanan gedik molozu (Ek5-G5): EDDY molozunun aynı yuvasıyla aynı değerdeyse onun çivisi
    for (key, mi), row in rows.items():
        if key in recoloured and (RUBBLE_SOURCE, mi) in rows and signature(row[0]) == signature(rows[RUBBLE_SOURCE, mi][0]):
            row[1] = rows[RUBBLE_SOURCE, mi][1]
    # Modeli değişenler: değeri birebir tutan ve değeri değişmeyecek olan adı alır
    for (key, mi), row in rows.items():
        if row[1] is None and key not in ORACLE:
            name = base_sig.get(signature(row[0]))
            if name is not None and name not in changed: row[1] = name
    # Ortak ad: yeni değer, katmanda olmayan kullanıcıya da geçer
    for (key, mi), row in rows.items():
        if row[1] in SHARED and row[1] in changed:
            k, m = changed[row[1]][0].split('#m')
            row[0] = rows[k, int(m)][0]
    units, new_sig, splits = {}, {}, []
    # Duvar hasarı: o ana dek verilmiş adlar (imza → adlar); değeri birebir tutan hasarlı ya da yıkık malzeme önce aynı tesisin adını alır
    assigned = {}
    users_by_pin = {}
    for (key, mi), (vals, pin) in rows.items():
        if pin is not None: users_by_pin.setdefault(pin, {}).setdefault(signature(vals), []).append('%s#m%d' % (key, mi))
    for (key, mi), (vals, pin) in rows.items():
        if key in ORACLE: continue
        sig, where, name = signature(vals), '%s#m%d' % (key, mi), pin
        if pin is not None and len(users_by_pin[pin]) > 1:
            keep = signature(base_vals[pin])
            if keep not in users_by_pin[pin]: errors.append('%s: kullanıcılar ayrıştı, değişmeyeni yok: %s' % (pin, sorted(users_by_pin[pin].values())))
            if sig != keep: name = None
        if name is None and key in duvar and sig in assigned:
            same = assigned[sig]
            name = next((n for n in same if n.startswith('e5b_%s_' % glbs[key].grp)), same[0])
        if name is None:
            name = new_sig.get(sig)
            if name is None:
                glb = glbs[key]
                name = 'e5b_%s_%s_m%d' % (glb.grp, glb.name, mi)
                if name in base_vals: name = 'e5b_%s_%s_ek5_m%d' % (glb.grp, glb.name, mi)
                new_sig[sig] = name
                if pin is not None: splits.append('%s → %s (%s)' % (pin, name, where))
        if name not in units: units[name] = dict(name=name, kind='glb', **vals, users=[])
        elif any(units[name][k] != v for k, v in vals.items()): errors.append('%s: aynı adla iki değer (%s)' % (name, where))
        units[name]['users'].append(where)
        rows[key, mi][1] = name
        if name not in assigned.setdefault(sig, []): assigned[sig].append(name)
    by_sig = {signature({k: v for k, v in u.items() if k not in ('name', 'kind', 'users')}): n for n, u in units.items()}

    entries, node_names, node_mats = {}, {}, {}
    for key, glb in glbs.items():
        out, mat_nodes = [], {}
        prims = glb.node_prims()
        for ni, ml in prims.items():
            for mi in ml:
                mat_nodes.setdefault(mi, [])
                if ni not in mat_nodes[mi]: mat_nodes[mi].append(ni)
        mat_name = {}
        for mi in range(len(glb.js.get('materials', []))):
            if (key, mi) not in rows: continue
            vals, name = rows[key, mi]
            if key in ORACLE: name = by_sig.get(signature(vals))
            mat_name[mi] = name
            out.append(dict(materialIndex=mi, catalogId=None, unity=name, raw=name, nodes=sorted(mat_nodes.get(mi, [])), baseHex=vals['baseHex'],
                            castShadows=vals['surface'] != 'Transparent' and mi not in NO_CAST.get(key, ()), receiveShadows=True,
                            surface=vals['surface'], envK=vals['envK']))
        entries[key] = out
        node_names[key] = {n['name']: i for i, n in enumerate(glb.js['nodes']) if n.get('name')}
        node_mats[key] = {str(ni): [mat_name.get(mi) for mi in ml] for ni, ml in prims.items() if len(ml) > 1}
        cover = sorted(set(n for e in out for n in e['nodes']))
        if cover != sorted(prims): errors.append('%s: ağlı düğümler girdilerle birebir değil' % key)
        if any(mi < 0 for ml in prims.values() for mi in ml): errors.append('%s: malzemesiz primitif' % key)
        if key in ORACLE:
            notes.append('%s: kâhin; %d / %d malzeme ortak (%s kendi değeriyle, kurulmaz)' % (
                key, sum(1 for e in out if e['unity']), len(out), ', '.join('m%d' % e['materialIndex'] for e in out if not e['unity']) or 'hiçbiri'))
    errors.extend(problems)

    for name, (source, fit) in SMOOTH_FIT.items():
        if name not in units or units[name]['smoothness'] != source: errors.append('SMOOTH_FIT: %s kaynakta %s değil' % (name, source)); continue
        units[name]['smoothness'] = fit
        log.append('kareye göre pürüzsüzlük: %s %g → %g' % (name, source, fit))
    for name, (source, fit) in METAL_FIT.items():
        if name not in units or units[name]['metallic'] != source: errors.append('METAL_FIT: %s kaynakta %s değil' % (name, source)); continue
        units[name]['metallic'] = fit
        log.append('kareye göre metallik: %s %g → %g' % (name, source, fit))
    for name, (source, fit) in COLOR_FIT.items():
        if name not in units or units[name]['baseHex'] != source: errors.append('COLOR_FIT: %s kaynakta %s değil' % (name, source)); continue
        units[name]['baseHex'] = fit
        if name in EMISSION_FOLLOWS:
            units[name]['emissionLinear'] = [r6(lin(int(fit[i:i + 2], 16) / 255)) for i in (1, 3, 5)] + units[name]['emissionLinear'][3:]
        log.append('kareye göre taban rengi: %s %s → %s' % (name, source, fit))
    for name, (source, pal, gloss) in PALETTE_FIT.items():
        if name not in units or units[name]['baseHex'] != source: errors.append('PALETTE_FIT: %s kaynakta %s değil' % (name, source)); continue
        if pal not in units or 'taban' not in units[pal]['textures'] or units[pal]['envK'] != units[name]['envK']:
            errors.append('PALETTE_FIT: %s paletin dokulu malzemesi değil ya da envK\'sı %s ile farklı' % (pal, name)); continue
        for k in PALETTE_KEYS:
            if k in units[pal]: units[name][k] = units[pal][k]
        if 'ms' not in units[name]['textures']: errors.append('PALETTE_FIT: %s ms dokusuz, pürüzsüzlük çarpanı uygulanamaz' % name); continue
        units[name]['smoothness'] = gloss
        log.append('tasarımın paletinden: %s ← %s (%s), pürüzsüzlük × %g' % (name, pal, ', '.join(os.path.basename(t) for t in units[pal]['textures'].values()), gloss))
    for key, mi in TWO_FACED.items():
        u = units[next(e['unity'] for e in entries[key] if e['materialIndex'] == mi)]
        if u['cull'] != 'Off' or u['users'] != ['%s#m%d' % (key, mi)]: errors.append('TWO_FACED: %s iki yüzlü değil ya da başka kullananı var: %s' % (u['name'], u['users'])); continue
        u['cull'] = None
        glbs[key].raw, t = two_faced(glbs[key].raw, mi)
        log.append('iki kabuk: %s m%d (%s): %d üçgen, tek yüzlü' % (key, mi, u['name'], t))

    # ---------------------------------------------------------------------------------------------------------------------------
    # Özet ve iç denetimler
    # ---------------------------------------------------------------------------------------------------------------------------
    for u in units.values():
        for role, path in u['textures'].items():
            if os.path.basename(path) not in textures.items: errors.append('%s: doku yok: %s' % (u['name'], path))
    kinds = {}
    for t in textures.items.values(): kinds[t['kind']] = kinds.get(t['kind'], 0) + 1
    total_mats = sum(len(v) for v in entries.values())
    log.append('glTF malzemesi %d → Unity malzemesi %d (aynı değerliler birleşti); doku %d (%s)' % (
        total_mats, len(units), len(textures.items), ', '.join('%s %d' % kv for kv in sorted(kinds.items()))))
    fresh = sorted(set(units) - set(base_vals))
    log.append('ad çivisi: %d Rev6 + pafta adının %d\'i sürüyor; yeni ad %d: %s' % (len(base_vals), len(set(units) & set(base_vals)), len(fresh), ', '.join(fresh)))
    log.append('Rev9 renkleri: %s; rengi ya da alfası değişen çivili ad %d%s' % ('AÇIK' if rev9 else 'kapalı (Rev6 rengi)', len(rev9_names),
                                                                            '; bölünen: ' + '; '.join(splits) if splits else ''))
    log.append('kullanıcısı kalmayan ad (%d): %s' % (len(set(base_vals) - set(units)), ', '.join(sorted(set(base_vals) - set(units)))))
    log.append('kullanıcısı kalmayan doku (%d): %s' % (len(set(base_tex.items) - set(textures.items)), ', '.join(sorted(set(base_tex.items) - set(textures.items)))))
    dist, origin = {}, {}
    for u in units.values():
        dist[u['envK']] = dist.get(u['envK'], 0) + 1
        o = envk_from[u['users'][0]]
        origin[o] = origin.get(o, 0) + 1
        if u['envK'] is None or u['envK'] >= 1 and u['users'][0].split('#')[0] not in PAFTA and \
                tuple((lambda k, m: (k, int(m)))(*u['users'][0].split('#m'))) not in ENVK_SET: errors.append('%s: envK %s (ortamı tam alır)' % (u['name'], u['envK']))
    log.append('envK: %s; kaynağı: %s' % (', '.join('%g × %d' % kv for kv in sorted(dist.items())), ', '.join('%s %d' % kv for kv in sorted(origin.items()))))
    clear = [u for u in units.values() if u['surface'] == 'Transparent' and 'taban' in u['textures']]
    alpha_ok = [u for u in clear if textures.items[os.path.basename(u['textures']['taban'])]['role'] == 'saydam']
    log.append('saydam ve dokulu malzeme %d, tabanı alfayla içe aktarılan %d' % (len(clear), len(alpha_ok)))
    if len(clear) != len(alpha_ok): errors.append('saydam malzemenin tabanı alfasız: %s' % sorted(u['name'] for u in clear if u not in alpha_ok))
    log.append('yazısız türevler: %s' % '; '.join('%s "%s" %d px (zemin %s)' % v for v in sorted(derived.values())))
    log.append('Rev6 eşinden alınan doku: %s' % '; '.join(twins.values()))
    unused = set(TEXT_FREE) - set(derived) - set(base_derived)
    if unused: errors.append('TEXT_FREE\'de hiçbir GLB\'nin kullanmadığı doku: %s' % sorted(unused))
    tris = sum(r['tris'] for r in check_rows)
    log.append('üçgen (%d GLB): %d; GLB bayt %d' % (len(glbs), tris, sum(len(g.raw) for g in glbs.values())))
    for k, n in ADD_NODES.items(): log.append('eklenen düğüm: %s → "%s" (Node-%d, ana düğüm %d, %s)' % (k, n['name'], node_names[k][n['name']], n['parent'], n['translation']))
    log.extend(notes)

    used = sorted(k for k in glbs if k not in ORACLE)

    def glb_doc(k):
        d = dict(materials=entries[k], hiddenNodes=[], nodeNames=node_names[k], nodeMaterials=node_mats[k])
        if k in layer and k not in yenileme: d['sourceEk5'] = layer[k].file
        if k in yenileme: d['sourcePackage'] = YENILEME_PACKAGE + '/glb/' + yenileme[k].file + '.glb'
        if k in recoloured: d['recolor8'] = k.split('/')[0] + ' (RULE.rubble: ' + RUBBLE_SOURCE + ', Ek5-G5)'
        if k in ROOT_POSE: d['rootPose'] = ROOT_POSE[k]
        if k in TELSIZ: d['sourcePackage'] = TELSIZ_PACKAGE + '/glb/' + k.split('/')[1] + '.glb'
        if k in figur: d['sourcePackage'] = FIGUR_PACKAGE + '/glb/' + k.split('/')[1] + '.glb'
        if k in replaced: d['sourceEk5'] = replaced[k]
        if k in duvar or k in replaced: d['sourcePackage'] = DUVAR_PACKAGE + '/glb/' + k + '.glb'
        if k in NODE_LIFT: d['nodeLift'] = dict(zip(('node', 'from', 'to'), NODE_LIFT[k]))
        if k in duvar:
            # Alt ağ sırasıyla glTF malzeme adları (tek ağ, malzeme başına bir primitif): kare başına rengin yuvaları (k0_uc …, bavul0 …)
            d['subMeshNames'] = [glbs[k].js['materials'][p['material']].get('name') for p in glbs[k].js['meshes'][0]['primitives']]
        return d

    doc = dict(
        _note='Tools/ek4/baskin_glb.py üretir; elle düzenleme. Rev6Ek4MenuGlb.BaskinSet bu dosyadan doku ayarını, e5b_* malzemelerini ve '
              'Prefabs/Rev6Ek4/Baskin/<grup>/<ad> varyantlarını kurar (Node-i → alt ağ başına malzeme). GLB anahtarı "<grup>/<ad>". '
              'rootPose olan GLB sarılı prefab olur (kök → GLB_kok → GLB). glbs\'te olup usedGlbs\'te olmayan GLB yalnız test kâhinidir. '
              'sourceEk5 olan GLB Ek 5 paketinden gelir; rev9: kit renkleri Rev9 mu (Ek5-C6). sourcePackage: başka paketten (telsiz, duvar hasarı, insan figürleri, baskın yenileme); '
              'subMeshNames: duvar hasarı modelinin alt ağ sırasıyla glTF malzeme adları; nodeLift: hattın kaldırdığı düğüm.',
        source='Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity/modeller',
        sourceEk5=EK5_PACKAGE + '/glb/baskin',
        rev9=rev9,
        usedGlbs=used,
        glbs={k: glb_doc(k) for k in sorted(glbs)},
        unityMaterials=[{k: v for k, v in units[n].items() if not (k in ('bumpScale', 'cull', 'offset', 'queueOffset') and v is None)} for n in sorted(units)],
        textures=[{k: v for k, v in dict(file=t['file'], role=t['role'], w=t['w'], h=t['h'], wrap=t['wrap'],
                                          wrapV=t['wrapV'] if t['wrapV'] != t['wrap'] else None,
                                          compression='HighQuality' if t['w'] % 4 == 0 and t['h'] % 4 == 0 and not any(h in t['file'] for h in RAW_TEXTURES) else 'Uncompressed',
                                          kind=t['kind'], sources=t['sources'][:6]).items() if v is not None}
                  for _, t in sorted(textures.items.items())],
        manifestCheck=check_rows,
        triangles=tris)

    # ---------------------------------------------------------------------------------------------------------------------------
    # Çıktı: Assets ya da --cikti klasörü; aynı düzen (Glb/, Textures/, JSON)
    # ---------------------------------------------------------------------------------------------------------------------------
    files = {'Glb/%s/%s.glb' % (g.grp, g.name): g.raw for g in glbs.values()}
    files.update({'Textures/' + n: t['data'] for n, t in textures.items.items()})
    files[os.path.basename(JSON_OUT)] = (json.dumps(doc, ensure_ascii=False, indent=1) + '\n').encode('utf-8')
    if os.path.exists(JSON_OUT) and not rev9 and json.load(open(JSON_OUT, encoding='utf-8')).get('rev9'):
        errors.append('Assets\'teki JSON Rev9\'lu, bu koşu değil: kit renkleri Rev6\'ya dönerdi (REV9 sabiti ya da --rev9)')
    root = out_dir or OUT
    if not errors and not only_check:
        written = 0
        for rel, data in files.items():
            p = os.path.join(root, rel)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            if not (os.path.exists(p) and open(p, 'rb').read() == data):
                open(p, 'wb').write(data); written += 1
        if not out_dir:
            meta_tpl = open(K9_META, encoding='utf-8').read()
            old = meta_tpl.split('\n')[1]
            for glb in glbs.values():
                os.makedirs(os.path.join(PREFAB_DIR, glb.grp), exist_ok=True)
                p = os.path.join(GLB_OUT, glb.grp, glb.name + '.glb.meta')
                if not os.path.exists(p):
                    open(p, 'w', encoding='utf-8').write(meta_tpl.replace(old, 'guid: ' + uuid.uuid4().hex)); written += 1
        log.append('yazılan dosya: %d (değişmeyenlere dokunulmadı)' % written)
    missing, other, extra = disk_diff(root, files)
    text = '%s: beklenen %d dosya; eksik %d, farklı %d, fazla %d' % (out_dir or OUT, len(files), len(missing), len(other), len(extra))
    if out_dir and (missing or other or extra): errors.append(text + ': ' + ', '.join((missing + other + extra)[:12]))
    else: log.append(text + (' (hattın yeni çıktısı henüz içe aktarılmadı)' if missing or other else '') +
                     ('; listede olmayan: ' + ', '.join(extra) if extra else ''))
    print('\n'.join(log))
    if errors:
        print('KENDİNİ SINAMA BAŞARISIZ (%d):\n  ' % len(errors) + '\n  '.join(errors[:60]))
        sys.exit(1)
    print('kendini sınama: tamam')


if __name__ == '__main__':
    main()
