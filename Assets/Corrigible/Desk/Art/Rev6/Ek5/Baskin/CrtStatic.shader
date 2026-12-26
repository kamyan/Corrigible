Shader "Corrigible/Raid/CrtStatic"
{
    // Baskının arka planı (25 Aralık 2026): baskına geçişin rapor ekranındaki yeşil parazit (CrtRevealCore.hlsl'nin sinyalsiz hâli), masanın
    // hemen üstünde. Desen ekran uzayında, 1920 × 1080 biriminde (kamera dönse de ekrana sabit). Hesap sRGB değerlerle yapılır; sonra gelen
    // pozlama ve ton eşlemenin (RaidVolumeProfile) ekranda aynı rengi vermesi için _Grade ile ters düzeltilir. RaidCrtStatic sürer.
    Properties
    {
        _Strength ("Goruntu (0 kapali)", Range(0,1)) = 1
        _Shade ("Kose koyulugu", Range(0,1)) = 1
        _Grade ("Renk duzeltmesi (carpan rgb, us)", Vector) = (1, 1, 1, 1)
        _CrtRollY ("Bant", Float) = -200
        _CrtFrame ("Kare", Float) = 0
        [HideInInspector] _CrtHalf ("Yari ekran", Vector) = (960, 540, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-200" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Static"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Grade, _CrtHalf;
                float _Strength, _Shade, _CrtRollY, _CrtFrame;
            CBUFFER_END

            #include "CrtNoise.hlsl"

            struct Input { float4 position : POSITION; };
            struct Pixel { float4 position : SV_POSITION; };

            Pixel Vert(Input v)
            {
                Pixel o;
                o.position = TransformObjectToHClip(v.position.xyz);
                return o;
            }

            float4 Frag(Pixel i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.position);
                float2 n = float2(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0);
                float2 p = float2(960.0 + n.x * _CrtHalf.x, 540.0 + n.y * _CrtHalf.y);
                float shade = lerp(1.0, CrtShade(n), _Shade);
                float light = CrtStaticLight(p, (uint)_CrtFrame, _CrtRollY);
                float3 display = CrtPhosphor(CrtTone(light, shade));
                float3 scene = _Grade.rgb * pow(max(SRGBToLinear(display), 1e-6), _Grade.a);
                return float4(scene, _Strength);
            }
            ENDHLSL
        }
    }
}
