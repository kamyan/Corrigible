// Ek5-E12a · baskın bitince tahtanın kararması, kapıdaki açıklık ve parıltısı (PROMPT_rev6_ek5.md §3.3; kaynak/three/b7/sr7.js:16–17). Değerler
// köşe verisinde: RaidOutcomeShade raid_tokens › hud.ek5.outcomeDim'den yazar, hiçbiri burada durmaz.
//   TEXCOORD0  xy açıklığın merkezinden yer, z açıklığın, w parıltının yarıçapı (px)
//   TEXCOORD1  x karartmanın, y parıltının saydamlığı; z, w renkleri (sRGB, 24 bit paketli)
//   TEXCOORD2  x orta durağın yeri (yarıçapın oranı), yzw merkezdeki, orta duraktaki ve kenardaki açıklık
//   TEXCOORD3  xy tasarımla tutan iki parlaklık (sRGB gri): koyusu hep, açığı ekran karardıkça
// Tasarım karartmayı (kaynak üstte) ve parıltıyı (Screen) sRGB'de karıştırır; arayüz doğrusal uzayda karışır ve ekranın rengini okuyamaz. İkisinin
// toplam etkisi bu yüzden tek katmanda, arayüzün kendi ön çarpımlı karışımıyla verilir: sonuç = renk + ekran · (1 − alfa). Renk ve alfa her pikselde
// tasarımın iki parlaklıktaki sonucundan çıkar; plandaki tek değerli 1 − (1 − α)^2,2'nin piksele göre hâli.
Shader "Corrigible/UI/OutcomeDim"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            Name "OutcomeDim"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 local : TEXCOORD0;
                float4 tone : TEXCOORD1;
                float4 stops : TEXCOORD2;
                float4 fit : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 local : TEXCOORD0;
                float2 alpha : TEXCOORD1;
                float3 dark : TEXCOORD2;
                float3 glow : TEXCOORD3;
                float4 stops : TEXCOORD4;
                float2 fit : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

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
                o.local = v.local;
                o.alpha = v.tone.xy * v.color.a;
                o.dark = Unpack(v.tone.z);
                o.glow = Unpack(v.tone.w);
                o.stops = v.stops;
                o.fit = v.fit.xy;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float r = length(i.local.xy), t = saturate(r / max(i.local.z, 1e-3)), mid = i.stops.x;
                float open = t < mid ? lerp(i.stops.y, i.stops.z, t / mid) : lerp(i.stops.z, i.stops.w, (t - mid) / (1 - mid));
                float dark = i.alpha.x * (1 - open), glow = i.alpha.y * saturate(1 - r / max(i.local.w, 1e-3));

                // Tasarımın iki grideki sonucu (sRGB → doğrusal); aradaki doğrunun eğimi ekranın payı, kalanı renk
                float3 from, to;
                from = lerp(i.fit.xxx, i.dark, dark); from += glow * i.glow * (1 - from);
                to = lerp(i.fit.yyy, i.dark, dark); to += glow * i.glow * (1 - to);
                from = float3(GammaToLinearSpaceExact(from.r), GammaToLinearSpaceExact(from.g), GammaToLinearSpaceExact(from.b));
                to = float3(GammaToLinearSpaceExact(to.r), GammaToLinearSpaceExact(to.g), GammaToLinearSpaceExact(to.b));
                float low = GammaToLinearSpaceExact(i.fit.x), high = GammaToLinearSpaceExact(i.fit.y);
                float keep = min(1, dot(to - from, 1.0 / 3.0) / (high - low));
                return float4(max(0, from - keep * low), 1 - keep);
            }
            ENDCG
        }
    }
}
