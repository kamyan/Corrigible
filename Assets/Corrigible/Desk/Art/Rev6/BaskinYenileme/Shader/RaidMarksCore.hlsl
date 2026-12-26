// Zemin işaretlerinin çizimi: tahtanın tamamı tek dörtgen, kareler iki küçük dokudan (8 × 8, Point) okunur. Aynı dosya önizlemede de çalıştı.
// _CellsA: R yürüme alanı, G yetenek hedefi, B yeteneğin alanı, A vurulacak kare. _CellsB: R nişan alınan kare, G yol (1 kuzey, 2 doğu, 4 güney,
// 8 batı; 255'e bölünmüş), B uyanma yeri, A seçili kişi. uv: sütun ve satır, 0-8 (satır aşağı büyür). Çıkış öncarpılmış.

#ifndef RAID_MARKS_CORE
#define RAID_MARKS_CORE

float Ms(float a, float b, float x) { float t = clamp((x - a) / (b - a), 0.0, 1.0); return t * t * (3.0 - 2.0 * t); }
float Inside(float2 c) { return step(0.0, c.x) * step(0.0, c.y) * step(c.x, 7.0) * step(c.y, 7.0); }
float CellA(float2 c, float4 channel) { return Inside(c) * step(0.5, dot(CELLS(_CellsA, c), channel)); }
float4 Over(float4 under, float3 color, float a) { a = clamp(a, 0.0, 1.0); return float4(under.rgb * (1.0 - a) + color * a, under.a * (1.0 - a) + a); }
float Corner(float a, float b, float r) { return a < r && b < r ? r - length(float2(r - a, r - b)) : min(a, b); }
float Band(float d, float halfWidth, float aa) { return Ms(halfWidth + aa, halfWidth - aa, abs(d)); }
float Segment(float2 p, float2 a, float2 b) { float2 d = b - a; float t = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return length(p - a - d * t); }

// Karenin içinden dış hatta uzaklık (içeride artı). Komşusu da işaretli kenar yoktur: alan tek parça okunur.
float Region(float2 c, float2 p, float4 channel, float inset, float r)
{
    float l = CellA(c + float2(-1.0, 0.0), channel), e = CellA(c + float2(1.0, 0.0), channel), t = CellA(c + float2(0.0, -1.0), channel), b = CellA(c + float2(0.0, 1.0), channel);
    float dl = l > 0.5 ? 9.0 : p.x - inset, de = e > 0.5 ? 9.0 : 1.0 - p.x - inset, dt = t > 0.5 ? 9.0 : p.y - inset, db = b > 0.5 ? 9.0 : 1.0 - p.y - inset;
    float d = min(min(Corner(dl, dt, r), Corner(de, dt, r)), min(Corner(dl, db, r), Corner(de, db, r)));
    if (l * t > 0.5 && CellA(c + float2(-1.0, -1.0), channel) < 0.5) d = min(d, length(p) - inset);
    if (e * t > 0.5 && CellA(c + float2(1.0, -1.0), channel) < 0.5) d = min(d, length(float2(1.0 - p.x, p.y)) - inset);
    if (l * b > 0.5 && CellA(c + float2(-1.0, 1.0), channel) < 0.5) d = min(d, length(float2(p.x, 1.0 - p.y)) - inset);
    if (e * b > 0.5 && CellA(c + float2(1.0, 1.0), channel) < 0.5) d = min(d, length(1.0 - p) - inset);
    return d;
}

// Alan: ince dolgu, kenarda içe doğru sönen ışık, tek dış çizgi
float AreaInk(float d, float fill, float glow, float reach, float line1, float width, float aa)
{
    float body = Ms(-aa, aa, d), ink = fill * body;
    ink = ink + (1.0 - ink) * glow * body * exp(-max(d, 0.0) / reach);
    return ink + (1.0 - ink) * line1 * Band(d, width, aa);
}

// Köşe ayraçları
float Brackets(float2 p, float inset, float arm, float width, float aa)
{
    float2 q = min(p, 1.0 - p), o = float2(inset, inset);
    return Ms(width + aa, width - aa, min(Segment(q, o, o + float2(arm, 0.0)), Segment(q, o, o + float2(0.0, arm))));
}

