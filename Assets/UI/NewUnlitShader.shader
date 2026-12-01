Shader "UI/HorizontalFade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        
        // C# 스크립트에서 전달받을 페이드 비율 (0 ~ 1)
        _LeftFadeRatio ("Left Fade Ratio", Range(0, 1)) = 0.0
        _RightFadeRatio ("Right Fade Ratio", Range(0, 1)) = 0.0

        // UI 마스크(Mask) 적용을 위한 필수 속성들
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _LeftFadeRatio;
            float _RightFadeRatio;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, IN.texcoord) * IN.color;

                // 왼쪽 페이드 (0부터 _LeftFadeRatio까지 알파값이 0에서 1로 증가)
                float leftFade = 1.0;
                if (_LeftFadeRatio > 0.0) 
                {
                    leftFade = saturate(IN.texcoord.x / _LeftFadeRatio);
                }

                // 오른쪽 페이드 (1-_RightFadeRatio부터 1까지 알파값이 1에서 0으로 감소)
                float rightFade = 1.0;
                if (_RightFadeRatio > 0.0) 
                {
                    rightFade = saturate((1.0 - IN.texcoord.x) / _RightFadeRatio);
                }

                // 기존 색상의 알파값에 페이드 값을 곱함
                col.a *= min(leftFade, rightFade);

                return col;
            }
            ENDCG
        }
    }
}