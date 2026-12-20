#!/usr/bin/env python3
"""Ek 4 · E4 adım 0c: KLS kamerası (salter_kls §2.6, test_arac §2.6).

Tasarımın KLS karesindeki şalter `cam_kls.json` ile çizildi (three.js, şalterin iç çerçevesinde; YXZ Euler, -z ileri). Bu araç onu
Unity'nin dünyasına taşır: kamera konumu, bakış hedefi (bakış ışınının şalter duvarını kestiği nokta), Unity Euler'i (x eğim, y sapma,
z yuvarlanma), fovV ve odak (sensör yarı yüksekliği 10,125 mm; sahnedeki fizik kamerası). Doğrulama: levha dikdörtgeni (`cam_kls.json`
"plate": iç çerçevede sol x, üst y, genişlik, yükseklik; ön yüz z 0,006) bu kamerayla tasarımın levha dörtgenine (kls.js plate2:
(752,36) (1153,35) (1150,242) (757,240)) iz düşürülür, köşe başına artık yazılır. "plate" levhanın dış dikdörtgenidir; plate2 onun iç
yüzünü çizer (izdüşümün ≈ %90'ı; `olcek_tasarim_izdusum`): dış dikdörtgenin artığı ≈ 23 px RMS beklenir, kamera hatası değildir. `pnp`'ye
plate2'nin çizdiği yüzün köşeleri verilir.

İç çerçeve ↔ Unity (kls_cam.py): O = kök + (−0,2; +0,32927; 0), Unity = (O.x + x, O.y + y, kök.z − z) (z ekseni ters).

İki alt komut:
  dogrudan --kok X Y Z            kök (şalterin Unity kökü) için kamera; levha dörtgeninin artığı.
  pnp --kose <json> [--kok X Y Z] Unity'deki levhanın dört dünya köşesinden (sol üst, sağ üst, sağ alt, sol alt; editörde eval ile
                                  alınmış JSON: [[x,y,z], ...] ya da {"kose": [...]}) kamera pozu, fovV sabit (cam_kls.json): Gauss-Newton,
                                  başlangıç `dogrudan`'ın kamerası (kök yoksa köşelerden). Artık px yazılır.
Çıktı JSON (stdout, ya da --cikti dosya). Belirlenimci.

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/kls_kamera.py dogrudan --kok 1.085 1.174 2.30
  Tools/ek4-python -I Tools/ek4/kls_kamera.py pnp --kose Temp/kls_levha.json --kok 1.085 1.174 2.30
"""
import sys, os, json, math, argparse
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
CAM = os.path.join(BASE, 'Docs', 'UI_Rev6', 'uygulama_ek4', 'SonSalter_Rev6_Ek4', 'kaynak', 'three', 'cam_kls.json')
W, H = 1920, 1080
OFS = (-0.2, 0.32927)
PLATE_Z = 0.006
QUAD = [(752, 36), (1153, 35), (1150, 242), (757, 240)]  # kls.js plate2: sol üst, sağ üst, sağ alt, sol alt
SENSOR_HALF_MM = 10.125


def three_R(yaw, pitch, roll):
    cy, sy = math.cos(yaw), math.sin(yaw)
    cp, sp = math.cos(pitch), math.sin(pitch)
    cr, sr = math.cos(roll), math.sin(roll)
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rx = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    Rz = np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]])
    return Ry @ Rx @ Rz  # YXZ


def load_cam():
    return json.load(open(CAM, encoding='utf-8'))


def int_to_world(p, root):
    return np.array([root[0] + OFS[0] + p[0], root[1] + OFS[1] + p[1], root[2] - p[2]])


def plate_corners_int(cam):
    x, y, w, h = cam['plate']
    return [(x, y, PLATE_Z), (x + w, y, PLATE_Z), (x + w, y - h, PLATE_Z), (x, y - h, PLATE_Z)]


