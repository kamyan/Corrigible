#!/usr/bin/env python3
"""Ek 4 · tam kare fark haritası (E1 plan §8c; 8d kalibrasyon döngüsünün tabanı).

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/fark_haritasi.py <kart> [<kart> ...] [--asama E1] [--unity <png>] [--hedef <png>]
                                                  [--cikti <klasör>] [--sessiz] [--paket <paket kökü>]
  --paket: hedef/, capalar/ (veri maskesi) ve sahne/ bu paketten okunur (Ek5-A0: Ek 5 için
           --paket ../Docs/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5). Verilmezse Ek 4 paketi; çıktı eskisiyle bayt aynı.
           PROBLAR tablosu Ek 4 kartlarınındır (kart adıyla seçilir).
  Örnekler:
    Tools/ek4-python -I Tools/ek4/fark_haritasi.py M0 M0-EN M1 M2 MS M3-1 M3-2 M3-3 M3-4
    Tools/ek4-python -I Tools/ek4/fark_haritasi.py M0 --unity /yol/M0_kosu1.png --hedef /yol/M0_kosu2.png --cikti /tmp/x

Girdiler (karşılaştırıcı Tools/ek4_karsilastir.sh ile aynı yollar):
  Unity karesi   Docs/UI_Rev6/uygulama_ek4/unity/<kart>.png
  Tasarım karesi Docs/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4/hedef/<kart>.png (capalar/<kart>.json'un "hedef" alanı varsa o)
  Veri bölgeleri capalar/<kart>.json "veri" (ölçüme girmez, haritada gri)
  Nesne kutuları sahne/<kart>.json: nesneler / yazilar3B "ekranKutu", yazilar2B, sekiller2B. Hücre merkezini içeren 2B kutu, yoksa
                 belirgin biçimde önde olan (ekranDerinlik farkı > 0,005) ya da en dar 3B nesne; içinde yazı kutusu varsa ayraçla
                 eklenir. Kutu bir AABB izdüşümüdür, örtüşmeyi bilmez: tahmindir.
  M3-1…4: hedef/M3.png bir dizi panosudur; kart n, panonun n. paneliyle karşılaştırılır. Panel 860 × 484 px (1920 × 1080'in
                 0,4479'u); Unity karesi önce INTER_AREA ile panel boyuna indirilir, sonra iki görüntü de INTER_LINEAR ile
                 1920 × 1080'e çıkarılır (aynı bulanıklık; ızgara ve koordinatlar tam kareyle aynı). Maskelenen: panelin alt yazı bandı
                 (alt 86 px → tam karede y ≥ 888), 3 px çerçeve, 1. paneldeki kesik ok, 3. paneldeki "· · ·". Nesne kutuları
                 M3-1 → M2, M3-2 → M0, M3-4 → K1 kartından (kadraj aynıysa geçerli; panel hizası raporda).

Ölçüm (sRGB → CIELAB D65, CIEDE2000; karşılaştırıcının dönüşümüyle aynı, piksel başına vektörlü):
  1. Bütün kare: ΔE00 ortalaması, 95. yüzdeliği, ΔE00 ≤ 5 ve ≤ 2 piksel payı (%), işaretli ΔL* ortalaması (Unity − tasarım);
     aynıları iki görüntü Gauss σ 2 px ile yumuşatılınca (gren, doku gürültüsü, yarım piksel kayma ve kenar yumuşatması düşer).
  2. Izgara: 48 × 27 hücre (40 × 40 px); hücre başına ortanca ΔE00 ve ortanca işaretli ΔL*. Geçerli pikseli %50'nin altındaki hücre boş.
  3. En kötü 15 hücre (ortanca ΔE00'e göre): işaretli ΔL*, Δa*, Δb* (piksel farklarının ortancası), iki görüntünün ortanca L*'ı, nesne.
  4. Problar: kartın sahne/<kart>.json renk örnekleri (7 × 7 ortanca) ve 5 × 5 ızgarası (9 × 9 ortanca) ile aşağıdaki PROBLAR
     tablosu (nokta = 5 × 5 ortalama, bölge = Lab ortalaması; ΔE00 Lab ortalamaları arasında, karşılaştırıcı gibi).
Çıktı (<çıktı> varsayılan Docs/UI_Rev6/uygulama_ek4/raporlar/<aşama>/):
  <kart>_fark.jpg  üstte piksel ΔE00 ısı haritası (0–20, Unity karesinin koyu gri tonu üstünde; en kötü 15 hücre numaralı kutu),
                   altta solda hücre ortanca ΔE00 (0–20), sağda hücre ortanca ΔL* (−30…+30; mavi = Unity koyu, kırmızı = Unity açık).
  <kart>_fark.md   özet, en kötü hücreler, problar, iki ızgara (metin).
  <kart>_fark.json aynı değerler makine okunur (8d döngüsü için).
  Konsola kart başına bir özet satırı (markdown tablo satırı).
Belirlenimci: rastgelelik yok, girdiler aynıysa çıktı bayt bayt aynı (JPEG kodlayıcısı dahil). Süre kart başına ≈ 1 sn.
Çıkış kodu: her kart ölçüldüyse 0, karesi ya da hedefi olmayan kart varsa 1.
"""
import sys, os, json, argparse, math, warnings
import numpy as np
import cv2

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
EK4 = os.path.join(BASE, 'Docs', 'UI_Rev6', 'uygulama_ek4')
PKG = os.path.join(EK4, 'SonSalter_Rev6_Ek4')
W, H, CELL = 1920, 1080, 40
GX, GY = W // CELL, H // CELL  # 48 × 27

