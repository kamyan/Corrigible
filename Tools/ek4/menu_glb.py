#!/usr/bin/env python3
"""
Rev6 · Ek 4 · E1 · Menü GLB malzeme ve doku üreticisi (E1_plan §1b).

Çalıştırma (proje kökünden):
  Tools/ek4-python -I Tools/ek4/menu_glb.py            # üret + kendini sına
  Tools/ek4-python -I Tools/ek4/menu_glb.py --sina     # yalnız kendini sına, dosya yazma

Okur:
  - Docs/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4/glb/menu/*.glb (JSON + BIN parçası; 19 dosya)
  - …/sahne/menu_malzemeler.json (katalog MAT01…MAT42)
  - …/fontlar/BigShouldersStencilDisplay_800ExtraBold.ttf (başlık damlaları)
  - …/kaynak/three/rmenu2.js sabitleri (aşağıda koda gömülü, satır referansıyla)

Yazar (yalnız içerik değişince; bayt karşılaştırması):
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Menu/menu_glb_malzeme.json
      glbs.<glb>.materials[]  : her glTF malzemesi; `unity` atanacak Unity malzemesi (E1 kararları uygulanmış, gizlide null)
      glbs.<glb>.hiddenNodes[]: renderer'ı kapatılacak düğümler (kart düzlemi, kopyalanacak ibre/sürgü başlığı/işaretçi)
      unityMaterials[]        : üretilecek Unity malzemeleri (69 GLB + 12 ek); Rev6Ek4MenuGlb bunları kurar
      textures[]              : Menu/Textures/ altındaki dokular ve içe aktarma rolleri
      drips                   : başlık damlası dörtgenlerinin tasarım duvarındaki yeri (4. adım için)
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Menu/Textures/*.png

Kaynak: analizcinin betikleri (raporlar/E1/plan/araclar/glbdump.py, match.py, build.py) tek dosyada birleşti; eşleme ölçütü ve adlar
aynı. Farklar: "kepenk" dokuları "cep" adını alır (rafın eğik cebinin ön paneli, rmenu2.js:214); DİL · LANGUAGE etiketinin yazısız
türevi üretilmez (K5); dB yüzleri ibresiz ortak yüzü (K11), DİL döner levhası geniş SES levhasını (K6) alır.

Kendini sınama (sağlamazsa çıkış kodu 1): 187/187 malzeme tek katalog kimliğine eşleşir; 42 kimliğin hepsi kullanılır; katalogdaki
ağ/üçgen sayıları M0 + M1 kümesinin toplamıdır; her ağlı düğüm tek girdide; her Unity malzemesinin dokusu yazılmış.
"""
import sys, os, io, json, struct, hashlib, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
PKG = os.path.join(BASE, 'Docs/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4')
GLB_DIR = os.path.join(PKG, 'glb/menu')
CATALOG = os.path.join(PKG, 'sahne/menu_malzemeler.json')
TITLE_FONT = os.path.join(PKG, 'fontlar/BigShouldersStencilDisplay_800ExtraBold.ttf')
MENU_DIR = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Menu'
TEX_DIR = MENU_DIR + '/Textures'
JSON_OUT = MENU_DIR + '/menu_glb_malzeme.json'

ROLE = {'baseColor': 'taban', 'metallicRoughness': 'ms', 'normal': 'normal', 'emissive': 'isima'}

# ---------------------------------------------------------------------------------------------------------------------------
# GLB okuma
# ---------------------------------------------------------------------------------------------------------------------------

def read_glb(path):
    data = open(path, 'rb').read()
    magic, ver, length = struct.unpack_from('<III', data, 0)
    if magic != 0x46546C67: raise ValueError('GLB değil: ' + path)
    off = 12; js = None; bin_ = None
    while off < length:
        clen, ctype = struct.unpack_from('<II', data, off); off += 8
        chunk = data[off:off + clen]; off += clen
        if ctype == 0x4E4F534A: js = json.loads(chunk.decode('utf-8'))
        elif ctype == 0x004E4942: bin_ = chunk
    return js, bin_


def image_bytes(js, bin_, i):
    bv = js['bufferViews'][js['images'][i]['bufferView']]
    o = bv.get('byteOffset', 0)
    b = bin_[o:o + bv['byteLength']]
    if b[:8] != b'\x89PNG\r\n\x1a\n': raise ValueError('PNG değil: görüntü %d' % i)
    return b


def decode(b):
    return np.asarray(Image.open(io.BytesIO(b)).convert('RGBA'))


def pixhash(a):
    return hashlib.md5(np.ascontiguousarray(a).tobytes()).hexdigest()[:12]


def lin2srgb(c):
    c = max(0.0, min(1.0, c))
    return 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def hexs(rgb):
    return '#' + ''.join('%02X' % round(lin2srgb(x) * 255) for x in rgb[:3])


def r6(x):
    return None if x is None else round(float(x), 6)


class Glb:
    def __init__(self, path):
        self.name = os.path.basename(path)[:-4]
        self.js, self.bin = read_glb(path)
        js = self.js
        self.images = []
        for i in range(len(js.get('images', []))):
            b = image_bytes(js, self.bin, i)
            a = decode(b)
            self.images.append(dict(i=i, bytes=b, arr=a, w=a.shape[1], h=a.shape[0], hash=pixhash(a)))
        # malzeme → ağlı düğümler ve ağ başına üçgen
        self.mat_nodes = {}
        self.mat_meshes = {}
        for ni, n in enumerate(js['nodes']):
            if 'mesh' not in n: continue
            mesh = js['meshes'][n['mesh']]
            for pr in mesh['primitives']:
                mi = pr.get('material', -1)
                idx = pr.get('indices')
                tris = js['accessors'][idx]['count'] // 3 if idx is not None else js['accessors'][pr['attributes']['POSITION']]['count'] // 3
                self.mat_nodes.setdefault(mi, []).append(ni)
                self.mat_meshes.setdefault(mi, []).append(tris)
        self.mesh_nodes = [ni for ni, n in enumerate(js['nodes']) if 'mesh' in n]

    def texture(self, ti):
        """Doku bağı → (görüntü kaydı, sarma, tekrar)."""
        tx = self.js['textures'][ti['index']]
        img = self.images[tx['source']]
        smp = self.js.get('samplers', [])[tx['sampler']] if tx.get('sampler') is not None else {}
        wrap = 'Repeat' if smp.get('wrapS', 10497) == 10497 else 'Clamp'
        scale = (ti.get('extensions') or {}).get('KHR_texture_transform', {}).get('scale')
        return img, wrap, scale

    def materials(self):
        out = []
        for i, m in enumerate(self.js.get('materials', [])):
            pbr = m.get('pbrMetallicRoughness', {})
            bcf = pbr.get('baseColorFactor', [1, 1, 1, 1])
            tex = {}
            for role, ti in (('baseColor', pbr.get('baseColorTexture')), ('metallicRoughness', pbr.get('metallicRoughnessTexture')),
                             ('normal', m.get('normalTexture')), ('occlusion', m.get('occlusionTexture')), ('emissive', m.get('emissiveTexture'))):
                if ti is not None: tex[role] = self.texture(ti)
            if 'occlusion' in tex: raise ValueError('%s#m%d: occlusion dokusu beklenmiyordu' % (self.name, i))
            em = m.get('emissiveFactor', [0, 0, 0])
            es = m.get('extensions', {}).get('KHR_materials_emissive_strength', {}).get('emissiveStrength', 1.0)
            out.append(dict(index=i, baseColorFactor=bcf, baseHex=hexs(bcf), alpha=bcf[3] if len(bcf) > 3 else 1.0,
                            metallic=pbr.get('metallicFactor', 1.0), roughness=pbr.get('roughnessFactor', 1.0),
                            emissiveFactor=em, emissiveStrength=es, emissiveHex=hexs(em) if any(em) else None,
                            alphaMode=m.get('alphaMode', 'OPAQUE'), doubleSided=m.get('doubleSided', False), textures=tex,
                            nodes=self.mat_nodes.get(i, []), meshTris=self.mat_meshes.get(i, [])))
        return out


