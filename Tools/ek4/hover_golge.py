#!/usr/bin/env python3
"""
Rev6 · Ek 4 · E1 · Menü üzerine gelme etiketinin 9 dilim sprite'ları (E1_plan §6).

Çalıştırma (proje kökünden):
  Tools/ek4-python -I Tools/ek4/hover_golge.py            # üret + kendini sına
  Tools/ek4-python -I Tools/ek4/hover_golge.py --sina     # yalnız kendini sına, dosya yazma

Okur: Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json → menu.rev6.hoverTag.shadow {alpha, blur, pad, linearK} ve frame {w}.

Yazar (yalnız içerik değişince; bayt karşılaştırması):
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/UI/e4u_hover_golge.png
      Tuvalin gölgesi (rmenu2.js:367: shadowBlur 18 → Gauss σ = blur / 2 = 9 px) dikdörtgen kutudan önceden bulanıklaştırılmış.
      Beyaz, alfa = kenar profili g = Φ(x / σ) · Φ(y / σ) (ayrılabilir; kutu yeterince büyükse 9 dilimle tam). Kutunun kenarı dokunun
      kenarından `pad` px içeride; dilim kenarı = pad + iç (iç = ⌈3σ⌉ + 1: kenar profilinin 1'e oturduğu yer), ortada 4 px düz alan.
      Doğrusal karışıma pişirme (8d tur 14, kalibrasyon_taban §5 satır 6): tuval gölgeyi gama uzayında karıştırır (z · (1 − a)), oyunun
      arayüzü doğrusal uzayda (lin(z) · (1 − a)); aynı alfa koyu duvarda açık kalır. Doğrusal uzayda aynı sonucu a' = 1 − (1 − a)^k verir
      (k duvarın tonuna bağlı; sRGB 30–36 duvarda 1,5–1,7; token linearK, M2 ve MS karelerine uydurulmuş). Doku alfası normalize edilir:
      t' = (1 − (1 − α · g)^k) / (1 − (1 − α)^k); Image.color'un alfası α' = 1 − (1 − α)^k (HoverTag aynı formülü kullanır). Böylece
      a' = α' · t' tam olarak 1 − (1 − α · g)^k olur; k = 1 eski doku.
      Sprite'ın rengi siyah; HoverTag gölge Image'ını kutudan `pad` px taşırır, dy aşağı kaydırır.
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/UI/e4u_hover_cerceve.png
      İç çerçeve: dış kenarda `w` texel opak beyaz çizgi, gerisi saydam; dilim kenarı w + 1. HoverTag Image'ı kutudan
      inset − w / 2 px içeri alır (tuvalin strokeRect'i çizgiyi inset'in iki yanına yayar: 4–6 px).

Unity içe aktarma ayarları (tek seferlik betikle kuruldu, .meta'da): Sprite (2D and UI), Single, PPU 100 (1 texel = 1 tuval px),
FullRect, Clamp, Bilinear, mipmap yok, sıkıştırma yok; spriteBorder gölgede (pad + iç) × 4, çerçevede (w + 1) × 4. Bu betik yazdığı
kenar değerlerini basar; token değişip değerler değişirse .meta'daki kenar da güncellenmeli.

Kendini sınama (sağlamazsa çıkış kodu 1): gölgede köşe 0, düz alan 255, kutu kenarındaki texel ≈ t'(Φ(0,5/σ)) · 255, profil tekdüze;
çerçevede çizgi opak, iç saydam.
"""
import sys, os, io, json, math
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOKENS = os.path.join(ROOT, 'Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json')
UI_DIR = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/UI'
SHADOW_OUT = UI_DIR + '/e4u_hover_golge.png'
FRAME_OUT = UI_DIR + '/e4u_hover_cerceve.png'
CENTER = 4  # dilimlerin arasındaki düz alan (texel)


def phi(x):
    return 0.5 * (1.0 + math.erf(x / math.sqrt(2.0)))


def tokens():
    d = json.load(open(TOKENS, encoding='utf-8'))
    ht = d['menu']['rev6']['hoverTag']
    sh = ht['shadow']
    return (float(sh['blur']), int(sh['pad']), int(ht['frame']['w']), float(sh['alpha']), float(sh.get('linearK', 1.0)))