# M3 dizi panosu: kart → (panel sol üst x, y), panel 860 × 484, alt yazı bandı 86 px; ek maskeler pano koordinatında (x, y, w, h)
M3_PANEL = {'M3-1': (60, 56), 'M3-2': (1000, 56), 'M3-3': (60, 564), 'M3-4': (1000, 564)}
M3_PW, M3_PH, M3_BAND = 860, 484, 86
M3_MASKS = {'M3-1': [(314, 172, 190, 154)],   # kesik ok (#e2c58e), 321–500 × 176–320
            'M3-3': [(452, 836, 76, 26)]}      # "· · ·" (490, 856), α 0,6
M3_OBJ = {'M3-1': 'M2', 'M3-2': 'M0', 'M3-4': 'K1'}

# Problar: (ad, tür, değer). tür: 'nokta' (x, y) 5 × 5 ortalama · 'bolge' (x, y, w, h) Lab ortalaması ·
# 'cizgi' (x, y, w) 1 px yüksek yatay çizgi · 'harf' (x, y, w, h) tasarımın en koyu %30'u (harf maskesi; iki karede aynı maske) ·
# 'tepe' (x, y, w, h) L*'ın 99,9. yüzdeliği (en parlak) · 'zemin' (x, y, w, h) ortanca renk · 'murekkep' (x, y, w, h) yazı:
# bölge ortalaması + mürekkep genişliği (|L* − ortanca| > 12 olan sütunların kapsamı; açık zeminde koyu yazı için güvenilir) ·
# 'kenar' (y, x0, x1) etiket/plaka genişliği: 3 satırlık bantta L* sıçraması > 8 olan en dış iki sütun.
PROBLAR = {
    'M0': [
        ('Sol lamba camı merkezi', 'nokta', (685, 384)),
        ('Sağ lamba camı merkezi (kart tablosu)', 'nokta', (1318, 384)),
        ('Sağ lamba camı (5def noktası)', 'nokta', (1300, 384)),
        ('Sol lamba hâlesi, 40 px yukarı', 'nokta', (685, 344)),
        ('Sol lamba hâlesi, 80 px yukarı', 'nokta', (685, 304)),
        ('Sağ lamba hâlesi, 40 px yukarı', 'nokta', (1318, 344)),
        ('Zil topuzu (5abc "lamba altı sıcak nokta")', 'nokta', (640, 480)),
        ('Saatin krem tepesi (lamba altı)', 'bolge', (600, 560, 80, 40)),
        ('Cam altları sol', 'bolge', (600, 400, 80, 40)),
        ('Cam altları sağ', 'bolge', (1240, 400, 80, 40)),
        ('Saat altı duvar', 'nokta', (640, 1000)),
        ('Başlık harfi (700, 170)', 'nokta', (700, 170)),
        ('Başlık harfleri (maske, SON ŞALTER kutusu)', 'harf', (659, 110, 602, 136)),
        ('Altyazı harfleri (maske)', 'harf', (626, 269, 667, 27)),
        ('PUANTAJ plakası (kenar)', 'kenar', (862, 540, 720)),
        ('SES · DİL etiketi (kenar)', 'kenar', (683, 1080, 1260)),
        ('DİKKAT kutusu (kenar)', 'kenar', (770, 1440, 1570)),
        ('DEVAM', 'murekkep', (441, 970, 112, 32)),
        ('kartını saate bas', 'murekkep', (390, 1000, 214, 34)),
        ('YENİ HAREKÂT', 'murekkep', (659, 963, 243, 41)),
        ('boş kartı saate bas', 'murekkep', (661, 1001, 240, 40)),
        ('AYARLAR', 'murekkep', (1069, 971, 151, 32)),
        ('ses · dil', 'murekkep', (1093, 1001, 102, 34)),
        ('ÇIKIŞ', 'murekkep', (1373, 968, 110, 40)),
        ('ana şalteri indir', 'murekkep', (1329, 1000, 196, 39)),
        ('Köşe sol üst', 'nokta', (60, 60)),
        ('Köşe sağ alt', 'nokta', (1860, 1000)),
        ('Kare ortalaması', 'bolge', (0, 0, 1920, 1080)),
    ],
    'M0-EN': [
        ('Sol lamba camı merkezi', 'nokta', (685, 384)),
        ('Sağ lamba camı merkezi', 'nokta', (1318, 384)),
        ('Başlık harfleri (maske, CORRIGIBLE kutusu)', 'harf', (674, 110, 571, 110)),
        ('Altyazı harfleri (maske)', 'harf', (615, 272, 690, 24)),
        ('TIME CLOCK plakası (kenar; TR 205 → EN 263 mm, §2.8)', 'kenar', (862, 540, 720)),
        ('SOUND · LANGUAGE etiketi (kenar; 170 → 267 mm)', 'kenar', (683, 1080, 1260)),
        ('CAUTION kutusu (kenar; 105 → 123 mm)', 'kenar', (770, 1440, 1570)),
        ('CONTINUE', 'murekkep', (412, 970, 169, 31)),
        ('punch your card', 'murekkep', (393, 1001, 208, 36)),
        ('NEW CAMPAIGN', 'murekkep', (656, 971, 249, 32)),
        ('punch a blank card', 'murekkep', (660, 1002, 242, 36)),
        ('SETTINGS', 'murekkep', (1059, 971, 170, 32)),
        ('sound · language', 'murekkep', (1035, 1002, 218, 37)),
        ('EXIT', 'murekkep', (1382, 971, 92, 30)),
        ('pull the main switch', 'murekkep', (1300, 1001, 254, 36)),
        ('Kare ortalaması', 'bolge', (0, 0, 1920, 1080)),
    ],
    'M1': [
        ('dB göstergeleri ve dolap içi üstü', 'bolge', (1040, 320, 240, 80)),
        ('dB göstergesi sol', 'bolge', (1040, 320, 80, 40)),
        ('dB göstergesi orta', 'bolge', (1120, 320, 80, 40)),
        ('dB göstergesi sağ', 'bolge', (1200, 320, 80, 40)),
        ('Dolap içi (1180, 584)', 'nokta', (1180, 584)),
        ('Dolap içi alt (1180, 711)', 'nokta', (1180, 711)),
        ('Kapak orta sol (bölge)', 'bolge', (460, 460, 80, 80)),
        ('Kapak üst sol (bölge)', 'bolge', (420, 100, 80, 80)),
        ('Kapak iç yüz (620, 516)', 'nokta', (620, 516)),
        ('Sol kenar saat', 'bolge', (0, 280, 40, 40)),
        ('Sol üst köşe', 'nokta', (60, 60)),
        ('Kare ortalaması', 'bolge', (0, 0, 1920, 1080)),
    ],
    'M2': [
        ('Saatin üst parlaması', 'bolge', (920, 160, 160, 40)),
        ('Saat camı üst (1000, 180)', 'nokta', (1000, 180)),
        ('DEVAM etiketi kâğıdı', 'bolge', (420, 440, 40, 20)),
        ('DEVAM gölgesi +2 px', 'cizgi', (346, 481, 9)),
        ('DEVAM gölgesi +6 px', 'cizgi', (346, 485, 9)),
        ('DEVAM gölgesi +10 px', 'cizgi', (346, 489, 9)),
        ('DEVAM hâlesi +18 px', 'cizgi', (346, 497, 9)),
        ('DEVAM hâlesi sol 10 px', 'nokta', (235, 437)),
        ('Kare ortalaması', 'bolge', (0, 0, 1920, 1080)),
    ],
    'MS': [
        ('ÇIKIŞ etiketi kâğıdı', 'bolge', (1520, 240, 40, 20)),
        ('ÇIKIŞ gölgesi +2 px', 'cizgi', (1446, 279, 9)),
        ('ÇIKIŞ gölgesi +6 px', 'cizgi', (1446, 283, 9)),
        ('ÇIKIŞ gölgesi +10 px', 'cizgi', (1446, 287, 9)),
        ('ÇIKIŞ hâlesi +18 px', 'cizgi', (1446, 295, 9)),
        ('ÇIKIŞ hâlesi sağ 10 px (üçgensiz taraf değil: kutu sağı)', 'nokta', (1588, 220)),
        ('Kare ortalaması', 'bolge', (0, 0, 1920, 1080)),
    ],
    'M3-1': [
        ('Kare ortalaması (bant hariç)', 'bolge', (0, 0, 1920, 888)),
    ],
    'M3-2': [
        ('Kare ortalaması (bant hariç)', 'bolge', (0, 0, 1920, 888)),
        ('Başlık çevresi', 'bolge', (700, 120, 520, 140)),
        ('Sol üst köşe', 'bolge', (0, 0, 300, 300)),
        ('Sol lamba camı (sönük)', 'nokta', (685, 384)),
    ],
    'M3-3': [
        ('Kare ortalaması (bant hariç)', 'bolge', (0, 0, 1920, 888)),
        ('Örtü rengi (ortanca)', 'zemin', (0, 0, 1920, 888)),
        ('Hayalet başlık, en parlak (L* 99,9. yüzdelik)', 'tepe', (0, 0, 1920, 888)),
    ],
    'M3-4': [
        ('Kare ortalaması (bant hariç)', 'bolge', (0, 0, 1920, 888)),
    ],
}


