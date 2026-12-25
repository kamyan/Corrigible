Shader "Corrigible/UI/CrtReveal"
{
    // Baskına geçiş (tam ekran RawImage). _MainTex: çizim katmanı (mip'li; kırmızı tahta, yeşil yazılar), _CrtRaid: baskın kamerasının dokusu (mip'li).
    // İki doku da sRGB biçimli olmalı. Hesap CrtRevealCore.hlsl'de.
    Properties
    {
        [PerRendererData] _MainTex ("Cizim", 2D) = "black" {}
        _CrtRaid ("Baskin karesi", 2D) = "black" {}
        _CrtHalf ("Yari ekran", Vector) = (960, 540, 0, 0)
        _CrtBoard ("Olcek, merkez", Vector) = (1, 960, 540, 0)
        _CrtPlate ("Tahta tabani", Vector) = (960, 543, 731, 531)
        _CrtScanY ("Tarama", Float) = -1000
        _CrtFlat ("Duzlesme", Float) = 0
        _CrtColour ("Renk", Float) = 0
        _CrtFlash ("Parlama", Float) = 0
        _CrtRollY ("Bant", Float) = -200
        _CrtLinePhase ("Cizgi evresi", Float) = 0
        _CrtGlitch ("Parazit", Float) = 0
        _CrtFrame ("Kare", Float) = 0
        _CrtVeil ("Acilis perdesi", Float) = 9
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _CrtRaid;
            float4 _MainTex_ST, _CrtHalf, _CrtBoard, _CrtPlate;
            float _CrtScanY, _CrtFlat, _CrtColour, _CrtFlash, _CrtRollY, _CrtLinePhase, _CrtGlitch, _CrtFrame, _CrtVeil;

            // Tam sRGB eğrisi: UnityCG'nin yaklaşık işlevleri son karede 1–2 ton fark bırakır
            float3 ToDisplay(float3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                return c;
                #else
                c = max(c, 0.0);
                return lerp(c * 12.92, 1.055 * pow(max(c, 0.00001), 1.0 / 2.4) - 0.055, step(0.0031308, c));
                #endif
            }

            float3 FromDisplay(float3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                return c;
                #else
                return lerp(c / 12.92, pow((max(c, 0.0) + 0.055) / 1.055, 2.4), step(0.04045, c));
                #endif
            }

            float2 Uv(float2 p)
            {
                return float2((p.x - 960.0) / (2.0 * _CrtHalf.x) + 0.5, 0.5 - (p.y - 540.0) / (2.0 * _CrtHalf.y));
            }

            float Inside(float2 uv)
            {
                return step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
            }

            float2 CRT_DRAWING(float2 p) { float2 uv = Uv(p); return ToDisplay(tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb).rg * Inside(uv); }
            float2 CRT_DRAWING_SOFT(float2 p) { return ToDisplay(tex2Dlod(_MainTex, float4(Uv(p), 0, 3)).rgb).rg; }
            float3 CRT_RAID(float2 q) { return ToDisplay(tex2Dlod(_CrtRaid, float4(Uv(q), 0, 0)).rgb); }
            float3 CRT_RAID_SOFT(float2 q) { return ToDisplay(tex2Dlod(_CrtRaid, float4(Uv(q), 0, 3)).rgb); }

            #include "CrtRevealCore.hlsl"

            struct Input { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Pixel Vert(Input v)
            {
                Pixel o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            float4 Frag(Pixel i) : SV_Target
            {
                float2 p = float2(960.0 + (i.uv.x - 0.5) * 2.0 * _CrtHalf.x, 540.0 + (0.5 - i.uv.y) * 2.0 * _CrtHalf.y);
                float3 c = FromDisplay(CrtReveal(p));
                float veil = smoothstep(0.0, 1.0, _CrtVeil + (1.0 - i.uv.y) * 0.46);
                return float4(c, veil * i.color.a);
            }
            ENDHLSL
        }
    }
}
