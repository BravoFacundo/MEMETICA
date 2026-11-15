// Memetica / UI Sticker
// A meme picture in the UI (the MemeDex's cells) as a die-cut sticker: the border follows the picture's shape (its
// alpha, as MemeSticker in the orbs), a thin ink line around it and a soft shadow under it. A picture without
// transparency (a video) is a rectangle sticker.
// Metal (the run's medal, MemeDexView sets it): the border becomes silver or gold (Border Color light, Metal Dark
// dark, across it) and a shine sweeps the whole MemeDex diagonally, over the border and a little over the picture.
// Shine Time: MemeDexView sets it (unscaled: it also moves in the pause menu).

Shader "Memetica/UI Sticker"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture (alpha = shape)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Sticker)]
        _Margin ("Space Around The Picture", Range(0, 0.3)) = 0.1
        _Border ("Border", Range(0, 0.15)) = 0.045
        _BorderColor ("Border Color (metal: its light)", Color) = (1, 1, 1, 1)
        _Ink ("Ink Line", Range(0, 0.05)) = 0.008
        _InkColor ("Ink", Color) = (0.13, 0.11, 0.16, 1)
        _Cutoff ("Shape Threshold", Range(0.05, 0.95)) = 0.5

        [Header(Shadow)]
        _ShadowColor ("Shadow", Color) = (0, 0, 0, 0.4)
        _ShadowOffset ("Shadow Offset (x, y)", Vector) = (0.015, -0.03, 0, 0)

        [Header(Metal)]
        _Metal ("Metal (0 paper, 1 silver or gold)", Range(0, 1)) = 0
        _MetalDark ("Metal Dark", Color) = (0.55, 0.57, 0.62, 1)
        _ShineColor ("Shine", Color) = (1, 1, 1, 1)
        _ShineWidth ("Shine Width", Range(0.01, 0.5)) = 0.08
        _ShineScale ("Shine Size (smaller: wider waves)", Float) = 0.0012
        _ShineSpeed ("Shine Speed", Float) = 0.25
        _ShineOnPicture ("Shine Over The Picture", Range(0, 1)) = 0.3
        _ShineTime ("Shine Time (MemeDexView sets it)", Float) = 0

        // UI (masks, clipping)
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

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 canvas : TEXCOORD1;   // the vertex on the canvas (clipping, and the shine's sweep)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST, _MainTex_TexelSize;
            fixed4 _Color, _BorderColor, _InkColor, _ShadowColor, _MetalDark, _ShineColor;
            half _Margin, _Border, _Ink, _Cutoff, _Metal, _ShineWidth, _ShineOnPicture;
            float _ShineScale, _ShineSpeed, _ShineTime;
            float4 _ShadowOffset, _ClipRect;

            v2f vert (appdata v)
            {
                v2f o;
                o.canvas = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            // The picture's alpha, 0 outside it; blurred a bit (mip bias) so the borders come out round
            half ShapeAt (float2 uv, half blur)
            {
                half inside = all(uv == saturate(uv));
                return tex2Dbias(_MainTex, float4(uv, 0, blur)).a * inside;
            }

            // The shape grown by radius: the most alpha around, in 12 directions
            half Grown (float2 uv, half radius)
            {
                half a = 0;
                [unroll] for (int k = 0; k < 12; k++)
                {
                    float angle = k * 0.5235988;   // 30 degrees
                    a = max(a, ShapeAt(uv + float2(cos(angle), sin(angle)) * radius, 2.5));
                }
                return a;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // The picture a bit smaller than its rect, so border and shadow fit; not square: whole, as big as it fits
                float2 uv = 0.5 + (i.uv - 0.5) * (1 + 2 * _Margin);
                float aspect = _MainTex_TexelSize.z / max(_MainTex_TexelSize.w, 1);
                uv = 0.5 + (uv - 0.5) * (aspect > 1 ? float2(1, aspect) : float2(1 / aspect, 1));

                fixed4 picture = tex2D(_MainTex, uv);
                picture.a *= all(uv == saturate(uv));
                half w = 0.08;
                half pictureA = smoothstep(_Cutoff - w, _Cutoff + w, picture.a);
                half borderA = smoothstep(_Cutoff - w, _Cutoff + w, Grown(uv, _Border));
                half stickerA = smoothstep(_Cutoff - w, _Cutoff + w, Grown(uv, _Border + _Ink));
                half shadowA = smoothstep(_Cutoff - 0.3, _Cutoff + 0.3, Grown(uv - _ShadowOffset.xy, _Border + _Ink)) * _ShadowColor.a;

                // Metal: light to dark across the sticker, and the shine passing (a diagonal band over the whole canvas)
                float sweep = (i.canvas.x + i.canvas.y) * _ShineScale - _ShineTime * _ShineSpeed;
                half band = saturate(1 - abs(frac(sweep) - 0.5) / _ShineWidth);
                band *= band * _Metal;
                half across = saturate(0.5 + (i.uv.x - i.uv.y) * 0.8);
                fixed3 metal = lerp(_MetalDark.rgb, _BorderColor.rgb, across);
                fixed3 border = lerp(_BorderColor.rgb, metal, _Metal) + _ShineColor.rgb * band;

                fixed3 col = lerp(_InkColor.rgb, border, borderA);
                col = lerp(col, picture.rgb * i.color.rgb + _ShineColor.rgb * band * _ShineOnPicture, pictureA);

                // The sticker over its shadow
                fixed4 result;
                result.a = stickerA + shadowA * (1 - stickerA);
                result.rgb = (col * stickerA + _ShadowColor.rgb * shadowA * (1 - stickerA)) / max(result.a, 0.0001);
                result.a *= i.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.canvas.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