# ------------------------------------------------------------------ renk

def srgb_to_lab(rgb):
    c = rgb.astype(np.float64) / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    M = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
    xyz = c @ M.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 216 / 24389, np.cbrt(xyz), (24389 / 27 * xyz + 16) / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def de2000(lab1, lab2):
    """CIEDE2000, dizi üstünde (karşılaştırıcının skaler de2000'iyle aynı formül; kT = kC = kH = 1)."""
    L1, a1, b1 = lab1[..., 0], lab1[..., 1], lab1[..., 2]
    L2, a2, b2 = lab2[..., 0], lab2[..., 1], lab2[..., 2]
    C1, C2 = np.hypot(a1, b1), np.hypot(a2, b2)
    Cm7 = ((C1 + C2) / 2) ** 7
    G = 0.5 * (1 - np.sqrt(Cm7 / (Cm7 + 25.0 ** 7)))
    a1p, a2p = (1 + G) * a1, (1 + G) * a2
    C1p, C2p = np.hypot(a1p, b1), np.hypot(a2p, b2)
    h1p = np.degrees(np.arctan2(b1, a1p)) % 360
    h2p = np.degrees(np.arctan2(b2, a2p)) % 360
    dLp, dCp = L2 - L1, C2p - C1p
    zero = (C1p * C2p) == 0
    dh = h2p - h1p
    dh = np.where(dh > 180, dh - 360, np.where(dh < -180, dh + 360, dh))
    dh = np.where(zero, 0.0, dh)
    dHp = 2 * np.sqrt(C1p * C2p) * np.sin(np.radians(dh / 2))
    Lpm, Cpm = (L1 + L2) / 2, (C1p + C2p) / 2
    hs = h1p + h2p
    hpm = np.where(np.abs(h1p - h2p) > 180, np.where(hs < 360, (hs + 360) / 2, (hs - 360) / 2), hs / 2)
    hpm = np.where(zero, hs, hpm)
    T = (1 - 0.17 * np.cos(np.radians(hpm - 30)) + 0.24 * np.cos(np.radians(2 * hpm))
         + 0.32 * np.cos(np.radians(3 * hpm + 6)) - 0.20 * np.cos(np.radians(4 * hpm - 63)))
    dth = 30 * np.exp(-((hpm - 275) / 25) ** 2)
    Cpm7 = Cpm ** 7
    Rc = 2 * np.sqrt(Cpm7 / (Cpm7 + 25.0 ** 7))
    Sl = 1 + 0.015 * (Lpm - 50) ** 2 / np.sqrt(20 + (Lpm - 50) ** 2)
    Sc = 1 + 0.045 * Cpm
    Sh = 1 + 0.015 * Cpm * T
    Rt = -np.sin(np.radians(2 * dth)) * Rc
    return np.sqrt((dLp / Sl) ** 2 + (dCp / Sc) ** 2 + (dHp / Sh) ** 2 + Rt * (dCp / Sc) * (dHp / Sh))


