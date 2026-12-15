Shader "Polar Run/Surface"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Emission ("Signal intensity", Range(0, 3)) = 0
        _Ice ("Ice texture", Range(0, 1)) = 0
        _Deck ("Deck finish", Float) = 0
        _Cabin ("Cabin material", Float) = 0
        _GuideGlow ("Guide rail bounce", Vector) = (0.02, 0.18, 0.21, 0)
        _IceMap ("Glacial ice albedo", 2D) = "gray" {}
        _MetalMap ("Brushed gunmetal albedo", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                float3 local : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half4 _Color;
            half _Emission;
            half _Ice;
            half _Deck;
            half _Cabin;
            float4 _GuideGlow;
            sampler2D _IceMap;
            sampler2D _MetalMap;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.local = input.vertex.xyz;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            float3 SurfaceMap(sampler2D map, float3 samplePosition, float3 normal)
            {
                float3 weights = abs(normal);
                weights *= weights;
                weights /= max(0.001, dot(weights, float3(1, 1, 1)));
                return tex2D(map, samplePosition.zy).rgb * weights.x + tex2D(map, samplePosition.xz).rgb * weights.y +
                    tex2D(map, samplePosition.xy).rgb * weights.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normal);
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                float light = 0.53 + 0.47 * saturate(dot(normal, float3(-0.25, 0.83, -0.5)));
                float rim = pow(1 - saturate(abs(dot(normal, view))), 4);
                float ribs = 0.5 + 0.5 * cos((input.world.z + 12) * 0.3927);
                float lamp = 0.62 + 0.38 * ribs;
                float3 surface = _Color.rgb * light;
                if (_Ice > 0)
                {
                    float3 detail = SurfaceMap(_IceMap, input.world * float3(0.29, 0.24, 0.17), normal);
                    float3 fine = SurfaceMap(_IceMap, input.world * float3(0.91, 0.74, 0.49) + 0.36, normal);
                    surface = surface * (0.50 + detail * 1.65 + fine * 0.24);
                    surface += (detail * 0.22 + float3(0.018, 0.043, 0.066)) * rim * lamp;
                }
                else if (_Emission < 1)
                {
                    float3 position = lerp(input.world * 0.46, input.local * 1.1, _Cabin);
                    float grain = dot(SurfaceMap(_MetalMap, position, normal), float3(0.24, 0.56, 0.2));
                    surface *= light * (0.62 + grain * 1.30);
                    surface += float3(0.022, 0.047, 0.066) * rim * lamp;
                    if (_Deck > 0)
                    {
                        float seam = abs(frac((input.world.z + 11.6) / 4) - 0.5);
                        float edge = smoothstep(0.479, 0.496, seam);
                        float panel = 0.94 + 0.12 * frac(floor((input.world.z + 9.6) / 4) * 0.618);
                        surface *= panel * (1 - 0.36 * edge);
                        float bounce = exp(-abs(abs(input.world.x) - 4.93) * 2.45);
                        surface += _GuideGlow.rgb * bounce * (0.46 + 0.54 * ribs);
                        surface += float3(0.045, 0.105, 0.13) * rim * ribs * 0.7;
                    }
                }
                half4 color = half4(lerp(surface, _Color.rgb, saturate(_Emission)) + _Color.rgb * max(0, _Emission - 1), 1);
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