float4 RaidMarks(float2 uv, float time)
{
    float2 c = floor(uv), p = uv - c;
    if (Inside(c) < 0.5) return float4(0.0, 0.0, 0.0, 0.0);
    float aa = max(fwidth(uv.x), fwidth(uv.y)) * 0.75;
    float4 a = CELLS(_CellsA, c), b = CELLS(_CellsB, c), o = float4(0.0, 0.0, 0.0, 0.0);
    float2 m = p - 0.5; float r = length(m);

    // 1 · yürüme alanı
    if (a.r > 0.5) o = Over(o, _MoveColor.rgb, AreaInk(Region(c, p, float4(1.0, 0.0, 0.0, 0.0), 0.045, 0.13), 0.15, 0.34, 0.085, 0.95, 0.015, aa));

    // 2 · vurulacak kare: kırmızı iç ışık, dört kenardan içeri bakan ok
    if (a.a > 0.5)
    {
        float d = min(min(Corner(p.x - 0.055, p.y - 0.055, 0.10), Corner(0.945 - p.x, p.y - 0.055, 0.10)), min(Corner(p.x - 0.055, 0.945 - p.y, 0.10), Corner(0.945 - p.x, 0.945 - p.y, 0.10)));
        o = Over(o, _ThreatColor.rgb, AreaInk(d, 0.16, 0.46, 0.11, 0.95, 0.015, aa));
        float2 q = abs(m); float s = max(q.x, q.y), t = min(q.x, q.y);
        o = Over(o, _ThreatColor.rgb, 0.95 * Ms(-aa, aa, min((s - 0.30) * 0.594 - t * 0.804, 0.415 - s)));
    }

    // 3 · yeteneğin alanı (EMP, patlama)
    if (a.b > 0.5) o = Over(o, _EffectColor.rgb, AreaInk(Region(c, p, float4(0.0, 0.0, 1.0, 0.0), 0.045, 0.13), 0.20, 0.50, 0.12, 1.0, 0.020, aa));

    // 4 · yeteneğin hedefi: ayraç; nişan alınan kare: kalın beyaz ayraç
    float box = Ms(0.5 - 0.07 + aa, 0.5 - 0.07 - aa, max(abs(m.x), abs(m.y)));
    if (a.g > 0.5) { o = Over(o, _TargetColor.rgb, 0.08 * box); o = Over(o, _TargetColor.rgb, Brackets(p, 0.07, 0.24, 0.0225, aa)); }
    if (b.r > 0.5) { o = Over(o, _AimColor.rgb, 0.20 * box); o = Over(o, _AimColor.rgb, Brackets(p, 0.07, 0.24, 0.0275, aa)); }

    // 5 · yol: kareden kareye eşit aralıklı noktalar, yürüyüş yönünde akar
    float code = floor(b.g * 255.0 + 0.5);
    if (code > 0.5)
    {
        float dots = 9.0;
        for (int i = 0; i < 4; i++)
        {
            float bit = i == 0 ? 1.0 : i == 1 ? 2.0 : i == 2 ? 4.0 : 8.0;
            if (floor(code / bit) - 2.0 * floor(code / (bit * 2.0)) < 0.5) continue;
            float along = i == 0 ? -m.y : i == 1 ? m.x : i == 2 ? m.y : -m.x, across = i == 0 || i == 2 ? m.x : m.y;
            float step1 = clamp(floor(along * 6.0), 0.0, 2.0);
            dots = min(dots, length(float2(along - (step1 + 0.5) / 6.0, across)));
        }
        o = Over(o, _PathShade.rgb, _PathShade.a * Ms(0.085, 0.035, dots));
        o = Over(o, _PathColor.rgb, Ms(0.0375 + aa, 0.0375 - aa, dots));
    }

    // 6 · uyanma yeri: dönen kesik halka, iki ok
    if (b.b > 0.5)
    {
        float turn = atan2(m.y, m.x) * 1.9099 - time * 0.5, dash = Ms(0.62, 0.56, abs(frac(turn) * 2.0 - 1.0));
        o = Over(o, _ThreatColor.rgb, 0.40 * Ms(0.36, 0.0, r) + 0.03 * Ms(0.36 + aa, 0.36 - aa, r));
        o = Over(o, _ThreatColor.rgb, 0.95 * dash * Band(r - 0.36, 0.015, aa));
        float2 q = float2(abs(m.x), m.y); float v = min(Segment(q, float2(0.0, -0.10), float2(0.10, -0.02)), Segment(q, float2(0.0, 0.06), float2(0.10, 0.14)));
        o = Over(o, _ThreatColor.rgb, 0.95 * Ms(0.02 + aa, 0.02 - aa, v));
    }

    // 7 · seçili kişi
    if (b.a > 0.5) o = Over(o, _SelectColor.rgb, Band(r - 0.445, 0.0325, aa));
    return o;
}
#endif
