// Baskın efektlerinin renk hesabı. Aynı dosya önizlemede (WebGL) ve oyunda (URP) çalışır; bu yüzden yalnız iki dilin ortak sözdizimi kullanılır.
// Çıkış hep öncarpılmış renk: Blend One OneMinusSrcAlpha. Renkler doğrusal uzayda, 1'in üstü bloom'a gider.
// Dokular sRGB kapalı okunur. Yapraklar: R duman ışığı / 1.5, G karekök(ışıma / Emax), B ısı, A örtücülük.

#ifndef RAID_FX_CORE
#define RAID_FX_CORE

float Ss(float a, float b, float x) { float t = clamp((x - a) / (b - a), 0.0, 1.0); return t * t * (3.0 - 2.0 * t); }

float3 Ramp(float h)
{
    h = clamp(h, 0.0, 1.0) * 4.0;
    float3 c = lerp(_Ramp[0].rgb, _Ramp[1].rgb, clamp(h, 0.0, 1.0));
    c = lerp(c, _Ramp[2].rgb, clamp(h - 1.0, 0.0, 1.0));
    c = lerp(c, _Ramp[3].rgb, clamp(h - 2.0, 0.0, 1.0));
    return lerp(c, _Ramp[4].rgb, clamp(h - 3.0, 0.0, 1.0));
}

// 0 · doku yaprağı. _RectA, _RectB: iki kare; _P0: (kare arası, ışıma × Emax, opaklık, duman ışığı); _P1.x: ısı çarpanı; _Tint: duman rengi
float4 FxSheet(float2 uv)
{
    float4 c = lerp(SAMPLE(_MainTex, _RectA.xy + uv * _RectA.zw), SAMPLE(_MainTex, _RectB.xy + uv * _RectB.zw), _P0.x);
    float3 r = _Tint.rgb * c.r * 1.5 * _P0.w + Ramp(c.b * _P1.x) * c.g * c.g * _P0.y;
    return float4(r, c.a) * _P0.z;
}

// 1 · parlama. _P0: (güç, ısı, örtücülük)
float4 FxGlow(float2 uv)
{
    float k = SAMPLE(_MainTex, uv).r;
    return float4(Ramp(k * 1.25 * _P0.y) * k * _P0.x, clamp(k * _P0.z, 0.0, 1.0));
}

// 2 · uçan iz (mermi, kapsül kuyruğu). uv.x kuyruktan uca. _P0: (güç, hale)
float4 FxStreak(float2 uv)
{
    float u = uv.x, v = abs(uv.y * 2.0 - 1.0);
    float ends = Ss(0.0, 0.75, u) * Ss(1.0, 0.93, u);
    float w = lerp(0.18, 1.0, Ss(0.0, 0.85, u));
    float core = Ss(w * 0.24, w * 0.06, v);
    float q = v / (w * 0.60 + 0.001);
    float halo = exp(-q * q * 2.2);
    float3 r = Ramp(core * 0.95 + halo * 0.38) * (core * 2.8 + halo * 1.25);
    float a = clamp(core + halo * _P0.y * 1.1, 0.0, 1.0);
    return float4(r * _P0.x * ends, a * ends * min(1.0, _P0.x));
}

// 3 · şimşek. _P0: (güç, satır 0-7, dokuda başlangıç, dokuda boy); _P1: (açılma başı, sonu)
float4 FxArc(float2 uv)
{
    float m = Ss(_P1.x - 0.04, _P1.x + 0.04, uv.x) * Ss(_P1.y + 0.04, _P1.y - 0.04, uv.x);
    float4 c = SAMPLE(_MainTex, float2(_P0.z + uv.x * _P0.w, 1.0 - (_P0.y + 1.0 - uv.y) / 8.0));
    float3 r = Ramp(c.r * 0.9 + c.g * 0.40) * (c.r * 3.2 + c.g * 0.9);
    return float4(r * _P0.x * m, clamp(c.a * _P0.x, 0.0, 1.0) * m * 0.85);
}

