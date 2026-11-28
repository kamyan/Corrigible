# Ek 3 · C-sart: şart işaretleri bileşen sayfası (13 kural × kalıcı / "… 2" / "… 1", tur şeridi glifleri, renk ailesi, süzülme ve çarpma)
# Çıktı: gövde HTML'i (x-dc içine) → mk_ek3.py page() ile sarar. Önizleme: st/csart_preview.html
import html
S = '/tmp/claude-0/-home-claude/f9f1d8f0-179f-52d6-bfd9-32e90720d06b/scratchpad/'
LANE = {
  'A': dict(name='A · HAREKET', sub='mor · Ek 1/2 ailesi, değişmedi', ink='#3D1C70', mark='#7A44C8', fill='#C7A8F0', stroke='#A57CEB', bg='#2A1F3A', lab='#D9C4FA', solid='#7A44C8', ui='#C9AAF2'),
  'B': dict(name='B · ISI', sub='gülkurusu · yeni', ink='#7B2458', mark='#CB57B5', fill='#F9BCEA', stroke='#E07CC8', bg='#3A1730', lab='#F6C6EA', solid='#A63C93', ui='#F4B6E4'),
  'C': dict(name='C · ORTAM', sub='camgöbeği · yeni', ink='#0B4F57', mark='#13909A', fill='#A9DCE3', stroke='#3FB6C0', bg='#0F2E33', lab='#BDEBF0', solid='#0E7882', ui='#9EDDE4'),
}
MONO = "'IBM Plex Mono', 'Courier Prime', monospace"; SANS = "'Libre Franklin', Arial, sans-serif"
E = html.escape
uid = [0]
def nid(p): uid[0] += 1; return f'{p}{uid[0]}'

# ---------------- glifler (merkez cx, cy; boy s) ----------------
def glyph(g, cx, cy, s, col, sw=None):
    sw = sw or max(1.6, s * 0.11); o = f'stroke="{col}" stroke-width="{sw:.1f}" fill="none" stroke-linecap="round" stroke-linejoin="round"'
    if g == 'hook': return f'<path d="M{cx},{cy - s * .5} L{cx},{cy + s * .05} A{s * .18},{s * .18} 0 1 1 {cx - s * .36},{cy + s * .05}" {o}/><rect x="{cx - s * .2}" y="{cy - s * .58}" width="{s * .4}" height="{s * .12}" fill="{col}"/>'
    if g == 'flame': return f'<path d="M{cx},{cy - s * .55} C{cx + s * .45},{cy - s * .1} {cx + s * .35},{cy + s * .45} {cx},{cy + s * .45} C{cx - s * .35},{cy + s * .45} {cx - s * .45},{cy - s * .05} {cx - s * .1},{cy - s * .2} C{cx - s * .05},{cy} {cx + s * .05},{cy - s * .3} {cx},{cy - s * .55}Z" fill="{col}"/>'
    if g == 'barrel': return f'<rect x="{cx - s * .28}" y="{cy - s * .42}" width="{s * .56}" height="{s * .84}" rx="{s * .06}" {o}/><path d="M{cx - s * .28},{cy - s * .14} H{cx + s * .28} M{cx - s * .28},{cy + s * .14} H{cx + s * .28}" {o}/>'
    if g == 'cloud': return f'<g fill="{col}"><circle cx="{cx - s * .2}" cy="{cy + s * .06}" r="{s * .17}"/><circle cx="{cx + s * .02}" cy="{cy - s * .1}" r="{s * .22}"/><circle cx="{cx + s * .24}" cy="{cy + s * .07}" r="{s * .16}"/><rect x="{cx - s * .2}" y="{cy + s * .06}" width="{s * .44}" height="{s * .17}"/></g>'
    if g == 'spark':
        p = ''.join(f'M{cx + math.cos(a) * s * (0.16 if i % 2 else 0.1):.1f},{cy + math.sin(a) * s * (0.16 if i % 2 else 0.1):.1f} L{cx + math.cos(a) * s * (0.34 if i % 2 else 0.5):.1f},{cy + math.sin(a) * s * (0.34 if i % 2 else 0.5):.1f} ' for i, a in [(i, i * math.pi / 4) for i in range(8)])
        return f'<path d="{p}" {o}/><circle cx="{cx}" cy="{cy}" r="{s * .08}" fill="{col}"/>'
    if g == 'storm': return f'<path d="M{cx - s * .42},{cy + s * .38} A{s * .42},{s * .42} 0 0 1 {cx + s * .42},{cy + s * .38} Z" {o}/><path d="M{cx + s * .06},{cy - s * .62} L{cx - s * .12},{cy - s * .28} L{cx + s * .08},{cy - s * .26} L{cx - s * .08},{cy + s * .06}" {o}/>'
    if g == 'cabin': return f'<rect x="{cx - s * .32}" y="{cy - s * .45}" width="{s * .64}" height="{s * .9}" rx="{s * .05}" {o}/><path d="M{cx - s * .14},{cy - s * .08} L{cx},{cy - s * .26} L{cx + s * .14},{cy - s * .08} Z M{cx - s * .14},{cy + s * .08} L{cx},{cy + s * .26} L{cx + s * .14},{cy + s * .08} Z" fill="{col}"/>'
    if g == 'tilt': return f'<path d="M{cx - s * .5},{cy + s * .26} L{cx + s * .38},{cy - s * .18}" {o}/><path d="M{cx + s * .14},{cy - s * .3} L{cx + s * .46},{cy - s * .22} L{cx + s * .3},{cy + s * .06}" {o}/><path d="M{cx - s * .5},{cy + s * .44} H{cx + s * .5}" stroke="{col}" stroke-width="{sw * .6:.1f}" stroke-dasharray="{s * .1:.1f},{s * .08:.1f}"/>'
    if g == 'edge': return f'<path d="M{cx - s * .5},{cy} H{cx + s * .5}" stroke="{col}" stroke-width="{sw:.1f}" stroke-dasharray="{s * .2:.1f},{s * .12:.1f}"/><path d="M{cx - s * .3},{cy - s * .08} L{cx - s * .2},{cy - s * .36} L{cx - s * .1},{cy - s * .08} M{cx + s * .1},{cy - s * .08} L{cx + s * .2},{cy - s * .36} L{cx + s * .3},{cy - s * .08}" {o}/>'
    if g == 'belt': return f'<path d="M{cx - s * .42},{cy - s * .3} L{cx - s * .12},{cy} L{cx - s * .42},{cy + s * .3} M{cx + s * .02},{cy - s * .3} L{cx + s * .32},{cy} L{cx + s * .02},{cy + s * .3}" {o}/>'
    if g == 'wave': return f'<path d="M{cx - s * .5},{cy - s * .12} q{s * .125},{-s * .14} {s * .25},0 t{s * .25},0 t{s * .25},0 t{s * .25},0 M{cx - s * .5},{cy + s * .18} q{s * .125},{-s * .14} {s * .25},0 t{s * .25},0 t{s * .25},0 t{s * .25},0" {o}/>'
    if g == 'lines3': return f'<path d="M{cx - s * .46},{cy - s * .26} H{cx + s * .46} M{cx - s * .46},{cy} H{cx + s * .46} M{cx - s * .46},{cy + s * .26} H{cx + s * .46}" {o}/>'
    if g == 'molten': return f'<rect x="{cx - s * .46}" y="{cy - s * .3}" width="{s * .92}" height="{s * .6}" fill="{col}" opacity=".55"/><rect x="{cx - s * .46}" y="{cy - s * .3}" width="{s * .92}" height="{s * .6}" {o}/>'
    if g == 'float': return f'<path d="M{cx - s * .5},{cy - s * .22} L{cx - s * .3},{cy} L{cx - s * .5},{cy + s * .22} M{cx - s * .12},{cy - s * .22} L{cx + s * .08},{cy} L{cx - s * .12},{cy + s * .22}" {o}/><path d="M{cx + s * .36},{cy - s * .34} V{cy + s * .34}" stroke="{col}" stroke-width="{sw * 1.4:.1f}"/>'
    if g == 'star': return ''.join(f'<path d="M{cx},{cy} L{cx + math.cos(a) * s * (0.55 if i % 2 == 0 else 0.3):.1f},{cy + math.sin(a) * s * (0.55 if i % 2 == 0 else 0.3):.1f}" {o}/>' for i, a in [(i, i * math.pi / 4 + 0.39) for i in range(8)])
    if len(g) <= 2: return f'<text x="{cx}" y="{cy + s * .34}" font-family="{MONO}" font-weight="700" font-size="{s * .9}" fill="{col}" text-anchor="middle">{E(g)}</text>'
    return ''