def lab_hex(rgb):
    return '#%02X%02X%02X' % tuple(int(round(v)) for v in rgb)


# ------------------------------------------------------------------ girdi

def load_rgb(p):
    im = cv2.imread(p, cv2.IMREAD_COLOR)
    if im is None:
        sys.exit('okunamadı: ' + p)
    if im.shape[1] != W or im.shape[0] != H:
        im = cv2.resize(im, (W, H), interpolation=cv2.INTER_AREA)
    return cv2.cvtColor(im, cv2.COLOR_BGR2RGB)


def jload(p):
    if not os.path.exists(p):
        return None
    with open(p, encoding='utf-8') as f:
        return json.load(f)


def rect_mask(mask, x, y, w, h, val=0):
    x0, y0 = max(0, int(math.floor(x))), max(0, int(math.floor(y)))
    x1, y1 = min(mask.shape[1], int(math.ceil(x + w))), min(mask.shape[0], int(math.ceil(y + h)))
    if x1 > x0 and y1 > y0:
        mask[y0:y1, x0:x1] = val


def prepare(card, unity_path, target_path):
    """(T, U, mask, objects, note): T, U 1920 × 1080 RGB uint8; mask True = ölçülür."""
    note = []
    mask = np.ones((H, W), bool)
    if card in M3_PANEL:
        px, py = M3_PANEL[card]
        board = load_rgb(target_path or os.path.join(PKG, 'hedef', 'M3.png'))
        panel = board[py:py + M3_PH, px:px + M3_PW]
        T = cv2.resize(panel, (W, H), interpolation=cv2.INTER_LINEAR)
        U0 = load_rgb(unity_path)
        small = cv2.resize(U0, (M3_PW, M3_PH), interpolation=cv2.INTER_AREA)
        U = cv2.resize(small, (W, H), interpolation=cv2.INTER_LINEAR)
        s = W / M3_PW
        pm = np.ones((M3_PH, M3_PW), bool)
        pm[M3_PH - M3_BAND:, :] = False
        pm[:3, :] = pm[-3:, :] = False
        pm[:, :3] = pm[:, -3:] = False
        for (bx, by, bw, bh) in M3_MASKS.get(card, []):
            rect_mask(pm, bx - px, by - py, bw, bh)
        mask = cv2.resize(pm.astype(np.uint8), (W, H), interpolation=cv2.INTER_NEAREST) > 0
        # panel hizası: Unity'nin panel boyu karesinde, panelin iç kırpımı ±12 px aranır (normalleştirilmiş çapraz ilinti)
        g_small = cv2.cvtColor(small, cv2.COLOR_RGB2GRAY)
        g_pan = cv2.cvtColor(panel, cv2.COLOR_RGB2GRAY)
        m = 12
        tpl = g_pan[m + 20:M3_PH - M3_BAND - m, m + 20:M3_PW - m - 20]
        r = cv2.matchTemplate(g_small, tpl, cv2.TM_CCOEFF_NORMED)
        _, mv, _, ml = cv2.minMaxLoc(r)
        dx, dy = ml[0] - (m + 20), ml[1] - (m + 20)
        note.append('panel %s (%d, %d, %d × %d), ölçek %.4f; panel hizası (Unity − tasarım, panel px) %+d, %+d, skor %.2f'
                    % (card[-1], px, py, M3_PW, M3_PH, 1 / s, dx, dy, mv))
        obj_card = M3_OBJ.get(card)
        objects = load_objects(obj_card) if obj_card else []
        if obj_card:
            note.append('nesne kutuları %s kartından' % obj_card)
        return T, U, U0, (board_panel_native(board, px, py), pm), mask, objects, note
    spec = jload(os.path.join(PKG, 'capalar', card + '.json')) or {}
    tp = target_path or os.path.join(PKG, 'hedef', spec.get('hedef', card + '.png'))
    if not os.path.exists(tp):
        return None
    T = load_rgb(tp)
    U = load_rgb(unity_path)
    for v in spec.get('veri', []):
        rect_mask(mask, *v['xywh'])
    return T, U, U, None, mask, load_objects(card), note


def board_panel_native(board, px, py):
    return board[py:py + M3_PH, px:px + M3_PW]


def load_objects(card):
    """Ekran kutuları: (ad, x0, y0, x1, y1, tür, derinlik). Görünmeyen (w ya da h ≤ 0) kutular atlanır."""
    d = jload(os.path.join(PKG, 'sahne', card + '.json')) or {}
    out = []

    def add(name, box, kind, depth=None):
        if not box:
            return
        x, y, w, h = box
        if w <= 0 or h <= 0:
            return
        x0, y0, x1, y1 = max(0, x), max(0, y), min(W, x + w), min(H, y + h)
        if x1 > x0 and y1 > y0:
            out.append((name, x0, y0, x1, y1, kind, depth))

    for n in d.get('nesneler', []):
        add(n['ad'], n.get('ekranKutu'), 'nesne', n.get('ekranDerinlik'))
    for t in d.get('yazilar3B', []):
        add('yazı «%s»' % t['metin'], t.get('ekranKutu'), 'yazi')
    for t in d.get('yazilar2B', []):
        w = t.get('genislik') or 0
        x = t['x'] - (w if t.get('hiza') in ('right', 'end') else w / 2 if t.get('hiza') == 'center' else 0)
        add('2B yazı «%s»' % t['metin'], (x, t['y'] - (t.get('ust') or 0), w, (t.get('ust') or 0) + (t.get('alt') or 0)), 'yazi')
    for s in d.get('sekiller2B', []):
        a = s.get('a')
        if s.get('op') in ('fillRect', 'strokeRect') and isinstance(a, list) and len(a) == 4 and all(isinstance(v, (int, float)) for v in a):
            if a[2] < W * 0.9:  # tam ekran örtüler nesne değil
                add('2B kutu (%s)' % s['op'], a, 'sekil')
    return out


