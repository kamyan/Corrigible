#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: salt okunur sahne YAML okuyucusu (oda_isik analizinin sc_oi.py'si; plan §0c: analistlerin okuyucularından
yalnız bu taşınır, öbürleri birleştirilmez).

Unity sahne YAML'ını (DeskGame.unity) belge belge dizinler; nesne adı, yol, dünya konumu/ileri yönü/ölçeği (prefab örneğinin
"stripped" dönüşümünde zincir durur, yazılır). Dosyaya yazmaz; dizin önbelleği Temp/ altında (sahne değişince yenilenir).

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/sahne_oku.py <sahne.unity> bul <ad deseni (regex)>
  Tools/ek4-python -I Tools/ek4/sahne_oku.py <sahne.unity> dunya <GameObject ya da Transform fileID>
"""
import sys, re, pickle, os, math
SC = sys.argv[1]
_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
_cache_dir = os.path.join(_root, 'Temp', 'ek4_sahne_oku')
os.makedirs(_cache_dir, exist_ok=True)
cache = os.path.join(_cache_dir, os.path.basename(SC) + '.idx')
def build():
    docs = {}; cur = None; buf = []; start = 0
    with open(SC, encoding='utf-8', errors='replace') as f:
        for ln, line in enumerate(f, 1):
            if line.startswith('--- !u!'):
                if cur: docs[cur[1]] = (cur[0], ''.join(buf), start, cur[2])
                m = re.match(r'--- !u!(\d+) &(-?\d+)( stripped)?', line)
                cur = (int(m.group(1)), m.group(2), bool(m.group(3))); buf = []; start = ln
            else: buf.append(line)
    if cur: docs[cur[1]] = (cur[0], ''.join(buf), start, cur[2])
    return docs
if os.path.exists(cache) and os.path.getmtime(cache) > os.path.getmtime(SC): docs = pickle.load(open(cache, 'rb'))
else: docs = build(); pickle.dump(docs, open(cache, 'wb'))
def field(txt, key):
    m = re.search(r'^\s*' + re.escape(key) + r': (.*)$', txt, re.M); return m.group(1).strip() if m else None
def fid(s):
    m = re.search(r'fileID: (-?\d+)', s or ''); return m.group(1) if m else None
go_name = {}; tr_of_go = {}; go_of_tr = {}; father = {}
for k, (cls, txt, ln, st) in docs.items():
    if cls == 1 and not st: go_name[k] = field(txt, 'm_Name')
    if cls in (4, 224) and not st:
        g = fid(field(txt, 'm_GameObject')); go_of_tr[k] = g; tr_of_go[g] = k; father[k] = fid(field(txt, 'm_Father'))
def path(tr):
    p = []; n = 0
    while tr and tr != '0' and n < 60:
        g = go_of_tr.get(tr); p.append(go_name.get(g, '?')); tr = father.get(tr); n += 1
    return '/'.join(reversed(p))
def q(t):
    r = dict(re.findall(r'([xyzw]): ([-0-9.e]+)', field(docs[t][1], 'm_LocalRotation'))); return [float(r['x']), float(r['y']), float(r['z']), float(r['w'])]
def v(t, key):
    r = dict(re.findall(r'([xyz]): ([-0-9.e]+)', field(docs[t][1], key))); return [float(r['x']), float(r['y']), float(r['z'])]
def qmul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return [aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz]
def rot(qq, p):
    x, y, z, w = qq; px, py, pz = p
    ix = w*px + y*pz - z*py; iy = w*py + z*px - x*pz; iz = w*pz + x*py - y*px; iw = -x*px - y*py - z*pz
    return [ix*w - iw*x - iy*z + iz*y, iy*w - iw*y - iz*x + ix*z, iz*w - iw*z - ix*y + iy*x]
cmd = sys.argv[2]; arg = sys.argv[3] if len(sys.argv) > 3 else ''
if cmd == 'bul':
    for g, n in go_name.items():
        if n and re.search(arg, n):
            tr = tr_of_go.get(g); print(g, path(tr) if tr else n)
elif cmd == 'dunya':
    t = tr_of_go.get(arg, arg); chain = []
    while t and t != '0':
        if docs[t][3]: print('stripped zincir', t); break
        chain.append(t); t = father.get(t)
    P = [0,0,0]; Q = [0,0,0,1]; S = [1,1,1]
    for t in reversed(chain):
        lp = v(t, 'm_LocalPosition'); ls = v(t, 'm_LocalScale'); lp = [lp[i]*S[i] for i in range(3)]
        d = rot(Q, lp); P = [P[i]+d[i] for i in range(3)]; Q = qmul(Q, q(t)); S = [S[i]*ls[i] for i in range(3)]
    fwd = rot(Q, [0,0,1])
    print(path(tr_of_go.get(arg, arg)), 'P', ['%.4f' % x for x in P], 'ileri', ['%.3f' % x for x in fwd], 'ölçek', ['%.4f' % x for x in S])
