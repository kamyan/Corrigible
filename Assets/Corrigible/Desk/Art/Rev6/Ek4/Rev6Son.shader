// Rev6 · Ek 4 · son işlem geçişi (URP 17 / Unity 6, Full Screen Pass Renderer Feature).
// Tasarım karelerinin 2B bitişini birebir yapar; kaynak: kaynak/three/rmenu2.js:349–361 (lens), rtex.js:93–100 (finish).
//   1. Mercek: hafif fıçı bozulması k, kenarlarda renk saçılması ca, siyahlarda kalkma lift (sRGB 0–255 ölçeğinde).
//   2. Kenar yumuşaması: 1,3 px Gauss bulanıklığı, merkezden 0,42H'de %0 → 1,05H'de %80 karışım.
//   3. Vinyet: iki daireli radyal geçiş (merkez (W/2, 0,48H) r 0,32H → merkez (W/2, 0,50H) r 1,02H), siyah, alfa = vig·t.
//   4. Gren: tek renkli düzgün gürültü, overlay karışımı, alfa = grain.
// Kurulum: URP Renderer → Add Renderer Feature → Full Screen Pass Renderer Feature
//   Injection Point: After Rendering Post Processing · Requirements: Color · Pass Material: Rev6Son.mat (bu shader).
//   Volume'de URP Vignette, Film Grain, Lens Distortion, Chromatic Aberration KAPALI olmalı (bu geçiş yapar).
// Sahne/poz başına değerler PROMPT_rev6_ek4.md §2.6 tablosundadır (menü vig 0,46, M1/K9 0,56, M2/MS 0,50, baskın 0,42 mercek yok ...).
// Proje uyarlaması (Ek 4 · E0): değerler malzemede değil, global shader özelliklerindedir (_Rev6Son_K …; C# Rev6Son.Apply,
//   poz karışımı Rev6SonDriver). Malzeme oyunda kirlenmez; sürücü yokken hepsi 0'dır ve geçiş görüntüyü değiştirmez.
//   Hesap paketteki shader'la birebir aynıdır; özellik bağlantısı dışında tek fark vinyetin y yönü (canvas y aşağı, URP texcoord y yukarı).
Shader "Rev6/Son"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            Name "Rev6Son"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Rev6Son_K, _Rev6Son_CA, _Rev6Son_Lift, _Rev6Son_EdgeBlur, _Rev6Son_Vig, _Rev6Son_Grain, _Rev6Son_Seed;
            #define _K _Rev6Son_K
            #define _CA _Rev6Son_CA
            #define _Lift _Rev6Son_Lift
            #define _EdgeBlur _Rev6Son_EdgeBlur
            #define _Vig _Rev6Son_Vig
            #define _Grain _Rev6Son_Grain
            #define _Seed _Rev6Son_Seed

            float3 SrcSRGB(float2 uv)
            {
                float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                #if !UNITY_COLORSPACE_GAMMA
                c = LinearToSRGB(saturate(c));
                #endif
                return c;
            }

            // three: çıktı pikseli d (merkezden), örnek = merkez + d·f·(1 + (ch−1)·ca·r²·4), f = (1 + k·r²)/(1 + k), r² = |d|²/|merkez|²
            float3 Lens(float2 p, float2 res)
            {
                float2 c = res * 0.5; float R2 = dot(c, c); float2 d = p - c; float r2 = dot(d, d) / R2;
                float f = (1.0 + _K * r2) / (1.0 + _K);
                float3 o;
                [unroll] for (int ch = 0; ch < 3; ch++)
                {
                    float fc = f * (1.0 + (ch - 1) * _CA * r2 * 4.0);
                    float2 s = clamp(c + d * fc, 0.5, res - 1.5);
                    o[ch] = SrcSRGB(s / res)[ch];
                }
                float L = _Lift / 255.0;
                return L + o * (1.0 - L);
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(443.897, 441.423) + _Seed * 0.1031);
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }

            // iki daireli radyal geçişte t (canvas createRadialGradient kuralı)
            float RadialT(float2 p, float2 c0, float r0, float2 c1, float r1)
            {
                float2 cd = c1 - c0; float2 pd = p - c0; float dr = r1 - r0;
                float a = dot(cd, cd) - dr * dr; float b = dot(pd, cd) + r0 * dr; float cc = dot(pd, pd) - r0 * r0;
                float disc = max(b * b - a * cc, 0.0);
                float t1 = (b + sqrt(disc)) / a; float t2 = (b - sqrt(disc)) / a;
                float t = max(t1, t2);
                if (r0 + t * dr < 0.0) t = min(t1, t2);
                return t;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 res = _ScreenParams.xy;
                float2 p = i.texcoord * res;
                float3 col = (_K > 0.0 || _CA > 0.0 || _Lift > 0.0) ? Lens(p, res) : SrcSRGB(i.texcoord);

                // kenar yumuşaması (σ ≈ 1,3 px; 3×3 dokunuşla yaklaşık)
                if (_EdgeBlur > 0.5 && _K > 0.0)
                {
                    float3 b = col; float wsum = 1.0;
                    [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        if (x == 0 && y == 0) continue;
                        float2 o = float2(x, y) * 1.3;
                        float w = exp(-dot(o, o) / (2.0 * 1.69));
                        b += Lens(p + o, res) * w; wsum += w;
                    }
                    b /= wsum;
                    float r = length(p - res * 0.5);
                    float m = 0.8 * saturate((r - 0.42 * res.y) / ((1.05 - 0.42) * res.y));
                    col = lerp(col, b, m);
                }

                // vinyet
                if (_Vig > 0.0)
                {
                    // Proje düzeltmesi (Ek 4 · E0): tasarımın geçişi canvas koordinatındadır (y aşağı); URP'de texcoord.y = 0 görüntünün altı.
                    // İç daire merkezin 0,02H üstünde kalsın diye y çevrilir (ölçüm: düz beyaz kare, vinyet 0,56; çevirmeden üst 0,847, alt 0,871).
                    float2 pc = float2(p.x, res.y - p.y);
                    float t = saturate(RadialT(pc, float2(res.x * 0.5, res.y * 0.48), res.y * 0.32, float2(res.x * 0.5, res.y * 0.5), res.y * 1.02));
                    col *= 1.0 - _Vig * t;
                }

                // gren (overlay)
                if (_Grain > 0.0)
                {
                    float s = Hash(floor(p));
                    float3 ov = col < 0.5 ? 2.0 * col * s : 1.0 - 2.0 * (1.0 - col) * (1.0 - s);
                    col = lerp(col, ov, _Grain);
                }

                #if !UNITY_COLORSPACE_GAMMA
                col = SRGBToLinear(saturate(col));
                #endif
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
