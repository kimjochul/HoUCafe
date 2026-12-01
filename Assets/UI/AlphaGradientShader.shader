Shader "UI/AlphaGradientShader"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Alpha ("Base Alpha", Range(0,1)) = 0.7
        _GradientStart ("Gradient Start (px)", Float) = 400
        _GradientEnd ("Gradient End (px)", Float) = 600
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { 
            "Queue"="Transparent" 
            "IgnoreProjector"="True" 
            "RenderType"="Transparent" 
            "PreviewType"="Plane" 
            "CanUseSpriteAtlas"="True"
        }
        LOD 100

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 texcoord : TEXCOORD0;
                float screenY : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Alpha;
            float _GradientStart;
            float _GradientEnd;

            v2f vert (appdata_t v)
            {
                v2f o;
                float4 worldPos = UnityObjectToClipPos(v.vertex);
                o.vertex = worldPos;
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);

                // 클립 좌표 → 화면 픽셀 Y 변환
                float4 screenPos = ComputeScreenPos(worldPos);
                o.screenY = screenPos.y / screenPos.w * _ScreenParams.y;

                return o;
            }

            fixed4 frag (v2f i) : SV_Target
{
    float y = i.screenY;
    float gradientAlpha;

    if (y <= 400.0)
    {
        gradientAlpha = _Alpha;
    }
    else if (y > 400.0 && y < 600.0)
    {
        float t = (600.0 - y) / 200.0;
        // 부드럽게 사라지는 감쇠 곡선 적용 (예: ease-out)
        float eased = pow(t, 2.5); // 또는 smoothstep(0, 1, t);
        gradientAlpha = _Alpha * eased;
    }
    else
    {
        gradientAlpha = 0.0;
    }

    fixed4 texColor = tex2D(_MainTex, i.texcoord) * _Color;
    texColor.a *= gradientAlpha;
    return texColor;
}

            ENDCG
        }
    }
}

