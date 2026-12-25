// Baskına geçişin CRT görüntüsü (fragman V4'ün reconstruct() işlevi, tek geçişte).
// p: 1920 × 1080 biriminde piksel, y aşağı doğru. Bütün hesap sRGB 0–1 değerlerle yapılır; doğrusal renk uzayında
// dokular okunurken ve sonuç yazılırken çevrilir (CrtReveal.shader).
//
// Bu dosyayı kullanan yer şunları tanımlar:
//   float2 CRT_DRAWING(float2 p)        çizim katmanı: x tahta (kırmızı), y yazılar (yeşil); dışarısı 0
//   float2 CRT_DRAWING_SOFT(float2 p)   çizim katmanının 3. mip düzeyi (parlama için)
//   float3 CRT_RAID(float2 q)           baskın kamerasının karesi, sRGB
//   float3 CRT_RAID_SOFT(float2 q)      baskın karesinin 3. mip düzeyi, sRGB
//
//   _CrtHalf    yarı ekran, 1080 biriminde (16:9'da 960, 540)
//   _CrtBoard   x ölçek, yz tahtanın merkezi (px)
//   _CrtPlate   xy tahta tabanının merkezi, zw yarı genişlik ve yarı yükseklik (baskın karesinde px)
//   _CrtScanY _CrtFlat _CrtColour _CrtFlash _CrtRollY _CrtLinePhase _CrtGlitch _CrtFrame   → CrtRevealTimeline

float CrtHash(uint x, uint y, uint z)
{
    uint h = x * 374761393u + y * 668265263u + z * 2246822519u;
    h = (h ^ (h >> 13)) * 1274126177u;
    h = h ^ (h >> 16);
    return (float)(h & 16777215u) / 16777215.0;
}

// −1…1, ortada yoğun
float CrtNoise(uint x, uint y, uint z)
{
    return CrtHash(x, y, z) + CrtHash(x, y, z + 7919u) - 1.0;
}

float CrtLuma(float3 c)
{
    return c.x * 0.299 + c.y * 0.587 + c.z * 0.114;
}

// Baskın karesinin içi 1, dışı 0
float CrtInside(float2 q)
{
    return step(abs(q.x - 960.0), _CrtHalf.x) * step(abs(q.y - 540.0), _CrtHalf.y);
}

// Gerçek tahtanın fosfor hâli: kenarlar parlak, yüzeyler sönük, koyu zemin karanlık
float CrtPlateSignal(float2 q)
{
    float a = CrtLuma(CRT_RAID(q + float2(-0.75, -0.75)));
    float b = CrtLuma(CRT_RAID(q + float2(0.75, -0.75)));
    float c = CrtLuma(CRT_RAID(q + float2(-0.75, 0.75)));
    float d = CrtLuma(CRT_RAID(q + float2(0.75, 0.75)));
    float edge = abs(a - d) + abs(b - c);
    float lum = (a + b + c + d) * 0.25;
    return (smoothstep(0.07, 0.26, edge) * 0.46 + max(0.0, lum - 0.07) * 0.46) * CrtInside(q);
}