import math

# ---------------- kare (yukarıdan, T px) ----------------
FLOOR = '#E4E1DA'
def tile(x, y, T, L, kind=None, pat=None, icon=None, flick=False, w=1, extra='', edge=False, fall=False):
    W = T * w; c = nid('c'); out = [f'<rect x="{x}" y="{y}" width="{W}" height="{T}" fill="{FLOOR}" stroke="#B9B5AC" stroke-width="1"/>']
    if edge:  # açık kenar: üst kenarda kesik çizgi, dışa bakan tırnaklar (katar vagonu); fall: düşme oku
        out.append(f'<path d="M{x + 3},{y + 5} H{x + W - 3}" stroke="#fff" stroke-width="6" stroke-dasharray="11,6"/><path d="M{x + 3},{y + 5} H{x + W - 3}" stroke="{L["mark"]}" stroke-width="3.5" stroke-dasharray="11,6"/>')
        out += [f'<path d="M{x + fx * W - 6},{y - 1} L{x + fx * W},{y - 11} L{x + fx * W + 6},{y - 1}" stroke="{L["mark"]}" stroke-width="2.6" fill="none" stroke-linejoin="round"/>' for fx in (0.25, 0.5, 0.75)]
        if fall: out.append(f'<rect x="{x}" y="{y}" width="{W}" height="{T}" fill="{L["fill"]}" opacity=".18"/><path d="M{x + W / 2},{y + T * .78} V{y + 8}" stroke="#fff" stroke-width="9"/><path d="M{x + W / 2},{y + T * .78} V{y + 10}" stroke="{L["mark"]}" stroke-width="5"/><path d="M{x + W / 2 - 10},{y + 12} L{x + W / 2},{y - 6} L{x + W / 2 + 10},{y + 12} Z" fill="{L["mark"]}" stroke="#fff" stroke-width="1.5"/>')
    if w > 1: out += [f'<path d="M{x + T * i},{y} V{y + T}" stroke="#B9B5AC" stroke-width="1"/>' for i in range(1, w)]
    if kind:
        fa = dict(event=.4, next=.12, land=.14, perm=.26, flat=.34, thin=.05, solid=.6, preview=.18).get(kind, .2)
        out.append(f'<clipPath id="{c}"><rect x="{x + 4}" y="{y + 4}" width="{W - 8}" height="{T - 8}"/></clipPath><rect x="{x}" y="{y}" width="{W}" height="{T}" fill="{L["fill"]}" opacity="{fa}"/>')
        if kind in ('event', 'perm'):
            hp = ''.join(f'M{x + i},{y} l{T},{T} ' for i in range(-T, W + T, 9)); out.append(f'<path d="{hp}" stroke="{L["ink"]}" stroke-width="2" opacity="{.42 if kind == "event" else .3}" clip-path="url(#{c})"/>')
            if kind == 'event': hp2 = ''.join(f'M{x + i},{y + T} l{T},{-T} ' for i in range(-T, W + T, 9)); out.append(f'<path d="{hp2}" stroke="{L["ink"]}" stroke-width="2" opacity=".42" clip-path="url(#{c})"/>')
        if pat == 'wave2':
            for fy in (.38, .64): out.append(f'<path d="M{x + 7},{y + T * fy} ' + ''.join(f'q{T * .0625:.1f},{-T * .07:.1f} {T * .125:.1f},0 t{T * .125:.1f},0 ' for _ in range(int(w * 3.6))) + f'" stroke="{L["ink"]}" stroke-width="2.6" fill="none" opacity=".85" clip-path="url(#{c})"/>')
        if pat == 'lines3': out += [f'<path d="M{x + 9},{y + T * fy} H{x + W - 9}" stroke="{L["ink"]}" stroke-width="2.6" opacity=".85"/>' for fy in (.32, .5, .68)]
        if pat == 'dots': out += [f'<circle cx="{x + 12 + i * 15}" cy="{y + 12 + j * 15}" r="2.4" fill="{L["ink"]}" opacity="{.4 if kind == "next" else .8}"/>' for i in range(int((W - 14) / 15) + 1) for j in range(int((T - 14) / 15) + 1)]
        lw = dict(event=4, next=3, land=3, perm=3, flat=2.6, thin=2, solid=6, preview=2.6).get(kind, 3); dash = ' stroke-dasharray="9,5"' if kind in ('next', 'preview') else ' stroke-dasharray="6,4"' if kind == 'thin' else ''
        out.append(f'<rect x="{x + 4}" y="{y + 4}" width="{W - 8}" height="{T - 8}" fill="none" stroke="{L["mark"] if kind == "preview" else L["ink"]}" stroke-width="{lw}"{dash}/>')
        if kind in ('event', 'land'): out.append(f'<rect x="{x + 11}" y="{y + 11}" width="{W - 22}" height="{T - 22}" fill="none" stroke="{L["ink"]}" stroke-width="1.5"/>')
    if icon:
        cx, cy = x + W / 2, y + T / 2; out.append(f'<circle cx="{cx}" cy="{cy}" r="{T * .27}" fill="#fff" opacity=".55"/>' + glyph(icon, cx, cy, T * .38, L['ink']))
    if flick:  # titreme: dört köşede kısa ışınlar (şerit işaret renginde)
        for sx, sy in ((0, 0), (1, 0), (0, 1), (1, 1)):
            px, py = x + sx * W, y + sy * T; dx, dy = (-1 if sx == 0 else 1), (-1 if sy == 0 else 1)
            out.append(f'<path d="M{px + dx * 3},{py + dy * 9} l{dx * 7},0 M{px + dx * 9},{py + dy * 3} l0,{dy * 7}" stroke="{L["mark"]}" stroke-width="2.4" stroke-linecap="round"/>')
    return ''.join(out) + extra

