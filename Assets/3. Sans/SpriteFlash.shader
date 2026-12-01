Shader "Custom/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _BaseMap ("Sprite Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _FlashColor ("Flash Color", Color) = (1,1,1,1)
        _FlashAmount ("Flash Amount", Range(0,1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Sprite Flash"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // SRP Batcher가 동작하려면 프로퍼티가 이 버퍼 안에 있어야 한다.
            // 단, 2D SRP Batcher는 _ST / _TexelSize를 지원하지 않으므로 넣지 않는다.
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _FlashColor;
                float _FlashAmount;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);

                // 스프라이트는 아틀라스 UV가 메시에 이미 들어 있으므로 그대로 쓴다
                OUT.uv = IN.uv;

                OUT.color = IN.color * _BaseColor;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * IN.color;

                // 알파는 건드리지 않고 RGB만 점멸색으로 끌어당긴다.
                // 그래야 실루엣 모양이 유지된 채로 하얗게 보인다.
                c.rgb = lerp(c.rgb, _FlashColor.rgb, _FlashAmount);

                return c;
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}