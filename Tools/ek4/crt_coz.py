#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c (2. adım için): CRT gövdesinin yerleşim çözücüsü (oda_isik analizinin crt_coz2.py + crt_coz3.py'si, argümanlı).

CRT gövdesinin yerel kutusu (BX, BY, BZ; cam altı GY) kökün dönüşü (yaw), ölçeği ve tabanıyla dünyaya konur; K1, K6 ve K8 kameralarının
iğne modeliyle (fizik kamera, dikey FOV, dikey mercek kaydırması) izdüşürülür. Tasarım karelerinden okunan hedef pikseller
(--hedef JSON; varsayılan analizin değerleri) en küçük karelerle tutturulur: kök X, Z, ölçek, taban, yaw.
Kameralar tokens_siginak.json'un cameras bölümünden okunur (--tokens; yoksa analizin E2 değerleri).

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/crt_coz.py [--tokens Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json] [--hedef hedef.json]
      [--anahtarlar K1sol,K1ust,K1cam] [--taban 0.863] [--bugun 1.344,0.763,1.915,1.0,35]
Hedef anahtarları: K1sol (gövdenin K1'deki sol u'su), K1ust (arka üst kenarın v'si), K1cam (cam altı ön kenar v), K6sol, K6sag, K6alt,
K6cam, K8sag, K8ust, K8cam. Çıktı: bugünkü yerleşimin izdüşümü ve her anahtar kümesi için çözüm + artıklar (px). Belirlenimci.
"""
import sys, json, argparse, itertools
import numpy as np
from scipy.optimize import least_squares

BX = (-0.182, 0.171); BY = (0.003, 0.342); BZ = (-0.240, 0.053); GY = (0.079, 0.311)
H_DEFAULT = dict(K1sol=1683, K1ust=377, K1cam=575, K6sol=1060, K6sag=1440, K6alt=195, K6cam=128, K8sag=255, K8ust=715, K8cam=900)
CAMS_DEFAULT = {'K1': ((0, 1.52, -0.15), (0, 0, 1), 56.7, -0.324), 'K6': ((0.40, 1.28, 0.42), (0.313, -0.543, 0.779), 42, 0.0),
                'K8': ((0.05, 1.35, 0.6832), (0.998, -0.070, 0.0), 58, 0.0)}


def cam(pos, fwd, fov, shift=0.0):
    f = np.array(fwd, float); f /= np.linalg.norm(f); up = np.array([0, 1, 0.])
    r = np.cross(up, f); r /= np.linalg.norm(r); u = np.cross(f, r)
    F = 540 / np.tan(np.radians(fov / 2)); vpp = 540 + shift * 1080
    def P(p):
        d = np.array(p) - np.array(pos); x, y, z = d @ r, d @ u, d @ f
        return np.array([960 + F * x / z, vpp - F * y / z])
    return P


def cams_from_tokens(path):
    if not path:
        return CAMS_DEFAULT
    t = json.load(open(path, encoding='utf-8')).get('cameras', {})
    out = dict(CAMS_DEFAULT)
    for k in ('K1', 'K6', 'K8'):
        c = t.get(k)
        if not isinstance(c, dict) or 'pos' not in c or 'target' not in c:
            continue
        fwd = np.array(c['target'], float) - np.array(c['pos'], float)
        shift = c.get('lensShift', [0, out[k][3]])
        out[k] = (tuple(c['pos']), tuple(fwd), c.get('fovV', out[k][2]), shift[1] if isinstance(shift, list) else shift)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--tokens'); ap.add_argument('--hedef'); ap.add_argument('--anahtarlar'); ap.add_argument('--taban', type=float)
    ap.add_argument('--bugun', default='1.344,0.763,1.915,1.0,35')
    a = ap.parse_args()
    C = {k: cam(*v) for k, v in cams_from_tokens(a.tokens).items()}
    H = dict(H_DEFAULT)
    if a.hedef:
        H.update(json.load(open(a.hedef, encoding='utf-8')))

    def W(p, X, base, Z, s, psi):
        c, sn = np.cos(np.radians(psi)), np.sin(np.radians(psi)); x, y, z = p[0] * s, p[1] * s, p[2] * s
        return np.array([X + x * c + z * sn, base - BY[0] * s + y, Z - x * sn + z * c])

    def feats(v):
        X, Z, s, base, psi = v
        corners = [W((x, y, z), X, base, Z, s, psi) for x in BX for y in BY for z in BZ]
        front = [W((x, y, BZ[0]), X, base, Z, s, psi) for x in BX for y in BY]
        g = W((0, GY[0], BZ[0]), X, base, Z, s, psi)
        k1 = np.array([C['K1'](c) for c in corners]); k6f = np.array([C['K6'](c) for c in front]); k8 = np.array([C['K8'](c) for c in corners])
        top1 = min(C['K1'](W((x, BY[1], BZ[1]), X, base, Z, s, psi))[1] for x in BX)
        return dict(K1sol=k1[:, 0].min(), K1ust=top1, K1cam=C['K1'](g)[1], K6sol=k6f[:, 0].min(), K6sag=k6f[:, 0].max(), K6alt=k6f[:, 1].max(),
                    K6cam=C['K6'](g)[1], K8sag=k8[:, 0].max(), K8ust=k8[:, 1].min(), K8cam=C['K8'](g)[1])

    X, base, Z, s, psi = [float(v) for v in a.bugun.split(',')]
    f = feats([X, Z, s, base, psi])
    print('bugün | kök (%.3f; %.3f; %.3f) s %.3f yaw %.0f' % (X, base, Z, s, psi))
    print('   ', {k: round(float(f[k])) for k in H}, '\n    hedef', H)

    def run(keys, fix=None):
        def r(v):
            ff = feats(v); return [ff[k] - H[k] for k in keys] + ([(v[3] - fix) * 2000] if fix else [])
        best = None
        for x0 in ([1.3, 1.7, 1.0, 0.8, 30], [1.45, 1.55, 0.95, 0.86, 20], [1.2, 1.8, 1.1, 0.76, 40]):
            sol = least_squares(r, x0, bounds=([0.8, 1.0, 0.6, 0.70, -10], [2.0, 2.2, 1.6, 1.0, 70]))
            if best is None or sol.cost < best.cost: best = sol
        ff = feats(best.x)
        print('anahtarlar', keys, '(taban sabit %.3f)' % fix if fix else '')
        print('   kök X %.3f Z %.3f s %.3f taban %.3f yaw %.1f' % tuple(best.x))
        print('   artıklar', {k: round(float(ff[k] - H[k])) for k in H})

    if a.anahtarlar:
        run(a.anahtarlar.split(','), a.taban)
    else:
        for keys, fix in itertools.product((['K1sol', 'K1ust', 'K1cam'], ['K6sol', 'K6sag', 'K6alt', 'K6cam'], list(H)), (None, 0.863)):
            run(keys, fix)


if __name__ == '__main__':
    main()