def chip(cx, cy, t, L, mode='solid', px=13):
    w = len(t) * px * 0.62 + 18; h = 24; x0 = cx - w / 2
    if mode == 'solid': return f'<rect x="{x0}" y="{cy - h / 2}" width="{w}" height="{h}" rx="3" fill="{L["solid"]}"/><text x="{cx}" y="{cy + px * .36}" font-family="{MONO}" font-weight="700" font-size="{px}" fill="#fff" text-anchor="middle" letter-spacing=".5">{E(t)}</text>'
    dash = ' stroke-dasharray="5,3"' if mode == 'dashed' else ''
    return f'<rect x="{x0}" y="{cy - h / 2}" width="{w}" height="{h}" rx="3" fill="{L["bg"]}" stroke="{L["stroke"]}" stroke-width="1.8"{dash}/><text x="{cx}" y="{cy + px * .36}" font-family="{MONO}" font-weight="700" font-size="{px}" fill="{L["lab"]}" text-anchor="middle" letter-spacing=".5">{E(t)}</text>'

def dash_cell(cx, cy, t='—', sub='hep açık'):
    return f'<text x="{cx}" y="{cy - 2}" font-family="{MONO}" font-size="22" fill="#6E6759" text-anchor="middle">{E(t)}</text><text x="{cx}" y="{cy + 22}" font-family="{SANS}" font-size="14" fill="#8E8576" text-anchor="middle">{E(sub)}</text>'

