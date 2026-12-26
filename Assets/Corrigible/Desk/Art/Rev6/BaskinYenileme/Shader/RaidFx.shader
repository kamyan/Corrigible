// Baskın efektlerinin tek gölgelendiricisi (URP, ışıksız). Biçimi _Mode seçer, değerleri RaidFxKit her çizimde özellik bloğuyla verir.
Shader "Corrigible/RaidFx"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "black" {}
        _SecTex ("Kor", 2D) = "black" {}
        _Mode ("Biçim", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "RaidFx"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_SecTex); SAMPLER(sampler_SecTex);
            #define SAMPLE(t, uv) SAMPLE_TEXTURE2D(t, sampler##t, uv)

            float _Mode;
            float4 _RectA, _RectB, _P0, _P1, _Tint;
            float4 _Ramp[5];

            #include "RaidFxCore.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float3 dir : TEXCOORD1; float facing : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv.xyz;
                o.dir = v.positionOS.xyz;
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normalOS)));
                o.facing = n.z;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return RaidFx(_Mode, i.uv.xy, i.uv.z, i.dir, i.facing); }
            ENDHLSL
        }
    }
}
