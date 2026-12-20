#!/usr/bin/env python3
"""
Ek 4 · E3 adım 10g · Aday kartının ekran kartının (K8A-oku) 9 dilim gölge sprite'ı.

Çalıştırma (proje kökünden):
  Tools/ek4-python -I Tools/ek4/okuma_golge.py            # üret + kendini sına
  Tools/ek4-python -I Tools/ek4/okuma_golge.py --sina     # yalnız kendini sına, dosya yazma

Okur: Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json → admission.readCard.shadow {alpha, blur, padPx, linearK}.

Yazar (yalnız içerik değişince; bayt karşılaştırması):
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/UI/e3u_okuma_golge.png
      Tasarımın gölgesi (kfix.js:39–41: rgba(0,0,0,0,6), shadowBlur 30 → Gauss σ = blur / 2 = 15 px, y +12) dikdörtgen kutudan önceden
      bulanıklaştırılmış. Beyaz, alfa = kenar profili g = Φ(x / σ) · Φ(y / σ) (ayrılabilir; kutu yeterince büyükse 9 dilimle tam). Kutunun
      kenarı dokunun kenarından `padPx` içeride; dilim kenarı = pad + iç (iç = ⌈3σ⌉ + 1), ortada 4 px düz alan.
      Doğrusal karışıma pişirme (E1 hover_golge.py ile aynı formül, Ek4-V41): tuval gölgeyi gama uzayında karıştırır, oyunun arayüzü
      doğrusal uzayda; aynı sonucu a' = 1 − (1 − a)^k verir. Doku alfası normalize: t' = (1 − (1 − α · g)^k) / (1 − (1 − α)^k);
      CandidateReadCardView gölge Image'ının alfasını α' = 1 − (1 − α)^k yazar, böylece a' = α' · t' = 1 − (1 − α · g)^k.
      Sprite'ın rengi siyah (Image.color); görünüm Image'ı kartın kutusundan padPx taşırır, dyPx aşağı kaydırır.

Unity içe aktarma ayarları (tek seferlik eval ile, .meta'da): Sprite (2D and UI), Single, PPU 100 (1 texel = 1 tuval px), FullRect,
Clamp, Bilinear, mipmap yok, sıkıştırma yok; spriteBorder (pad + iç) × 4. Betik kenar değerini basar.

Kendini sınama (sağlamazsa çıkış kodu 1): köşe 0, düz alan 255, kutu kenarındaki texel ≈ t'(Φ(0,5/σ)) · 255, profil tekdüze.
"""
import sys, os, io, json, math
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOKENS = os.path.join(ROOT, 'Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json')
OUT = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/UI/e3u_okuma_golge.png'
CENTER = 4  # dilimlerin arasındaki düz alan (texel)


def phi(x):
    return 0.5 * (1.0 + math.erf(x / math.sqrt(2.0)))


def tokens():
    d = json.load(open(TOKENS, encoding='utf-8'))
    sh = d['admission']['readCard']['shadow']
    return float(sh['blur']), int(sh['padPx']), float(sh['alpha']), float(sh.get('linearK', 1.0))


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
        d = min(u, size - u) - pad  # kenara uzaklık (içeri +)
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


def check(shadow, border, prof, pad, blur, alpha, k):
    errors = []
    a = np.asarray(shadow)[..., 3].astype(int)
    n = a.shape[0]
    sigma = blur / 2.0
    if a[0, 0] != 0: errors.append('köşe saydam değil: %d' % a[0, 0])
    if a[n // 2, n // 2] != 255: errors.append('düz alan 255 değil: %d' % a[n // 2, n // 2])
    mid = n // 2
    expect = round(bake(phi(0.5 / sigma) * prof[mid], alpha, k) * 255)
    if abs(a[pad, mid] - expect) > 1: errors.append('kutu kenarı %d, beklenen %d' % (a[pad, mid], expect))
    if np.any(np.diff(prof[: n // 2]) < 0): errors.append('profil tekdüze değil')
    if a[border, mid] != 255: errors.append('dilim kenarında profil 1 değil: %d' % a[border, mid])
    return errors


def main():
    only_check = '--sina' in sys.argv[1:]
    blur, pad, alpha, k = tokens()
    shadow, border, prof = shadow_image(blur, pad, alpha, k)
    errors = check(shadow, border, prof, pad, blur, alpha, k)
    print('gölge: %d × %d, σ %.1f, pad %d, dilim kenarı %d' % (shadow.width, shadow.height, blur / 2, pad, border))
    print('doğrusal karışım: k %.2f, Image alfası 1 − (1 − %.2f)^k = %.4f' % (k, alpha, 1 - (1 - alpha) ** k))
    if errors:
        for e in errors: print('HATA:', e)
        return 1
    if only_check:
        print('sınama geçti (dosya yazılmadı)')
        return 0
    print(('yazıldı: ' if write_if_changed(OUT, png_bytes(shadow)) else 'aynı: ') + OUT)
    return 0


if __name__ == '__main__':
    sys.exit(main())
