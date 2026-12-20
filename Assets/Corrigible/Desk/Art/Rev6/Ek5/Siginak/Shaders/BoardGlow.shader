// Ek5-F2b · K4: pano lambasının, panonun hemen üstündeki duvara düşen izi. Duvar, lamba ve çerez değişmeden (Ek5-S125 (b)) duvarın önündeki ince bir
// yüzey arkasındaki rengi çarpar: duvarın kendi dokusu ve kabartması kalır, yalnız ışığı artar. Ekran okumaz, derinlik yazmaz.
//   _ShareMap   çarpan (doğrusal, HDR, ≥ 1; kenarlarında 1'e söner)
//   _ReliefMap  Ek5-F9c: sağ dıştaki betonun kabartması; çarpanın logaritması (128 = 1, 255 = exp(_ReliefRange); dışında 1)
//   _Weight     payın ağırlığı (özellik bloğu, BoardPoseLight): 0 iken çarpan 1, yüzey ayrıca kapalıdır
Shader "Corrigible/K4/BoardGlow"
{
    Properties
    {
        _ShareMap("Işık payı (doğrusal)", 2D) = "white" {}
        _ReliefMap("Duvarın kabartması (log çarpan)", 2D) = "gray" {}
        _ReliefRange("Kabartmanın uç değeri (ln)", Float) = 0
        _Weight("Payın ağırlığı", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-110" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "BoardGlow"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend DstColor Zero, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _ShareMap_ST;
            float4 _ReliefMap_ST;
            float _ReliefRange;
            float _Weight;
            CBUFFER_END
            TEXTURE2D(_ShareMap); SAMPLER(sampler_ShareMap);
            TEXTURE2D(_ReliefMap); SAMPLER(sampler_ReliefMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 share = SAMPLE_TEXTURE2D_LOD(_ShareMap, sampler_ShareMap, i.uv, 0).rgb;
                // Doku 1080p'de 1,5 nokta / piksel: kaydırma olmasa yarım kopya inerdi ve kabartma yumuşardı
                float relief = SAMPLE_TEXTURE2D_BIAS(_ReliefMap, sampler_ReliefMap, i.uv * _ReliefMap_ST.xy + _ReliefMap_ST.zw, -0.6).r;
                share *= exp((relief * 255 - 128) / 127 * _ReliefRange);
                return float4(lerp(float3(1, 1, 1), share, _Weight), 1);
            }
            ENDHLSL
        }
    }
}