def object_at(objects, cx, cy):
    """Hücre merkezindeki nesne (tahmin). 2B kutu varsa o; yoksa 3B nesnelerden belirgin biçimde önde olan (derinlik farkı > 0,005),
    değilse en dar kutu. Merkezi bir yazı kutusu da içeriyorsa en darı ayraçla eklenir (yazı arkada kalmış olabilir)."""
    hit = [o for o in objects if o[1] <= cx < o[3] and o[2] <= cy < o[4]]
    if not hit:
        return '—'
    area = lambda o: (o[3] - o[1]) * (o[4] - o[2])
    shapes = sorted([o for o in hit if o[5] == 'sekil'], key=area)
    objs = [o for o in hit if o[5] == 'nesne']
    texts = sorted([o for o in hit if o[5] == 'yazi'], key=area)
    name = None
    if shapes:
        name = shapes[0][0]
    elif objs:
        best = min(objs, key=area)
        depths = [o for o in objs if o[6] is not None]
        if depths and best[6] is not None:
            near = min(depths, key=lambda o: o[6])
            if near[6] < best[6] - 0.005:
                best = near
        name = best[0]
    if texts:
        name = '%s (%s)' % (name, texts[0][0]) if name else texts[0][0]
    return name


# ------------------------------------------------------------------ ölçüm

def cell_medians(arr, valid):
    """arr H×W, valid H×W → GY×GX ortanca (geçerli %50'nin altındaysa nan)."""
    a = np.where(valid, arr, np.nan).reshape(GY, CELL, GX, CELL).transpose(0, 2, 1, 3).reshape(GY, GX, CELL * CELL)
    frac = valid.reshape(GY, CELL, GX, CELL).mean(axis=(1, 3))
    with warnings.catch_warnings():
        warnings.simplefilter('ignore', RuntimeWarning)
        med = np.nanmedian(a, axis=2)
    med[frac < 0.5] = np.nan
    return med


def probe_value(kind, val, rgb, lab, ref_lab=None, valid=None):
    """Bir görüntüde probun değeri: (Lab, sRGB, ek). ref_lab: 'harf' maskesi tasarımdan kurulur ve ikinciye aynen uygulanır.
    valid: bölge türlerinde (bolge, zemin, tepe, harf) yalnız ölçülen pikseller (M3 panellerinde bant, ok ve "· · ·" dışarıda)."""
    if kind == 'nokta':
        x, y = val
        r = rgb[y - 2:y + 3, x - 2:x + 3].reshape(-1, 3).astype(float)
        l = lab[y - 2:y + 3, x - 2:x + 3].reshape(-1, 3)
        return l.mean(0), r.mean(0), None
    if kind == 'cizgi':
        x, y, w = val
        r = rgb[y, x:x + w].astype(float)
        l = lab[y, x:x + w]
        return l.mean(0), r.mean(0), None
    if kind == 'kenar':
        y, xa, xb = val
        L = lab[y - 1:y + 2, xa:xb, 0].mean(0)
        idx = np.nonzero(np.abs(np.diff(L)) > 8)[0]
        r = rgb[y - 1:y + 2, xa:xb].reshape(-1, 3).astype(float)
        l = lab[y - 1:y + 2, xa:xb].reshape(-1, 3)
        ext = (int(idx.min()) + xa, int(idx.max()) + xa + 1) if len(idx) else (-1, -1)
        return l.mean(0), r.mean(0), ext
    x, y, w, h = val
    x0, y0, x1, y1 = max(0, x), max(0, y), min(W, x + w), min(H, y + h)
    R = rgb[y0:y1, x0:x1].reshape(-1, 3).astype(float)
    Lb = lab[y0:y1, x0:x1].reshape(-1, 3)
    if valid is not None and kind in ('bolge', 'zemin', 'tepe', 'harf'):
        keep = valid[y0:y1, x0:x1].reshape(-1)
        R, Lb = R[keep], Lb[keep]
    if kind == 'bolge':
        return Lb.mean(0), R.mean(0), None
    if kind == 'zemin':
        r = np.median(R, axis=0)
        return srgb_to_lab(r.reshape(1, 1, 3))[0, 0], r, None
    if kind == 'tepe':
        L = Lb[:, 0]
        thr = np.percentile(L, 99.9)
        sel = L >= thr
        return Lb[sel].mean(0), R[sel].mean(0), 'en çok sRGB %s' % lab_hex(R.max(0))
    if kind == 'harf':
        sel = ref_lab if ref_lab is not None else (Lb[:, 0] <= np.percentile(Lb[:, 0], 30))
        return Lb[sel].mean(0), R[sel].mean(0), sel
    if kind == 'murekkep':
        L = lab[y0:y1, x0:x1, 0]
        ink = np.abs(L - np.median(L)) > 12
        cols = np.nonzero(ink.sum(0) >= 2)[0]
        rows = np.nonzero(ink.sum(1) >= 2)[0]
        ext = (int(cols.max() - cols.min() + 1) if len(cols) else 0, int(rows.max() - rows.min() + 1) if len(rows) else 0,
               int(cols.min()) + x0 if len(cols) else -1)
        return Lb.mean(0), R.mean(0), ext
    raise ValueError(kind)


