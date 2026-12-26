// İşaretin yerdeki dokuları (SonSalter_IlkSaatler PROMPT §2: isaret_is, isaret_hale, isaret_dalga): beyaz dokunun alfası, renk _BaseColor.
// Tasarım sRGB'de karıştırır, tahta HDR'de ve ton eşlemeyle: soluk alfa aydınlık zeminde kaybolur. _Power (1'in altı) onu geri kaldırır.
Shader "Corrigible/Cue Mark"
{
    Properties
    {
        _BaseMap("Doku (alfa)", 2D) = "white" {}
        [HDR] _BaseColor("Renk", Color) = (1, 0.6, 0.18, 1)
        _Power("Alfanın üssü", Range(0.2, 1)) = 0.5
        _Thick("Çizginin kalınlaşması (dokunun payı)", Range(0, 0.05)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "CueMark"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float _Power;
            float _Thick;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                if (_Thick > 0)
                {
                    a = max(a, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv + float2(_Thick, 0)).a);
                    a = max(a, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv - float2(_Thick, 0)).a);
                    a = max(a, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv + float2(0, _Thick)).a);
                    a = max(a, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv - float2(0, _Thick)).a);
                }
                return float4(_BaseColor.rgb, _BaseColor.a * pow(a, _Power));
            }
            ENDHLSL
        }
    }
}
