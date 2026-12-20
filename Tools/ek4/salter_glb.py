#!/usr/bin/env python3
"""
Rev6 · Ek 4 · E4 · Adım 4a · Son şalterin (Ek 3 modeli) GLB malzeme ve doku üreticisi (E4_plan §5 4a, salter_kls.md §2).

Çalıştırma (proje kökünden):
  Tools/ek4-python -I Tools/ek4/salter_glb.py            # GLB'leri kopyala, dokuları ve JSON'u üret, kendini sına
  Tools/ek4-python -I Tools/ek4/salter_glb.py --sina     # yalnız kendini sına, dosya yazma

Okur (salt okunur): Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity/modeller/salter/son_salter{,_tabela,_bant,_bant_dusmus,_muhur,
_muhur_kesik}.glb ve kaynak/three/salter.js'in sabitleri (aşağıda koda gömülü, satır referansıyla).

Yazar (yalnız içerik değişince; bayt karşılaştırması):
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Salter/Glb/*.glb (+ .meta yoksa K9 GLB'lerinin glTFast ayarlarıyla yeni GUID)
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Salter/Textures/e4st_*.{jpg,png}
  - Assets/Corrigible/Desk/Art/Rev6/Ek4/Salter/salter_glb_malzeme.json (Rev6Ek4MenuGlb.SalterSet biçimi; menü JSON'unun alanları +
    isteğe bağlı nodeNames, nodeMaterials, bumpScale, cull, wrapV)

Kararlar:
  - envK salter.js'ten: varsayılan M() 0,55 (:13), boxT 0,2, red/redF 0,22 (:41–43), lamba camı 0,9 (:68). Handoff'taki 0,28/0,85
    PROMPT §2.5'in genel rk9 örnekleriydi; GLB'nin kaynağı salter.js (VARSAYIM, adim_4.md).
  - Dokuya basılı yazılar (HAT, GERİ ALINMAZ, KİLİTLİ) yazısız türeve geçer, yazı TMP + DeskLocText (plan 4c); I ve O dokuda kalır.
    HAT ve GERİ ALINMAZ: yazı pikselleri (satır ortancasından koyu, 3 px genişletilmiş; vidalar dışarıda) ağırlıklı bulanıklıkla
    doldurulur. KİLİTLİ etiketi: çerçevenin içi zemin rengiyle (#121110, salter.js:53) doldurulur.
  - Kanalın EXT_materials_bump yükseklik dokusu (salter.js:59 conduit) normal haritaya çevrilir (glTFast EXT_materials_bump'ı
    okumaz): G, öbür normal dokularıyla aynı kuralla (Flip Green ile içe aktarılır) çevrik yazılır.
  - Lamba camının üç hâli (salter.js:62 LAMBA): sönük GLB'den (MAT4), amber ve kırmızı ek malzeme; LastSwitchLook değiştirir.
  - Malzeme normal ölçeği (normalTexture.scale 0,5) bumpScale'e; çift yüzlü (bant_dusmus şeridi) cull Off.
"""
import sys, os, io, json, struct, hashlib, uuid
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
SRC = os.path.join(BASE, 'Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity/modeller/salter')
OUT = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Salter'
GLB_OUT = OUT + '/Glb'
TEX_DIR = OUT + '/Textures'
JSON_OUT = OUT + '/salter_glb_malzeme.json'
K9_META = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/K9/Glb/k9_dolap_kapak.glb.meta'
GLBS = ['son_salter', 'son_salter_tabela', 'son_salter_bant', 'son_salter_bant_dusmus', 'son_salter_muhur', 'son_salter_muhur_kesik']
NODES = {'son_salter': 53, 'son_salter_tabela': 3, 'son_salter_bant': 13, 'son_salter_bant_dusmus': 7, 'son_salter_muhur': 7,
         'son_salter_muhur_kesik': 7}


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
    return data, js, bin_


def lin2srgb(c):
    c = max(0.0, min(1.0, c))
    return 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def srgb2lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hexs(rgb):
    return '#' + ''.join('%02X' % round(lin2srgb(x) * 255) for x in rgb[:3])