# ---------------- 13 kural ----------------
# her hücre: (tile kwargs | None, chip (metin, kip) | None) ; glyph: tur şeridi glifi ya da None (hep açık)
R13 = [
  ('KATAR', 'Katar', 'A', 'WAYPOINT', dict(edge=True), ('KENAR AÇIK', 'line'), None, None, dict(edge=True, fall=True), ('DÜŞER', 'solid'), None, 'itilen düşer · TAKİP EDER · AYIR'),
  ('YALPA', 'Yalpa', 'A', 'HALCYON', None, None, dict(kind='next', icon='tilt'), ('YALPA 2', 'dashed'), dict(kind='event', icon='tilt', flick=True), ('YALPA 1', 'solid'), 'tilt', '2 batı · 4 doğu · 6 batı; kenar okları'),
  ('BULUT', 'Söndürme bulutu', 'C', 'VERITY', dict(kind='flat', pat='dots', icon='cloud'), ('DAĞILIR', 'solid'), dict(kind='next', pat='dots', icon='B'), ('BULUT 2', 'dashed'), dict(kind='event', pat='dots', icon='cloud', flick=True), ('BULUT 1', 'solid'), 'cloud', 'tek turlar; bir tur sürer, sonra DAĞILIR'),
  ('VİNÇ', 'İstif', 'A', 'TESSEL', dict(kind='land', icon='hook'), ('İNİŞ YERİ', 'line'), dict(kind='next', icon='hook'), ('VİNÇ 2', 'dashed'), dict(kind='event', icon='hook', flick=True), ('VİNÇ 1', 'solid'), 'hook', 'çift turlar; nesne varsa VİNÇ BEKLER'),
  ('YANGIN', 'Yangın', 'B', 'HEADWATER', dict(kind='thin', icon='flame'), ('YIĞIN', 'line'), dict(kind='next', icon='flame'), ('YANAR 2', 'dashed'), dict(kind='event', icon='flame', flick=True), ('YANAR 1', 'solid'), 'flame', 'fitil: değen yığın bir tur sonra yanar'),
  ('DÖKÜM', 'Döküm oluğu', 'B', 'CAIRN', dict(kind='solid', w=2), ('DÖKÜM', 'line'), None, None, None, None, None, 'kalıcı; titremez · tur sonu −1'),
  ('VARİL', 'Varil', 'B', 'EMBER', None, None, dict(kind='next', icon='barrel'), ('VARİL 2', 'dashed'), dict(kind='event', icon='barrel', flick=True), ('VARİL 1', 'solid'), 'barrel', 'fitil; patlama alanı dört yan'),
  ('KABİN', 'Asansör', 'A', 'SOLACE', dict(kind='land', icon='A'), ('DURAK A', 'line'), dict(kind='next', icon='B'), ('KABİN 2', 'dashed'), dict(kind='event', icon='cabin', flick=True), ('KABİN 1', 'solid'), 'cabin', 'çift turlar; durak doluysa KABİN BEKLER'),
  ('BANT', 'Yürüyen yol', 'A', 'EDDY', dict(kind='perm', icon='belt', w=2), ('BANT', 'line'), None, None, None, None, None, 'kalıcı; okun yönü bedelsiz'),
  ('SU', 'Su basmış bölme', 'C', 'QUORUM', dict(kind='flat', pat='wave2'), ('EYLEM YOK', 'line'), None, None, None, None, None, 'kalıcı; birimde EYLEM YOK'),
  ('SOĞUK', 'Soğuk koridor', 'C', 'BOREALIS', dict(kind='flat', pat='lines3'), ('DARBE +1', 'line'), None, None, None, None, None, 'kalıcı; buzdan (çift tarama) ayrı'),
  ('KAYNAK', 'Robot kol', 'B', 'PARAGON', None, None, dict(kind='next'), ('sonraki', 'none'), dict(kind='event', icon='spark', flick=True), ('KAYNAK', 'solid'), 'spark', 'her tur; sonraki kare soluk'),
  ('FIRTINA', 'Ağırlıksızlık ve fırtına', 'B', 'LODESTAR', dict(kind='land', icon='storm'), ('SİPER', 'line'), dict(kind='next', icon='storm'), ('FIRTINA 2', 'dashed'), dict(kind='event', icon='storm', flick=True), ('FIRTINA 1', 'solid'), 'storm', '3 · 6 · 9; süzülme A şeridinde'),
]

