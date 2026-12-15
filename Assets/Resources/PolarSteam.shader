Shader "Polar Run/Steam"
{
    Properties { _Elapsed ("Sector time", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) UNITY_VERTEX_OUTPUT_STEREO };
            float _Elapsed;

            Output Vert(Input input)
            {
                Output output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Output, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            half4 Frag(Output input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float height = input.uv.y;
                float side = input.uv.x * 2 - 1;
                float drift = sin(height * 11 - _Elapsed * 4.1) * (0.09 + height * 0.12);
                float plume = 1 - smoothstep(0.10, 0.43 + height * 0.51, abs(side - drift));
                float billow = 0.56 + 0.25 * sin(height * 23 - _Elapsed * 9 + sin(side * 7) * 2) +
                    0.19 * cos(height * 43 - _Elapsed * 15 + side * 11);
                float alpha = plume * saturate(billow) * (1 - smoothstep(0.56, 1, height)) * smoothstep(0, 0.08, height);
                half4 color = half4(lerp(half3(0.57, 0.82, 0.97), half3(0.86, 0.94, 1), billow), alpha * 0.69);
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}