def hex_lin(h):
    h = h.lstrip('#')
    return [srgb2lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)]


def r6(x):
    return None if x is None else round(float(x), 6)


def pixhash(a):
    return hashlib.md5(np.ascontiguousarray(a).tobytes()).hexdigest()[:12]


def png_bytes(a):
    bio = io.BytesIO()
    Image.fromarray(np.ascontiguousarray(a.astype(np.uint8)), 'RGBA').save(bio, format='PNG', compress_level=9)
    return bio.getvalue()


def bake_ms(mr, metallic_factor, roughness_factor):
    """MR → MS (URP Metallic Alpha): R = B · metallicFactor, G = B = 0, A = 255 − G · roughnessFactor (menu_glb.py ile aynı)."""
    out = np.zeros_like(mr)
    out[..., 0] = np.round(mr[..., 2].astype(np.float64) * metallic_factor).astype(np.uint8)
    out[..., 3] = (255 - np.round(mr[..., 1].astype(np.float64) * roughness_factor)).astype(np.uint8)
    return out


class Glb:
    def __init__(self, name):
        self.name = name
        self.raw, self.js, self.bin = read_glb(os.path.join(SRC, name + '.glb'))
        js = self.js
        self.images = []
        for i, im in enumerate(js.get('images', [])):
            bv = js['bufferViews'][im['bufferView']]
            o = bv.get('byteOffset', 0)
            b = self.bin[o:o + bv['byteLength']]
            a = np.asarray(Image.open(io.BytesIO(b)).convert('RGBA'))
            ext = 'png' if b[:8] == b'\x89PNG\r\n\x1a\n' else 'jpg'
            self.images.append(dict(i=i, bytes=b, arr=a, w=a.shape[1], h=a.shape[0], ext=ext, hash=pixhash(a)))

    def tex(self, ti):
        tx = self.js['textures'][ti['index']]
        smp = self.js['samplers'][tx['sampler']] if 'sampler' in tx else {}
        wrapS = 'Repeat' if smp.get('wrapS', 10497) == 10497 else 'Clamp'
        wrapT = 'Repeat' if smp.get('wrapT', 10497) == 10497 else 'Clamp'
        scale = (ti.get('extensions') or {}).get('KHR_texture_transform', {}).get('scale')
        return self.images[tx['source']], wrapS, wrapT, scale

    def node_prims(self):
        """Ağlı düğüm → primitif malzeme indisleri (glTFast aynı köşe düzenindeki primitifleri tek ağın alt ağları yapar)."""
        out = {}
        for ni, n in enumerate(self.js['nodes']):
            if 'mesh' in n:
                out[ni] = [p.get('material', -1) for p in self.js['meshes'][n['mesh']]['primitives']]
        return out