def run_probes(card, T, U, labT, labU, probe_T=None, probe_labT=None, probe_U=None, probe_labU=None, valid=None):
    """Problar. M3 kartlarında Unity değerleri özgün (küçültülmemiş) karede, tasarımınkiler panelin büyütülmüş hâlinde ölçülür."""
    PT, PLT = (probe_T, probe_labT) if probe_T is not None else (T, labT)
    PU, PLU = (probe_U, probe_labU) if probe_U is not None else (U, labU)
    rows = []
    for (name, kind, val) in PROBLAR.get(card, []):
        lt, rt, et = probe_value(kind, val, PT, PLT, valid=valid)
        lu, ru, eu = probe_value(kind, val, PU, PLU, ref_lab=et if kind == 'harf' else None, valid=valid)
        d = float(de2000(lt, lu))
        extra = ''
        if kind == 'murekkep':
            extra = 'mürekkep genişliği T %d / U %d px (Δ %+d), yükseklik %d / %d, sol x %d / %d' % (
                et[0], eu[0], eu[0] - et[0], et[1], eu[1], et[2], eu[2])
        elif kind == 'kenar':
            extra = 'kenarlar T %d–%d (%d px) / U %d–%d (%d px), oran U/T %s' % (
                et[0], et[1], et[1] - et[0], eu[0], eu[1], eu[1] - eu[0], fnum((eu[1] - eu[0]) / max(1, et[1] - et[0]), 3))
        elif kind == 'tepe':
            extra = 'T %s · U %s' % (et, eu)
        elif kind == 'harf':
            extra = 'maske %d px (tasarımın en koyu %%30\'u)' % int(et.sum())
        rows.append(dict(ad=name, tur=kind, deger=list(val), T_lab=[round(float(v), 2) for v in lt], U_lab=[round(float(v), 2) for v in lu],
                         T_rgb=lab_hex(rt), U_rgb=lab_hex(ru), dE00=round(d, 2), dL=round(float(lu[0] - lt[0]), 2),
                         db=round(float(lu[2] - lt[2]), 2), ek=extra))
    return rows


def sample_probes(card, T, U, labT, labU):
    """sahne/<kart>.json renk örnekleri (7 × 7 ortanca) ve 5 × 5 ızgarası (9 × 9 ortanca); sRGB kanal ortancası → Lab."""
    d = jload(os.path.join(PKG, 'sahne', card + '.json')) or {}
    rows = []
    for key, half, label in (('renkOrnekleri', 3, 'nesne'), ('renkIzgara', 4, 'nokta')):
        for s in d.get(key, []):
            x, y = int(s['x']), int(s['y'])
            if not (half <= x < W - half and half <= y < H - half):
                continue
            rt = np.median(T[y - half:y + half + 1, x - half:x + half + 1].reshape(-1, 3), axis=0)
            ru = np.median(U[y - half:y + half + 1, x - half:x + half + 1].reshape(-1, 3), axis=0)
            lt = srgb_to_lab(rt.reshape(1, 1, 3))[0, 0]
            lu = srgb_to_lab(ru.reshape(1, 1, 3))[0, 0]
            name = (s.get('nokta', '') + ' ' if key == 'renkIzgara' else '') + s.get('nesne', '')
            rows.append(dict(ad=name.strip(), tur=key, deger=[x, y], T_lab=[round(float(v), 2) for v in lt], U_lab=[round(float(v), 2) for v in lu],
                             T_rgb=lab_hex(rt), U_rgb=lab_hex(ru), dE00=round(float(de2000(lt, lu)), 2), dL=round(float(lu[0] - lt[0]), 2),
                             db=round(float(lu[2] - lt[2]), 2), ek='hedef (kart) %s' % s.get('hedef', '')))
    return rows


# ------------------------------------------------------------------ çıktı

def fnum(v, nd=1, sign=False):
    if v is None or (isinstance(v, float) and math.isnan(v)):
        return '—'
    s = ('%+.' + str(nd) + 'f' if sign else '%.' + str(nd) + 'f') % v
    return s.replace('.', ',')