# ---------------------------------------------------------------------------------------------------------------------------
# Katalog eşleme (araclar/match.py: sig_match)
# ---------------------------------------------------------------------------------------------------------------------------

def sig_match(m, c):
    """glTF malzemesi m ile katalog c eşleşir mi; neden listesi döner (boş = eşleşme)."""
    why = []
    if m['baseHex'].upper() != c['baseColor'].upper(): why.append('renk')
    tex = m['textures']; hasMR = 'metallicRoughness' in tex
    cm = c['metallic']; cs = c['smoothness']
    if isinstance(cm, str):
        if not (hasMR and abs(m['metallic'] - 1) < 1e-6): why.append('metal-harita')
    elif abs(m['metallic'] - cm) > 1e-3: why.append('metal')
    if isinstance(cs, str):
        if not hasMR: why.append('pürüz-harita')
    elif hasMR or abs((1 - m['roughness']) - cs) > 1e-3: why.append('pürüz')
    ct = c.get('transparent')
    if ct is not None:
        if m['alphaMode'] != 'BLEND' or abs(m['alpha'] - ct) > 1e-3: why.append('saydam')
    elif m['alphaMode'] != 'OPAQUE': why.append('saydam')
    ce = c.get('emission')
    if ce:
        if not m['emissiveHex'] or m['emissiveHex'].upper() != ce[0].upper() or abs(m['emissiveStrength'] - ce[1]) > 1e-3: why.append('ışıma')
    elif m['emissiveHex']: why.append('ışıma')
    if bool(c.get('baseMap')) != ('baseColor' in tex): why.append('taban-dokusu')
    if bool(c.get('normalMap')) != ('normal' in tex): why.append('normal')
    return why


# ---------------------------------------------------------------------------------------------------------------------------
# Adlar (araclar/build.py: SLUG, PART; "kepenk" → "cep")
# ---------------------------------------------------------------------------------------------------------------------------

SLUG = {'MAT02': 'yesil_boya', 'MAT04': 'koyu_yesil_boya', 'MAT05': 'krem', 'MAT06': 'krom', 'MAT07': 'siyah', 'MAT09': 'cam_010',
        'MAT10': 'duz_050505', 'MAT12': 'nikel', 'MAT13': 'galvaniz', 'MAT15': 'gri_boya_A', 'MAT16': 'lamba_yesil', 'MAT17': 'lamba_kirmizi',
        'MAT18': 'lamba_sari', 'MAT20': 'cam_007', 'MAT21': 'beyaz', 'MAT23': 'gri_boya_C', 'MAT24': 'sari', 'MAT25': 'kirmizi', 'MAT26': 'dokum',
        'MAT27': 'dokum_acik', 'MAT30': 'kaucuk', 'MAT31': 'levha_arkasi', 'MAT33': 'duz_9A9D9B', 'MAT34': 'kabin_lambasi', 'MAT35': 'duz_2C2C2C',
        'MAT36': 'duz_151515', 'MAT37': 'duz_2B4F8F', 'MAT38': 'duz_5A3A22', 'MAT39': 'duz_8A8C86', 'MAT40': 'duz_1C1C1C', 'MAT41': 'duz_3A3D3C',
        'MAT42': 'duz_4A4E4D'}

G = 'ayarlar_dolabi_govde'
PART = {('duvar', 0): 'duvar', ('puantaj_saati', 1): 'puantaj_on', ('puantaj_saati', 6): 'puantaj_kadran', ('puantaj_saati', 9): 'puantaj_tarih',
        ('puantaj_saati', 10): 'puantaj_plaka', ('boru_kablo', 0): 'boru'}
for _r in ('V014', 'V001'):
    PART[('kart_rafi_' + _r, 1)] = 'raf_%s_pano' % _r
    PART[('kart_rafi_' + _r, 4)] = 'raf_%s_kart' % _r
    PART[('kart_rafi_' + _r, 5)] = 'raf_%s_cep' % _r            # analizcide "kepenk" (rafın eğik cebinin ön paneli)
for _l in ('DEVAM', 'YENI_HAREKAT', 'AYARLAR', 'CIKIS'):
    PART[('levha_' + _l, 1)] = 'levha_' + _l
for _g in ('ayarlar_dolabi', 'ayarlar_dolabi_kapak'):
    PART[(_g, 7)] = 'dolap_olcer_V'; PART[(_g, 9)] = 'dolap_olcer_A'; PART[(_g, 11)] = 'dolap_olcer_Hz'; PART[(_g, 14)] = 'dolap_kapak_etiketi'
PART[('ayarlar_dolabi', 1)] = 'dolap_on_kapali'
PART[('ayarlar_dolabi_kapak', 1)] = 'dolap_on_kapak'
PART[('ayarlar_dolabi_kapak', 17)] = 'dolap_kapak_ic'
PART[('ayarlar_dolabi_kapak', 28)] = 'dolap_ayar_karti'
PART.update({(G, 1): 'dolap_ic_arka', (G, 3): 'dolap_montaj_plakasi', (G, 7): 'dolap_kanal_yuvasi', (G, 9): 'dolap_olcer_dB_GENEL',
             (G, 21): 'dolap_olcer_dB_MUZIK', (G, 30): 'dolap_olcer_dB_ORTAM', (G, 37): 'dolap_olcer_dB_EFEKT', (G, 44): 'dolap_ses_levhasi',
             (G, 45): 'dolap_dil_levhasi', (G, 46): 'dolap_etiket_SES', (G, 47): 'dolap_etiket_DIL', (G, 48): 'dolap_etiket_YALNIZ'})
for _i in (13, 23, 32, 39): PART[(G, _i)] = 'dolap_surgu_levhasi'
for _i in (18, 27, 36, 43): PART[(G, _i)] = 'dolap_kanal_etiketi'
for _g in ('cikis_salteri', 'cikis_govde'): PART[(_g, 1)] = 'cikis_on'
for _g in ('lamba_sol', 'lamba_sag'): PART[(_g, 1)] = 'lamba_cami'

# E1 kararları (E1_plan §1b, §1c, §9)
HIDDEN_PARTS = {'raf_V014_kart', 'raf_V001_kart'}                       # kart düzlemi gizli; ShiftCard çizer (§4.0)
ASSIGN = {'dolap_dil_levhasi': 'e4m_MAT22_dolap_dil_levhasi_genis',    # K6: 140 mm DİL levhası (SES levhasının yazısız dokusu)
          'dolap_olcer_dB_GENEL': 'e4m_MAT19_dolap_olcer_dB_ibresiz',  # K11: ibreler sürgüyü izler, yüz ibresiz
          'dolap_olcer_dB_MUZIK': 'e4m_MAT19_dolap_olcer_dB_ibresiz',
          'dolap_olcer_dB_ORTAM': 'e4m_MAT19_dolap_olcer_dB_ibresiz',
          'dolap_olcer_dB_EFEKT': 'e4m_MAT19_dolap_olcer_dB_ibresiz'}
NOT_GENERATED = {'dolap_dil_levhasi'}                                   # yerini …_genis aldı
TEXT_OVERRIDE = {'puantaj_tarih': 'e4t_puantaj_tarih_yazisiz_taban.png'}  # K9: pencereler TMP rakamı
HIDDEN_NODES = {'kart_rafi_V014': [7], 'kart_rafi_V001': [7], 'puantaj_saati': [10, 11],
                G: list(range(32, 37)) + list(range(51, 56)) + list(range(70, 75)) + list(range(89, 94)) + [101, 102, 108, 109]}