float3 CrtReveal(float2 p)
{
    // Geniş ve yüksek ekranlarda p eksiye iner; rastgelelik için kaydırılır
    uint px = (uint)(p.x + 4096.0);
    uint py = (uint)(p.y + 4096.0);
    uint frame = (uint)_CrtFrame;
    float2 mid = float2(960.0, 540.0);
    float2 n = float2((p.x - mid.x) / _CrtHalf.x, (p.y - mid.y) / _CrtHalf.y);
    float r = n.x * n.x + n.y * n.y;
    float shade = 1.0 - 0.13 * r - 0.205 * n.x * n.x * n.y * n.y;
    float corner = pow(abs(n.x), 14.0) + pow(abs(n.y), 14.0);
    float tube = 1.0 - smoothstep(0.87, 0.995, corner);

    // Bombe ve satır titremesi
    float bend = lerp(1.01 - 0.006 * r, 1.0, _CrtFlat);
    float shift = 0.5 * CrtNoise(3u, py, frame);
    if (_CrtGlitch > 0.5)
    {
        for (uint i = 0u; i < 5u; i++)
        {
            float from = 20.0 + CrtHash(11u, i, frame) * 1000.0;
            float rows = 3.0 + CrtHash(12u, i, frame) * 31.0;
            if (p.y >= from && p.y < from + rows) shift += (CrtHash(13u, i, frame) * 2.0 - 1.0) * 32.0;
        }
    }
    float2 s = float2(mid.x + n.x * _CrtHalf.x * bend + shift, mid.y + n.y * _CrtHalf.y * bend);

    // Çizim
    float2 draw = CRT_DRAWING(s);
    float2 a = CRT_DRAWING_SOFT(s + float2(-7.0, -7.0));
    float2 b = CRT_DRAWING_SOFT(s + float2(7.0, -7.0));
    float2 c = CRT_DRAWING_SOFT(s + float2(-7.0, 7.0));
    float2 d = CRT_DRAWING_SOFT(s + float2(7.0, 7.0));
    float board = draw.x;
    float halo = 0.25 * (a.x + b.x + c.x + d.x);

    // Tarama: çizginin üstünde çizilen tahtanın yerini gerçek tahta alır; yazılara dokunmaz
    float2 q = float2((s.x - _CrtBoard.y) / _CrtBoard.x + mid.x, (s.y - _CrtBoard.z) / _CrtBoard.x + mid.y);
    if (_CrtScanY > -900.0)
    {
        float plate = smoothstep(1.03, 1.0, abs(q.x - _CrtPlate.x) / _CrtPlate.z + abs(q.y - _CrtPlate.y) / _CrtPlate.w);
        float done = smoothstep(-5.0, 45.0, _CrtScanY - s.y) * 0.89;
        if (done > 0.0)
        {
            board = lerp(board, CrtPlateSignal(q), done);
            halo = lerp(halo, max(0.0, CrtLuma(CRT_RAID_SOFT(q)) - 0.07) * 0.62 * CrtInside(q), done);
        }
        float bar = (s.y - _CrtScanY) / 11.0;
        board += 0.243 * exp(-bar * bar) * plate;
    }
    float signal = board + draw.y;
    halo += 0.25 * (a.y + b.y + c.y + d.y);

    // Tarama çizgileri, yuvarlanan bant, karıncalanma
    float light = (signal * 0.86 + halo * 0.52) * (1.0 + 0.103 * sin(p.y * 1.75 - _CrtLinePhase)) * shade;
    float coarse = CrtNoise(px / 2u, py / 2u, frame + 101u) * 1.7;
    float fine = CrtNoise(px, py, frame + 211u) * 2.45;
    float roll = (p.y - _CrtRollY) / 34.0;
    light += (0.79 + coarse * 0.41) * 0.047 * exp(-roll * roll);
    light += coarse * 0.0157 + fine * 0.0196;
    float tone = (light + 0.0706 + (1.0 - shade) * 0.051) * (0.38 + 0.62 * tube);
    float3 crt = saturate(float3(tone * 0.515, tone + 0.008, tone * 0.72 + 0.004));

    // Renk yukarıdan aşağı gelir; gerçek kare bombesiz okunur, sonunda ekranla birebirdir
    float colour = smoothstep(0.0, 1.0, _CrtColour - 0.08 * (n.y + 1.0));
    if (colour <= 0.0) return crt;
    float2 flat = float2((p.x - _CrtBoard.y) / _CrtBoard.x + mid.x, (p.y - _CrtBoard.z) / _CrtBoard.x + mid.y);
    // Kare küçükken dışarıda kalan yer köşenin zemin rengi
    float3 raid = lerp(CRT_RAID(float2(966.0 - _CrtHalf.x, 546.0 - _CrtHalf.y)), CRT_RAID(flat), CrtInside(flat));
    return saturate(lerp(crt, raid, colour) + float3(_CrtFlash, _CrtFlash, _CrtFlash));
}
