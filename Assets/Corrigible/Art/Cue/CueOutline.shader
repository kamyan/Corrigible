// İşaretin konturu (SonSalter_IlkSaatler PROMPT §2): aynı ağ _Units birim şişer, ön yüzü çizilmez, gölge almaz ve düşürmez.
// İki malzeme bir kabukta sırayla çalışır (CueOutline.cs):
//   _Grow = 0  gövdenin görünen yüzünü şablona yazar ve _Tint ile ambere çalar (kendi malzemesine dokunmadan); böylece çizgi gövdenin içine girmez, yalnız dış çevresinde kalır
//   _Grow = 1  şişen kabuk (_Widen katı, _Fade soluklukta: aynı kabuk daha geniş ve soluk katlarla yumuşak haleye döner); şablonda kendi numarası olmayan yere amber basar ve orayı işaretler (saydam katlar üst üste binmesin)
// _Pull kabuğu kameraya biraz yaklaştırır: alt kenar zeminin içinde kaybolmasın.
Shader "Corrigible/Cue Outline"
{
    Properties
    {
        [HDR] _BaseColor("Renk", Color) = (1, 0.6, 0.18, 1)
        _Tint("Yüzün amberi", Color) = (1, 0.7, 0.38, 0)
        _Strength("Yüzün amberinin gücü", Float) = 3.6
        _Units("Kalınlık (dünya)", Float) = 0.026
        _Pull("Kameraya yaklaşma (dünya)", Float) = 0.06
        _Grow("Kabuk", Range(0, 1)) = 1
        _Widen("Kalınlığın katı", Float) = 1
        _Fade("Alfanın katı", Range(0, 1)) = 1
        _Id("Şablon numarası (16 katı: arayüz maskeleri alt bitlerde)", Float) = 16
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("Şablon", Float) = 6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Çizilmeyen yüz", Float) = 1
        _ColorMask("Renk maskesi", Float) = 15
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Kaynak", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Hedef", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "CueOutline"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], Zero One
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]
            ColorMask [_ColorMask]
            Stencil { Ref [_Id] ReadMask 240 WriteMask 240 Comp [_StencilComp] Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _Tint;
            float _Units;
            float _Pull;
            float _Grow;
            float _Widen;
            float _Fade;
            float _Strength;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(positionOS.xyz) + TransformObjectToWorldNormal(normalOS) * (_Units * _Grow * _Widen);
                float3 toEye = IsPerspectiveProjection() ? normalize(GetCameraPositionWS() - ws) : -GetViewForwardDir();
                // Şablon da kıl payı öne gelir: gövdenin kendi derinliğiyle titreşmesin
                ws += toEye * lerp(0.002, _Pull, _Grow);
                return TransformWorldToHClip(ws);
            }

            float4 Frag() : SV_Target
            {
                if (_Grow > 0.5) return float4(_BaseColor.rgb, _BaseColor.a * _Fade);
                // Baskında çarpan olarak biner (Blend DstColor One): açık yüz ısınır, siyah yüz siyah kalır; 3,6 tasarımın 0,25'inin ölçülen gücü.
                // Odada kapağın kendisi siyahtır: olduğu gibi eklenir (Blend One One, _Strength küçük)
                return float4(_Tint.rgb * _Tint.a * _Strength, 0);
            }
            ENDHLSL
        }
    }
}
