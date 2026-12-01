// 아래 깔린 픽셀에 빛을 더하는 스프라이트 셰이더.
//
// Blend One One이 핵심이다. 반투명 합성이 아니라 덧셈이라서
// 어두운 바닥 위에 그리면 바닥이 실제로 밝아진다. 탄 자체만 밝아지는 게 아니다.
//
// Light2D가 아니라 그냥 스프라이트라서 다른 탄들과 같은 방식으로 그려진다.
// 라이트 텍스처를 늘리지 않으므로 수백 개가 떠 있어도 라이트 수백 개와는 비용이 다르다.
// 대신 반투명 덧칠(오버드로)을 먹으니 글로우 크기는 작게 유지할 것.
//
// SpriteRenderer.color가 그대로 색과 세기로 들어간다. 알파를 낮추면 흐릿해진다.
Shader "VamSurvivor/AdditiveGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Range(0, 8)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Cull Off
        ZWrite Off
        Blend One One   // 더하기 합성

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // SRP Batcher가 묶으려면 머티리얼 값이 이 블록 안에 있어야 한다.
            //
            // _MainTex_ST는 절대 넣지 않는다. 2D SRP Batcher는 _ST와 _TexelSize를
            // 지원하지 않아서, 선언만 해도 이 머티리얼을 쓰는 2D 렌더러 전체의
            // 배칭이 꺼진다. 탄이 수백 개일 때 이게 바로 성능 문제가 된다.
            //
            // 어차피 SpriteRenderer는 아틀라스 좌표로 변환된 UV를 넘겨주므로
            // 타일링/오프셋을 적용할 일이 없다.
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);

                // 알파를 밝기로 쓴다. 가장자리는 0이라 더해지는 게 없어 자연스럽게 사라진다.
                half3 glow = tex.rgb * tex.a
                             * IN.color.rgb * IN.color.a
                             * _Color.rgb * _Intensity;

                // 덧셈 합성이라 알파는 더하지 않는다. 1을 쓰면 대상 알파가 계속 쌓인다.
                return half4(glow, 0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
