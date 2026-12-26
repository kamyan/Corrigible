// Baskın tahtasının zemin işaretleri (URP, ışıksız, öncarpılmış). Dörtgenin uv'si 0-8: x sütun, y satır.
Shader "Corrigible/RaidMarks"
{
    Properties
    {
        [NoScaleOffset] _CellsA ("Kareler A", 2D) = "black" {}
        [NoScaleOffset] _CellsB ("Kareler B", 2D) = "black" {}
        _MoveColor ("Yürüme", Color) = (0.4353, 0.6510, 1, 1)
        _TargetColor ("Hedef", Color) = (0.5294, 0.9059, 0.6706, 1)
        _EffectColor ("Yeteneğin alanı", Color) = (0.3765, 0.7451, 1, 1)
        _AimColor ("Nişan", Color) = (0.9137, 0.9686, 1, 1)
        _ThreatColor ("Tehdit", Color) = (0.9373, 0.2941, 0.2353, 1)
        _PathColor ("Yol", Color) = (0.9137, 0.9451, 1, 1)
        _PathShade ("Yolun gölgesi", Color) = (0.0784, 0.1961, 0.4314, 0.55)
        _SelectColor ("Seçili", Color) = (0.9608, 0.8392, 0.2745, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "RaidMarks"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CellsA); SAMPLER(sampler_CellsA);
            TEXTURE2D(_CellsB); SAMPLER(sampler_CellsB);
            #define CELLS(t, c) SAMPLE_TEXTURE2D_LOD(t, sampler##t, ((c) + 0.5) / 8.0, 0)

            CBUFFER_START(UnityPerMaterial)
            float4 _MoveColor, _TargetColor, _EffectColor, _AimColor, _ThreatColor, _PathColor, _PathShade, _SelectColor;
            CBUFFER_END

            #include "RaidMarksCore.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target { return RaidMarks(i.uv, _Time.y); }
            ENDHLSL
        }
    }
}
