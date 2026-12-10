// Matte cable / metal head, drawn like the "B - Matte cables" mockups. Hand-written URP HLSL (no Shader Graph).
//   _Metal = 0  cable body: flat palette colour with one lighter highlight band on the side facing the light (the mockup tubes have no dark
//               edge shading), mixed toward white in sRGB space.
//   _Metal = 1  head (collar + arrowhead): a silver plate whose brightness is a vertical gradient in SCREEN space across the head (light at the
//               top, dark at the bottom), with a dark outline where the surface turns away (n.y small).
//   _Metal = 2  the head's outline mesh: flat dark steel.
// Colour constants of the metal are written in sRGB and converted here, because the project renders in linear colour space.
// Fragments outside the board's play area are discarded, except inside this cable's own exit slot: that is how a cable slides out from
// under the bezel without fading.
Shader "Arrows/Cable"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.36, 0.59, 0.56, 1)
        _Brightness ("Brightness", Float) = 1
        _Ambient ("Ambient", Float) = 0.40
        _Metal ("0 = cable body, 1 = metal head, 2 = head outline", Float) = 0
        _HeadZ ("Head centre (world z)", Float) = 0
        _HeadHalf ("Head half extent along screen vertical (world z)", Float) = 0.3
        _ClipRect ("Play area (world xz: minX minZ maxX maxZ)", Vector) = (-1000, -1000, 1000, 1000)
        _SlotRect ("Exit slot (world xz)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Brightness;
                half _Ambient;
                half _Metal;
                float _HeadZ;
                float _HeadHalf;
                float4 _ClipRect;
                float4 _SlotRect;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            // sRGB <-> linear, gamma 2.2 approximation (a few levels off the exact curve at most)
            half3 ToGamma(half3 c) { return pow(max(c, 0.0001), 1.0 / 2.2); }
            half3 ToLinear(half3 c) { return pow(max(c, 0.0), 2.2); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                bool inBoard = all(p >= _ClipRect.xy) && all(p <= _ClipRect.zw);
                bool inSlot = all(p >= _SlotRect.xy) && all(p <= _SlotRect.zw);
                clip((inBoard || inSlot) ? 1.0 : -1.0);

                const half3 outlineSrgb = half3(0.17, 0.19, 0.23);
                if (_Metal > 1.5) return half4(ToLinear(outlineSrgb) * _Brightness, 1);

                half3 n = normalize(i.normalWS);
                if (_Metal > 0.5)
                {
                    half t = saturate(0.5 + (i.positionWS.z - _HeadZ) / (2.0 * max(_HeadHalf, 0.0001)));    // 1 at the screen-top of the head
                    half3 plate = lerp(half3(0.43, 0.455, 0.49), half3(0.885, 0.895, 0.915), t);
                    half edge = smoothstep(0.22, 0.93, saturate(n.y));
                    return half4(ToLinear(lerp(outlineSrgb, plate, edge)) * _Brightness, 1);
                }

                // cable body: highlight band where the surface faces the light sideways
                half2 l2 = normalize(_MainLightPosition.xz);
                half d = dot(n.xz, l2);
                half band = smoothstep(0.05, 0.10, d) * (1.0 - smoothstep(0.62, 0.67, d));
                half3 g = ToGamma(_BaseColor.rgb);
                g = g + (1.0 - g) * (0.21 * band);
                return half4(ToLinear(g) * _Brightness, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
