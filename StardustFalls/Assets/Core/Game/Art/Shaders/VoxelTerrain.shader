Shader "StardustFalls/VoxelTerrain"
{
    Properties { _Blocks ("Blocks", 2DArray) = "" {} }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D_ARRAY(_Blocks);
            SAMPLER(sampler_Blocks);

            // Réglages globaux envoyés par VoxelGraphics (0 = effet désactivé).
            float _VoxelAO;          // force de l'occlusion ambiante
            float _VoxelAOPower;     // contraste : plus il est haut, plus les creux sont marqués
            float _VoxelEdge;        // force du liseré clair
            float _VoxelEdgeWidth;   // largeur du liseré, en mètres
            float _VoxelBevel;       // largeur du biseau, en mètres
            float4 _VoxelEdgeColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;      // r = occlusion, g = arêtes saillantes
                float3 uv : TEXCOORD0;     // xy = position sur la cellule, z = couche de texture
                float4 bounds : TEXCOORD1; // étendue de la face : u0, v0, u1, v1
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float ao : TEXCOORD3;
                nointerpolation float mask : TEXCOORD4;
                nointerpolation float4 bounds : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalOS = input.normalOS;
                o.uv = input.uv;
                o.ao = input.color.r;
                o.mask = round(input.color.g * 255.0);
                o.bounds = input.bounds;
                return o;
            }

            // Les directions de u et v sur chaque face (mêmes règles que ChunkMesher).
            void FaceAxes(float3 n, out float3 u, out float3 v)
            {
                v = float3(0, 1, 0);
                if (abs(n.y) > 0.5) { u = float3(1, 0, 0); v = float3(0, 0, 1); }
                else if (abs(n.z) > 0.5) u = float3(-sign(n.z), 0, 0);
                else u = float3(0, 0, sign(n.x));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalOS);
                float2 uv = i.uv.xy;
                float4 b = i.bounds;
                uint mask = (uint)(i.mask + 0.5);

                // Distance (en mètres) aux quatre arêtes, seulement si elles sont saillantes.
                const float noEdge = 9.0;
                float dL = (mask & 1u) != 0u ? max(uv.x - b.x, 0.0) : noEdge;
                float dB = (mask & 2u) != 0u ? max(uv.y - b.y, 0.0) : noEdge;
                float dR = (mask & 4u) != 0u ? max(b.z - uv.x, 0.0) : noEdge;
                float dT = (mask & 8u) != 0u ? max(b.w - uv.y, 0.0) : noEdge;

                // Biseau : près d'une arête saillante, la normale s'incline vers l'extérieur.
                float3 u, v;
                FaceAxes(n, u, v);
                float4 tilt = 0;
                if (_VoxelBevel > 0.0001)
                    tilt = saturate(1.0 - float4(dL, dB, dR, dT) / _VoxelBevel);
                float3 nb = normalize(n + u * (tilt.z - tilt.x) + v * (tilt.w - tilt.y));

                // Liseré clair le long des arêtes saillantes, qui s'estompe avec la distance.
                float edge = min(min(dL, dB), min(dR, dT));
                float fade = saturate(1.0 - (distance(_WorldSpaceCameraPos, i.positionWS) - 25.0) / 25.0);
                float h = (1.0 - smoothstep(0.0, max(_VoxelEdgeWidth, 0.0001), edge)) * _VoxelEdge * fade;

                half3 albedo = SAMPLE_TEXTURE2D_ARRAY(_Blocks, sampler_Blocks, i.uv.xy, i.uv.z).rgb;
                albedo = saturate(albedo + _VoxelEdgeColor.rgb * h);

                // Occlusion ambiante : surtout sur la lumière ambiante, un peu sur le soleil.
                float aoFactor = lerp(1.0 - _VoxelAO, 1.0, pow(max(i.ao, 0.0001), max(_VoxelAOPower, 0.01)));
                float3 nWS = normalize(TransformObjectToWorldNormal(nb));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 light = SampleSH(nWS) * aoFactor
                            + sun.color * (saturate(dot(nWS, sun.direction)) * sun.shadowAttenuation
                                           * lerp(1.0, aoFactor, 0.5));
                return half4(albedo * light, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