# ---------------------------------------------------------------------------------------------------------------------------
# GLB malzemesi → Unity malzemesi (salter.js:34–60 MAT(); adlar e4_salter_*)
# ---------------------------------------------------------------------------------------------------------------------------
# (glb, malzeme) → (ad, envK, parça adı (doku öneki) ya da None)
MAP = {
    ('son_salter', 0): ('arka_plaka', 0.55, 'arka_plaka'),
    ('son_salter', 1): ('celik', 0.55, None),
    ('son_salter', 2): ('koyu', 0.55, None),
    ('son_salter', 3): ('krom', 0.55, None),
    ('son_salter', 4): ('lamba_sonuk', 0.9, None),
    ('son_salter', 5): ('hat_etiketi', 0.55, 'hat_etiketi'),
    ('son_salter', 6): ('kutu', 0.55, 'kutu'),
    ('son_salter', 7): ('kutu_ust', 0.2, 'kutu_ust'),
    ('son_salter', 8): ('kutu_on', 0.55, 'kutu_on'),
    ('son_salter', 9): ('kol_yuvasi', 0.55, None),
    ('son_salter', 10): ('etiket_I', 0.55, 'etiket_I'),
    ('son_salter', 11): ('etiket_O', 0.55, 'etiket_O'),
    ('son_salter', 12): ('kanal', 0.55, 'kanal'),
    ('son_salter', 13): ('kapak', 0.22, 'kapak'),
    ('son_salter', 14): ('kapak_on', 0.22, 'kapak_on'),
    ('son_salter', 15): ('kapak_ic', 0.55, None),
    ('son_salter', 16): ('bakalit', 0.55, None),
    ('son_salter', 17): ('kaucuk', 0.55, None),
    ('son_salter', 18): ('geri_alinmaz', 0.55, 'geri_alinmaz'),
    ('son_salter_tabela', 0): ('tabela', 0.55, 'tabela'),
    ('son_salter_bant', 7): ('koyu', 0.55, None),
    ('son_salter_bant', 8): ('etiket_kilitli', 0.55, 'etiket_kilitli'),
    ('son_salter_bant', 9): ('krom', 0.55, None),
    ('son_salter_bant_dusmus', 1): ('serit_dusmus', 0.55, 'serit_dusmus'),
    ('son_salter_bant_dusmus', 2): ('koyu', 0.55, None),
    ('son_salter_bant_dusmus', 3): ('etiket_kilitli', 0.55, 'etiket_kilitli'),
    ('son_salter_muhur', 0): ('tel', 0.55, None),
    ('son_salter_muhur', 1): ('kursun', 0.55, None),
    ('son_salter_muhur', 2): ('muhur_07', 0.55, 'muhur_07'),
    ('son_salter_muhur_kesik', 0): ('tel', 0.55, None),
    ('son_salter_muhur_kesik', 1): ('kursun', 0.55, None),
    ('son_salter_muhur_kesik', 2): ('muhur_07', 0.55, 'muhur_07'),
}
# Bandın sarı-siyah kayışları (salter.js:20 hazardMat): tek doku, KHR_texture_transform ölçeği parça boyuna göre; aynı ölçekler tek malzeme
HAZARD = {('son_salter_bant', i) for i in range(7)} | {('son_salter_bant_dusmus', 0)}
TEXT_FREE = {'hat_etiketi': 'HAT', 'geri_alinmaz': 'GERİ ALINMAZ', 'etiket_kilitli': 'KİLİTLİ'}
ROLE = {'baseColor': 'taban', 'metallicRoughness': 'ms', 'normal': 'normal'}
# Lamba camı (salter.js:62 LAMBA; :68 envMapIntensity 0,9, metalness 0)
FLAT = {'tabela_ayrac': ('#2A2620', 0.35, 'Transparent'), 'asma_kilit': ('#4A4438', 1.0, 'Opaque'), 'ana_hat_etiketi': ('#E6DCC0', 1.0, 'Opaque')}
LAMP = {'lamba_amber': ('#FFC46A', '#FF9A1F', 3.2, 0.2), 'lamba_kirmizi': ('#FF5A40', '#FF2A14', 3.6, 0.2)}


def text_free_inpaint(a, x0, x1, thr=22, grow=3, radius=9):
    """Yazı piksellerini (satır ortancasından koyu) x0…x1 aralığında ağırlıklı Gauss bulanıklığıyla doldurur."""
    rgb = a[..., :3].astype(np.float64)
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722])
    med = np.median(lum, axis=1, keepdims=True)
    mask = (med - lum) > thr
    mask[:, :x0] = False
    mask[:, x1:] = False
    m = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(2 * grow + 1))
    mask = np.asarray(m) > 0
    mask[:, :x0] = False
    mask[:, x1:] = False
    keep = (~mask).astype(np.float64)

    x = np.arange(-3 * radius, 3 * radius + 1)
    kern = np.exp(-0.5 * (x / radius) ** 2); kern /= kern.sum()

    def blur(ch):
        p = np.pad(ch, ((3 * radius, 3 * radius), (3 * radius, 3 * radius)), mode='edge')
        p = np.apply_along_axis(lambda r: np.convolve(r, kern, mode='valid'), 1, p)
        return np.apply_along_axis(lambda c: np.convolve(c, kern, mode='valid'), 0, p)

    out = rgb.copy()
    wk = blur(keep)
    for c in range(3):
        v = blur(rgb[..., c] * keep) / np.maximum(wk, 1e-6)
        out[..., c] = np.where(mask, v, rgb[..., c])
    res = a.copy()
    res[..., :3] = np.clip(np.round(out), 0, 255).astype(np.uint8)
    return res, int(mask.sum())


