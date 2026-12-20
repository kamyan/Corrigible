#!/usr/bin/env python3
"""
Ek 4 · E2 · adım 4b (K16, D10): sayaç plakasının yumuşak gölgesi, 9 dilim sprite `ui_soft_r4`.

Çalıştırma (proje kökünden):
  Tools/ek4-python -I Tools/ek4/plaka_golge.py            # üret + kendini sına
  Tools/ek4-python -I Tools/ek4/plaka_golge.py --sina     # yalnız kendini sına, dosya yazma

Okur: Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json → space.counterPlate.shadow {alpha, blur, pad, linearK}.

Yazar (yalnız içerik değişince; bayt karşılaştırması):
  - Assets/Corrigible/Desk/Art/Siginak/Sprites/ui_soft_r4.png
      Tasarımın plaka gölgesi (kfix.js:30: rgba(0,0,0,0,45), shadowBlur 4, shadowOffsetY 2): tuvalin bulanıklığı Gauss σ = blur / 2 = 2 px,
      dikdörtgen kutudan önceden bulanıklaştırılmış. Beyaz, alfa = kenar profili g = Φ(x / σ) · Φ(y / σ) (ayrılabilir; dikdörtgenin
      Gauss bulanıklığı bu çarpımın kendisidir, 9 dilimle tam). Kutunun kenarı dokunun kenarından `pad` px içeride; dilim kenarı =
      pad + iç (iç = ⌈3σ⌉ + 1: profilin 1'e oturduğu yer), ortada 4 px düz alan (Tools/ek4/hover_golge.py'nin yöntemi).
      Doğrusal karışıma pişirme: tuval gölgeyi gama uzayında karıştırır (z · (1 − a)), plakalar ise son işlemden sonra doğrusal HDR
      tampona karışır (PostWorld katmanı; lin(z) · (1 − a)). Doğrusal uzayda aynı sonucu a' = 1 − (1 − a)^k verir (k 2,2: sRGB'nin
      üssü; E2 plan 4b "doğrusal eşdeğeri 0,731"). Doku alfası normalize edilir: t' = (1 − (1 − α · g)^k) / (1 − (1 − α)^k); Image.color'un
      alfası α' = 1 − (1 − α)^k (CounterPlate aynı formülü kullanır); böylece a' = α' · t' tam olarak 1 − (1 − α · g)^k olur.
      Sprite'ın rengi siyah; CounterPlate gölge Image'ını plakadan `pad` px taşırır, dy px aşağı kaydırır.

Unity içe aktarma ayarları SiginakSpriteManifest'ten (Sliced, PPU 100: 1 texel = 1 tuval birimi = K1'de 1 ekran px; FullRect, Clamp,
Bilinear, mipmap yok, sıkıştırma yok). Manifestteki dilim kenarı bu betiğin bastığı değerle aynı olmalı (pad 7, σ 2 → 14); token
değişip kenar değişirse manifest de güncellenir (SiginakFoundationTests.Sprites_ImportedWithManifestSettings yakalar).

Kendini sınama (sağlamazsa çıkış kodu 1): köşe 0, düz alan 255, kutu kenarındaki texel ≈ t'(Φ(0,5/σ)) · 255, profil tekdüze,
dilim kenarında 255.
"""
import sys, os, io, json, math
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOKENS = os.path.join(ROOT, 'Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json')
OUT = 'Assets/Corrigible/Desk/Art/Siginak/Sprites/ui_soft_r4.png'
CENTER = 4  # dilimlerin arasındaki düz alan (texel)


def phi(x):
    return 0.5 * (1.0 + math.erf(x / math.sqrt(2.0)))


def tokens():
    d = json.load(open(TOKENS, encoding='utf-8'))
    sh = d['space']['counterPlate']['shadow']
    return float(sh['blur']), int(sh['pad']), float(sh['alpha']), float(sh['linearK'])


def bake(g, alpha, k):
    """Kenar profili g (0–1) → doğrusal karışıma pişirilmiş, normalize doku alfası t' (0–1)."""
    return (1.0 - (1.0 - alpha * g) ** k) / (1.0 - (1.0 - alpha) ** k)


def shadow_image(blur, pad, alpha, k):
    sigma = blur / 2.0
    inner = int(math.ceil(3 * sigma)) + 1
    border = pad + inner
    size = 2 * border + CENTER
    prof = np.zeros(size, dtype=np.float64)
    for i in range(size):
        u = i + 0.5
        d = min(u, size - u) - pad  # kutunun kenarına uzaklık (içeri +)
        prof[i] = phi(d / sigma)
    a8 = np.clip(np.rint(bake(np.outer(prof, prof), alpha, k) * 255.0), 0, 255).astype(np.uint8)
    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[..., 0:3] = 255
    rgba[..., 3] = a8
    return Image.fromarray(rgba, 'RGBA'), border, prof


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


def check(img, border, prof, pad, blur, alpha, k):
    errors = []
    a = np.asarray(img)[..., 3].astype(int)
    n = a.shape[0]
    sigma = blur / 2.0
    mid = n // 2
    if a[0, 0] != 0: errors.append('köşe saydam değil: %d' % a[0, 0])
    if a[mid, mid] != 255: errors.append('düz alan 255 değil: %d' % a[mid, mid])
    expect = round(bake(phi(0.5 / sigma) * prof[mid], alpha, k) * 255)
    if abs(a[pad, mid] - expect) > 1: errors.append('kutu kenarı %d, beklenen %d' % (a[pad, mid], expect))
    if np.any(np.diff(prof[: n // 2]) < 0): errors.append('profil tekdüze değil')
    if a[border, mid] != 255: errors.append('dilim kenarında profil 1 değil: %d' % a[border, mid])
    return errors


def main():
    only_check = '--sina' in sys.argv[1:]
    blur, pad, alpha, k = tokens()
    img, border, prof = shadow_image(blur, pad, alpha, k)
    errors = check(img, border, prof, pad, blur, alpha, k)
    print('ui_soft_r4: %d × %d, σ %.1f, pad %d, dilim kenarı %d' % (img.width, img.height, blur / 2, pad, border))
    print('doğrusal karışım: k %.2f, Image alfası 1 − (1 − %.2f)^k = %.4f' % (k, alpha, 1 - (1 - alpha) ** k))
    if errors:
        for e in errors: print('HATA:', e)
        return 1
    if only_check:
        print('sınama geçti (dosya yazılmadı)')
        return 0
    print(('yazıldı: ' if write_if_changed(OUT, png_bytes(img)) else 'aynı: ') + OUT)
    return 0


if __name__ == '__main__':
    sys.exit(main())
