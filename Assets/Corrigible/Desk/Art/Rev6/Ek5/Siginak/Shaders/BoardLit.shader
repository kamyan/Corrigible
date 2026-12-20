// Ek5-F2b · K4 panosunun mantarı ve çerçevesi: ışıklı yüzey + yumuşak ışık payı haritası. Tasarımın karesinde lambanın altı neredeyse beyaz-sarı,
// bizim lambamızda kahverengi; lamba ve çerez kâğıtların haritasına bağlı olduğu için değişmez, farkı yüzeyin albedosu taşır (Ek5-S125 (b); kâğıtlardaki
// yöntem: BoardPaperLight). Değerler malzemede (Rev6Ek5BoardSurface), burada tasarım değeri yok:
//   _BaseMap, _BumpMap, _ORM  yüzeyin kendi dokusu ve greni (mantar: Leartes atlasının oda kopyası; ORM = örtme, pürüzlülük, metal)
//   _ShareMap                 panoya yayılan pay (mantarda iç alan, çerçevede dış kutu) (doğrusal, HDR, kanal başına); yeri _ShareMap_ST ile UV0'dan
//   _K4BoardLight             payın ağırlığı, genel (global) değer: 0 pay yok, yüzey Ek 4'teki gibi; 1 K4 pozu. Yalnız BoardPoseLight yazar
// Ağırlık 0 iken hesap Leartes S_SimpleAsset'inkiyle (mantar) ve dokusuz URP/Lit'inkiyle (çerçeve) aynıdır: öbür pozlar değişmez. Işık hesabı URP'nin
// kendi geçişleri (LitForwardPass, ShadowCasterPass, DepthOnlyPass, LitDepthNormalsPass).
Shader "Corrigible/K4/BoardLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Yüzey dokusu", 2D) = "white" {}
        [MainColor] _BaseColor("Renk", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _ORM("Örtme, pürüzlülük, metal", 2D) = "white" {}
        _Roughness("Pürüzlülük çarpanı", Float) = 1
        _Metallic("Metal çarpanı", Float) = 0
        _ShareMap("Işık payı (doğrusal)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseMap_TexelSize;
        float4 _ShareMap_ST;
        half4 _BaseColor;
        half _Roughness;
        half _Metallic;
        CBUFFER_END
        half _K4BoardLight;

        // URP geçişlerinin okuduğu, burada kullanılmayan özellikler
        #define _Surface 0
        #define _BumpScale half(1.0)

        TEXTURE2D(_ORM); SAMPLER(sampler_ORM);
        TEXTURE2D(_ShareMap); SAMPLER(sampler_ShareMap);

        half3 Share(float2 uv)
        {
            half3 share = SAMPLE_TEXTURE2D_LOD(_ShareMap, sampler_ShareMap, uv * _ShareMap_ST.xy + _ShareMap_ST.zw, 0).rgb;
            return lerp(half3(1, 1, 1), share, _K4BoardLight);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
            {
                s = (SurfaceData)0;
                half3 orm = SAMPLE_TEXTURE2D(_ORM, sampler_ORM, uv).rgb;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb * Share(uv);
                s.metallic = saturate(orm.b * _Metallic);
                s.smoothness = saturate(1 - orm.g * _Roughness);
                s.occlusion = orm.r;
                s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap));
                s.alpha = 1;
                s.clearCoatSmoothness = 1;
            }

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
