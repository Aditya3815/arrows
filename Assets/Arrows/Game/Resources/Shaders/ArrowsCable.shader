// Matte rubber cable / metal tip. Hand-written URP HLSL (no Shader Graph).
// One main light (from the key light), wrapped diffuse, a thin tight highlight on the lit edge, a darker side away from the light, no gloss.
// Fragments outside the board's play area are discarded, except inside this cable's own exit slot: that is how a cable slides out from
// under the bezel without fading.
Shader "Arrows/Cable"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.36, 0.59, 0.56, 1)
        _Brightness ("Brightness", Float) = 1
        _Ambient ("Ambient", Float) = 0.40
        _SpecStrength ("Highlight strength", Float) = 0.14
        _SpecPower ("Highlight tightness", Float) = 40
        _Metal ("Metal plate mode (0 = rubber, 1 = flat silver with dark outline)", Float) = 0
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
                half _SpecStrength;
                half _SpecPower;
                half _Metal;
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

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                bool inBoard = all(p >= _ClipRect.xy) && all(p <= _ClipRect.zw);
                bool inSlot = all(p >= _SlotRect.xy) && all(p <= _SlotRect.zw);
                clip((inBoard || inSlot) ? 1.0 : -1.0);

                half3 n = normalize(i.normalWS);
                half3 l = normalize(_MainLightPosition.xyz);
                half3 v = half3(0, 1, 0);                              // straight-down orthographic camera
                half wrap = saturate(dot(n, l) * 0.5 + 0.5);
                half diffuse = wrap * wrap;
                half3 lightColor = _MainLightColor.rgb;
                half3 col = _BaseColor.rgb * (_Ambient + (1.0 - _Ambient) * diffuse * lightColor);
                half3 h = normalize(l + v);
                half spec = pow(saturate(dot(n, h)), _SpecPower) * _SpecStrength;
                if (_Metal > 0.5)
                {
                    // Seen from above the squashed collar and arrowhead are mostly flat: a bright plate, lighter toward the light, with a thin dark
                    // outline where the surface turns away (n.y small). Matches the silver heads of the mockups.
                    half top = saturate(n.y);
                    half edge = smoothstep(0.12, 0.45, top);
                    half lit = saturate(dot(n, l) * 0.5 + 0.5);
                    half3 plate = lerp(half3(0.55, 0.58, 0.63), half3(0.90, 0.92, 0.95), lit * lit);
                    half3 metal = lerp(half3(0.27, 0.30, 0.35), plate, edge);
                    return half4(metal * _Brightness + spec * lightColor, 1);
                }
                col = col * _Brightness + spec * lightColor;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
