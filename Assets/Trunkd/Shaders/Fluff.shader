// Plüsch, Teppich, Rasen: viele dünne Schalen übereinander, auf denen nur die einzelnen Fasern stehen bleiben.
// Die Schalen legt Fluff.cs beim Start an. TEXCOORD1 = Fußpunkt der Faser (xyz) und Höhe der Schale (w, 0 bis 1).
// Punktfarbe = Farbe, ihr Alpha = Felllänge an dieser Stelle.
Shader "Trunkd/Fluff"
{
    Properties
    {
        [MainColor] _BaseColor("Farbe", Color) = (1,1,1,1)
        _Length("Faserlänge (m)", Float) = 0.12
        _Density("Fasern pro Meter", Float) = 24
        _Thickness("Faserdicke", Range(0.2, 1)) = 0.62
        _Comb("Fallrichtung (Objekt)", Vector) = (0, -0.6, -0.25, 0)
        _RootShade("Dunkler am Fuß", Range(0, 1)) = 0.5
        _Rim("Heller Flaum am Rand", Range(0, 2)) = 0.55
        _Variation("Farbunterschiede", Range(0, 1)) = 0.16
        _Patches("Große Flecken", Range(0, 1)) = 0
        _SecondColor("Karofarbe", Color) = (1,1,1,1)
        _Checker("Karogröße (m), 0 = aus", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+20" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SecondColor;
            float4 _Comb;
            float _Length;
            float _Density;
            float _Thickness;
            float _RootShade;
            float _Rim;
            float _Variation;
            float _Patches;
            float _Checker;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float4 root : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 root : TEXCOORD2;
            half4 color : TEXCOORD3;
        };

        float3 Hash(float3 p)
        {
            p = frac(p * float3(0.1031, 0.1030, 0.0973));
            p += dot(p, p.yxz + 33.33);
            return frac((p.xxy + p.yxx) * p.zyx);
        }

        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i.xyx).x, Hash((i + float2(1, 0)).xyx).x, f.x), lerp(Hash((i + float2(0, 1)).xyx).x, Hash((i + 1).xyx).x, f.x), f.y);
        }

        float3 Grow(Attributes input)
        {
            float height = input.root.w;
            float reach = _Length * input.color.a * height;
            return input.positionOS + input.normalOS * reach + _Comb.xyz * reach * height;
        }

        /// Deckkraft einer Faser an dieser Stelle. strand: Zufallswerte und Lage in der Faser.
        float Coverage(float4 root, out float3 random, out float3 offset)
        {
            // Schräg gedrehtes Raster: So sieht man auf flachen Teppichen keine Reihen.
            float3 p = float3(dot(root.xyz, float3(0.743, 0.371, 0.557)), dot(root.xyz, float3(-0.557, 0.803, 0.208)), dot(root.xyz, float3(-0.370, -0.465, 0.804))) * _Density;
            float3 cell = floor(p);
            random = Hash(cell + 17.0);
            offset = p - cell - 0.5 - (random - 0.5) * 0.62;
            // Jede Faser fällt ein wenig in ihre eigene Richtung.
            offset += (random.zxy - 0.5) * 0.7 * root.w * root.w;
            float height = root.w;
            if (height <= 0.001) return 1;
            float reach = lerp(0.45, 1.0, random.x);
            float radius = _Thickness * pow(saturate(1 - height / reach), 0.8);
            float footprint = max(length(ddx(p)), length(ddy(p)));
            float sharp = saturate((radius - length(offset)) / max(footprint, 0.02) + 0.5) * step(height, reach);
            // Fasern kleiner als ein Bildpunkt: mittlere Deckkraft statt Flimmern
            float average = saturate(1.15 * (1 - height * 1.15));
            return lerp(sharp, average, saturate(footprint * 1.1 - 0.55));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(Grow(input));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.root = input.root;
                output.color = half4(pow(max(input.color.rgb, 0), 2.2), input.color.a);
                return output;
            }

            /// Weiches Stofflicht: läuft um die Kante herum und lässt den Flaum am Rand aufleuchten.
            half3 Cloth(Light light, float3 normal, float3 view, half3 albedo, half fuzz)
            {
                half wrapped = saturate((dot(normal, light.direction) + 0.35) / 1.35);
                half shade = light.shadowAttenuation * light.distanceAttenuation;
                return light.color * shade * (albedo * wrapped + (albedo * 0.7 + 0.08) * fuzz * wrapped);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 random, offset;
                float alpha = Coverage(input.root, random, offset);
                clip(alpha - 0.12);

                float height = input.root.w;
                float3 normal = normalize(normalize(input.normalWS) + TransformObjectToWorldDir(offset + 1e-4) * 0.35 * height);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float2 square = floor(input.root.xz / max(_Checker, 0.01));
                bool second = _Checker > 0 && frac((square.x + square.y) * 0.5) > 0.25;
                half3 albedo = (second ? _SecondColor.rgb : _BaseColor.rgb) * input.color.rgb;
                albedo *= 1 + (random.y - 0.5) * 2 * _Variation;
                if (_Patches > 0) albedo *= 1 + (Noise(input.root.xz * 1.3) * 0.6 + Noise(input.root.xz * 5.1) * 0.4 - 0.5) * 2 * _Patches;
                half depth = lerp(1 - _RootShade, 1.08, sqrt(height));
                half fuzz = pow(1 - saturate(dot(normal, view)), 3) * _Rim * (0.3 + 0.7 * height);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normal;
                inputData.viewDirectionWS = view;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);

                Light main = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 color = SampleSH(normal) * albedo * occlusion.indirectAmbientOcclusion * (1 + fuzz);
                color += Cloth(main, normal, view, albedo, fuzz) * occlusion.directAmbientOcclusion;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                #if defined(_CLUSTER_LIGHT_LOOP)
                [loop] for (uint i = 0; i < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); i++)
                    color += Cloth(GetAdditionalLight(i, input.positionWS, half4(1, 1, 1, 1)), normal, view, albedo, fuzz);
                #endif
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    color += Cloth(GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1)), normal, view, albedo, fuzz);
                LIGHT_LOOP_END
                #endif
                return half4(color * depth, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            // Nur die unterste Schale wirft Schatten, dafür etwas aufgeplustert. Die übrigen fallen zu einem Punkt zusammen.
            float4 Vert(Attributes input) : SV_POSITION
            {
                if (input.root.w > 0.001) return float4(0, 0, 0, -1);
                float3 position = TransformObjectToWorld(input.positionOS + input.normalOS * _Length * input.color.a * 0.45);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 direction = normalize(_LightPosition - position);
                #else
                float3 direction = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, direction)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            // Für die Umgebungsschatten reicht die unterste Schale. So bleibt das weiche Fell davon frei.
            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                if (input.root.w > 0.001)
                {
                    output.positionCS = float4(0, 0, 0, -1);
                    return output;
                }
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(Attributes input) : SV_POSITION
            {
                if (input.root.w > 0.001) return float4(0, 0, 0, -1);
                return TransformObjectToHClip(input.positionOS);
            }

            half Frag(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }
    }
}