def text_free_tag(a):
    """KİLİTLİ etiketi (salter.js:53): zemin #121110, çerçeve #E0B021 bw 7 bi 12. Çerçevenin içi (16 px içeri) zemin rengiyle."""
    res = a.copy()
    h, w = a.shape[:2]
    res[17:h - 17, 17:w - 17, :3] = (0x12, 0x11, 0x10)
    return res, int((h - 34) * (w - 34))


def conduit_normal(bump):
    """EXT_materials_bump yüksekliği → teğet uzayı normal (G çevrik: Flip Green ile içe aktarılır)."""
    h = bump[..., 0].astype(np.float64) / 255.0
    hp = np.pad(h, ((1, 1), (1, 1)), mode='wrap')
    hs = (hp[:-2, 1:-1] + 2 * hp[1:-1, 1:-1] + hp[2:, 1:-1]) / 4          # dikeyde 1 px yumuşatma
    hs = np.pad(hs, ((1, 1), (1, 1)), mode='wrap')
    k = 5.0
    dx = (hs[1:-1, 2:] - hs[1:-1, :-2]) / 2 * k
    dr = (hs[2:, 1:-1] - hs[:-2, 1:-1]) / 2 * k                             # satır yönü (görüntüde aşağı)
    nx, ny_unity, nz = -dx, dr, np.ones_like(dx)                           # Unity +V = görüntüde yukarı → −∂h/∂v = +∂h/∂satır
    n = np.stack([nx, ny_unity, nz], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    out = np.zeros(bump.shape[:2] + (4,), np.uint8)
    out[..., 0] = np.round((n[..., 0] * 0.5 + 0.5) * 255)
    out[..., 1] = np.round((-n[..., 1] * 0.5 + 0.5) * 255)                  # Flip Green içe aktarmada geri çevrilir
    out[..., 2] = np.round((n[..., 2] * 0.5 + 0.5) * 255)
    out[..., 3] = 255
    return out


def main():
    only_check = '--sina' in sys.argv
    os.chdir(ROOT)
    errors, log = [], []
    glbs = {g: Glb(g) for g in GLBS}
    for g, glb in glbs.items():
        n = len(glb.js['nodes'])
        log.append('%s: %d düğüm, %d ağ, %d malzeme, %d görüntü, %d bayt' % (g, n, len(glb.js['meshes']), len(glb.js.get('materials', [])),
                                                                         len(glb.images), len(glb.raw)))
        if n != NODES[g]: errors.append('%s: %d düğüm (beklenen %d)' % (g, n, NODES[g]))

    textures = {}

    def add_tex(name, role, arr, wrap, source, raw=None, kind='kaynak', wrapV=None):
        if name in textures:
            if textures[name]['hash'] != pixhash(arr): errors.append('aynı adla iki farklı doku: ' + name)
            if source not in textures[name]['sources']: textures[name]['sources'].append(source)
            return TEX_DIR + '/' + name
        textures[name] = dict(file=TEX_DIR + '/' + name, role=role, w=int(arr.shape[1]), h=int(arr.shape[0]), wrap=wrap, wrapV=wrapV,
                              hash=pixhash(arr), kind=kind, sources=[source], data=raw if raw is not None else png_bytes(arr))
        return TEX_DIR + '/' + name

    units, entries, node_names, node_mats = {}, {}, {}, {}
    derived_note = {}
    for g, glb in glbs.items():
        out = []
        mat_name = {}
        prims = glb.node_prims()
        mat_nodes = {}
        for ni, ml in prims.items():
            for mi in ml: mat_nodes.setdefault(mi, [])
            for mi in ml:
                if ni not in mat_nodes[mi]: mat_nodes[mi].append(ni)
        for mi, m in enumerate(glb.js.get('materials', [])):
            pbr = m.get('pbrMetallicRoughness', {})
            bcf = pbr.get('baseColorFactor', [1, 1, 1, 1])
            metal, rough = pbr.get('metallicFactor', 1.0), pbr.get('roughnessFactor', 1.0)
            key = (g, mi)
            tex_files, tiling, wrap, wrapV = {}, None, None, None
            bump_scale = None
            cull = 'Off' if m.get('doubleSided') else None
            if key in HAZARD:
                img, wS, wT, scale = glb.tex(pbr['baseColorTexture'])
                tiling = [r6(scale[0]), r6(scale[1])] if scale else None
                name = 'serit_%03d' % round((scale[0] if scale else 1) * 100)
                envK, part = 0.55, 'serit'
                tex_files['taban'] = add_tex('e4st_serit_taban.' + img['ext'], 'taban', img['arr'], wS, '%s#image%d' % (g, img['i']),
                                             raw=img['bytes'], wrapV=wT)
                wrap, wrapV = wS, wT
            else:
                if key not in MAP: errors.append('%s#m%d: eşleme yok' % key); continue
                name, envK, part = MAP[key]
                for role, ti in (('baseColor', pbr.get('baseColorTexture')), ('metallicRoughness', pbr.get('metallicRoughnessTexture')),
                                 ('normal', m.get('normalTexture'))):
                    if ti is None: continue
                    img, wS, wT, scale = glb.tex(ti)
                    if scale: tiling = [r6(scale[0]), r6(scale[1])]
                    wrap = wS if wrap is None else wrap
                    wrapV = wT if wrapV is None else wrapV
                    src = '%s#image%d' % (g, img['i'])
                    if role == 'metallicRoughness':
                        tex_files['ms'] = add_tex('e4st_%s_ms.png' % part, 'ms', bake_ms(img['arr'], metal, rough), wS,
                                                  src + ' MR → MS (R = B·%g, A = 255 − G·%g)' % (metal, rough), kind='pişirme', wrapV=wT)
                    elif role == 'normal':
                        tex_files['normal'] = add_tex('e4st_%s_normal.%s' % (part, img['ext']), 'normal', img['arr'], wS, src,
                                                      raw=img['bytes'], wrapV=wT)
                        if abs(ti.get('scale', 1.0) - 1.0) > 1e-6: bump_scale = r6(ti.get('scale', 1.0))
                    elif part in TEXT_FREE:
                        a = img['arr']
                        if part == 'etiket_kilitli':
                            arr, n = text_free_tag(a)
                        elif part == 'geri_alinmaz':
                            # salter.js:31 vidalar tuvalde (1024 × 176) x = h·0,32 ve w − h·0,32, yarıçap h·0,13; GLB görüntüsü
                            # yatayda 512'ye inmiş: vida + 0,03h pay görüntü genişliğiyle ölçeklenir
                            cut = int(round(a.shape[1] * (0.32 + 0.16) * 176 / 1024)) + 2
                            arr, n = text_free_inpaint(a, cut, a.shape[1] - cut)
                        else:
                            arr, n = text_free_inpaint(a, 6, a.shape[1] - 6)
                        fname = 'e4st_%s_yazisiz_taban.png' % part
                        tex_files['taban'] = add_tex(fname, 'taban', arr, wS, '%s yazısız ("%s" dolduruldu, %d px)' % (src, TEXT_FREE[part], n),
                                                     kind='türev', wrapV=wT)
                        derived_note[part] = n
                    else:
                        tex_files['taban'] = add_tex('e4st_%s_taban.%s' % (part, img['ext']), 'taban', img['arr'], wS, src,
                                                     raw=img['bytes'], wrapV=wT)
                bump = (m.get('extensions') or {}).get('EXT_materials_bump')
                if bump:
                    img, wS, wT, scale = glb.tex(bump['bumpTexture'])
                    tiling = [r6(scale[0]), r6(scale[1])] if scale else None
                    tex_files['normal'] = add_tex('e4st_kanal_normal.png', 'normal', conduit_normal(img['arr']), wS,
                                                  '%s#image%d EXT_materials_bump (bumpFactor %g) → normal, k 5, G çevrik' %
                                                  (g, img['i'], bump.get('bumpFactor', 1)), kind='türev', wrapV=wT)
                    wrap, wrapV = wS, wT
            unity = 'e4_salter_' + name
            mat_name[mi] = unity
            hasMR = 'ms' in tex_files
            es = m.get('extensions', {}).get('KHR_materials_emissive_strength', {}).get('emissiveStrength', 1.0)
            em = m.get('emissiveFactor', [0, 0, 0])
            emission = [r6(em[0]), r6(em[1]), r6(em[2]), r6(es)] if any(em) and es > 0 else None
            vals = dict(catalogId=None, catalogName=None, baseHex=hexs(bcf), alpha=r6(bcf[3] if len(bcf) > 3 else 1.0),
                        metallic=None if (hasMR and metal == 1) else r6(metal), smoothness=None if hasMR else r6(1 - rough),
                        envK=envK, emissionLinear=emission, textures=dict(sorted(tex_files.items())), tiling=tiling,
                        wrap=wrap if tex_files else None, surface='Transparent' if m.get('alphaMode') == 'BLEND' else 'Opaque',
                        receiveShadows=True, bumpScale=bump_scale, cull=cull)
            u = units.get(unity)
            if u is None:
                units[unity] = u = dict(name=unity, kind='glb', **vals, users=[])
            elif {k: u[k] for k in vals} != vals:
                errors.append('%s: aynı adlı malzemenin değerleri farklı (%s#m%d)' % (unity, g, mi))
            u['users'].append('%s#m%d' % (g, mi))
            out.append(dict(materialIndex=mi, catalogId=None, unity=unity, raw=unity, nodes=sorted(mat_nodes.get(mi, [])), baseHex=vals['baseHex'],
                            castShadows=True, receiveShadows=True, surface=vals['surface'], envK=envK))
        entries[g] = out
        node_names[g] = {n['name']: i for i, n in enumerate(glb.js['nodes']) if n.get('name')}
        node_mats[g] = {str(ni): [mat_name.get(mi) for mi in ml] for ni, ml in prims.items()}
        cover = sorted(n for e in out for n in e['nodes'])
        if sorted(set(cover)) != sorted(prims): errors.append('%s: ağlı düğümler girdilerle birebir değil' % g)

    # Lamba camının ek hâlleri (LastSwitchLook)
    base = {k: v for k, v in units['e4_salter_lamba_sonuk'].items() if k not in ('name', 'kind', 'users')}
    for name, (col, emi, strength, rough) in LAMP.items():
        v = dict(base); v.update(baseHex=col, smoothness=r6(1 - rough), emissionLinear=[r6(x) for x in hex_lin(emi)] + [r6(strength)])
        units['e4_salter_' + name] = dict(name='e4_salter_' + name, kind='ek', **v, users=[])

    # Yazı ve kanal etiketinin düz malzemeleri (plan 4c ayraç ve asma kilit: kls.js plate2; 4d ANA HAT etiketi krem #E6DCC0)
    for name, (col, alpha, surface) in FLAT.items():
        v = dict(catalogId=None, catalogName=None, baseHex=col, alpha=alpha, metallic=0.1, smoothness=0.45, envK=0.55, emissionLinear=None,
                 textures={}, tiling=None, wrap=None, surface=surface, receiveShadows=True, bumpScale=None, cull=None)
        units['e4_salter_' + name] = dict(name='e4_salter_' + name, kind='ek', **v, users=[])

    for u in units.values():
        for role, path in u['textures'].items():
            if os.path.basename(path) not in textures: errors.append('%s: doku yok: %s' % (u['name'], path))
    for g in GLBS:
        for ni, lst in node_mats[g].items():
            for mname in lst:
                if mname not in units: errors.append('%s/Node-%s: malzeme üretilmiyor: %s' % (g, ni, mname))
    kinds = {}
    for t in textures.values(): kinds[t['kind']] = kinds.get(t['kind'], 0) + 1
    log.append('Unity malzemesi: %d (GLB %d + ek %d); doku %d (%s)' % (len(units), sum(1 for u in units.values() if u['kind'] == 'glb'),
                                                                  sum(1 for u in units.values() if u['kind'] == 'ek'), len(textures),
                                                                  ', '.join('%s %d' % kv for kv in sorted(kinds.items()))))
    log.append('yazısız türevler (doldurulan px): %s' % ', '.join('%s %d' % kv for kv in sorted(derived_note.items())))
    tris = 0
    for g, glb in glbs.items():
        for n in glb.js['nodes']:
            if 'mesh' in n:
                for p in glb.js['meshes'][n['mesh']]['primitives']:
                    acc = p['indices'] if 'indices' in p else p['attributes']['POSITION']
                    tris += glb.js['accessors'][acc]['count'] // 3
    log.append('üçgen (6 GLB): %d' % tris)

    doc = dict(
        _note='Tools/ek4/salter_glb.py üretir; elle düzenleme. Rev6Ek4MenuGlb.SalterSet bu dosyadan doku ayarını, e4_salter_* '
              'malzemelerini ve Prefabs/Rev6Ek4/Salter varyantlarını kurar (düğüm adı ya da Node-i → alt ağ başına malzeme).',
        source='Docs/UI_Rev6/uygulama/SonSalter_Rev6_Unity/modeller/salter',
        usedGlbs=GLBS,
        glbs={g: dict(materials=entries[g], hiddenNodes=[], nodeNames=node_names[g], nodeMaterials=node_mats[g]) for g in GLBS},
        unityMaterials=[{k: v for k, v in units[n].items() if not (k in ('bumpScale', 'cull') and v is None)} for n in sorted(units)],
        textures=[{k: v for k, v in dict(file=t['file'], role=t['role'], w=t['w'], h=t['h'], wrap=t['wrap'],
                                          wrapV=t['wrapV'] if t['wrapV'] != t['wrap'] else None,
                                          compression='HighQuality' if t['w'] % 4 == 0 and t['h'] % 4 == 0 else 'Uncompressed',
                                          kind=t['kind'], sources=t['sources']).items() if v is not None}
                  for _, t in sorted(textures.items())],
        triangles=tris)
    js_bytes = (json.dumps(doc, ensure_ascii=False, indent=1) + '\n').encode('utf-8')
    written = 0
    if not errors and not only_check:
        os.makedirs(TEX_DIR, exist_ok=True)
        os.makedirs(GLB_OUT, exist_ok=True)
        meta_tpl = open(K9_META, encoding='utf-8').read()
        for g, glb in glbs.items():
            p = os.path.join(GLB_OUT, g + '.glb')
            if not (os.path.exists(p) and open(p, 'rb').read() == glb.raw):
                open(p, 'wb').write(glb.raw); written += 1
            if not os.path.exists(p + '.meta'):
                old = meta_tpl.split('\n')[1]
                open(p + '.meta', 'w', encoding='utf-8').write(meta_tpl.replace(old, 'guid: ' + uuid.uuid4().hex)); written += 1
        for name, t in sorted(textures.items()):
            p = os.path.join(TEX_DIR, name)
            if not (os.path.exists(p) and open(p, 'rb').read() == t['data']):
                open(p, 'wb').write(t['data']); written += 1
        stale = sorted(f for f in os.listdir(TEX_DIR) if not f.endswith('.meta') and f not in textures)
        if stale: log.append('UYARI: Textures/ içinde listede olmayan dosya: %s' % stale)
        if not (os.path.exists(JSON_OUT) and open(JSON_OUT, 'rb').read() == js_bytes):
            open(JSON_OUT, 'wb').write(js_bytes); written += 1
        log.append('yazılan dosya: %d (değişmeyenlere dokunulmadı)' % written)
    print('\n'.join(log))
    if errors:
        print('KENDİNİ SINAMA BAŞARISIZ:\n  ' + '\n  '.join(errors))
        sys.exit(1)
    print('kendini sınama: tamam')


if __name__ == '__main__':
    main()
