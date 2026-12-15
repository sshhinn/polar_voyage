Shader "Polar Run/Surface"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Emission ("Signal intensity", Range(0, 3)) = 0
        _Ice ("Ice texture", Range(0, 1)) = 0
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half4 _Color;
            half _Emission;
            half _Ice;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            float Hash31(float3 point)
            {
                point = frac(point * 0.1031);
                point += dot(point, point.yzx + 33.33);
                return frac((point.x + point.y) * point.z);
            }

            float GrainAt(float3 point)
            {
                float3 cell = floor(point);
                float3 f = frac(point);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(Hash31(cell), Hash31(cell + float3(1, 0, 0)), f.x);
                float b = lerp(Hash31(cell + float3(0, 1, 0)), Hash31(cell + float3(1, 1, 0)), f.x);
                float c = lerp(Hash31(cell + float3(0, 0, 1)), Hash31(cell + float3(1, 0, 1)), f.x);
                float d = lerp(Hash31(cell + float3(0, 1, 1)), Hash31(cell + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normal);
                half light = 0.61h + 0.38h * saturate(dot(normal, half3(-0.25h, 0.83h, -0.5h)));
                half3 albedo = _Color.rgb * light;
                if (_Ice > 0)
                {
                    float shape = GrainAt(input.world * float3(1.4, 2.6, 0.38));
                    float detail = GrainAt(input.world * float3(7.5, 6.0, 3.4));
                    float strata = sin(dot(input.world, float3(1.0, 4.1, 0.42)) + 6.0 * shape);
                    float vein = pow(saturate(0.5 + 0.5 * strata), 13) * smoothstep(0.34, 0.74, shape);
                    albedo *= 0.58 + 0.63 * shape + 0.21 * detail;
                    albedo += (0.053 * shape + 0.14 * vein) * half3(0.18h, 0.58h, 1.0h);
                }
                half4 color = half4(lerp(albedo, _Color.rgb, saturate(_Emission)) + _Color.rgb * max(0, _Emission - 1), 1);
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
