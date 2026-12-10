// Flat-colour matte surfaces from vertex colours: board plate, bezel, screws, peg dots, exit slots, mirror plates, debug view.
// Vertex alpha = how much the main light shapes the colour (0 = flat, 1 = fully lit), so dots and slots stay flat while bevels shade.
// _NoiseAmount adds a very faint luminance grain from the world position (the board surface uses < 2 %).
Shader "Arrows/Matte"
{
    Properties
    {
        _Ambient ("Ambient", Float) = 0.45
        _NoiseAmount ("Grain (luminance fraction)", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Ambient;
                half _NoiseAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 l = normalize(_MainLightPosition.xyz);
                half wrap = saturate(dot(n, l) * 0.5 + 0.5);
                half diffuse = wrap * wrap;
                half shade = _Ambient + (1.0 - _Ambient) * diffuse * 1.15;
                half lit = lerp(1.0, shade, i.color.a);
                half3 col = i.color.rgb * lit;
                float g = hash21(floor(i.positionWS.xz * 48.0)) - 0.5;
                col *= 1.0 + g * _NoiseAmount;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