// 4 · kıvılcım. heat köşeden gelir (1 yeni, 0 sönmüş). _P0.x: güç
float4 FxSpark(float2 uv, float heat)
{
    float v = abs(uv.y * 2.0 - 1.0), u = uv.x;
    float k = Ss(1.0, 0.15, v) * Ss(0.0, 0.55, u) * Ss(1.0, 0.86, u);
    float a = k * Ss(0.0, 0.18, heat);
    return float4(Ramp(heat * (0.55 + 0.55 * k)) * _P0.x * heat * a, a);
}

// 5 · yanık izi. _P0: (opaklık, kor, kor dokusu var mı)
float4 FxDecal(float2 uv)
{
    float4 c = SAMPLE(_MainTex, uv);
    float a = c.a * _P0.x;
    float3 r = pow(max(c.rgb, float3(0.0, 0.0, 0.0)), float3(2.2, 2.2, 2.2)) * a;
    if (_P0.z > 0.5) { float q = SAMPLE(_SecTex, uv).r; r += Ramp(q * _P0.y * 0.8) * q * _P0.y * 1.7; }
    return float4(r, a);
}

// 6 · buz. _P0: (büyüme 0-1.1, opaklık)
float4 FxIce(float2 uv)
{
    float4 c = SAMPLE(_MainTex, uv);
    float g = Ss(_P0.x, _P0.x - 0.10, c.g);
    float edge = Ss(_P0.x - 0.16, _P0.x - 0.02, c.g) * g;
    float a = c.a * g * _P0.y;
    float3 r = lerp(float3(0.30, 0.62, 0.86), float3(0.93, 0.985, 1.0), Ss(0.52, 0.80, c.r));
    r = r * (0.78 + 0.5 * c.a) + float3(0.35, 0.8, 1.1) * edge * 0.9;
    return float4(r * a, a * 0.92);
}

// 7 · karenin parlaması. _P0: (güç, ısı, örtücülük)
float4 FxTile(float2 uv)
{
    float2 p = abs(uv * 2.0 - 1.0);
    float d = max(p.x, p.y);
    float edge = Ss(0.35, 0.98, d);
    float s = Ss(1.0, 0.965, d) * (0.30 + 0.70 * edge * edge);
    return float4(Ramp(_P0.y * (0.35 + 0.65 * edge)) * s * _P0.x, s * _P0.z);
}

// 8 · yer dalgası, 4 × 4 karelik düzlemde. _P0: (yarıçap, güç, kalınlık, artı biçimi)
float4 FxShock(float2 uv)
{
    float2 p = (uv - 0.5) * 4.0;
    float d = length(p);
    float2 q = abs(p);
    float m = _P0.w > 0.5 ? max(Ss(1.5, 1.46, q.x) * Ss(0.5, 0.47, q.y), Ss(1.5, 1.46, q.y) * Ss(0.5, 0.47, q.x)) : 1.0;
    float k = Ss(_P0.x - _P0.z, _P0.x - _P0.z * 0.12, d) * Ss(_P0.x + 0.03, _P0.x, d) * m;
    return float4(Ramp(k) * k * _P0.y, k * min(1.0, _P0.y) * 0.75);
}

// 9 · namlu alevi (4 × 2 çeşit). _P0: (güç, hücre x, hücre y)
float4 FxMuzzle(float2 uv)
{
    float4 q = SAMPLE(_MainTex, _P0.yz + uv * float2(0.25, 0.5));
    return float4(Ramp(q.b) * q.g * q.g * _P0.x, q.a * min(1.0, _P0.x * 0.6));
}

// 10 · nişan ışını. _P0.x: güç
float4 FxLaser(float2 uv)
{
    float k = Ss(1.0, 0.2, abs(uv.y * 2.0 - 1.0));
    return float4(float3(1.0, 0.07, 0.03) * 1.6 * k * _P0.x, k * _P0.x * 0.8);
}

