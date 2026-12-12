
Shader "Custom/HologramMarker"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.1, 0.9, 1.0, 1.0)
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.12
        _FresnelPower ("Edge Glow Power", Range(0.5, 8)) = 2.5
        _FresnelStrength ("Edge Glow Strength", Range(0, 3)) = 1.5
        _ScanDensity ("Scanline Density", Float) = 40
        _ScanSpeed ("Scanline Speed", Float) = 1.5
        _ScanStrength ("Scanline Strength", Range(0, 1)) = 0.5
        _FadeToTop ("Fade Toward Top", Range(0, 1)) = 0.8
        _PulseSpeed ("Pulse Speed", Float) = 2
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.2
        _Flicker ("Flicker", Range(0, 1)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _BaseAlpha;
                half _FresnelPower;
                half _FresnelStrength;
                float _ScanDensity;
                float _ScanSpeed;
                half _ScanStrength;
                half _FadeToTop;
                float _PulseSpeed;
                half _PulseAmount;
                half _Flicker;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));

                float rim = pow(1.0 - saturate(abs(dot(n, viewDir))), _FresnelPower);

                float scan = sin(i.positionWS.y * _ScanDensity - _Time.y * _ScanSpeed * 6.2831853) * 0.5 + 0.5;
                scan = lerp(1.0, scan, _ScanStrength);

                float fade = lerp(1.0, saturate(1.0 - i.uv.y), _FadeToTop);

                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * _PulseAmount;
                float flicker = 1.0 - _Flicker * frac(sin(floor(_Time.y * 24.0) * 12.9898) * 43758.5453);

                float alpha = (_BaseAlpha + rim * _FresnelStrength) * scan * fade * pulse * flicker;
                half3 color = _Color.rgb * (1.0 + rim);

                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
