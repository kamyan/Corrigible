#!/usr/bin/env python3
"""
Rev6 · Belge çekmecesi (25 Aralık 2026) · GLB malzeme ve doku üreticisi (salter_glb.py'ın küçük eşi).

Çalıştırma (proje kökünden):
  Tools/ek4-python -I -B Tools/ek4/cekmece_glb.py            # GLB'yi kopyala, dokuları ve JSON'u üret, kendini sına
  Tools/ek4-python -I -B Tools/ek4/cekmece_glb.py --sina     # yalnız kendini sına, dosya yazma

Okur (salt okunur): Docs/UI_Rev6/SonSalter_BelgeCekmecesi/{glb/belge_cekmecesi.glb, modeller.json}.
Yazar (yalnız içerik değişince): Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/Cekmece/{Glb, Textures, cekmece_glb_malzeme.json}
(Rev6Ek4MenuGlb.CekmeceSet biçimi). Ardından Corrigible > Rev6 > Ek 4 > Belge çekmecesi GLB setini kur.

Kararlar:
  - Paket düğümü adlı ve hiyerarşilidir; GLB bayt bayt kopyalanır, ağlar birleştirilmez.
  - MR → MS (R = B, A = 255 − G; menu_glb.py ile aynı).
  - Örtme (ORM'nin R'si, şiddet 0,8) envK ile aynı yuvayı ister (Rev6EnvK siyah Occlusion Map kullanır). İkisi tek dokuda çarpılır:
    "ao" rolü, değer = envK · (1 − 0,8 · (1 − R)), malzemede Occlusion Strength 1. envK pakette yok; odanın K9 kapağıyla aynı 0,28.
  - Işıma GLB'de 0'dır; şiddeti PassDrawer yazar. Anahtar sözcüğü açık kalsın diye malzemeye görünmez bir taban (0,001) yazılır.
"""
import sys, os, io, json, struct, uuid
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(os.path.dirname(ROOT), 'Docs/UI_Rev6/SonSalter_BelgeCekmecesi')
OUT = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/Cekmece'
GLB = 'belge_cekmecesi'
META = 'Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/K9/Glb/k9_dolap_kapak.glb.meta'
ENVK, AO_STRENGTH, EMISSION_FLOOR = 0.28, 0.8, 0.001


def srgb_hex(c):
    def f(v): return 12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055
    return '#%02X%02X%02X' % tuple(int(round(255 * f(max(0.0, min(1.0, v))))) for v in c[:3])


def png(a):
    b = io.BytesIO(); Image.fromarray(a).save(b, 'PNG', optimize=False, compress_level=6); return b.getvalue()


def same(path, data): return os.path.exists(path) and open(path, 'rb').read() == data


