# SonSalter_Rev6_Unity · BENİOKU

Revizyon 6 tasarım tuvalini (sürüm 56, 28 Kasım 2026) Unity'ye uygulatmak için Claude Code paketi. Ek 1, Ek 2 ve Ek 3 (son hâl) tek talimatta: `PROMPT.md`.

## Kullanım

1. Zip'i projede `Docs/UI_Rev6/uygulama/` klasörüne aç. Eski bir paket varsa önce klasörü boşalt. Klasör Assets dışında kalır; Unity içe almaz.
2. Claude Code'u proje kökünde başlat ve şunu yaz:

   > Docs/UI_Rev6/uygulama/PROMPT.md dosyasını baştan sona oku ve Aşama 0'ı yap. Bitince dur ve raporu göster.

3. Claude Code her aşamanın sonunda durur ve `Docs/UI_Rev6/rapor/asama<n>.md` raporunu yazar. Raporu oku, sonra devam ettir: "Aşama 1'e geç".
4. Aşama 3b (K4 sade) yalnız sen onaylarsan yapılır.

## Aşamalar

| Aşama | İçerik |
|---|---|
| 0 | Keşif ve eşleme (kod değişmez); kural motorlarını brif Ek 3 ile karşılaştırma |
| 1 | Ortak temel: token 1.4 ve Ek 3 token yaması, yerelleştirme, okunurluk denetimi, ekran görüntüsü aracı, renk kapısı |
| 2 | Menü |
| 3 | Komuta odası (3b: K4 sade, isteğe bağlı) |
| 4 | Çelik baskın tahtası, HUD, VERITY ve HEADWATER ortamları |
| 5 | On bir baskın yeri (A1–A5, A7–A12, A10B), şart işaretleri, AK1/AK2/TK kitleri, eksik modeller (konteyner, kereste yığını, Mühürleyici, kalas) |
| 6 | EDDY terminali (Ek 2) |
| 7 | Son şalter (sekiz durum, BAĞLANTI EMRİ, damga) ve Mars finali (yörünge çizelgesi, üç kanat, fırtına, süzülme, İtki dronu, çekirdek, ses, son rapor) |
| 8 | Son doğrulama |

Oyunda on iki yerin kuralları, Mars'ın kuralı ve son şalterin akışı zaten çalışıyor. Claude Code motorları yeniden yazmaz; brifle karşılaştırır, görünüşü, işaretleri, modelleri ve kitleri kurar. Tek davranış değişikliği: damgadan sonra kol inik, lamba kırmızı kalır.

## İçerik

| Klasör | Ne var |
|---|---|
| `PROMPT.md` | Claude Code talimatı (tek belge) |
| `tokens/ek3_tokens.json` | raid_tokens.json yaması: rules.*, kits.mars, kits.jk, kits.sea.wings (Aşama 1) |
| `kareler/` | Tuvalin hedef görüntüleri: menü, oda, baskın, on iki yer, EDDY, son şalter ve Mars, bileşenler (C-sart dahil), gözden geçirme |
| `notlar/` | Kart notları (`KARTLAR.md`); tablolar, kararlar ve özet (`TABLOLAR.md`; S-kararlar = Ek 3); brif ve üç ekinin kopyası |
| `modeller/` | Baskın parçaları, bina kitleri (TESSEL ve Mars'ın üç kanadı dahil), kural nesneleri, makineler (İtki dronu, Mühürleyici dahil) ve son şalter. GLB, 1 birim = 1 kare (son şalter 1 birim = 1 m); glTFast gerekir, Claude Code ekler |
| `kaynak/three/` | Kareleri üreten kod; yalnız ölçü, renk ve yerleşim için |
| `kaynak/isaretler/`, `kaynak/glifler/` | Şart işareti dokuları (SVG, kare başına 256 px); tur şeridi ve makine glifleri (SVG, beyaz) |

## Kapsam dışı

Şunlar beklemede:

- Baskın ekranı önerileri B1–B3.
- Tahta malzeme alternatifleri BY1–BY7.

Ek 3'teki ad, kural ve metinler kesindir. Tasarım önerileri (şart renk ailesi, VİNÇ 1 titreme rengi, süzülme işareti, geçit çubuğu, Mars ışıkları ve sesi, çekirdek eşiği ve ötekiler) varsayılan olarak uygulanır ve bir ayar ya da token arkasında durur (`PROMPT.md` §8).