def matrix(X0, Y0, rows):
    T = 76; RH = 132; cols = [X0 + 250, X0 + 410, X0 + 570]; gx = X0 + 770
    out = [f'<text x="{X0}" y="{Y0 + 18}" font-family="{MONO}" font-weight="700" font-size="15" fill="#C9A86A" letter-spacing="1.5">KURAL · ŞERİT</text>']
    for i, (h, h2) in enumerate((('KALICI', 'hep açık'), ('GELECEK TUR', '“… 2”'), ('OLAY TURU', '“… 1”'))): out.append(f'<text x="{cols[i] + T / 2}" y="{Y0 + 18}" font-family="{MONO}" font-weight="700" font-size="15" fill="#C9A86A" text-anchor="middle" letter-spacing="1">{h}</text><text x="{cols[i] + T / 2}" y="{Y0 + 38}" font-family="{MONO}" font-size="14" fill="#A89C84" text-anchor="middle">{h2}</text>')
    out.append(f'<text x="{gx + 40}" y="{Y0 + 18}" font-family="{MONO}" font-weight="700" font-size="15" fill="#C9A86A" text-anchor="middle" letter-spacing="1">TUR ŞERİDİ</text><text x="{gx + 40}" y="{Y0 + 38}" font-family="{MONO}" font-size="14" fill="#A89C84" text-anchor="middle">glif</text>')
    out.append(f'<path d="M{X0},{Y0 + 48} H{X0 + 860}" stroke="#C9A86A" stroke-width="2"/>')
    for r, (lab, card, ln, place, p, pc, n, nc, e, ec, g, note) in enumerate(rows):
        L = LANE[ln]; y = Y0 + 64 + r * RH
        out.append(f'<rect x="{X0}" y="{y - 6}" width="6" height="{T + 40}" fill="{L["mark"]}"/>')
        out.append(f'<text x="{X0 + 18}" y="{y + 20}" font-family="{MONO}" font-weight="700" font-size="21" fill="#F2E9CC" letter-spacing="1">{E(lab)}</text>')
        out.append(f'<text x="{X0 + 18}" y="{y + 44}" font-family="{SANS}" font-weight="600" font-size="16" fill="#CFC4AC">{E(card)}</text>')
        out.append(f'<text x="{X0 + 18}" y="{y + 66}" font-family="{SANS}" font-size="15" fill="#A89C84">{E(place)} · şerit {ln} · {E(L["name"].split(" · ")[1].lower())}</text>')
        out.append(f'<foreignObject x="{X0 + 18}" y="{y + 74}" width="226" height="46"><div xmlns="http://www.w3.org/1999/xhtml" style="font: 400 14px/1.25 {SANS}; color: #A89C84">{E(note)}</div></foreignObject>')
        for ci, (tk, ch) in enumerate(((p, pc), (n, nc), (e, ec))):
            cx = cols[ci] + T / 2
            if tk is None: out.append(dash_cell(cx, y + T / 2, '—', 'hep açık' if ci > 0 and g is None else 'yok')); continue
            w = tk.get('w', 1); tx0 = cx - T * w / 2 if w == 1 else cols[ci]; cx = tx0 + T * w / 2
            out.append(tile(tx0, y, T, L, **{k: v for k, v in tk.items()}))
            if ch and ch[1] != 'none': out.append(chip(cx, y + T + 18, ch[0], L, 'solid' if ch[1] == 'solid' else 'dashed' if ch[1] == 'dashed' else 'line'))
            elif ch: out.append(f'<text x="{cx}" y="{y + T + 22}" font-family="{SANS}" font-size="14" fill="#A89C84" text-anchor="middle">{E(ch[0])}</text>')
        # şerit glifi: koyu panelde tur hücresi ve altında glif
        if g:
            out.append(f'<rect x="{gx}" y="{y + 2}" width="80" height="{T + 8}" rx="6" fill="#1D2022" stroke="#3A3F43"/><rect x="{gx + 22}" y="{y + 12}" width="36" height="36" rx="4" fill="none" stroke="{L["ui"]}" stroke-width="2.5"/><text x="{gx + 40}" y="{y + 36}" font-family="{MONO}" font-weight="700" font-size="16" fill="#E9E4D6" text-anchor="middle">4</text>' + glyph(g, gx + 40, y + 66, 18, L['ui'], 2.4))
        else: out.append(dash_cell(gx + 40, y + T / 2, '—', 'glif yok'))
    return ''.join(out)

def strip(X, Y, title, N, n, events, L, g, chipT):
    big = N > 6; cs = 26 if big else 36; step = 32 if big else 46; w = 120 + N * step + 20
    out = [f'<rect x="{X}" y="{Y}" width="{w}" height="104" rx="6" fill="#1D2022" stroke="#3A3F43"/><text x="{X + 16}" y="{Y + 24}" font-family="{MONO}" font-weight="700" font-size="14" fill="#8E949A" letter-spacing="1.5">{E(title)}</text>',
           f'<text x="{X + 16}" y="{Y + 66}" font-family="{MONO}" font-weight="700" font-size="30" fill="#E9E4D6">{n}/{N}</text>']
    x0 = X + 110
    for i in range(1, N + 1):
        bx = x0 + (i - 1) * step; by = Y + 36; st = 'done' if i < n else 'cur' if i == n else 'last' if i > N - 2 else 'next'
        fill = '#E9E4D6' if st == 'cur' else 'none'; strokeC = '#4A4F53' if st == 'done' else '#EF4B3C' if st == 'last' else '#3D7BE0' if st == 'next' else '#E9E4D6'
        dash = ' stroke-dasharray="4,3"' if st == 'last' else ''
        tc = '#14181A' if st == 'cur' else '#4A4F53' if st == 'done' else '#EF4B3C' if st == 'last' else '#8CB4FF'
        out.append(f'<rect x="{bx}" y="{by}" width="{cs}" height="{cs}" rx="3" fill="{fill}" stroke="{strokeC}" stroke-width="1.6"{dash}/><text x="{bx + cs / 2}" y="{by + cs / 2 + 5}" font-family="{MONO}" font-weight="700" font-size="{13 if big else 15}" fill="{tc}" text-anchor="middle">{i}</text>')
        if i in events:
            op = .45 if i < n else 1; out.append(f'<g opacity="{op}">' + glyph(g, bx + cs / 2, by + cs + 14, 15, L['ui'], 2.2) + '</g>')
            if i == n: out.append(f'<rect x="{bx - 4}" y="{by - 4}" width="{cs + 8}" height="{cs + 8}" rx="5" fill="none" stroke="{L["ui"]}" stroke-width="2.5"/>')
    if chipT: out.append(chip(X + w - 70, Y + 22, chipT, L, 'solid', 12))
    return ''.join(out), w

