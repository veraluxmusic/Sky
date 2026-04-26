Shader "Sky/Terrain/Tile Terrain"
{
    Properties
    {
        _TerrainColorMap("Terrain Color Map", 2D) = "white" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 0.45
        _LightStrength("Light Strength", Range(0, 2)) = 0.75
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_TerrainColorMap);
            SAMPLER(sampler_TerrainColorMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _AmbientStrength;
                float _LightStrength;
                float _MapWidth;
                float _MapHeight;
                float _TileSize;
                float4 _MapOrigin;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS);

                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(input.normalOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalize(normalInputs.normalWS);

                return output;
            }

            float2 CalculateTileUv(float3 positionWS)
            {
                float safeTileSize = max(_TileSize, 0.0001);

                float2 mapPosition =
                    (positionWS.xz - _MapOrigin.xy) / safeTileSize;

                float tileX = clamp(
                    floor(mapPosition.x),
                    0.0,
                    max(_MapWidth - 1.0, 0.0));

                float tileY = clamp(
                    floor(mapPosition.y),
                    0.0,
                    max(_MapHeight - 1.0, 0.0));

                return float2(
                    (tileX + 0.5) / max(_MapWidth, 1.0),
                    (tileY + 0.5) / max(_MapHeight, 1.0));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 terrainUv = CalculateTileUv(input.positionWS);

                float3 terrainColor =
                    SAMPLE_TEXTURE2D(
                        _TerrainColorMap,
                        sampler_TerrainColorMap,
                        terrainUv).rgb;

                Light mainLight = GetMainLight();

                float3 normalWS = normalize(input.normalWS);

                float directional =
                    saturate(dot(normalWS, normalize(mainLight.direction)));

                float lightAmount =
                    saturate(_AmbientStrength + directional * _LightStrength);

                float3 color =
                    terrainColor *
                    _Tint.rgb *
                    mainLight.color.rgb *
                    lightAmount;

                return half4(color, 1.0);
            }

            ENDHLSL
        }
    }

    FallBack Off
}