def flip(v):
    """three (sağ el) ↔ Unity (sol el): z ters."""
    return np.array([v[0], v[1], -v[2]])


def unity_basis(cam):
    """Kameranın Unity dünyasındaki ileri, yukarı ve sağ birim vektörleri."""
    R = three_R(cam['yaw'], cam['pitch'], cam['roll'])
    fwd = flip(R @ np.array([0, 0, -1.0]))
    up = flip(R @ np.array([0, 1.0, 0]))
    right = flip(R @ np.array([1.0, 0, 0]))
    return fwd, up, right


def euler_from_basis(fwd, up):
    """Unity Euler (ZXY uygulama sırası; x eğim aşağı +, y sapma, z yuvarlanma), derece."""
    yaw = math.atan2(fwd[0], fwd[2])
    pitch = -math.asin(max(-1.0, min(1.0, fwd[1])))
    # yuvarlanma: yaw/pitch ile kurulan yukarı vektöre göre
    cy, sy, cp, sp = math.cos(yaw), math.sin(yaw), math.cos(pitch), math.sin(pitch)
    up0 = np.array([sy * sp, cp, cy * sp])
    right0 = np.array([cy, 0.0, -sy])
    roll = math.atan2(-float(np.dot(up, right0)), float(np.dot(up, up0)))
    return math.degrees(pitch), math.degrees(yaw), math.degrees(roll)


def basis_from_euler(px, py, pz):
    p, y, r = math.radians(px), math.radians(py), math.radians(pz)
    cy, sy, cp, sp, cr, sr = math.cos(y), math.sin(y), math.cos(p), math.sin(p), math.cos(r), math.sin(r)
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rx = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    Rz = np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]])
    M = Ry @ Rx @ Rz  # Unity: Z, sonra X, sonra Y
    return M @ np.array([0, 0, 1.0]), M @ np.array([0, 1.0, 0]), M @ np.array([1.0, 0, 0])


def project(pw, pos, fwd, up, right, f):
    d = np.array(pw) - pos
    z = float(np.dot(d, fwd))
    return (W / 2 + f * float(np.dot(d, right)) / z, H / 2 - f * float(np.dot(d, up)) / z, z)


def wall_hit(pos, fwd, z_wall):
    t = (z_wall - pos[2]) / fwd[2]
    return pos + fwd * t, t


def focal_px(vfov):
    return (H / 2) / math.tan(math.radians(vfov) / 2)


def residuals(corners_w, pos, fwd, up, right, f):
    out = []
    for c, q in zip(corners_w, QUAD):
        u, v, _ = project(c, pos, fwd, up, right, f)
        out.append((u - q[0], v - q[1]))
    return out


def report(pos, fwd, up, right, f, vfov, corners_w, z_wall, extra=None):
    target, dist = wall_hit(pos, fwd, z_wall)
    ex, ey, ez = euler_from_basis(fwd, up)
    res = residuals(corners_w, pos, fwd, up, right, f)
    rms = math.sqrt(sum(dx * dx + dy * dy for dx, dy in res) / len(res))
    pr = [project(c, pos, fwd, up, right, f)[:2] for c in corners_w]
    span = lambda P: ((P[1][0] - P[0][0] + P[2][0] - P[3][0]) / 2, (P[3][1] - P[0][1] + P[2][1] - P[1][1]) / 2)
    (dw, dh), (pw, ph) = span(QUAD), span(pr)
    r = {
        'pos': [round(float(v), 4) for v in pos],
        'target': [round(float(v), 4) for v in target],
        'hedef_uzaklik_m': round(float(dist), 3),
        'euler': [round(ex, 3), round(ey, 3), round(ez, 4)],
        'fovV': round(vfov, 3),
        'odak_px': round(f, 2),
        'odak_mm': round(SENSOR_HALF_MM / math.tan(math.radians(vfov) / 2), 3),
        'levha_tasarim': QUAD,
        'levha_izdusum': [[round(u, 2), round(v, 2)] for (u, v, _) in (project(c, pos, fwd, up, right, f) for c in corners_w)],
        'artik_px': [[round(dx, 2), round(dy, 2)] for dx, dy in res],
        'artik_rms_px': round(rms, 3),
        # plate2 dörtgeninin izdüşüme oranı (genişlik, yükseklik): cam_kls "plate" levhanın dış dikdörtgeni; plate2 onun ≈ %90'ı (iç yüz)
        'olcek_tasarim_izdusum': [round(dw / pw, 4), round(dh / ph, 4)],
    }
    if extra: r.update(extra)
    return r


