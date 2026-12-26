// İşaretin kutusu dünya tuvalinde (panonun yuvası, EVRAK, gösterge; CueBox.cs): köşe rengi × _Gain. Arayüzün köşe rengi 1'de kesilir, ton eşlemeden
// sonra amber lambanın altında soluk kalır; kazanç onu tasarımın ekrandaki amberine getirir. Ekran tuvalinde (fişin düğmesi) arayüzün kendi malzemesi yeter.
// Yazılı kâğıdın dolgusu (uv.x = 1) önce altındakini _Paper ile çarpar: kâğıt ısınır, koyu yazı koyu kalır; üstüne yalnız _PaperAdd kadar amber eklenir.
Shader "Corrigible/Cue Box World"
{
    Properties
    {
        [HDR] _Gain("Kazanç", Color) = (1, 1, 1, 1)
        _Pull("Kameraya yaklaşma (m): kâğıdın düzlemindeki kutu tepsinin duvarında kesilmesin", Float) = 0
        [HDR] _Paper("Yazılı kâğıdın çarpanı; a: tam etkinin dolgu payı", Color) = (1.3, 1.05, 0.85, 0.16)
        _PaperAdd("Yazılı kâğıda eklenen amberin payı", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest LEqual
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Gain;
        float4 _Paper;
        float _Pull;
        float _PaperAdd;
        CBUFFER_END
        struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float paper : TEXCOORD0; };
        Varyings Vert(float4 positionOS : POSITION, float4 color : COLOR, float2 uv : TEXCOORD0)
        {
            Varyings o;
            float3 ws = TransformObjectToWorld(positionOS.xyz);
            // Yalnız derinlik öne gelir: ekrandaki yeri değişmez
            ws += normalize(GetCameraPositionWS() - ws) * _Pull;
            o.positionCS = TransformWorldToHClip(ws);
            o.color = color;
            o.paper = uv.x;
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend DstColor Zero, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                clip(i.paper - 0.5);
                return float4(lerp(float3(1, 1, 1), _Paper.rgb, min(i.color.a / max(_Paper.a, 1e-3), 1.4)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                return i.paper > 0.5 ? float4(i.color.rgb, i.color.a * _PaperAdd) : float4(i.color.rgb * _Gain.rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
