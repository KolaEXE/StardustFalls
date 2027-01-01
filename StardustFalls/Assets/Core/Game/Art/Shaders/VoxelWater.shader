Shader "StardustFalls/VoxelWater"
{
    Properties { _BaseColor ("Color", Color) = (0.25, 0.5, 0.85, 0.6) }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off // la surface se voit aussi depuis le dessous

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                half3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * 0.8;

                // Reflets qui bougent doucement, en gros pixels (8 par mètre).
                float2 p = floor(i.positionWS.xz * 8.0) / 8.0;
                float wave = sin(p.x * 3.0 + _Time.y * 1.5) * sin(p.y * 3.0 - _Time.y * 1.2);
                float top = step(0.5, n.y);

                half3 color = _BaseColor.rgb * light * (1.0 + 0.10 * wave * top);
                return half4(color, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
