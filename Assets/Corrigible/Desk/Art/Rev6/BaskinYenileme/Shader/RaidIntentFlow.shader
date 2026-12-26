// Niyet okunun gövdesi (RaidIntentLayer, ekran katmanı): krem kenar, içinde hedefe akan açık kırmızı çentikler.
// uv0: x baştan uzaklık (px), y kesitte −1..1, z okun boyu (px), w şerit mi (1). Köşe rengi okun rengi; α soluk ok için düşer.
// Şerit olmayan her şey (uç, kalkan, kopya, iptal, kural çizgisi) w = 0 ile kendi köşe rengiyle çizilir.
Shader "Corrigible/RaidIntentFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Edge ("Kenar", Color) = (0.957, 0.918, 0.847, 1)
        _Speed ("Akış (çentik/sn)", Float) = 0.9
        _Step ("Çentik aralığı (px)", Float) = 52
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Edge; float _Speed, _Step;

            struct Attributes { float4 vertex : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };

            Varyings Vert(Attributes v) { Varyings o; o.position = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; return o; }

            float Sm(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3 - 2 * t); }

            float4 Frag(Varyings i) : SV_Target
            {
                if (i.uv.w < 0.5) return i.color;
                float s = i.uv.x, v = abs(i.uv.y), aa = fwidth(i.uv.y) * 0.75;
                float edge = Sm(0.80 - aa, 0.80 + aa, v) * Sm(1 + aa, 1 - aa, v), body = Sm(0.80 + aa, 0.80 - aa, v);
                float d = frac((s - v * 11) / _Step - _Time.y * _Speed), notch = Sm(0, 0.10, d) * Sm(0.42, 0.32, d);
                // Tasarımın tuvali sRGB'de, oyun doğrusal karıştırır: gövdenin koyuluğu ve kapsaması hedefin karesine göre (hedef/ekran_1)
                float3 dark = pow(max(i.color.rgb, 0), 1.35) * 0.79, bright = lerp(i.color.rgb, float3(1, 0.80, 0.70), 0.38) * 0.87;
                float3 c = lerp(dark, bright, notch) * body + _Edge.rgb * edge;
                float a = saturate(body * (0.93 + 0.07 * notch) + edge * 0.95) * Sm(0, 0.22 * max(i.uv.z, 1), s);
                return float4(c, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
