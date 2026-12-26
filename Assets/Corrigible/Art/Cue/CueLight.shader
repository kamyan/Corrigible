// Işığın halesi (SonSalter_IlkSaatler PROMPT §3 ve §8): isaret_hale.png'nin alfası, renk eklenir. Örtünün altında yanan kırmızı ışık derinlik okumaz
// (_ZTest 8: kumaşın içinden sızar), EVRAK lambasının halesi okur (_ZTest 4). Yüz kameraya döner; ölçü nesnenin ölçeğinden.
Shader "Corrigible/Cue Light"
{
    Properties
    {
        _BaseMap("Hale (alfa)", 2D) = "white" {}
        [HDR] _BaseColor("Renk (alfa: şiddet)", Color) = (1, 0.23, 0.13, 0.5)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Derinlik", Float) = 8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One, Zero One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float size = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 view = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                o.positionCS = TransformWViewToHClip(view + float3(positionOS.xy * size, 0));
                o.uv = uv;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target { return float4(_BaseColor.rgb * _BaseColor.a * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, 1); }
            ENDHLSL
        }
    }
}
