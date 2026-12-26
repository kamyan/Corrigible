// CRT ekranının sinyalsiz zemini: karıncalanma, yuvarlanan bant, köşe koyuluğu ve fosforun rengi. Baskına geçiş (CrtRevealCore.hlsl) ve baskının
// arka planı (CrtStatic.shader) aynı hesabı kullanır. p: 1920 × 1080 biriminde piksel, y aşağı; değerler sRGB 0–1.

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

// Köşelere doğru koyulaşma; n: ekranın ortasından −1…1
float CrtShade(float2 n)
{
    float r = n.x * n.x + n.y * n.y;
    return 1.0 - 0.13 * r - 0.205 * n.x * n.x * n.y * n.y;
}

// Yuvarlanan bant ve karıncalanmanın ışığı
float CrtStaticLight(float2 p, uint frame, float rollY)
{
    // Geniş ve yüksek ekranlarda p eksiye iner; rastgelelik için kaydırılır
    uint px = (uint)(p.x + 4096.0);
    uint py = (uint)(p.y + 4096.0);
    float coarse = CrtNoise(px / 2u, py / 2u, frame + 101u) * 1.7;
    float fine = CrtNoise(px, py, frame + 211u) * 2.45;
    float roll = (p.y - rollY) / 34.0;
    return (0.79 + coarse * 0.41) * 0.047 * exp(-roll * roll) + coarse * 0.0157 + fine * 0.0196;
}

float CrtTone(float light, float shade)
{
    return light + 0.0706 + (1.0 - shade) * 0.051;
}

float3 CrtPhosphor(float tone)
{
    return saturate(float3(tone * 0.515, tone + 0.008, tone * 0.72 + 0.004));
}