def bake(g, alpha, k):
    """Kenar profili g (0–1) → doğrusal karışıma pişirilmiş, normalize doku alfası t' (0–1)."""
    return (1.0 - (1.0 - alpha * g) ** k) / (1.0 - (1.0 - alpha) ** k)


def shadow_image(blur, pad, alpha, k):
    sigma = blur / 2.0
    inner = int(math.ceil(3 * sigma)) + 1
    border = pad + inner
    size = 2 * border + CENTER
    # Tek kenarın profili, aynalı: u texel merkezi; kenar pad'de
    prof = np.zeros(size, dtype=np.float64)
    for i in range(size):
        u = i + 0.5
        d = min(u, size - u) - pad  # kenara uzaklık (içeri +)
        prof[i] = phi(d / sigma)
    a8 = np.clip(np.rint(bake(np.outer(prof, prof), alpha, k) * 255.0), 0, 255).astype(np.uint8)
    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[..., 0:3] = 255
    rgba[..., 3] = a8
    return Image.fromarray(rgba, 'RGBA'), border, prof


def frame_image(w):
    border = w + 1
    size = 2 * border + 2
    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[..., 0:3] = 255
    m = np.zeros((size, size), dtype=bool)
    m[:w, :] = m[-w:, :] = True
    m[:, :w] = m[:, -w:] = True
    rgba[..., 3] = np.where(m, 255, 0).astype(np.uint8)
    return Image.fromarray(rgba, 'RGBA'), border


def png_bytes(img):
    buf = io.BytesIO()
    img.save(buf, 'PNG')
    return buf.getvalue()


def write_if_changed(rel, data):
    path = os.path.join(ROOT, rel)
    old = open(path, 'rb').read() if os.path.exists(path) else None
    if old == data:
        return False
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(data)
    return True


def check(shadow, border, prof, pad, blur, frame, fborder, w, alpha, k):
    errors = []
    a = np.asarray(shadow)[..., 3].astype(int)
    n = a.shape[0]
    sigma = blur / 2.0
    if a[0, 0] != 0: errors.append('gölge köşesi saydam değil: %d' % a[0, 0])
    if a[n // 2, n // 2] != 255: errors.append('gölge düz alanı 255 değil: %d' % a[n // 2, n // 2])
    mid = n // 2
    expect = round(bake(phi(0.5 / sigma) * prof[mid], alpha, k) * 255)
    if abs(a[pad, mid] - expect) > 1: errors.append('kutu kenarı %d, beklenen %d' % (a[pad, mid], expect))
    half = prof[: n // 2]
    if np.any(np.diff(half) < 0): errors.append('profil tekdüze değil')
    if a[border, mid] != 255: errors.append('dilim kenarında profil 1 değil: %d' % a[border, mid])
    f = np.asarray(frame)[..., 3].astype(int)
    m = f.shape[0]
    if not (f[:w, :] == 255).all() or not (f[:, :w] == 255).all(): errors.append('çerçeve çizgisi opak değil')
    if not (f[w:m - w, w:m - w] == 0).all(): errors.append('çerçevenin içi saydam değil')
    return errors


def main():
    only_check = '--sina' in sys.argv[1:]
    blur, pad, w, alpha, k = tokens()
    shadow, border, prof = shadow_image(blur, pad, alpha, k)
    frame, fborder = frame_image(w)
    errors = check(shadow, border, prof, pad, blur, frame, fborder, w, alpha, k)
    print('gölge: %d × %d, σ %.1f, pad %d, dilim kenarı %d' % (shadow.width, shadow.height, blur / 2, pad, border))
    print('doğrusal karışım: k %.2f, Image alfası 1 − (1 − %.2f)^k = %.4f' % (k, alpha, 1 - (1 - alpha) ** k))
    print('çerçeve: %d × %d, çizgi %d, dilim kenarı %d' % (frame.width, frame.height, w, fborder))
    if errors:
        for e in errors: print('HATA:', e)
        return 1
    if only_check:
        print('sınama geçti (dosya yazılmadı)')
        return 0
    for rel, img in ((SHADOW_OUT, shadow), (FRAME_OUT, frame)):
        print(('yazıldı: ' if write_if_changed(rel, png_bytes(img)) else 'aynı: ') + rel)
    return 0


if __name__ == '__main__':
    sys.exit(main())