NOCAST = {'MAT09', 'MAT20', 'MAT28'}                                     # camlar gölge atmaz (three castShadow false)
PLANE_IDS = {'MAT01', 'MAT03', 'MAT08', 'MAT11', 'MAT14', 'MAT19', 'MAT22'}  # 2 üçgenli tuval düzlemleri: three add(…, false)
NORECEIVE = {'MAT09'}                                                    # saat kubbesi gölge almaz (rmenu2.js:201)
# Katalog sağlaması (araclar/match.py): M0 ve M1 sahnelerinin GLB kümeleri
M0 = ['duvar', 'puantaj_saati', 'kart_rafi_V014', 'kart_rafi_V001', 'ayarlar_dolabi', 'cikis_salteri', 'buat', 'lamba_sol', 'lamba_sag',
      'boru_kablo', 'levha_DEVAM', 'levha_YENI_HAREKAT', 'levha_AYARLAR', 'levha_CIKIS']
M1 = [x for x in M0 if x != 'ayarlar_dolabi'] + ['ayarlar_dolabi_govde', 'ayarlar_dolabi_kapak']
# Unity'de kullanılan 18 GLB (cikis_salteri yerine cikis_govde + cikis_kol + cikis_dil)
USED_GLBS = sorted(set(M0 + M1 + ['cikis_govde', 'cikis_kol', 'cikis_dil']) - {'cikis_salteri'})


def tex_name(part, role):
    if part.startswith('dolap_on_') and role in ('metallicRoughness', 'normal'): part = 'dolap_on'
    return 'e4t_%s_%s.png' % (part, ROLE[role])


# ---------------------------------------------------------------------------------------------------------------------------
# Doku işlemleri
# ---------------------------------------------------------------------------------------------------------------------------

def bake_ms(mr, metallic_factor, roughness_factor):
    """MR → MS (URP Metallic Alpha): R = B · metallicFactor, G = B = 0, A = 255 − G · roughnessFactor."""
    out = np.zeros_like(mr)
    out[..., 0] = np.round(mr[..., 2].astype(np.float64) * metallic_factor).astype(np.uint8)
    out[..., 3] = (255 - np.round(mr[..., 1].astype(np.float64) * roughness_factor)).astype(np.uint8)
    return out


def png_bytes(a):
    bio = io.BytesIO()
    Image.fromarray(np.ascontiguousarray(a.astype(np.uint8)), 'RGBA').save(bio, format='PNG', compress_level=9)
    return bio.getvalue()