def floatbox(X, Y, title, mode):
    """Yukarıdan 7×2 pafta: İtki (İ) A'yı doğuya iter; süzülme yolu (A şeridi), varış çift çerçevesi, çarpma yıldızı ve 1+1 çipi."""
    LA = LANE['A']; c = 44; out = [f'<text x="{X}" y="{Y - 12}" font-family="{MONO}" font-weight="700" font-size="16" fill="#F2E9CC" letter-spacing="1">{E(title)}</text>']
    for i in range(8):
        for j in range(2): out.append(f'<rect x="{X + i * c}" y="{Y + j * c}" width="{c}" height="{c}" fill="{FLOOR}" stroke="#B9B5AC"/>')
    out.append(f'<rect x="{X + 8 * c}" y="{Y - 6}" width="12" height="{2 * c + 12}" fill="#5C6266"/>')  # duvar
    row = Y + 0.5 * c
    def disc(i, t, col, bg='#fff'): return f'<circle cx="{X + (i + .5) * c}" cy="{row}" r="{c * .34}" fill="{bg}" stroke="{col}" stroke-width="3"/><text x="{X + (i + .5) * c}" y="{row + 6}" font-family="{MONO}" font-weight="800" font-size="17" fill="{col}" text-anchor="middle">{t}</text>'
    out.append(f'<path d="M{X + 1.95 * c},{row} H{X + 2.62 * c}" stroke="#EF4B3C" stroke-width="3"/><path d="M{X + 2.62 * c},{row - 6} l8,6 l-8,6Z" fill="#EF4B3C"/>')
    end = 7 if mode == 'wall' else 6
    for i in range(4, end): out.append(tile(X + i * c, Y, c, LA, kind='preview') + glyph('float', X + (i + .5) * c, row, c * .5, LA['ink'], 2.4))
    out.append(tile(X + end * c, Y, c, LA, kind='land'))
    out.append(disc(3, 'A', '#1A4789'))
    out.append(f'<text x="{X + 3.5 * c}" y="{Y + 1.5 * c + 6}" font-family="{SANS}" font-size="13" fill="#5E584C" text-anchor="middle">önce</text>')
    if mode == 'wall': sx = X + 8 * c - 2; lab = 'ÇARPAR 1'; sub = 'duvar hasar almaz'
    elif mode == 'unit': out.append(disc(7, 'R', '#EF4B3C', '#2A1714')); sx = X + 7 * c; lab = 'ÇARPAR 1+1'; sub = 'itilen 1 + çarpılan 1'
    else: out.append(f'<rect x="{X + 7 * c + 7}" y="{Y + 7}" width="{c - 14}" height="{c - 14}" fill="#4E5A3A" stroke="#2F3524" stroke-width="2"/>'); sx = X + 7 * c; lab = 'ÇARPAR 1+1'; sub = 'itilen 1 + nesne 1'
    out.append(f'<circle cx="{sx}" cy="{row}" r="13" fill="#fff"/>' + glyph('star', sx, row, 30, LA['ink'], 2.6))
    out.append(chip(X + (end + .5) * c, Y + 1.5 * c + 4, lab, LA, 'solid', 13))
    out.append(f'<text x="{X + 8 * c + 24}" y="{Y + 1.5 * c + 9}" font-family="{SANS}" font-size="15" fill="#CFC4AC">{E(sub)}</text>')
    if mode == 'wall':  # İtki geri teper: 0. sütuna kesik kırmızı ok ve varış çerçevesi
        out.append(f'<rect x="{X + 4}" y="{Y + 4}" width="{c - 8}" height="{c - 8}" fill="none" stroke="#EF4B3C" stroke-width="2" stroke-dasharray="5,3"/><path d="M{X + 1.2 * c},{row + 12} H{X + .62 * c}" stroke="#EF4B3C" stroke-width="3" stroke-dasharray="5,3"/><path d="M{X + .62 * c},{row + 6} l-8,6 l8,6Z" fill="#EF4B3C"/>')
        out.append(f'<text x="{X + 4}" y="{Y + 1.5 * c + 6}" font-family="{MONO}" font-weight="700" font-size="12" fill="#C2352A">GERİ TEPER</text>')
    out.append(disc(1, 'İ', '#EF4B3C', '#2A1714'))
    return ''.join(out)