def main():
    only_check = '--sina' in sys.argv
    os.chdir(ROOT)
    raw = open(os.path.join(SRC, 'glb', GLB + '.glb'), 'rb').read()
    n = struct.unpack_from('<I', raw, 12)[0]
    js, body = json.loads(raw[20:20 + n]), raw[20 + n + 8:]
    spec = json.load(open(os.path.join(SRC, 'modeller.json'), encoding='utf-8'))
    errors = []

    # Manifest: düğüm adı, üst düğüm, malzeme, üçgen, yerel konum (Unity x = −glTF x)
    parent = {c: i for i, nd in enumerate(js['nodes']) for c in nd.get('children', [])}
    tris = 0
    want = {d['ad']: d for d in spec['dugumler']}
    if sorted(want) != sorted(nd['name'] for nd in js['nodes']): errors.append('düğüm adları modeller.json ile aynı değil')
    for i, nd in enumerate(js['nodes']):
        d = want.get(nd['name'], {})
        up = js['nodes'][parent[i]]['name'] if i in parent else None
        if d.get('ust') != up: errors.append('%s: üst düğüm %s' % (nd['name'], up))
        t = nd.get('translation', [0, 0, 0])
        if np.abs(np.array([-t[0], t[1], t[2]]) - d.get('yerel_konum', [9, 9, 9])).max() > 1e-6: errors.append(nd['name'] + ': konum')
        if 'mesh' not in nd: continue
        prims = js['meshes'][nd['mesh']]['primitives']
        k = sum(js['accessors'][p['indices']]['count'] // 3 for p in prims); tris += k
        if len(prims) != 1 or js['materials'][prims[0]['material']]['name'] != d.get('malzeme') or k != d.get('ucgen'):
            errors.append('%s: alt ağ, malzeme ya da üçgen (%d)' % (nd['name'], k))
    if tris != spec['toplam_ucgen']: errors.append('üçgen %d' % tris)

    def image(ref):
        v = js['bufferViews'][js['images'][js['textures'][ref['index']]['source']]['bufferView']]
        o = v.get('byteOffset', 0); data = body[o:o + v['byteLength']]
        return data, np.array(Image.open(io.BytesIO(data)))

    files, textures, mats, entries, node_mats = {}, [], [], [], {}

    def add(name, role, data, arr, note):
        path = '%s/Textures/%s.png' % (OUT, name)
        files[path] = data
        h, w = arr.shape[:2]
        textures.append(dict(file=path, role=role, w=w, h=h, wrap='Clamp',
                             compression='HighQuality' if w % 4 == 0 and h % 4 == 0 else 'Uncompressed', sources=[note]))
        return path

    for mi, m in enumerate(js['materials']):
        pbr, tex = m['pbrMetallicRoughness'], {}
        if 'baseColorTexture' in pbr:
            data, a = image(pbr['baseColorTexture']); tex['taban'] = add('cekmece_taban', 'taban', data, a, 'cekmece_renk')
            data, orm = image(pbr['metallicRoughnessTexture'])
            ms = np.zeros(orm.shape[:2] + (4,), np.uint8); ms[..., 0] = orm[..., 2]; ms[..., 3] = 255 - orm[..., 1]
            tex['ms'] = add('cekmece_ms', 'ms', png(ms), ms, 'cekmece_orm: R = B, A = 255 − G')
            if m['occlusionTexture'].get('strength', 1) != AO_STRENGTH: errors.append('örtme şiddeti')
            ao = np.round(255 * ENVK * (1 - AO_STRENGTH * (1 - orm[..., 0] / 255.0))).astype(np.uint8)
            tex['ao'] = add('cekmece_ao', 'ao', png(ao), ao, 'cekmece_orm R × envK %g' % ENVK)
            data, a = image(m['normalTexture']); tex['normal'] = add('cekmece_normal', 'normal', data, a, 'cekmece_normal')
        if 'emissiveTexture' in m:
            data, a = image(m['emissiveTexture']); tex['isima'] = add('cekmece_cam_isik', 'isima', data, a, 'cam_isik')
        if any(m.get('emissiveFactor', [0])): errors.append(m['name'] + ': dosyada ışıma 0 beklenir')
        nodes = [i for i, nd in enumerate(js['nodes']) if 'mesh' in nd and js['meshes'][nd['mesh']]['primitives'][0]['material'] == mi]
        base = pbr.get('baseColorFactor', [1, 1, 1, 1])
        mats.append(dict(name=m['name'], kind='glb', baseHex=srgb_hex(base), alpha=1.0, metallic=None if 'ms' in tex else pbr['metallicFactor'],
                         smoothness=None if 'ms' in tex else round(1 - pbr['roughnessFactor'], 6), envK=ENVK,
                         emissionLinear=[1, 1, 1, EMISSION_FLOOR] if 'emissiveFactor' in m else None, textures=tex, tiling=None,
                         wrap='Clamp' if tex else None, surface='Opaque', receiveShadows=True))
        # Cam, ampul ve oklar ışığın kendisidir: gölge atmaz
        entries.append(dict(materialIndex=mi, unity=m['name'], raw=m['name'], nodes=nodes, castShadows=m['name'] == 'cekmece_govde',
                            receiveShadows=True, surface='Opaque'))
        for i in nodes: node_mats[str(i)] = [m['name']]

    doc = dict(_note='Tools/ek4/cekmece_glb.py üretir; elle düzenleme. Rev6Ek4MenuGlb.CekmeceSet okur.', source='Docs/UI_Rev6/SonSalter_BelgeCekmecesi',
               usedGlbs=[GLB], glbs={GLB: dict(materials=entries, hiddenNodes=[], nodeNames={nd['name']: i for i, nd in enumerate(js['nodes'])},
                                               nodeMaterials=node_mats)}, unityMaterials=mats, textures=textures, triangles=tris)
    files['%s/Glb/%s.glb' % (OUT, GLB)] = raw
    files[OUT + '/cekmece_glb_malzeme.json'] = (json.dumps(doc, ensure_ascii=False, indent=1) + '\n').encode('utf-8')
    if errors: print('KENDİNİ SINAMA BAŞARISIZ:\n  ' + '\n  '.join(errors)); sys.exit(1)
    stale = [p for p, d in files.items() if not same(p, d)]
    if only_check:
        print('güncel olmayan: ' + (', '.join(stale) or 'yok')); sys.exit(1 if stale else 0)
    for p in stale:
        os.makedirs(os.path.dirname(p), exist_ok=True); open(p, 'wb').write(files[p])
    meta = '%s/Glb/%s.glb.meta' % (OUT, GLB)
    if not os.path.exists(meta):
        t = open(META, encoding='utf-8').read(); open(meta, 'w', encoding='utf-8').write(t.replace(t.split('\n')[1], 'guid: ' + uuid.uuid4().hex))
    print('%d düğüm, %d üçgen, %d malzeme, %d doku; yazılan %d dosya; kendini sınama: tamam' % (len(js['nodes']), tris, len(mats), len(textures), len(stale)))


if __name__ == '__main__':
    main()