def three_slice(a, new_w, cap=None):
    """Yatay 3 dilim: uçlar olduğu gibi, orta bölge uzar. Ortadaki sütun komşularıyla aynıysa (düz bölge) kopyalanır, değilse
    `cap` genişliğinde uçlar bırakılıp orta bölge yeniden örneklenir."""
    h, w = a.shape[:2]
    add = new_w - w
    if add == 0: return a.copy()
    c = w // 2
    run = [x for x in range(w) if (a[:, x] == a[:, c]).all()]
    lo = hi = c
    while lo - 1 >= 0 and (a[:, lo - 1] == a[:, c]).all(): lo -= 1
    while hi + 1 < w and (a[:, hi + 1] == a[:, c]).all(): hi += 1
    if hi - lo >= 2 and add > 0:
        return np.concatenate([a[:, :c], np.repeat(a[:, c:c + 1], add, axis=1), a[:, c:]], axis=1)
    cap = cap or max(1, w // 8)
    mid = Image.fromarray(np.ascontiguousarray(a[:, cap:w - cap]), 'RGBA').resize((new_w - 2 * cap, h), Image.BICUBIC)
    return np.concatenate([a[:, :cap], np.asarray(mid), a[:, w - cap:]], axis=1)


def insert_cols(a, x, n):
    """x sütununun n kopyasını x'e ekler (düz sütun)."""
    return np.concatenate([a[:, :x], np.repeat(a[:, x:x + 1], n, axis=1), a[:, x:]], axis=1)


# ---------------------------------------------------------------------------------------------------------------------------
# Başlık damlaları (rmenu2.js:159–169; rtex.js:5, :27–29)
# ---------------------------------------------------------------------------------------------------------------------------

class Rng:
    """rtex.js:5 `rng(seed)` birebir: xorshift32, (seed · 2654435761) >>> 0 || 1."""
    def __init__(self, seed=1):
        self.s = (seed * 2654435761) & 0xFFFFFFFF or 1

    def __call__(self):
        s = self.s
        s = (s ^ (s << 13)) & 0xFFFFFFFF
        s = s ^ (s >> 17)
        s = (s ^ (s << 5)) & 0xFFFFFFFF
        self.s = s
        return s / 4294967296


WALL_W, WALL_H, CY = 4.6, 2.6, 1.83                    # rmenu2.js:22, :154 (WALL = { w: 4.6, h: 2.6, cy: CY })
PPM = 700                                              # rmenu2.js:154 (FAST değil)
WALL_X0, WALL_YTOP = -WALL_W / 2, CY + WALL_H / 2       # wx0, wyT
TITLES = {'TR': 'SON ŞALTER', 'EN': 'CORRIGIBLE'}       # rmenu2.js:18–19 TX.title
INK = (0x21, 0x1F, 0x1C)                               # '#211f1c'


def PX(mx): return (mx - WALL_X0) * PPM                # rtex.js:28 concrete(): (mx − x0) · ppm


def PY(my): return (WALL_YTOP - my) * PPM               # (yTop − my) · ppm


def title_alpha(text):
    """rmenu2.js:166–167: başlık 700 px/m'de; büyük harf yüksekliği 0,205 m ('SONALTER' ascent'inden), harf aralığı 0,035 em,
    ortalı, taban PY(2,44); üstüne blur(0,005 · PPM) · α 0,26 ikinci geçiş. Dönen: boya tuvalinin alfa kanalı (0–255, float)."""
    W, H = round(WALL_W * PPM), round(WALL_H * PPM)
    big = ImageFont.truetype(TITLE_FONT, 4000, layout_engine=ImageFont.Layout.RAQM)
    cap_r = -big.getbbox('SONALTER', anchor='ls')[1] / 4000.0
    fs = (0.205 * PPM) / cap_r
    font = ImageFont.truetype(TITLE_FONT, fs, layout_engine=ImageFont.Layout.RAQM)
    ls = fs * 0.035
    n = len(text)
    total = font.getlength(text) + n * ls                 # Chrome: harf aralığı her harften sonra (sonuncu dahil)
    x_start = PX(0) - total / 2
    base_y = PY(2.44)
    mask = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(mask)
    for i, ch in enumerate(text):
        if ch == ' ': continue
        xi = x_start + font.getlength(text[:i + 1]) - font.getlength(ch) + i * ls
        d.text((xi, base_y), ch, font=font, fill=255, anchor='ls')
    a1 = np.asarray(mask).astype(np.float64) / 255
    a2 = np.asarray(mask.filter(ImageFilter.GaussianBlur(0.005 * PPM))).astype(np.float64) / 255 * 0.26
    return (a1 + a2 * (1 - a1)) * 255, dict(fontSize=round(fs, 3), capRatio=round(cap_r, 5), letterSpacingPx=round(ls, 3))


def title_drips(text):
    """rmenu2.js:168–169: y 2,446 satırında alfa > 220 olan her 3. piksel; rng(13) ile 9 damla (L 8–58 mm, genişlik 2,2–4,4 mm).
    Dönen: (RGBA dizi: beyaz, alfa = damla örtüsü; tuval dikdörtgeni [x, y, w, h]; bilgi)."""
    alpha, info = title_alpha(text)
    y0 = round(PY(2.446)); x0 = round(PX(-1.3)); wpx = round(2.6 * PPM)
    row = np.round(alpha[y0, x0:x0 + wpx]).astype(int)
    xs = [x0 + i for i in range(0, wpx, 3) if row[i] > 220]
    r = Rng(13)
    S = 8                                                  # kenar yumuşatma için üst örnekleme
    W, H = round(WALL_W * PPM), round(WALL_H * PPM)
    band_y0, band_h = y0 - 4, 64
    big = Image.new('L', (W * S, band_h * S), 0)
    d = ImageDraw.Draw(big)
    drips = []
    for k in range(9):
        if not xs: break
        dx = xs[math.floor(r() * len(xs))]
        L = (0.008 + r() ** 2 * 0.05) * PPM
        wd = (0.0022 + r() * 0.0022) * PPM
        drips.append([dx, round(L, 3), round(wd, 3)])
        yb = y0 + L; R = wd * 0.42
        pts = [(dx - wd / 2, y0), (dx + wd / 2, y0), (dx + wd * 0.3, yb)]
        for j in range(33):                                # arc(dx, y0 + L, 0,42·wd, 0, π): sağdan alttan sola
            t = math.pi * j / 32
            pts.append((dx + R * math.cos(t), yb + R * math.sin(t)))
        pts.append((dx - wd * 0.3, yb))
        d.polygon([((x + 0.0) * S, (y - band_y0) * S) for x, y in pts], fill=255)
    cov = np.asarray(big.resize((W, band_h), Image.BOX)).astype(np.uint8)
    ys, xs_ = np.nonzero(cov)
    m = 2
    bx0, bx1 = xs_.min() - m, xs_.max() + 1 + m
    by0, by1 = ys.min() - m, ys.max() + 1 + m
    bw = -(-(bx1 - bx0) // 4) * 4; bh = -(-(by1 - by0) // 4) * 4   # 4'ün katı (BC7)
    crop = np.zeros((bh, bw, 4), np.uint8)
    crop[..., :3] = 255
    crop[:by1 - by0, :bx1 - bx0, 3] = cov[by0:by1, bx0:bx1]
    rect = [int(bx0), int(band_y0 + by0), int(bw), int(bh)]
    info.update(xsCount=len(xs), rowY=y0, drips=drips)
    return crop, rect, info


# ---------------------------------------------------------------------------------------------------------------------------
# Kurulum
# ---------------------------------------------------------------------------------------------------------------------------

def main():
    only_check = '--sina' in sys.argv
    os.chdir(ROOT)
    catalog = json.load(open(CATALOG, encoding='utf-8'))
    cat = {c['id']: c for c in catalog}
    glbs = {}
    for f in sorted(os.listdir(GLB_DIR)):
        if f.endswith('.glb'): glbs[f[:-4]] = Glb(os.path.join(GLB_DIR, f))
    errors = []
    log = []

    # 1) Eşleme
    matched = {}
    amb, none = [], []
    for g, glb in glbs.items():
        lst = []
        for m in glb.materials():
            cands = [c['id'] for c in catalog if not sig_match(m, c)]
            if len(cands) == 1: lst.append((m, cands[0]))
            elif not cands: none.append('%s#m%d' % (g, m['index']))
            else: amb.append('%s#m%d %s' % (g, m['index'], cands))
            if len(cands) != 1: lst.append((m, None))
        matched[g] = lst
    total = sum(len(v) for v in matched.values())
    ok = sum(1 for v in matched.values() for _, c in v if c)
    used = {c for v in matched.values() for _, c in v if c}
    log.append('eşleşme: %d/%d malzeme tek kimliğe; belirsiz %d, eşleşmeyen %d; kullanılan kimlik %d/%d' % (ok, total, len(amb), len(none), len(used), len(cat)))
    if ok != total or total != 187: errors.append('eşleşme 187/187 değil: %d/%d %s %s' % (ok, total, amb, none))
    if used != set(cat): errors.append('kullanılmayan kimlik: %s' % sorted(set(cat) - used))
    # katalog sağlaması (M0 + M1)
    cnt, tri = {}, {}
    for S in (M0, M1):
        for g in S:
            for m, cid in matched[g]:
                if not cid: continue
                cnt[cid] = cnt.get(cid, 0) + len(m['meshTris']); tri[cid] = tri.get(cid, 0) + sum(m['meshTris'])
    bad = [k for k in cat if cnt.get(k) != cat[k]['ag'] or tri.get(k) != cat[k]['ucgen']]
    log.append('katalog ağ/üçgen = M0 + M1: %d/%d kimlik' % (len(cat) - len(bad), len(cat)))
    if bad: errors.append('katalog ağ/üçgen tutmuyor: ' + ', '.join('%s (katalog %s/%s, GLB %s/%s)' % (k, cat[k]['ag'], cat[k]['ucgen'], cnt.get(k), tri.get(k)) for k in bad))
    # düğüm kapsamı
    for g, glb in glbs.items():
        cover = sorted(n for m, _ in matched[g] for n in m['nodes'])
        if cover != sorted(glb.mesh_nodes): errors.append('%s: ağlı düğümler girdilerle birebir değil' % g)

    # 2) Dokular ve Unity malzemeleri
    textures = {}          # dosya adı → kayıt
    tex_by_key = {}        # (piksel özeti, rol, metallicFactor) → dosya adı

    def add_texture(name, role, arr, w, h, wrap, source, raw_bytes=None, kind='kaynak'):
        if name in textures:
            t = textures[name]
            if t['hash'] != pixhash(arr): errors.append('aynı adla iki farklı doku: ' + name)
            if source not in t['sources']: t['sources'].append(source)
            return name
        textures[name] = dict(file=TEX_DIR + '/' + name, role=role, w=int(w), h=int(h), wrap=wrap, hash=pixhash(arr), kind=kind,
                              sources=[source], data=raw_bytes if raw_bytes is not None else png_bytes(arr))
        return name

    units = {}             # Unity malzemesi adı → değerler
    entries = {}
    src_images = {}        # (glb, görüntü) → dizi (türevler için)
    for g, glb in glbs.items():
        for img in glb.images: src_images[(g, img['i'])] = img
        out = []
        for m, cid in matched[g]:
            c = cat[cid]
            textured = bool(m['textures'])
            part = PART.get((g, m['index'])) if textured else None
            if textured and not part: errors.append('%s#m%d: dokulu ama parça adı yok' % (g, m['index'])); continue
            raw_name = 'e4m_%s_%s' % (cid, part if textured else SLUG[cid])
            hasMR = 'metallicRoughness' in m['textures']
            if hasMR and abs(m['roughness'] - 1) > 1e-6: errors.append('%s#m%d: roughnessFactor ≠ 1' % (g, m['index']))
            files = {}
            wrap = None; tiling = None
            hidden = part in HIDDEN_PARTS
            for role, (img, wr, scale) in m['textures'].items():
                if scale: tiling = [r6(scale[0]), r6(scale[1])]
                wrap = 'Repeat' if (wr == 'Repeat' or wrap == 'Repeat') else 'Clamp'
                if hidden or part in NOT_GENERATED: continue
                if role == 'baseColor' and part in TEXT_OVERRIDE: continue   # türev aşağıda
                name = tex_name(part, role)
                if role == 'metallicRoughness':
                    key = (img['hash'], role, m['metallic'])
                    if key not in tex_by_key:
                        tex_by_key[key] = add_texture(name, 'ms', bake_ms(img['arr'], m['metallic'], m['roughness']), img['w'], img['h'], wr,
                                                      '%s#image%d MR → MS (R = B·%g, A = 255 − G)' % (g, img['i'], m['metallic']), kind='pişirme')
                    files['ms'] = tex_by_key[key]
                else:
                    key = (img['hash'], role, None)
                    if key not in tex_by_key:
                        tex_by_key[key] = add_texture(name, ROLE[role], img['arr'], img['w'], img['h'], wr, '%s#image%d' % (g, img['i']), raw_bytes=img['bytes'])
                    else:
                        textures[tex_by_key[key]]['sources'].append('%s#image%d' % (g, img['i']))
                    files[ROLE[role]] = tex_by_key[key]
            if part in TEXT_OVERRIDE: files['taban'] = TEXT_OVERRIDE[part]
            metallic = None if (hasMR and m['metallic'] == 1) else r6(m['metallic'])
            smooth = None if hasMR else r6(1 - m['roughness'])
            em = None
            if m['emissiveHex']:
                ef = m['emissiveFactor']; em = [r6(ef[0]), r6(ef[1]), r6(ef[2]), r6(m['emissiveStrength'])]
            if 'emissive' in m['textures'] and 'isima' not in files: errors.append('%s#m%d: ışıma dokusu düştü' % (g, m['index']))
            tris_per_mesh = m['meshTris']
            plane = cid in PLANE_IDS and all(t == 2 for t in tris_per_mesh)
            cast = not (cid in NOCAST or plane)
            receive = cid not in NORECEIVE
            surface = 'Transparent' if m['alphaMode'] == 'BLEND' else 'Opaque'
            unity = None if hidden else ASSIGN.get(part, raw_name)
            vals = dict(catalogId=cid, catalogName=c['ad'], baseHex=m['baseHex'], alpha=r6(m['alpha']), metallic=metallic, smoothness=smooth,
                        envK=c['envK'], emissionLinear=em, textures={k: TEX_DIR + '/' + v for k, v in sorted(files.items())}, tiling=tiling,
                        wrap=wrap, surface=surface, receiveShadows=receive)
            entry = dict(materialIndex=m['index'], catalogId=cid, unity=unity, raw=raw_name, nodes=m['nodes'], baseHex=m['baseHex'],
                         alpha=r6(m['alpha']), metallic=metallic, smoothness=smooth, envK=c['envK'], emissionLinear=em,
                         textures=vals['textures'], tiling=tiling, wrap=wrap, surface=surface, castShadows=cast, receiveShadows=receive,
                         meshes=len(tris_per_mesh), tris=sum(tris_per_mesh))
            if hidden: entry['hidden'] = 'kart düzlemi gizli; ShiftCard e4m_MAT14_vardiya_karti ile çizer (E1_plan §3b)'
            if unity and unity != raw_name: entry['decision'] = {'e4m_MAT22_dolap_dil_levhasi_genis': 'K6', 'e4m_MAT19_dolap_olcer_dB_ibresiz': 'K11'}[unity]
            out.append(entry)
            if not hidden and part not in NOT_GENERATED and raw_name not in ASSIGN.values():
                u = units.get(raw_name)
                if u is None:
                    units[raw_name] = u = dict(name=raw_name, kind='glb', **vals, users=[])
                elif {k: u[k] for k in vals} != vals:
                    errors.append('%s: aynı adlı malzemenin değerleri farklı (%s#m%d)' % (raw_name, g, m['index']))
                u['users'].append('%s#m%d' % (g, m['index']))
        entries[g] = out

    # 3) Türev dokular (E1_plan §1b tablosu)
    def img(g, i): return src_images[(g, i)]['arr']

    def derived(name, role, arr, source, wrap='Clamp'):
        add_texture(name, role, arr, arr.shape[1], arr.shape[0], wrap, source, kind='türev')

    a = img('puantaj_saati', 4).copy()
    for x in (48, 168, 288): a[8:52, x:x + 84, :3] = (0xD8, 0xD0, 0xB8)     # rmenu2.js:205 pencereler; dikeyde simetrik
    derived('e4t_puantaj_tarih_yazisiz_taban.png', 'taban', a, 'puantaj_saati#image4, üç pencere #D8D0B8 (rmenu2.js:205)')

    a = img(G, 17)
    a = insert_cols(insert_cols(a, 432, 89), 80, 88)                       # vida bandı ile işaret çizgileri arası, iki yana düz sütun
    derived('e4t_dolap_dil_levhasi_genis_taban.png', 'taban', a, '%s#image17 (SES levhası, yazısız) 3 dilim: x 80 +88, x 432 +89 → 689 px (K6, 140 mm)' % G)

    st = np.stack([img(G, i) for i in (5, 8, 11, 14)]).astype(np.int32)
    lum = st[..., 0] * 2126 + st[..., 1] * 7152 + st[..., 2] * 722
    a = np.take_along_axis(st, lum.argmax(0)[None, ..., None].repeat(4, -1), 0)[0].astype(np.uint8)
    derived('e4t_dolap_olcer_dB_ibresiz_taban.png', 'taban', a, '%s#image5/8/11/14 piksel başına en açığı (K11: ibreler ayrı)' % G)

    derived('e4t_puantaj_plaka_EN_taban.png', 'taban', three_slice(img('puantaj_saati', 5), 526), 'puantaj_saati#image5 3 dilim → 526 px (TIME CLOCK, ×1,283)')
    derived('e4t_dolap_kapak_etiketi_EN_taban.png', 'taban', three_slice(img('ayarlar_dolabi', 6), 804), 'ayarlar_dolabi#image6 3 dilim → 804 px (SOUND · LANGUAGE, ×1,577)')
    derived('e4t_dolap_kanal_etiketi_EN_taban.png', 'taban', three_slice(img(G, 7), 321), '%s#image7 3 dilim → 321 px (AMBIENCE, ×1,07)' % G)

    # ÇIKIŞ DİKKAT kutusu (rmenu2.js:285–288): ön yüz 0,392 × 0,492 m, 2000 px/m; kutu P2(0,05; −0,1) merkezli 210 × 80 px
    # (105 × 40 mm). GLB görüntüsü dikeyde çevrik: satır = 984 − tuval y. Kırpılır, 3 dilimle 246 px'e (123 mm) uzar ve düz Unity
    # dörtgeni için dikeyde düzeltilir; normalde G de çevrilir ki bütün normal dokular aynı kuralla (Flip Green) içe aktarılsın.
    pw, ph = 0.42 - 0.028, 0.52 - 0.028
    sx, sy = (0.05 + pw / 2) * 2000, (ph / 2 + 0.1) * 2000                 # tuval: (492, 692)
    cx0, cy0 = round(sx - 105), round(984 - (sy + 40))                       # GLB görüntüsünde (387, 252)
    cm = [m for m, cid in matched['cikis_govde'] if m['index'] == 1][0]
    for role, src in (('taban', 'baseColor'), ('ms', 'metallicRoughness'), ('normal', 'normal')):
        im = cm['textures'][src][0]
        a = im['arr']
        if role == 'ms': a = bake_ms(a, cm['metallic'], cm['roughness'])
        a = three_slice(a[cy0:cy0 + 80, cx0:cx0 + 210], 246, cap=20)[::-1].copy()
        if role == 'normal': a[..., 1] = 255 - a[..., 1]
        derived('e4t_cikis_dikkat_EN_%s.png' % role, role, a,
                'cikis_govde#image%d kırpık (%d, %d, 210 × 80 px = 105 × 40 mm) 3 dilim → 246 px (123 mm), dikeyde düz%s' %
                (im['i'], cx0, cy0, '; G çevrik (Flip Green ile içe aktarılır)' if role == 'normal' else ''))

    derived('e4t_vardiya_karti_taban.png', 'taban', img('kart_rafi_V001', 3)[::-1].copy(), 'kart_rafi_V001#image3 (yazısız ızgara) dikeyde çevrik: düz Unity dörtgeni (K52)')

    drips = {}
    for lang, text in TITLES.items():
        arr, rect, info = title_drips(text)
        name = 'e4t_baslik_damla_%s.png' % lang
        derived(name, 'damla', arr, 'rmenu2.js:168–169 "%s": 9 damla, rng(13), #211F1C × alfa' % text)
        x, y, w, h = rect
        drips[lang] = dict(file=TEX_DIR + '/' + name, title=text, ppm=PPM, canvasRect=rect,
                           wallLeft=r6(x / PPM + WALL_X0), wallTop=r6(WALL_YTOP - y / PPM), sizeM=[r6(w / PPM), r6(h / PPM)],
                           wallCenter=[r6((x + w / 2) / PPM + WALL_X0), r6(WALL_YTOP - (y + h / 2) / PPM)], **info)

    # 4) Ek malzemeler (E1_plan §1c tablosu)
    def base(name_from): return {k: v for k, v in units[name_from].items() if k not in ('name', 'kind', 'users')}

    def ek(name, frm, **over):
        v = base(frm); v.update(over)
        if 'textures' in over: v['textures'] = {k: TEX_DIR + '/' + f for k, f in over['textures'].items()}
        units[name] = dict(name=name, kind='ek', **v, users=[])

    ek('e4m_MAT22_dolap_dil_levhasi_genis', 'e4m_MAT22_dolap_ses_levhasi', textures={'taban': 'e4t_dolap_dil_levhasi_genis_taban.png'})
    ek('e4m_MAT19_dolap_olcer_dB_ibresiz', 'e4m_MAT19_dolap_olcer_dB_GENEL', textures={'taban': 'e4t_dolap_olcer_dB_ibresiz_taban.png'})
    ek('e4m_MAT16_lamba_yesil_sonuk', 'e4m_MAT16_lamba_yesil', emissionLinear=None)
    ek('e4m_MAT34_kabin_lambasi_sonuk', 'e4m_MAT34_kabin_lambasi', emissionLinear=None)
    ek('e4m_MAT11_puantaj_plaka_EN', 'e4m_MAT11_puantaj_plaka', textures={'taban': 'e4t_puantaj_plaka_EN_taban.png'})
    ek('e4m_MAT22_dolap_kapak_etiketi_EN', 'e4m_MAT22_dolap_kapak_etiketi', textures={'taban': 'e4t_dolap_kapak_etiketi_EN_taban.png'})
    ek('e4m_MAT22_dolap_kanal_etiketi_EN', 'e4m_MAT22_dolap_kanal_etiketi', textures={'taban': 'e4t_dolap_kanal_etiketi_EN_taban.png'})
    ek('e4m_MAT03_cikis_dikkat_EN', 'e4m_MAT03_cikis_on', textures={'taban': 'e4t_cikis_dikkat_EN_taban.png', 'ms': 'e4t_cikis_dikkat_EN_ms.png',
                                                                  'normal': 'e4t_cikis_dikkat_EN_normal.png'})
    ek('e4m_MAT14_vardiya_karti', 'e4m_MAT14_dolap_ayar_karti', textures={'taban': 'e4t_vardiya_karti_taban.png'}, tiling=[1.0, 1.0])
    for lang in ('TR', 'EN'):
        units['e4m_baslik_damla_' + lang] = dict(name='e4m_baslik_damla_' + lang, kind='ek', catalogId=None, catalogName='başlık boyası damlası',
                                                 baseHex='#211F1C', alpha=1.0, metallic=0.0, smoothness=0.2, envK=0.12, emissionLinear=None,
                                                 textures={'taban': TEX_DIR + '/e4t_baslik_damla_%s.png' % lang}, tiling=None, wrap='Clamp',
                                                 surface='Transparent', receiveShadows=True, users=[])
    ek('e4m_dB_ibre', 'e4m_MAT07_siyah')
    for g, lst in entries.items():
        for e in lst:
            if not e['unity'] or e['unity'] not in units: continue
            u = units[e['unity']]
            e['textures'] = u['textures']                  # girdi, atanan malzemenin dokularını gösterir (K6, K11, K9)
            if u['kind'] == 'ek': u['users'].append('%s#m%d' % (g, e['materialIndex']))

    n_glb = sum(1 for u in units.values() if u['kind'] == 'glb'); n_ek = sum(1 for u in units.values() if u['kind'] == 'ek')
    log.append('Unity malzemesi: %d (GLB %d + ek %d)' % (len(units), n_glb, n_ek))
    if (n_glb, n_ek) != (69, 12): errors.append('malzeme sayısı 69 + 12 değil: %d + %d' % (n_glb, n_ek))
    for e in (e for lst in entries.values() for e in lst):
        if e['unity'] and e['unity'] not in units: errors.append('atanan malzeme üretilmiyor: ' + e['unity'])
    for u in units.values():
        for role, path in u['textures'].items():
            if os.path.basename(path) not in textures: errors.append('%s: doku yok: %s' % (u['name'], path))
    used_tex = {os.path.basename(p) for u in units.values() for p in u['textures'].values()}
    orphan = sorted(set(textures) - used_tex)
    if orphan: errors.append('kullanılmayan doku: %s' % orphan)
    kinds = {}
    for t in textures.values(): kinds[t['kind']] = kinds.get(t['kind'], 0) + 1
    roles = {}
    for t in textures.values(): roles[t['role']] = roles.get(t['role'], 0) + 1
    log.append('doku: %d (%s; rol %s)' % (len(textures), ', '.join('%s %d' % kv for kv in sorted(kinds.items())), ', '.join('%s %d' % kv for kv in sorted(roles.items()))))

    # 5) Yaz
    doc = dict(
        _note='Tools/ek4/menu_glb.py üretir; elle düzenleme. Rev6Ek4MenuGlb bu dosyadan doku ayarlarını, malzemeleri ve prefab varyantlarını kurar.',
        source='Docs/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4/glb/menu',
        usedGlbs=USED_GLBS,
        glbs={g: dict(materials=entries[g], hiddenNodes=HIDDEN_NODES.get(g, [])) for g in sorted(entries)},
        unityMaterials=[{k: v for k, v in units[n].items()} for n in sorted(units)],
        textures=[dict(file=t['file'], role=t['role'], w=t['w'], h=t['h'], wrap=t['wrap'],
                       compression='HighQuality' if t['w'] % 4 == 0 and t['h'] % 4 == 0 else 'Uncompressed', kind=t['kind'], sources=t['sources'])
                  for _, t in sorted(textures.items())],
        drips=drips)
    js_bytes = (json.dumps(doc, ensure_ascii=False, indent=1) + '\n').encode('utf-8')
    written = 0
    if not errors and not only_check:
        os.makedirs(TEX_DIR, exist_ok=True)
        for name, t in sorted(textures.items()):
            p = os.path.join(TEX_DIR, name)
            if not (os.path.exists(p) and open(p, 'rb').read() == t['data']):
                open(p, 'wb').write(t['data']); written += 1
        stale = sorted(f for f in os.listdir(TEX_DIR) if f.endswith('.png') and f not in textures)
        if stale: log.append('UYARI: Textures/ içinde listede olmayan dosya: %s' % stale)
        if not (os.path.exists(JSON_OUT) and open(JSON_OUT, 'rb').read() == js_bytes):
            open(JSON_OUT, 'wb').write(js_bytes); written += 1
        log.append('yazılan dosya: %d (değişmeyenlere dokunulmadı)' % written)
    for lang, d in drips.items():
        log.append('damla %s: %d damla, %d aday piksel, punto %.2f px, dörtgen %d×%d px, duvar merkezi (%.4f; %.4f) m' %
                   (lang, len(d['drips']), d['xsCount'], d['fontSize'], d['canvasRect'][2], d['canvasRect'][3], d['wallCenter'][0], d['wallCenter'][1]))
    print('\n'.join(log))
    if errors:
        print('KENDİNİ SINAMA BAŞARISIZ:\n  ' + '\n  '.join(errors))
        sys.exit(1)
    print('kendini sınama: tamam')


# ---------------------------------------------------------------------------------------------------------------------------
# İkinci küme: odadaki K9 dolabı (Ek 4 · E4 adım 2a; plan §3 2a, k9.md §2.1–2.2)
# ---------------------------------------------------------------------------------------------------------------------------
# Tools/ek4-python -I Tools/ek4/menu_glb.py --k9 [--sina]
#
# Okur (salt okunur): …/glb/oda/*.glb (3 dosya), …/glb/menu/*.glb, menünün menu_glb_malzeme.json'u, …/sahne/k9_malzemeler.json.
# Yazar (yalnız içerik değişince): Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/K9/k9_glb_malzeme.json ve Oda/K9/Textures/ altındaki tek
# yeni doku (MENÜYE DÖN levhası, k9_dolap_govde#image19). Menünün JSON'una, dokularına ve e4m_* malzemelerine yazmaz.
#
# Türev (plan 2d): DİL şeridinin dokusunda "DİL · LANGUAGE" pişmiş (menüde E1 K5 ile kaldı); K9 uzaklığında em 14,01 mm 15,35 px
# ediyor, plan 0,147 (≥ 16 px) istiyor: şerit yazısız türeve (MENÜYE DÖN şeridinin yazısız dokusu 3 dilimle 420 → 450 px) geçer,
# yazı TMP'dir (DeskLocText'siz, çevrilmez).
#
# Kural: K9 glTF malzemesi menü GLB'lerindeki bir malzemeyle birebir aynıysa (renk, alfa, metal, pürüz, ışıma, dokuların piksel özeti,
# sarma ve tekrar) menünün atadığı Unity malzemesinin değerleri `e4k9_` önekli oda kopyasına geçer; dokular menünün e4t_* dosyaları
# (salt okunur başvuru). Menüde eşi olmayanlar: MENÜYE DÖN levhası (yeni doku) ve kapak camı (K9 kataloğu MAT27, α 0,28). Duvar
# (k9_duvar_ve_boru düğüm 0) alınmaz (sağ duvar sahnede).
# Kendini sınama: düğüm sayıları 136 / 55 / 18; her K9 malzemesi tek karara bağlı; atanan her malzeme üretiliyor; dokular var.

K9_GLB_DIR = os.path.join(PKG, 'glb/oda')
K9_CATALOG = os.path.join(PKG, 'sahne/k9_malzemeler.json')
K9_DIR = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/K9'
K9_TEX_DIR = K9_DIR + '/Textures'
K9_JSON_OUT = K9_DIR + '/k9_glb_malzeme.json'
K9_GLBS = ['k9_dolap_govde', 'k9_dolap_kapak', 'k9_duvar_ve_boru']
K9_NODES = {'k9_dolap_govde': 136, 'k9_dolap_kapak': 55, 'k9_duvar_ve_boru': 18}
K9_COUNTERPART = {'k9_dolap_govde': 'ayarlar_dolabi_govde', 'k9_dolap_kapak': 'ayarlar_dolabi_kapak', 'k9_duvar_ve_boru': 'boru_kablo'}
# Kopyalarla çizilen ya da alınmayan düğümler (renderer kapalı): sürgü kolları (sap, başlık, çizgiler), SES/DİL düğmelerinin kolu ve
# beyaz çizgisi (E1 kalıbı), MENÜYE DÖN'ün tabanı, mantarı, kapak camı ve yanları (ShiftSwitch'in parçaları; plan 2c), kapağın mandalı
# (SettingsCabinet.latch, 23–26: topuz, yuva, dil, kam; kapak açılmadan 90° döner), duvar.
K9_HIDDEN = {'k9_dolap_govde': list(range(32, 37)) + list(range(51, 56)) + list(range(70, 75)) + list(range(89, 94)) +
                               [101, 102, 108, 109, 111, 113, 114, 115, 116],
             'k9_dolap_kapak': [23, 24, 25, 26], 'k9_duvar_ve_boru': [0]}
K9_NOT_TAKEN = {('k9_duvar_ve_boru', 0): 'duvar alınmaz (sağ duvar sahnede; k9.md §7.1)'}
# Kapak levhası K9'da nikel + TMP (K9-S5; EN'de LocVariant ölçeği): e4m_MAT22_dolap_kapak_etiketi_EN'in oda kopyası gerekmez.
K9_EK = ['e4m_MAT16_lamba_yesil_sonuk', 'e4m_MAT34_kabin_lambasi_sonuk', 'e4m_dB_ibre', 'e4m_MAT22_dolap_kanal_etiketi_EN']


def k9_name(menu_name): return 'e4k9_' + menu_name[len('e4m_'):]


def k9_sig(m):
    t = tuple(sorted((role, img['hash'], wr, tuple(sc) if sc else None) for role, (img, wr, sc) in m['textures'].items()))
    return (m['baseHex'], round(m['alpha'], 4), round(m['metallic'], 4), round(m['roughness'], 4), m['alphaMode'], m['emissiveHex'],
            round(m['emissiveStrength'], 3) if m['emissiveHex'] else None, t)


def main_k9():
    only_check = '--sina' in sys.argv
    os.chdir(ROOT)
    errors, log = [], []
    menu_json = json.load(open(JSON_OUT, encoding='utf-8'))
    munits = {u['name']: u for u in menu_json['unityMaterials']}
    mentries = {(g, e['materialIndex']): e for g, v in menu_json['glbs'].items() for e in v['materials']}
    kcat = json.load(open(K9_CATALOG, encoding='utf-8'))
    menu = {f[:-4]: Glb(os.path.join(GLB_DIR, f)) for f in sorted(os.listdir(GLB_DIR)) if f.endswith('.glb')}
    index = {}
    for g in sorted(menu):
        for m in menu[g].materials(): index.setdefault(k9_sig(m), []).append((g, m['index']))
    k9 = {g: Glb(os.path.join(K9_GLB_DIR, g + '.glb')) for g in K9_GLBS}
    for g, n in K9_NODES.items():
        got = len(k9[g].js['nodes'])
        log.append('%s: %d düğüm, %d ağ, %d malzeme, %d görüntü' % (g, got, len(k9[g].js.get('meshes', [])), len(k9[g].js.get('materials', [])), len(k9[g].images)))
        if got != n: errors.append('%s: %d düğüm (beklenen %d)' % (g, got, n))

    units, entries, textures = {}, {}, {}

    def unit_from(menu_name, kind, user):
        name = k9_name(menu_name)
        u = units.get(name)
        if u is None:
            src = munits.get(menu_name)
            if src is None: errors.append('menüde yok: ' + menu_name); return name
            units[name] = u = dict({k: v for k, v in src.items() if k not in ('name', 'kind', 'users')}, name=name, kind=kind, menuSource=menu_name, users=[])
        if user: u['users'].append(user)
        return name

    new_count = 0
    for g in K9_GLBS:
        glb = k9[g]
        out = []
        for m in glb.materials():
            kc = [c['id'] for c in kcat if not sig_match(m, c)]
            hits = index.get(k9_sig(m), [])
            cp = K9_COUNTERPART[g]
            pick = ([h for h in hits if h == (cp, m['index'])] or [h for h in hits if h[0] == cp] or [h for h in hits if h[0] in USED_GLBS])
            tris = m['meshTris']
            entry = dict(materialIndex=m['index'], k9CatalogId=kc[0] if len(kc) == 1 else None, nodes=m['nodes'], baseHex=m['baseHex'],
                         alpha=r6(m['alpha']), meshes=len(tris), tris=sum(tris))
            nt = K9_NOT_TAKEN.get((g, m['index']))
            if nt:
                entry.update(unity=None, castShadows=False, receiveShadows=True, hidden=nt, decision='alınmaz')
            elif pick and g == 'k9_dolap_govde' and m['nodes'] == [121] and mentries[pick[0]]['unity'] == 'e4m_MAT22_dolap_etiket_DIL':
                # DİL şeridi: yazısız türev (yukarıdaki not)
                me = mentries[pick[0]]
                blank = [x for x in glb.materials() if x['nodes'] == [123]][0]['textures']['baseColor'][0]
                img = m['textures']['baseColor'][0]
                arr = three_slice(blank['arr'], img['w'])
                tname = 'e4k9t_dolap_etiket_DIL_yazisiz_taban.png'
                textures[tname] = dict(file=K9_TEX_DIR + '/' + tname, role='taban', w=arr.shape[1], h=arr.shape[0], wrap='Clamp', hash=pixhash(arr),
                                       kind='türev', sources=['%s#image%d (MENÜYE DÖN şeridi, yazısız) 3 dilim → %d px (DİL · LANGUAGE TMP, plan 2d)' %
                                                              (g, blank['i'], img['w'])], data=png_bytes(arr))
                base = {k: v for k, v in munits[me['unity']].items() if k not in ('name', 'kind', 'users')}
                base.update(textures={'taban': K9_TEX_DIR + '/' + tname})
                name = 'e4k9_MAT22_dolap_etiket_DIL_yazisiz'
                units[name] = dict(base, name=name, kind='glb', menuSource=me['unity'], users=['%s#m%d' % (g, m['index'])])
                entry.update(unity=name, menuMatch='%s#m%d' % pick[0], catalogId=me['catalogId'], castShadows=me['castShadows'],
                             receiveShadows=me['receiveShadows'], textures=units[name]['textures'], surface='Opaque',
                             decision='yazısız türev (DİL · LANGUAGE TMP)')
                new_count += 1
            elif pick:
                me = mentries[pick[0]]
                if not me['unity']: errors.append('%s#m%d: menüdeki eşi gizli (%s#m%d)' % (g, m['index'], *pick[0])); continue
                name = unit_from(me['unity'], munits[me['unity']]['kind'], '%s#m%d' % (g, m['index']))
                entry.update(unity=name, menuMatch='%s#m%d' % pick[0], catalogId=me['catalogId'], castShadows=me['castShadows'],
                             receiveShadows=me['receiveShadows'], textures=units[name]['textures'], surface=units[name]['surface'])
            elif g == 'k9_dolap_govde' and m['textures'].get('baseColor') and m['nodes'] == [110]:
                # MENÜYE DÖN levhası: SES levhasının değerleri, kendi dokusu (image 19; menüyle paylaşılmayan tek doku)
                img, wr, scale = m['textures']['baseColor']
                tname = 'e4k9t_dolap_menuye_don_levhasi_taban.png'
                textures[tname] = dict(file=K9_TEX_DIR + '/' + tname, role='taban', w=img['w'], h=img['h'], wrap=wr, hash=img['hash'], kind='kaynak',
                                       sources=['%s#image%d' % (g, img['i'])], data=img['bytes'])
                base = {k: v for k, v in munits['e4m_MAT22_dolap_ses_levhasi'].items() if k not in ('name', 'kind', 'users')}
                if (base['baseHex'], base['metallic'], base['smoothness']) != (m['baseHex'], r6(m['metallic']), r6(1 - m['roughness'])):
                    errors.append('MENÜYE DÖN levhası SES levhasının değerlerinden farklı')
                name = 'e4k9_MAT22_dolap_menuye_don_levhasi'
                base.update(textures={'taban': K9_TEX_DIR + '/' + tname}, wrap='Clamp' if wr != 'Repeat' else 'Repeat')
                units[name] = dict(base, name=name, kind='glb', menuSource=None, users=['%s#m%d' % (g, m['index'])])
                ses = mentries[('ayarlar_dolabi_govde', 44)]
                entry.update(unity=name, catalogId=base['catalogId'], castShadows=ses['castShadows'], receiveShadows=ses['receiveShadows'],
                             textures=units[name]['textures'], surface='Opaque', decision='yeni doku (image %d)' % img['i'])
                new_count += 1
            elif m['alphaMode'] == 'BLEND' and len(kc) == 1 and kc[0] == 'MAT27':
                # Kapak camı: K9 kataloğu MAT27 (α 0,28; tema cabinet.controls.menuButton.coverAlpha ile aynı); gölge atmaz (NOCAST: camlar)
                c = [x for x in kcat if x['id'] == 'MAT27'][0]
                name = 'e4k9_MAT27_kapak_cami'
                u = units.get(name)
                if u is None:
                    units[name] = u = dict(name=name, kind='glb', catalogId=None, k9CatalogId='MAT27', catalogName=c['ad'], baseHex=m['baseHex'],
                                           alpha=r6(m['alpha']), metallic=r6(m['metallic']), smoothness=r6(1 - m['roughness']), envK=c['envK'],
                                           emissionLinear=None, textures={}, tiling=None, wrap=None, surface='Transparent', receiveShadows=True,
                                           menuSource=None, users=[])
                    new_count += 1
                u['users'].append('%s#m%d' % (g, m['index']))
                entry.update(unity=name, catalogId=None, castShadows=False, receiveShadows=True, textures={}, surface='Transparent',
                             decision='kapak camı (K9 MAT27)')
            else:
                errors.append('%s#m%d: menüde eşi yok ve kural yok' % (g, m['index']))
                continue
            out.append(entry)
        cover = sorted(n for e in out for n in e['nodes'])
        if cover != sorted(glb.mesh_nodes): errors.append('%s: ağlı düğümler girdilerle birebir değil' % g)
        entries[g] = out
    for menu_name in K9_EK:
        unit_from(menu_name, 'ek', None)
    for e in (e for lst in entries.values() for e in lst):
        if e['unity'] and e['unity'] not in units: errors.append('atanan malzeme üretilmiyor: ' + e['unity'])
    for u in units.values():
        for role, path in u['textures'].items():
            if path.startswith(TEX_DIR + '/'):
                if not os.path.exists(path): errors.append('%s: menü dokusu yok: %s' % (u['name'], path))
            elif os.path.basename(path) not in textures: errors.append('%s: doku yok: %s' % (u['name'], path))
    n_glb = sum(1 for u in units.values() if u['kind'] == 'glb'); n_ek = sum(1 for u in units.values() if u['kind'] == 'ek')
    shared = sorted({p for u in units.values() for p in u['textures'].values() if p.startswith(TEX_DIR + '/')})
    log.append('Unity malzemesi: %d (GLB %d + ek %d; yeni %d); paylaşılan menü dokusu %d (salt okunur); yeni doku %d' %
               (len(units), n_glb, n_ek, new_count, len(shared), len(textures)))
    if any(not u['name'].startswith('e4k9_') for u in units.values()): errors.append('e4k9_ öneki dışında malzeme')

    doc = dict(
        _note='Tools/ek4/menu_glb.py --k9 üretir; elle düzenleme. Rev6Ek4MenuGlb (K9 kümesi) bu dosyadan doku ayarını, e4k9_* malzemelerini '
              've Prefabs/Rev6Ek4/Oda varyantlarını kurar. Menü dokuları (Menu/Textures/e4t_*) salt okunur başvurudur.',
        source='Docs/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4/glb/oda',
        usedGlbs=K9_GLBS,
        glbs={g: dict(materials=entries[g], hiddenNodes=K9_HIDDEN[g]) for g in K9_GLBS},
        unityMaterials=[units[n] for n in sorted(units)],
        textures=[dict(file=t['file'], role=t['role'], w=t['w'], h=t['h'], wrap=t['wrap'],
                       compression='HighQuality' if t['w'] % 4 == 0 and t['h'] % 4 == 0 else 'Uncompressed', kind=t['kind'], sources=t['sources'])
                  for _, t in sorted(textures.items())],
        sharedTextures=shared)
    js_bytes = (json.dumps(doc, ensure_ascii=False, indent=1) + '\n').encode('utf-8')
    out_dir = os.environ.get('EK4_K9_OUT')            # sınama için başka klasöre yazdırma (proje dışı)
    tex_dir = os.path.join(out_dir, 'Textures') if out_dir else K9_TEX_DIR
    json_out = os.path.join(out_dir, os.path.basename(K9_JSON_OUT)) if out_dir else K9_JSON_OUT
    written = 0
    if not errors and not only_check:
        os.makedirs(tex_dir, exist_ok=True)
        for name, t in sorted(textures.items()):
            p = os.path.join(tex_dir, name)
            if not (os.path.exists(p) and open(p, 'rb').read() == t['data']):
                open(p, 'wb').write(t['data']); written += 1
        if not (os.path.exists(json_out) and open(json_out, 'rb').read() == js_bytes):
            open(json_out, 'wb').write(js_bytes); written += 1
        log.append('yazılan dosya: %d (%s)' % (written, json_out))
    print('\n'.join(log))
    if errors:
        print('KENDİNİ SINAMA BAŞARISIZ:\n  ' + '\n  '.join(errors))
        sys.exit(1)
    print('kendini sınama: tamam')


if __name__ == '__main__':
    if '--k9' in sys.argv: main_k9()
    else: main()