def heat_image(dE, valid, U, worst, gde, gdl):
    """BGR görüntü: üstte piksel ΔE00, altta hücre haritaları."""
    gray = cv2.cvtColor(U, cv2.COLOR_RGB2GRAY).astype(np.float32) * 0.45
    base = np.repeat(gray[..., None], 3, -1)
    cm = cv2.applyColorMap(np.clip(dE / 20 * 255, 0, 255).astype(np.uint8), cv2.COLORMAP_INFERNO).astype(np.float32)
    w = np.clip(dE / 5, 0, 1)[..., None]
    top = base * (1 - w) + cm * w
    top[~valid] = (90, 90, 90)
    top = top.astype(np.uint8)
    for gx in range(1, GX):
        top[:, gx * CELL] = (top[:, gx * CELL].astype(np.int32) * 3 // 4 + 16).astype(np.uint8)
    for gy in range(1, GY):
        top[gy * CELL, :] = (top[gy * CELL, :].astype(np.int32) * 3 // 4 + 16).astype(np.uint8)
    for i, c in enumerate(worst, 1):
        x0, y0 = c['gx'] * CELL, c['gy'] * CELL
        cv2.rectangle(top, (x0, y0), (x0 + CELL - 1, y0 + CELL - 1), (255, 255, 0), 2)
        cv2.putText(top, str(i), (x0 + 3, y0 + 15), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (255, 255, 0), 1, cv2.LINE_AA)
    cv2.putText(top, 'piksel dE00 (0-20, inferno) - camgobegi kutu: en kotu 15 hucre', (10, H - 12), cv2.FONT_HERSHEY_SIMPLEX, 0.6,
                (255, 255, 255), 2, cv2.LINE_AA)
    # alt şerit: hücre haritaları (48 × 27 → 960 × 540)
    s = 20
    e = np.clip(np.nan_to_num(gde, nan=0) / 20 * 255, 0, 255).astype(np.uint8)
    left = cv2.applyColorMap(e, cv2.COLORMAP_INFERNO)
    left[np.isnan(gde)] = (90, 90, 90)
    t = np.clip(np.nan_to_num(gdl, nan=0) / 30, -1, 1)
    right = np.zeros((GY, GX, 3), np.float32)
    # BGR: Unity açık (+) kırmızı, koyu (−) mavi
    right[..., 2] = np.where(t > 0, 255, 255 * (1 + t))
    right[..., 1] = 255 * (1 - np.abs(t))
    right[..., 0] = np.where(t < 0, 255, 255 * (1 - t))
    right = right.astype(np.uint8)
    right[np.isnan(gdl)] = (90, 90, 90)
    left = cv2.resize(left, (GX * s, GY * s), interpolation=cv2.INTER_NEAREST)
    right = cv2.resize(right, (GX * s, GY * s), interpolation=cv2.INTER_NEAREST)
    cv2.putText(left, 'hucre ortanca dE00 (0-20)', (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255, 255, 255), 2, cv2.LINE_AA)
    cv2.putText(right, 'hucre ortanca dL* (-30..+30; mavi: Unity koyu, kirmizi: Unity acik)', (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.5,
                (0, 0, 0), 2, cv2.LINE_AA)
    return np.vstack([top, np.hstack([left, right])])


def grid_text(g, sign=False):
    lines = ['   y\\x ' + ''.join('%4d' % (gx * CELL // 10) for gx in range(GX)) + '   (x/10)']
    for gy in range(GY):
        row = []
        for gx in range(GX):
            v = g[gy, gx]
            row.append('   ·' if np.isnan(v) else ('%+4d' % int(round(v)) if sign else '%4d' % int(round(v))))
        lines.append('%6d ' % (gy * CELL) + ''.join(row))
    return '\n'.join(lines)


def analyse(card, unity_path, target_path, out_dir, quiet=False):
    prep = prepare(card, unity_path, target_path)
    if prep is None:
        print('%s: hedef yok' % card)
        return None
    T, U, U0, panel_native, valid, objects, note = prep
    labT, labU = srgb_to_lab(T), srgb_to_lab(U)
    dE = de2000(labT, labU)
    dLab = labU - labT
    v = valid
    n = int(v.sum())
    # yumuşatılmış ΔE00: iki görüntü Gauss σ 2 px ile süzülür (gren, doku gürültüsü, yarım piksel kayma ve MSAA kenarı düşer)
    labTs = srgb_to_lab(cv2.GaussianBlur(T, (0, 0), 2.0))
    labUs = srgb_to_lab(cv2.GaussianBlur(U, (0, 0), 2.0))
    dEs = de2000(labTs, labUs)
    stats = dict(ortalama=float(dE[v].mean()), p95=float(np.percentile(dE[v], 95)), le5=float((dE[v] <= 5).mean() * 100),
                 le2=float((dE[v] <= 2).mean() * 100), dL=float(dLab[..., 0][v].mean()),
                 yumOrtalama=float(dEs[v].mean()), yumP95=float(np.percentile(dEs[v], 95)), yumLe5=float((dEs[v] <= 5).mean() * 100),
                 piksel=n, maske=float(100 - n / (W * H) * 100))
    gde = cell_medians(dE, v)
    gdl = cell_medians(dLab[..., 0], v)
    gda = cell_medians(dLab[..., 1], v)
    gdb = cell_medians(dLab[..., 2], v)
    gLt = cell_medians(labT[..., 0], v)
    gLu = cell_medians(labU[..., 0], v)
    order = np.argsort(np.nan_to_num(gde, nan=-1).ravel(), kind='stable')[::-1]
    worst = []
    for idx in order[:15]:
        gy, gx = divmod(int(idx), GX)
        if np.isnan(gde[gy, gx]):
            continue
        worst.append(dict(gx=gx, gy=gy, x=gx * CELL, y=gy * CELL, dE00=float(gde[gy, gx]), dL=float(gdl[gy, gx]), da=float(gda[gy, gx]),
                          db=float(gdb[gy, gx]), L_T=float(gLt[gy, gx]), L_U=float(gLu[gy, gx]),
                          nesne=object_at(objects, gx * CELL + CELL / 2, gy * CELL + CELL / 2)))
    # problar
    if card in M3_PANEL:
        labU0 = srgb_to_lab(U0)
        probes = run_probes(card, T, U, labT, labU, probe_U=U0, probe_labU=labU0, valid=v)
        # tasarım değeri panelin kendi çözünürlüğünde de (büyütme tepeyi yumuşatır); maskeli pikseller dışarıda
        pimg, pmask = panel_native
        pn = pimg[pmask].reshape(-1, 3)
        native = 'tasarım paneli kendi çözünürlüğünde (maskesiz pikseller): ortalama %s, ortanca %s, en çok %s' % (
            lab_hex(pn.mean(0)), lab_hex(np.median(pn, axis=0)), lab_hex(pn.max(0)))
        note.append(native)
        samples = []
    else:
        probes = run_probes(card, T, U, labT, labU)
        samples = sample_probes(card, T, U, labT, labU)
    # yaz
    os.makedirs(out_dir, exist_ok=True)
    img = heat_image(dE, v, U, worst, gde, gdl)
    cv2.imwrite(os.path.join(out_dir, card + '_fark.jpg'), img, [cv2.IMWRITE_JPEG_QUALITY, 82])
    rnd = lambda g: [[None if np.isnan(x) else round(float(x), 2) for x in row] for row in g]
    data = dict(kart=card, unity=os.path.relpath(unity_path, ROOT), notlar=note,
                ozet={k: (round(v_, 3) if isinstance(v_, float) else v_) for k, v_ in stats.items()},
                izgara=dict(hucre=CELL, gx=GX, gy=GY, dE00=rnd(gde), dL=rnd(gdl)),
                enKotu=[{k: (round(x, 2) if isinstance(x, float) else x) for k, x in w_.items()} for w_ in worst],
                problar=probes, ornekler=samples)
    with open(os.path.join(out_dir, card + '_fark.json'), 'w', encoding='utf-8') as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    L = ['# %s · tam kare fark haritası' % card, '',
         'Araç: `Tools/ek4/fark_haritasi.py` (E1 §8c). Unity karesi: `%s`. Görsel: `%s_fark.jpg`.' % (os.path.relpath(unity_path, ROOT), card), '']
    for s_ in note:
        L.append('- ' + s_)
    if note:
        L.append('')
    L += ['## Bütün kare', '',
          '| ΔE00 ortalama | ΔE00 95. yüzdelik | ΔE00 ≤ 5 | ΔE00 ≤ 2 | ΔL* ortalama (U − T) | Yumuşatılmış (σ 2): ortalama · p95 · ≤ 5 | Maskelenen |',
          '|---|---|---|---|---|---|---|',
          '| %s | %s | %% %s | %% %s | %s | %s · %s · %% %s | %% %s |' % (
              fnum(stats['ortalama'], 2), fnum(stats['p95'], 2), fnum(stats['le5'], 1), fnum(stats['le2'], 1), fnum(stats['dL'], 2, True),
              fnum(stats['yumOrtalama'], 2), fnum(stats['yumP95'], 2), fnum(stats['yumLe5'], 1), fnum(stats['maske'], 1)), '',
          '## En kötü 15 hücre (40 × 40 px; ortancalar; Δ = Unity − tasarım)', '',
          '| # | Hücre (x, y) | ΔE00 | ΔL* | Δa* | Δb* | L* tasarım / Unity | Nesne (kutu tahmini) |', '|---|---|---|---|---|---|---|---|']
    for i, w_ in enumerate(worst, 1):
        L.append('| %d | %d, %d | %s | %s | %s | %s | %s / %s | %s |' % (i, w_['x'], w_['y'], fnum(w_['dE00']), fnum(w_['dL'], 1, True), fnum(w_['da'], 1, True),
                                                                   fnum(w_['db'], 1, True), fnum(w_['L_T']), fnum(w_['L_U']), w_['nesne']))
    if probes:
        L += ['', '## Problar', '', '| Prob | Tür | Yer | Tasarım Lab · sRGB | Unity Lab · sRGB | ΔE00 | ΔL* | Δb* | Not |', '|---|---|---|---|---|---|---|---|---|']
        for p in probes:
            L.append('| %s | %s | %s | %s · %s | %s · %s | %s | %s | %s | %s |' % (
                p['ad'], p['tur'], ', '.join(str(x) for x in p['deger']), '; '.join(fnum(x) for x in p['T_lab']), p['T_rgb'],
                '; '.join(fnum(x) for x in p['U_lab']), p['U_rgb'], fnum(p['dE00']), fnum(p['dL'], 1, True), fnum(p['db'], 1, True), p['ek']))
    if samples:
        L += ['', '## Kart tablosunun renk noktaları (renk örnekleri 7 × 7, ızgara 9 × 9 ortanca)', '',
              '| Nokta | x, y | Tasarım | Unity | L* T / U | ΔE00 | ΔL* | Δb* |', '|---|---|---|---|---|---|---|---|']
        for p in samples:
            L.append('| %s | %d, %d | %s | %s | %s / %s | %s | %s | %s |' % (p['ad'], p['deger'][0], p['deger'][1], p['T_rgb'], p['U_rgb'],
                                                                         fnum(p['T_lab'][0]), fnum(p['U_lab'][0]), fnum(p['dE00']), fnum(p['dL'], 1, True), fnum(p['db'], 1, True)))
    L += ['', '## Izgara · hücre ortanca ΔE00', '', '```', grid_text(gde), '```', '',
          '## Izgara · hücre ortanca ΔL* (Unity − tasarım)', '', '```', grid_text(gdl, True), '```', '']
    with open(os.path.join(out_dir, card + '_fark.md'), 'w', encoding='utf-8') as f:
        f.write('\n'.join(L))
    line = '| %s | %s | %s | %s | %s | %s | %s · %s · %s | %s |' % (
        card, fnum(stats['ortalama'], 2), fnum(stats['p95'], 2), fnum(stats['le5'], 1), fnum(stats['le2'], 1), fnum(stats['dL'], 2, True),
        fnum(stats['yumOrtalama'], 2), fnum(stats['yumP95'], 2), fnum(stats['yumLe5'], 1), ', '.join('(%d, %d) %s' % (w_['x'], w_['y'], fnum(w_['dE00'])) for w_ in worst[:3]))
    if not quiet:
        print(line)
    return data


def main():
    ap = argparse.ArgumentParser(description='Ek 4 tam kare fark haritası')
    ap.add_argument('kartlar', nargs='+')
    ap.add_argument('--asama', default='E1')
    ap.add_argument('--unity', help='Unity karesi (tek kart için; varsayılan unity/<kart>.png)')
    ap.add_argument('--hedef', help='tasarım karesi yerine bu görüntü (tek kart için; M3 kartlarında pano)')
    ap.add_argument('--cikti', help='çıktı klasörü (varsayılan raporlar/<aşama>/)')
    ap.add_argument('--sessiz', action='store_true')
    ap.add_argument('--paket', help='hedef, capalar (veri maskesi) ve sahne bu paketten (varsayılan Ek 4 paketi)')
    a = ap.parse_args()
    if a.paket:
        global PKG
        PKG = os.path.abspath(a.paket)
    if (a.unity or a.hedef) and len(a.kartlar) != 1:
        sys.exit('--unity / --hedef yalnız tek kartla')
    out = a.cikti or os.path.join(EK4, 'raporlar', a.asama)
    if not a.sessiz:
        print('| Kart | ΔE00 ort. | ΔE00 p95 | ≤ 5 (%) | ≤ 2 (%) | ΔL* ort. | Yumuşatılmış ort. · p95 · ≤ 5 (%) | En kötü üç hücre |')
        print('|---|---|---|---|---|---|---|---|')
    rc = 0
    for c in a.kartlar:
        up = a.unity or os.path.join(EK4, 'unity', c + '.png')
        if not os.path.exists(up):
            print('%s: kare yok' % c)
            rc = 1
            continue
        if analyse(c, up, a.hedef, out, a.sessiz) is None:
            rc = 1
    sys.exit(rc)


if __name__ == '__main__':
    main()
