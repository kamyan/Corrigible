// Ek5-F12a · K4'ün kâğıtları: ışık haritası, üstten alta geçiş ve kâğıdın greni. Gren 0 iken hesap parlamasız URP/Lit ile aynıdır
// (_BaseMap · _BaseColor · 2 · _DetailAlbedoMap). Değerler malzemede (Rev6Ek5BoardPapers), burada tasarım değeri yok:
//   _BaseMap           pano lambasını dengeleyen harita; kâğıttaki yeri _BaseMap_ST (BoardPaper)
//   _DetailAlbedoMap   üstten alta geçiş ya da kâğıdın kendi dokusu (×2 okunur)
//   _GrainMap          bütün kâğıtların ortak greni: düzgün dağılımlı beyaz gürültü, ortası 0,5 (kaynak/three/k4v8.js grain())
//   _GrainTiling       ışık haritasının UV'sinden grenin UV'sine ölçek: K4'te bir nokta = bir piksel
//   _GrainGain         kanal başına göreli güç (sRGB'de ± amt / 2'nin doğrusal karşılığı)
// Gren kâğıdın sol alt köşesinden sayılır: kâğıtla birlikte taşınır ve döner. Uzak pozlarda mip'ler ortaya (0,5) iner, gren kaybolur.
// Eğik kâğıdın kenarı (Ek5-F12b): kâğıt 1 px içeri çekilir, çevresine aynı shader'ın ikinci malzemesi (_Surface 1, saydam) bir şerit çizer.
// Dört örnekli yumuşatma kenarı dört basamakta verir, ışımada (ton eğrisinden önce) ortaladığı için ilk basamak karenin yarısına yakın görünür:
// 0,2°'lik kenarda 1 px'lik kırık. Şerit kapsamı kâğıdın kendi UV'sinden, sürekli hesaplar:
//   _EdgePower         saydamlık = kapsam^(x + y · kapsam): ışımadaki karışım tasarımın sRGB karışımını versin
Shader "Corrigible/K4/BoardPaper"
{
    Properties
    {
        [MainTexture] _BaseMap("Işık haritası", 2D) = "white" {}
        [MainColor] _BaseColor("Renk", Color) = (1, 1, 1, 1)
        _DetailAlbedoMap("Üstten alta geçiş (×2)", 2D) = "linearGrey" {}
        _GrainMap("Gren", 2D) = "linearGrey" {}
        _GrainTiling("Gren ölçeği", Vector) = (1, 1, 0, 0)
        _GrainGain("Gren gücü", Vector) = (0, 0, 0, 0)
        _Surface("0 kâğıt, 1 kenar şeridi", Float) = 0
        _EdgePower("Kenar kapsamının üssü", Vector) = (1, 0, 0, 0)
        [HideInInspector] _SrcBlend("", Float) = 1
        [HideInInspector] _DstBlend("", Float) = 0
        [HideInInspector] _SrcBlendA("", Float) = 1
        [HideInInspector] _DstBlendA("", Float) = 0
        [HideInInspector] _ZWrite("", Float) = 1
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
        float4 _DetailAlbedoMap_ST;
        float4 _GrainTiling;
        float4 _EdgePower;
        half4 _BaseColor;
        half4 _GrainGain;
        float _Surface;
        CBUFFER_END

        // URP geçişlerinin okuduğu, burada kullanılmayan özellik
        #define _BumpScale half(1.0)

        TEXTURE2D(_DetailAlbedoMap); SAMPLER(sampler_DetailAlbedoMap);
        TEXTURE2D(_GrainMap); SAMPLER(sampler_GrainMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendA] [_DstBlendA]
            ZWrite [_ZWrite]
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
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

            // Pikselin kâğıdın altında kalan payı: kenara uzaklık (px) kâğıdın 0–1'inden (tuvalin kendi kenar yumuşatması gibi, sürekli)
            float Coverage(float2 uv)
            {
                float2 at = (uv - _BaseMap_ST.zw) / _BaseMap_ST.xy, dx = ddx(at), dy = ddy(at);
                float2 px = max(1e-6, sqrt(dx * dx + dy * dy));
                float2 near = saturate(at / px + 0.5) * saturate((1 - at) / px + 0.5);
                return near.x * near.y;
            }

            void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
            {
                s = (SurfaceData)0;
                half3 shade = half(2.0) * SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, uv * _DetailAlbedoMap_ST.xy + _DetailAlbedoMap_ST.zw).rgb;
                half grain = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, (uv - _BaseMap_ST.zw) * _GrainTiling.xy).r - half(0.5);
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb * shade * (half(1.0) + half(2.0) * grain * _GrainGain.rgb);
                s.occlusion = 1;
                s.normalTS = half3(0, 0, 1);
                s.alpha = 1;
                if (_Surface > 0.5)
                {
                    float cover = Coverage(uv);
                    s.alpha = pow(cover, _EdgePower.x + _EdgePower.y * cover);
                }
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
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