// 11 · havanın hedef halkası: kapanan dört yay ve ortada nokta. _P0.x: 0-1
float4 FxAimRing(float2 uv)
{
    float2 p = uv * 2.0 - 1.0;
    float d = length(p), k = _P0.x;
    float ring = Ss(0.045, 0.02, abs(d - lerp(0.96, 0.30, k * k)));
    ring *= Ss(0.0, 0.12, abs(sin(atan2(p.y, p.x) * 2.0)) - 0.12);
    float o = max(ring, Ss(0.07, 0.04, d)) * (0.35 + 0.65 * k);
    return float4(float3(1.0, 0.10, 0.04) * 1.5 * o, o * 0.9);
}

// 12 · havadaki şeyin gölgesi. _P0.x: koyuluk
float4 FxShadow(float2 uv) { return float4(0.0, 0.0, 0.0, _P0.x * Ss(1.0, 0.1, length(uv * 2.0 - 1.0))); }

// 13 · kalkan kubbesi. Birim küre: n nesne uzayında yön, facing kameraya dönüklük (0 kenar, 1 yüz). _P0: (güç, açılma 0-1.6); _Tint: renk
float HexDist(float2 p) { p = abs(p); return max(dot(p, float2(0.5, 0.8660254)), p.x); }
float2 HexWrap(float2 x, float2 y) { return x - y * floor(x / y); }
float4 FxDome(float3 n, float facing)
{
    if (facing < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 uv = float2(atan2(n.z, n.x) * 3.8197, n.y * 4.6);
    float2 r = float2(1.0, 1.7320508), h = r * 0.5;
    float2 a = HexWrap(uv, r) - h, b = HexWrap(uv - h, r) - h;
    float2 g = dot(a, a) < dot(b, b) ? a : b;
    float2 id = uv - g;
    float line1 = Ss(0.075, 0.02, 0.5 - HexDist(g));
    float rnd = frac(sin(dot(id, float2(12.98, 78.23))) * 43758.5);
    float rim = pow(clamp(1.0 - abs(facing), 0.0, 1.0), 2.2);
    float open = Ss(0.0, 0.25, _P0.y * 1.6 - (1.0 - n.y) - rnd * 0.3);
    float o = (line1 * 0.95 + rim * 0.85 + 0.13 + 0.22 * rnd) * open * _P0.x;
    return float4(lerp(_Tint.rgb, float3(1.0, 0.86, 0.78), line1 * 0.55) * 1.5 * o, clamp(o * 0.62, 0.0, 1.0));
}

// 14 · levyenin savruluşu. _P0.x: 0-1.75; _Tint: tarafın rengi
float4 FxSwipe(float2 uv)
{
    float k = _P0.x, u = uv.x, v = uv.y;
    float b = Ss(k - 0.75, k, u) * Ss(k + 0.02, k - 0.02, u);
    float o = b * Ss(0.0, 0.5, v) * Ss(1.0, 0.86, v);
    float3 c = lerp(_Tint.rgb, float3(1.0, 1.0, 1.0), Ss(0.6, 1.0, v * b));
    return float4(c * 1.7 * o, o * 0.7);
}

float4 RaidFx(float mode, float2 uv, float heat, float3 dir, float facing)
{
    if (mode < 0.5) return FxSheet(uv);
    if (mode < 1.5) return FxGlow(uv);
    if (mode < 2.5) return FxStreak(uv);
    if (mode < 3.5) return FxArc(uv);
    if (mode < 4.5) return FxSpark(uv, heat);
    if (mode < 5.5) return FxDecal(uv);
    if (mode < 6.5) return FxIce(uv);
    if (mode < 7.5) return FxTile(uv);
    if (mode < 8.5) return FxShock(uv);
    if (mode < 9.5) return FxMuzzle(uv);
    if (mode < 10.5) return FxLaser(uv);
    if (mode < 11.5) return FxAimRing(uv);
    if (mode < 12.5) return FxShadow(uv);
    if (mode < 13.5) return FxDome(normalize(dir), facing);
    return FxSwipe(uv);
}
#endif