def build():
    W = 1920; H = 2160; P = []
    # başlık
    P.append(f'<text x="40" y="58" font-family="\'Courier Prime\', monospace" font-weight="700" font-size="34" fill="#F2E9CC" letter-spacing="1">ŞART İŞARETLERİ · BİLEŞEN SAYFASI · EK 3</text>')
    P.append(f'<text x="1880" y="44" font-family="{SANS}" font-weight="500" font-size="18" fill="#CFC4AC" text-anchor="end">On üç kural; kalıcı, gelecek tur (“… 2”) ve olay turu (“… 1”) hâlleri;</text><text x="1880" y="68" font-family="{SANS}" font-weight="500" font-size="18" fill="#CFC4AC" text-anchor="end">tur şeridi glifleri; şart renk ailesi (öneri); süzülme yolu ve çarpma.</text>')
    P.append('<path d="M40,84 H1880" stroke="#C9A86A" stroke-width="2"/>')
    # renk ailesi
    Y = 108; P.append(f'<text x="40" y="{Y + 16}" font-family="{MONO}" font-weight="700" font-size="16" fill="#C9A86A" letter-spacing="1.5">ŞART RENK AİLESİ · ÖNERİ (Ek 1 §3 madde 5)</text>')
    rules = {'A': 'VİNÇ · KABİN · BANT · YALPA · KATAR · süzülme', 'B': 'YANGIN · DÖKÜM · VARİL · KAYNAK · FIRTINA', 'C': 'SU · SOĞUK · BULUT'}
    was = {'A': 'oyunda: istif moru → aynen', 'B': 'oyunda: döküm erimiş bakır, fırtına turuncu → B', 'C': 'oyunda: su deniz mavisi, soğuk çelik mavisi → C'}
    de = {'A': 'ΔE00 ekip mavisi 19 · desen ve çip ayırır', 'B': 'ΔE00 en yakın YZ kırmızısı 31', 'C': 'ΔE00 en yakın yürüme mavisi 26'}
    for i, k in enumerate('ABC'):
        L = LANE[k]; X = 40 + i * 620; y0 = Y + 32
        P.append(f'<rect x="{X}" y="{y0}" width="600" height="268" rx="8" fill="#1B1916" stroke="#3A342B"/><rect x="{X}" y="{y0}" width="8" height="268" rx="3" fill="{L["mark"]}"/>')
        P.append(f'<text x="{X + 26}" y="{y0 + 36}" font-family="{MONO}" font-weight="700" font-size="22" fill="#F2E9CC">{E(L["name"])}</text><text x="{X + 26}" y="{y0 + 60}" font-family="{SANS}" font-size="16" fill="#A89C84">{E(L["sub"])}</text>')
        for j, (nm, key) in enumerate((('mürekkep', 'ink'), ('işaret', 'mark'), ('dolgu', 'fill'))):
            sx = X + 26 + j * 120; P.append(f'<rect x="{sx}" y="{y0 + 76}" width="104" height="52" rx="4" fill="{L[key]}" stroke="#00000055"/><text x="{sx}" y="{y0 + 148}" font-family="{MONO}" font-size="14" fill="#CFC4AC">{nm}</text><text x="{sx}" y="{y0 + 166}" font-family="{MONO}" font-weight="700" font-size="14" fill="#EFE6CF">{L[key]}</text>')
        P.append(f'<rect x="{X + 392}" y="{y0 + 76}" width="186" height="96" rx="6" fill="#2A2D30"/>' + chip(X + 485, y0 + 102, 'VİNÇ 1' if k == 'A' else 'YANAR 1' if k == 'B' else 'BULUT 1', L, 'solid', 14) + chip(X + 485, y0 + 144, 'VİNÇ 2' if k == 'A' else 'YANAR 2' if k == 'B' else 'BULUT 2', L, 'dashed', 14))
        P.append(f'<text x="{X + 26}" y="{y0 + 198}" font-family="{SANS}" font-weight="600" font-size="17" fill="#EFE6CF">{E(rules[k])}</text><text x="{X + 26}" y="{y0 + 222}" font-family="{SANS}" font-size="15" fill="#CFC4AC">{E(was[k])}</text><text x="{X + 26}" y="{y0 + 246}" font-family="{SANS}" font-size="15" fill="#A89C84">{E(de[k])}</text>')
    Y = 420
    P.append(f'<foreignObject x="40" y="{Y}" width="1840" height="56"><div xmlns="http://www.w3.org/1999/xhtml" style="font: 400 18px/1.4 {SANS}; color: #E3D7BC">Renk kuralın <b>türünü</b> söyler (hareket, ısı, ortam); <b>kimlik</b> desende ve glifte: aynı şeritteki kurallar şekilden ayrılır. Bakır, turuncu ve çelik mavisi yer tutucuları ahşap, kalkan kahvesi ve yürüme mavisine çok yakın (yaklaşık ΔE00 6–16). Kırmızı yalnız YZ’nin: VİNÇ 1’in titreyen kırmızı çerçevesi şerit mürekkebiyle titrer (öneri).</div></foreignObject>')
    # 13 kural matrisi (iki yarım)
    Y = 500; P.append(f'<text x="40" y="{Y + 4}" font-family="{MONO}" font-weight="700" font-size="16" fill="#C9A86A" letter-spacing="1.5">ON ÜÇ KURAL · TAHTADA ÜÇ HÂL (yukarıdan; tahtada aynı doku zemine yatar)</text>')
    P.append(matrix(40, Y + 20, R13[:7])); P.append(matrix(1000, Y + 20, R13[7:]))
    # hâl dili açıklaması (sağ yarının altı, 6 satırdan kalan yer)
    yy = Y + 20 + 48 + 6 * 132 + 4
    P.append(f'<foreignObject x="1000" y="{yy}" width="880" height="130"><div xmlns="http://www.w3.org/1999/xhtml" style="font: 400 16px/1.4 {SANS}; color: #CFC4AC"><b style="color:#EFE6CF">Hâl dili.</b> Kalıcı: tek çerçeve ve desen (%30). Gelecek tur “… 2”: kesik çerçeve, soluk dolgu, kesik çip. Olay turu “… 1”: çift çerçeve, çapraz tarama, köşe ışınlarıyla titreme, dolu çip. Kural tarafa bakmaz: işaret ekip ve makine için aynı. Hep açık kuralların tur şeridinde glifi yok.</div></foreignObject>')
    # tur şeridi ve süzülme
    Y = 1500; P.append(f'<path d="M40,{Y - 18} H1880" stroke="#3A342B" stroke-width="2"/><text x="40" y="{Y + 8}" font-family="{MONO}" font-weight="700" font-size="16" fill="#C9A86A" letter-spacing="1.5">TUR ŞERİDİ · GLİF ÖNERİSİ</text>')
    s1, w1 = strip(40, Y + 26, 'TUR · İSTİF', 6, 4, [2, 4, 6], LANE['A'], 'hook', None)
    s2, w2 = strip(40, Y + 146, 'TUR · AĞIRLIKSIZLIK VE FIRTINA', 10, 6, [3, 6, 9], LANE['B'], 'storm', 'FIRTINA')
    s3, w3 = strip(40, Y + 266, 'TUR · SÖNDÜRME BULUTU', 10, 5, [1, 3, 5, 7, 9], LANE['C'], 'cloud', None)
    P += [s1, s2, s3]
    P.append(f'<foreignObject x="40" y="{Y + 384}" width="900" height="120"><div xmlns="http://www.w3.org/1999/xhtml" style="font: 400 16px/1.4 {SANS}; color: #CFC4AC">Bugünkü üçgen glif kuralın kendi glifine döner (kanca, yağmur bulutu, yarım daire ve şimşek …); geçmiş olaylar soluk, bu turun olayı şerit renginde halka. Mars’ta “FIRTINA” çipi yerinde kalır; olay adımı son turda işlemez.</div></foreignObject>')
    P.append(f'<text x="1000" y="{Y + 8}" font-family="{MONO}" font-weight="700" font-size="16" fill="#C9A86A" letter-spacing="1.5">AĞIRLIKSIZLIK · SÜZÜLME YOLU VE ÇARPMA (“1+1” dili)</text>')
    P.append(floatbox(1000, Y + 52, 'DUVARA ÇARPAR', 'wall')); P.append(floatbox(1000, Y + 200, 'BİRİME ÇARPAR', 'unit')); P.append(floatbox(1000, Y + 348, 'NESNEYE ÇARPAR', 'obj'))
    P.append(f'<foreignObject x="1000" y="{Y + 470}" width="880" height="150"><div xmlns="http://www.w3.org/1999/xhtml" style="font: 400 16px/1.4 {SANS}; color: #CFC4AC">Yol: ara kareler kesik çerçeve ve iki köşeli ok (A şeridi); varış: çift çerçeve; çarpma: yıldız ve çip. Çip “ÇARPAR n” itilenin, “+1” çarpılanın hasarı. Bir itmede itilen en çok 1 hasar alır (yoldaki kablo da sayılır). Cıvatalı makine yerinde tutar; Çapa’nın çekmesi süzülmez. İtki dronu ağırlıksızlıkta geri teper (kesik kırmızı ok).</div></foreignObject>')
    # İtki glifi
    P.append(f'<text x="40" y="{Y + 530}" font-family="{MONO}" font-weight="700" font-size="16" fill="#C9A86A" letter-spacing="1.5">İMZA GLİFİ · İTKİ DRONU (kısa harf “İ”)</text>')
    gy = Y + 552
    for i, (nm, g) in enumerate((('İTKİ', 'itki'), ('KIRAĞI', 'frost'), ('ZIRHLI', 'armor'))):
        gx = 40 + i * 150; P.append(f'<rect x="{gx}" y="{gy}" width="132" height="70" rx="6" fill="#1D2022" stroke="#3A3F43"/>' + mglyph(g, gx + 34, gy + 35) + f'<text x="{gx + 62}" y="{gy + 41}" font-family="{MONO}" font-weight="700" font-size="14" fill="#E9E4D6">{nm}</text>')
    P.append(f'<foreignObject x="500" y="{gy - 4}" width="440" height="84"><div xmlns="http://www.w3.org/1999/xhtml" style="font: 400 15px/1.35 {SANS}; color: #CFC4AC">İtki: memeden çıkan ok ve iki itki halkası; pervane yok. Kırağı kar tanesi, Zırhlı kalkan plakası taşır: üçü siluetten de ayrılır (MDL-ek3).</div></foreignObject>')
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" style="display: block">{"".join(P)}</svg>'
    return f'<div style="width: {W}px; height: {H}px; background: #141210; overflow: hidden">{svg}</div>', H