def cmd_dogrudan(a):
    cam = load_cam()
    root = a.kok
    pos = int_to_world(cam['pos'], root)
    fwd, up, right = unity_basis(cam)
    f = cam['f']
    corners = [int_to_world(p, root) for p in plate_corners_int(cam)]
    return report(pos, fwd, up, right, f, cam['vfov'], corners, root[2], {
        'kip': 'dogrudan', 'kok': root, 'cam_kls': os.path.relpath(CAM, ROOT),
        'kok_ofset': [round(float(v), 4) for v in pos - np.array(root)],
        'levha_kose_dunya': [[round(float(v), 4) for v in c] for c in corners],
    })


def cmd_pnp(a):
    cam = load_cam()
    data = json.load(open(a.kose, encoding='utf-8'))
    corners = data.get('kose', data) if isinstance(data, dict) else data
    corners = [np.array(c, dtype=float) for c in corners]
    if len(corners) != 4: raise SystemExit('dört köşe gerekli (sol üst, sağ üst, sağ alt, sol alt)')
    f = cam['f']
    if a.kok:
        pos0 = int_to_world(cam['pos'], a.kok)
        fwd0, up0, _ = unity_basis(cam)
        e0 = euler_from_basis(fwd0, up0)
    else:
        c = sum(corners) / 4
        pos0 = c + np.array([0.25, 0.63, -1.39])
        e0 = (24.0, -10.0, 0.0)
    x = np.array([*pos0, *e0], dtype=float)

    def res_vec(x):
        fwd, up, right = basis_from_euler(x[3], x[4], x[5])
        return np.array([v for pair in residuals(corners, x[:3], fwd, up, right, f) for v in pair])

    for _ in range(60):
        r0 = res_vec(x)
        J = np.zeros((8, 6))
        for k in range(6):
            h = 1e-6 if k < 3 else 1e-4
            dx = np.zeros(6); dx[k] = h
            J[:, k] = (res_vec(x + dx) - r0) / h
        step, *_ = np.linalg.lstsq(J, -r0, rcond=None)
        x = x + step
        if np.max(np.abs(step)) < 1e-9: break
    fwd, up, right = basis_from_euler(x[3], x[4], x[5])
    z_wall = float(np.mean([c[2] for c in corners]))
    return report(x[:3], fwd, up, right, f, cam['vfov'], corners, z_wall, {'kip': 'pnp', 'kose_dosyasi': a.kose})


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest='cmd', required=True)
    d = sub.add_parser('dogrudan'); d.add_argument('--kok', type=float, nargs=3, required=True); d.add_argument('--cikti')
    p = sub.add_parser('pnp'); p.add_argument('--kose', required=True); p.add_argument('--kok', type=float, nargs=3); p.add_argument('--cikti')
    a = ap.parse_args()
    r = cmd_dogrudan(a) if a.cmd == 'dogrudan' else cmd_pnp(a)
    text = json.dumps(r, ensure_ascii=False, indent=1)
    if a.cikti:
        os.makedirs(os.path.dirname(os.path.abspath(a.cikti)), exist_ok=True)
        open(a.cikti, 'w', encoding='utf-8').write(text + '\n')
    print(text)


if __name__ == '__main__':
    main()
