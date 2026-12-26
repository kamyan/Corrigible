// Ek5-E2a, E2b · baskın HUD'unun çelik paneli ve parçaları (PROMPT_rev6_ek4.md §6.4; kaynak/three/th_celik.js U.panel, key, cell, go). Tek
// malzeme, bütün ölçü ve renkler köşe verisinde (SteelPanelGraphic ve SteelPartGraphic raid_tokens › hud.ek5'ten yazar): aynı tuvaldeki paneller
// ve parçalar birlikte çizilir, hiçbir değer burada ya da malzemede durmaz. Şekiller dokusuz, işaretli uzaklıktan; kenar yumuşatma her
// çözünürlükte bir ekran pikseli.
//   TEXCOORD0  yerel yer (px, orta 0, y yukarı) ve yarı boy
//   TEXCOORD1  x yarıçap, y çerçeve kalınlığı, z çerçeve yolunun içeri payı, w tür 0 (gövde)
//              x yarıçap, y Gauss σ, z 0 gölge / 1 parıltı (zeminden açık) / 2 yalnız kutunun dışında hale, w tür 1 (gölge)
//              x yarığın yarı eni, yz yarığın yarı vektörü                   , w tür 2 (vida; yarıçap yarı boydan)
//              x yarıçap (0: keskin köşe), y çizgi kalınlığı, z yolun payı   , w tür 3 (yalnız çizgi)
//   TEXCOORD2  xyz renkler (sRGB, 24 bit paketli): gövdede üst, alt, çerçeve; vidada gövde, yarık; w doğrusal karışım üssü
//   TEXCOORD3  gövdenin üst parlaması: x rengi (paketli, çelikle karışmış), y üst kenardan yeri, z yarı kalınlığı, w uçların payı;
//              yalnız çizgide y kesiğin dolu, z boş uzunluğu (0: düz çizgi); kesik, tuvaldeki gibi üst kenarın solundan saat yönünde sayılır
// Tasarımın tuvali sRGB'de karıştırır, arayüz doğrusal uzayda: gövdenin içi burada sRGB'de karışır, zemine karışan saydamlık üsle çevrilir
// (raid_tokens'taki *LinearK): zeminden koyu gölgede α' = 1 − (1 − α)^k, zeminden açık her şeyde α' = α^k.
Shader "Corrigible/UI/SteelPanel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "SteelPanel"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 local : TEXCOORD0;
                float4 form : TEXCOORD1;
                float4 ink : TEXCOORD2;
                float4 gleam : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float4 local : TEXCOORD0;
                float4 form : TEXCOORD1;
                float4 inkA : TEXCOORD2;   // rgb birinci renk, a üs
                float3 inkB : TEXCOORD3;
                float3 inkC : TEXCOORD4;
                float3 inkD : TEXCOORD5;
                float3 gleam : TEXCOORD6;
                float4 mask : TEXCOORD7;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _ClipRect;
            float _UIMaskSoftnessX, _UIMaskSoftnessY;
            int _UIVertexColorAlwaysGammaSpace;

            float3 Unpack(float v)
            {
                float r = floor(v / 65536.0); v -= r * 65536.0;
                float g = floor(v / 256.0);
                return float3(r, g, v - g * 256.0) / 255.0;
            }

            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                // RectMask2D: UI/Default'un yumuşak maskesi
                float2 pixelSize = o.position.w / abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float4 clip = clamp(_ClipRect, -2e10, 2e10);
                o.mask = float4(v.vertex.xy * 2 - clip.xy - clip.zw, 0.25 / (0.25 * float2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize)));
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace()) v.color.rgb = UIGammaToLinear(v.color.rgb);
                o.color = v.color;
                o.local = v.local;
                o.form = v.form;
                o.inkA = float4(Unpack(v.ink.x), v.ink.w);
                o.inkB = Unpack(v.ink.y);
                o.inkC = Unpack(v.ink.z);
                o.inkD = Unpack(v.gleam.x);
                o.gleam = v.gleam.yzw;
                return o;
            }

            // Yuvarlak köşeli dikdörtgene işaretli uzaklık (içeride −)
            float RoundRect(float2 p, float2 h, float r)
            {
                float2 q = abs(p) - h + r;
                return length(max(q, 0)) + min(max(q.x, q.y), 0) - r;
            }

            // Kaplama: kenarın bir yanı ve ±w bandı (px: bir ekran pikselinin yerel boyu)
            float Cover(float d, float px) { return saturate(0.5 - d / px); }
            float Band(float d, float w, float px) { return saturate(0.5 + (w - d) / px) - saturate(0.5 - (w + d) / px); }

            // erf: Abramowitz–Stegun 7.1.25 (sapma ≤ 2,5e−5)
            float2 Erf(float2 x)
            {
                float2 a = abs(x), t = 1 / (1 + 0.47047 * a);
                return sign(x) * (1 - t * (0.3480242 + t * (-0.0958798 + t * 0.7478556)) * exp(-a * a));
            }

            // Tuvalin shadowBlur'u: dikdörtgenin Gauss bulanığı iki erf çarpımı; yuvarlak köşenin eksik alanı (1 − π/4) r², ağırlık merkezi
            // köşeden 0,2234 r içeride, tek Gauss olarak düşülür (r < σ)
            float Blur(float2 p, float2 h, float r, float sigma)
            {
                float k = 0.70710678 / sigma;
                float2 e = 0.5 * (Erf((h - p) * k) + Erf((h + p) * k));
                float2 d = (abs(p) - h + 0.2234 * r) * k;
                return saturate(e.x * e.y - (1 - UNITY_PI / 4) * r * r * k * k / UNITY_PI * exp(-dot(d, d)));
            }

            // Yuvarlak köşeli yolda, üst kenarın solundan (köşenin bitimi) saat yönünde uzunluk. Tarayıcı kesiği dizerken köşe yayını iki kirişle
            // ölçer (yarıçap 2–6 px): yayın boyu π/2 r değil 4 sin(π/8) r; kesiğin yeri yolun sonunda ,4 px ayrılmasın diye burada da öyle
            float Along(float2 p, float2 h, float r)
            {
                float2 c = h - r, u = abs(p) - c;
                float q = 1.5307 * r, curve = q * atan2(max(u.x, 0), max(u.y, 1e-5)) / (0.5 * UNITY_PI);   // köşede, yatay kenardan başlayan yay
                bool corner = u.x > 0 && u.y > 0;
                if (p.y > 0 && (corner ? p.x > 0 : u.y >= u.x)) return corner ? 2 * c.x + curve : c.x + p.x;
                if (p.x > 0 && (corner || u.x > u.y)) return 2 * c.x + q + (corner ? 2 * c.y + q - curve : c.y - p.y);
                if (p.y <= 0 && (corner || u.y >= u.x)) return 2 * (c.x + c.y + q) + (corner ? 2 * c.x + curve : c.x - p.x);
                return 4 * c.x + 2 * c.y + 3 * q + (corner ? 2 * c.y + q - curve : c.y + p.y);
            }

            // Kesik çizgi: s uzunluğunda dolu mu (uçlar dik)
            float Dash(float s, float on, float off, float px)
            {
                float period = on + off, t = s - period * floor(s / period);
                return max(Cover(abs(t - 0.5 * on) - 0.5 * on, px), Cover(period - t, px));
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.local.xy, h = i.local.zw;
                float px = max(1e-4, 0.5 * (length(ddx(p)) + length(ddy(p))));
                float3 rgb; float a;
                if (i.form.w < 0.5)
                {
                    // Gövde: dikey geçişli dolgu, üstünde çerçeve, en üstte parlama çizgisi; hepsi sRGB'de karışır
                    float t = saturate(0.5 - p.y / (2 * h.y));
                    float fill = Cover(RoundRect(p, h, i.form.x), px);
                    float edge = i.form.y > 0 ? Band(RoundRect(p, h - i.form.z, i.form.x), i.form.y * 0.5, px) : 0;
                    float gleam = Band(h.y - p.y - i.gleam.x, i.gleam.y, px) * Cover(abs(p.x) - h.x + i.gleam.z, px);
                    a = 1 - (1 - fill) * (1 - edge);
                    rgb = (lerp(i.inkA.rgb, i.inkB, t) * fill * (1 - edge) + i.inkC * edge) / max(a, 1e-4);
                    rgb = lerp(rgb, i.inkD, gleam);
                }
                else if (i.form.w < 1.5)
                {
                    a = Blur(p, h, i.form.x, i.form.y);
                    // Hale kutunun içini boyamaz
                    if (i.form.z > 1.5) a *= (1 - Cover(RoundRect(p, h, i.form.x), px));
                    rgb = i.inkA.rgb;
                }
                else if (i.form.w < 2.5)
                {
                    // Vida: daire ve eğik yarığı
                    float L = length(i.form.yz); float2 u = i.form.yz / L;
                    float slot = Band(dot(p, u), L, px) * Band(dot(p, float2(-u.y, u.x)), i.form.x, px);
                    a = Cover(length(p) - h.x, px);
                    rgb = lerp(i.inkA.rgb, i.inkB, slot);
                }
                else
                {
                    // Yalnız çizgi: yuvarlak köşede uzaklıktan, keskin köşede iki eksenden (dış köşe dolu)
                    float2 path = h - i.form.z, q = abs(p) - path;
                    a = Band(i.form.x > 0 ? RoundRect(p, path, i.form.x) : max(q.x, q.y), i.form.y * 0.5, px);
                    if (i.gleam.x > 0) a *= Dash(Along(p, path, i.form.x), i.gleam.x, i.gleam.y, px);
                    rgb = i.inkA.rgb;
                }
                a *= i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                float2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw);
                a *= m.x * m.y;
                #endif
                a = saturate(a);
                bool darker = i.form.w > 0.5 && i.form.w < 1.5 && i.form.z < 0.5;
                a = darker ? 1 - pow(1 - a, i.inkA.a) : pow(a, i.inkA.a);
                #ifdef UNITY_UI_ALPHACLIP
                clip(a - 0.001);
                #endif
                if (!IsGammaSpace()) rgb = float3(GammaToLinearSpaceExact(rgb.r), GammaToLinearSpaceExact(rgb.g), GammaToLinearSpaceExact(rgb.b));
                return float4(rgb * i.color.rgb * a, a);
            }
            ENDCG
        }
    }
}