def mglyph(g, cx, cy, col='#EF4B3C'):
    o = f'stroke="{col}" stroke-width="2.6" fill="none" stroke-linecap="round" stroke-linejoin="round"'
    if g == 'itki': return f'<path d="M{cx - 14},{cy - 9} L{cx - 4},{cy - 5} V{cy + 5} L{cx - 14},{cy + 9} Z" fill="{col}"/><path d="M{cx - 1},{cy} H{cx + 14}" {o}/><path d="M{cx + 9},{cy - 5} L{cx + 15},{cy} L{cx + 9},{cy + 5}" {o}/><path d="M{cx + 3},{cy - 9} A10,10 0 0 1 {cx + 3},{cy + 9} M{cx + 8},{cy - 13} A15,15 0 0 1 {cx + 8},{cy + 13}" {o} opacity=".7"/>'
    if g == 'frost': return ''.join(f'<path d="M{cx - math.cos(a) * 13:.1f},{cy - math.sin(a) * 13:.1f} L{cx + math.cos(a) * 13:.1f},{cy + math.sin(a) * 13:.1f}" {o}/>' for a in (0, math.pi / 3, 2 * math.pi / 3))
    if g == 'armor': return f'<path d="M{cx},{cy - 13} L{cx + 11},{cy - 8} V{cy + 2} C{cx + 11},{cy + 8} {cx + 5},{cy + 12} {cx},{cy + 14} C{cx - 5},{cy + 12} {cx - 11},{cy + 8} {cx - 11},{cy + 2} V{cy - 8} Z" {o}/>'
    return ''

if __name__ == '__main__':
    body, H = build()
    open(S + 'gen/csart_body.html', 'w', encoding='utf-8').write(body)
    FONTS = "https://fonts.googleapis.com/css2?family=Courier+Prime:wght@400;700&family=Libre+Franklin:wght@400;500;600;700&family=IBM+Plex+Mono:wght@400;500;700&display=swap"
    open(S + 'st/csart_preview.html', 'w', encoding='utf-8').write(f'<!doctype html><html><head><meta charset="utf-8"><link rel="stylesheet" href="{FONTS}"><style>body{{margin:0;background:#141210}}</style></head><body>{body}</body></html>')
    print('ok', H)
