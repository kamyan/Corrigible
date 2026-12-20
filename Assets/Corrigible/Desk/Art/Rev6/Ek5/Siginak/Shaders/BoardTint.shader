// Ek5-F2 · K4 panosunun saydam tasarım katmanları: cebin dolgusu, çerçevesi ve iç gölgesi, kâğıtların ve iğnelerin yumuşak gölgesi (PROMPT_rev6_ek5
// §2.3; kaynak/three/k4v8.js pocket(), paper(), pin()). Tasarımın tuvali sRGB'de, ton eğrisinden sonraki renkte karıştırır; oyun doğrusal ve ton
// eğrisinden önce. Sabit bir saydamlık bu yüzden yalnız tek parlaklıkta tutar (pano lambası altında 48 kat değişiyor). Burada arkadaki ışıklı
// yüzeyin rengi okunur (_CameraOpaqueTexture; PC_RPAsset'te açık), tasarımın karışımı orada hesaplanır ve sonuç çarpan olarak yazılır: katman ışığı
// arkasındaki yüzeyden alır, üst üste binen katmanlar sıradan bağımsızdır. Değerler köşe verisinde, malzemede ya da burada tasarım değeri yok:
//   COLOR      katman, ön çarpımlı sRGB (rgb = renk × saydamlık, a = saydamlık)
//   TEXCOORD0  kâğıdın ortasından yer (px)
//   TEXCOORD1  xy yarı boy (px), z Gauss σ (tuvalin shadowBlur'unun yarısı), w tür: 0 düz, 1 dikdörtgen gölge, 2 daire gölge (x yarıçap),
//              3 hazır çarpan (COLOR.rgb): altındaki yüzeyin rengi belliyse (destenin alt kâğıtları, Ek5-F5) hesap mesh'te yapılır. Arkadaki renk
//              yarı çözünürlükte okunur, birkaç piksellik şeritte yandaki ışıklı mantar karışıyordu
// Boş kit yuvası (Ek5-F4) cebin dolgusunun ve üstündeki kâğıdın gölgesinin üstüne çizilir. Çarpanlar yalnız ton eğrisinin düz yerinde sıradan
// bağımsız; lambanın altında koyu kesik çizgi iki kez kararırdı. Yuvanın malzemesi altındaki katmanları bilir, çarpanını onların üstünden hesaplar:
//   _Under     altındaki düz katman (ön çarpımlı sRGB); 0 = yok
//   _Above     üstteki kâğıdın gölgesi (özellik bloğu): x alt kenarı (px, yuvanın ortasından), y σ, z 1 = var
//   _AboveInk  o gölgenin rengi (sRGB) ve saydamlığı
// _Weight katmanın bütününün ağırlığı (özellik bloğu): pano lambasının çizilmiş gölgeleri lambayla birlikte açılır (BoardPoseLight); öbürlerinde 1.
Shader "Corrigible/K4/BoardTint"
{
    Properties
    {
        _Under("Alttaki düz katman (ön çarpımlı sRGB)", Vector) = (0, 0, 0, 0)
        _Above("Üstteki kâğıdın gölgesi (kenar px, σ, var)", Vector) = (0, 0, 0, 0)
        _AboveInk("Üstteki gölgenin rengi (sRGB, saydamlık)", Vector) = (0, 0, 0, 0)
        _Weight("Ağırlık", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "BoardTint"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend DstColor Zero, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Under;
            float4 _Above;
            float4 _AboveInk;
            float _Weight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 local : TEXCOORD0;
                float4 form : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 local : TEXCOORD0;
                float4 form : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.local = v.local;
                o.form = v.form;
                return o;
            }

            // URP'nin Neutral ton eğrisi ve tersi (BoardPaperLight.Tonemap ile aynı sabitler)
            static const float A = 0.2, B = 0.29, C = 0.24, D = 0.272, E = 0.02, F = 0.3, WhiteLevel = 5.3;
            float3 Curve(float3 x) { return (x * (A * x + C * B) + D * E) / (x * (A * x + B) + D * F) - E / F; }
            float WhiteScale() { return rcp(Curve(WhiteLevel.xxx).x); }

            float3 InverseCurve(float3 y)
            {
                float3 k = y + E / F;
                float3 a = A * (1 - k), b = B * (C - k), c = D * (E - k * F);
                return (-b + sqrt(max(0, b * b - 4 * a * c))) / (2 * a);
            }

            float3 Light(float3 srgb, float white) { return InverseCurve(SRGBToLinear(saturate(srgb)) / white) / white; }

            float Erf(float x)
            {
                float q = x * x;
                return sign(x) * sqrt(1 - exp(-q * (1.27324 + 0.147 * q) / (1 + 0.147 * q)));
            }

            float Profile(float2 p, float4 form)
            {
                if (form.w < 0.5) return 1;
                float k = rcp(max(0.01, form.z) * 1.41421356);
                if (form.w > 1.5) return 0.5 * (1 - Erf((length(p) - form.x) * k));
                float2 edge = float2(Erf((p.x + form.x) * k) - Erf((p.x - form.x) * k), Erf((p.y + form.y) * k) - Erf((p.y - form.y) * k)) * 0.5;
                return edge.x * edge.y;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                if (i.form.w > 2.5) return float4(lerp(1, i.color.rgb, _Weight), 1);
                float4 layer = i.color * (Profile(i.local, i.form) * _Weight);
                float white = WhiteScale();
                float3 behind = max(1e-4, SampleSceneColor(GetNormalizedScreenSpaceUV(i.positionCS)));
                behind = min(behind, WhiteLevel / white);
                float3 screen = LinearToSRGB(saturate(Curve(behind * white) * white));
                if (_Under.a + _Above.z > 0)
                {
                    float cast = _Above.z * _AboveInk.a * 0.5 * (1 - Erf((i.local.y - _Above.x) * rcp(max(0.01, _Above.y) * 1.41421356)));
                    // Altta çizilmiş olan: cebin dolgusu ve gölge ayrı ayrı mantardan hesaplanmış iki çarpan; istenen: gölge dolgunun üstünde (Ek5-F12a)
                    float3 bed = _Under.rgb + (1 - _Under.a) * screen, cork = Light(screen, white);
                    behind = max(1e-4, Light(bed, white) * Light(lerp(screen, _AboveInk.rgb, cast), white) / max(1e-4, cork));
                    screen = lerp(bed, _AboveInk.rgb, cast);
                }
                float3 wanted = layer.rgb + (1 - layer.a) * screen;
                float3 target = Light(wanted, white);
                return float4(target / behind, 1);
            }
            ENDHLSL
        }
    }
}
